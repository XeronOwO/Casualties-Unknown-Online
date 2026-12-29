using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Voice;

/// <summary>Bounded mono queue between the game and mixer threads. The mixer makes no Unity calls.</summary>
internal sealed class VoicePcm
{
	private const int Rate = VoicePlayout.Rate;
	private readonly float[] _samples = new float[VoicePlayout.Samples * 6];
	private readonly float[] _block = new float[VoicePlayout.Samples * 6];
	private readonly float[] _echo = new float[Rate / 5];
	private readonly object _gate = new();
	private int _read;
	private int _count;
	private int _position;
	private float _filtered;
	private int _tap;
	private float _gain;
	private float _pan;
	private float _wet;
	private float _last;
	private float _next;
	private volatile int _outputRate;
	private volatile VoiceAcoustics _space = VoiceAcoustics.Lobby;
	private volatile float _level = 1;

	internal void SetMix(VoiceAcoustics space, float level, int outputRate)
	{
		_space = space;
		_level = level;
		_outputRate = outputRate;
	}

	internal void Queue(float[] samples, bool reset)
	{
		lock (_gate)
		{
			if (reset || _count + samples.Length > _samples.Length)
			{
				_count = 0;
				_read = 0;
			}
			var start = (_read + _count) % _samples.Length;
			var first = Math.Min(samples.Length, _samples.Length - start);
			Array.Copy(samples, 0, _samples, start, first);
			Array.Copy(samples, first, _samples, 0, samples.Length - first);
			_count += samples.Length;
		}
	}

	internal void Render(float[] output, int channels)
	{
		var mix = _space;
		var outputRate = Math.Max(8000, _outputRate);
		_position %= outputRate;
		var blend = mix.Cutoff >= Rate / 2 ? 1 : 1 - MathF.Exp(-2 * MathF.PI * mix.Cutoff / Rate);
		var delay = (int)(mix.Delay * Rate);
		var gain = mix.Gain * _level;
		// Only copy under the lock. Resampling and reflections never hold up the game thread.
		var cursor = 0;
		var count = CopyBlock((_position + output.Length / channels * Rate) / outputRate);
		for (var i = 0; i < output.Length; i += channels)
		{
			_position += Rate;
			while (_position >= outputRate)
			{
				_position -= outputRate;
				var sample = cursor < count ? _block[cursor++] : 0f;
				_filtered += blend * (sample - _filtered);
				_wet += 0.005f * (mix.Reflections - _wet);
				var reflections = Tap(delay) + 0.55f * Tap(delay * 3 / 2 + 41) + 0.3f * Tap(delay * 2 + 97);
				_echo[_tap] = _filtered + reflections * _wet;
				_tap = (_tap + 1) % _echo.Length;
				_last = _next;
				_next = _filtered + reflections * _wet;
			}
			_gain += 0.004f * (gain - _gain);
			_pan += 0.004f * (mix.Pan - _pan);
			var value = Math.Clamp((_last + (float)_position / outputRate * (_next - _last)) * _gain, -1, 1);
			output[i] = channels == 1 ? value : value * (1 - Math.Max(0, _pan));
			if (channels > 1)
			{
				output[i + 1] = value * (1 + Math.Min(0, _pan));
			}
			for (var extra = 2; extra < channels; extra++)
			{
				output[i + extra] = 0;
			}
		}
	}

	private int CopyBlock(int wanted)
	{
		lock (_gate)
		{
			var count = Math.Min(_count, wanted);
			var first = Math.Min(count, _samples.Length - _read);
			Array.Copy(_samples, _read, _block, 0, first);
			Array.Copy(_samples, 0, _block, first, count - first);
			_count -= count;
			_read = (_read + count) % _samples.Length;
			return count;
		}
	}

	private float Tap(int age) => _echo[(_tap + _echo.Length - age) % _echo.Length];
}
