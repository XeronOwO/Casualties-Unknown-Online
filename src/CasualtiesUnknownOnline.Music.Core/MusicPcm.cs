using System;
using System.Threading.Tasks;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Decode on a worker. Write each page to a fixed-size Unity ring well before the playhead reaches it.</summary>
internal sealed class MusicPcm(MusicTrack track, Func<Func<float[]>, Task<float[]>>? schedule = null) : IDisposable
{
	private const int Ahead = 8;
	internal const int Capacity = 12 * MusicTrack.Rate;
	private readonly MusicDecoder _decoder = new(track);
	private readonly Func<Func<float[]>, Task<float[]>> _schedule = schedule ?? Task.Run;
	private readonly float[] _silence = new float[MusicTrack.Rate * track.Channels];
	private Task<float[]>? _work;
	private int _next;

	internal int FirstWrite { get; private set; } = -1;
	internal double Duration => track.Duration;
	internal double BufferedUntil => _next == track.Pages ? track.Duration : Math.Max(0, (_next * MusicTrack.Rate - track.Skip) / (double)MusicTrack.Rate);

	internal static int Offset(int sample) => sample % Capacity;
	internal static double Position(int sample, double elapsed)
	{
		var lap = Math.Round((elapsed * MusicTrack.Rate - sample) / Capacity);
		return (sample + lap * Capacity) / MusicTrack.Rate;
	}

	internal void Pump(MusicBuffer buffer, double position, Func<float[], int, bool> write)
	{
		var current = track.PageAt(position);
		if (_work != null)
		{
			if (!_work.IsCompleted)
			{
				return;
			}
			var data = _work.GetAwaiter().GetResult();
			_work = null;
			var start = _next * MusicTrack.Rate - track.Skip;
			if (start < 0)
			{
				// Trim the encoder and resampler delay exactly once at the beginning.
				var padding = -start * track.Channels;
				Array.Copy(data, padding, data, 0, data.Length - padding);
				Array.Clear(data, data.Length - padding, padding);
				start = 0;
			}
			// Never replay the previous lap during a starvation or a late game frame.
			if (!write(_silence, Offset((_next + 1) * MusicTrack.Rate - track.Skip)) || !write(data, Offset(start)))
			{
				throw new InvalidOperationException("Cannot write decoded audio to the MP3 source.");
			}
			if (FirstWrite < 0)
			{
				FirstWrite = start;
			}
			_next++;
		}
		if (_next < current)
		{
			_next = current;
		}
		if (_next < current + Ahead && buffer[_next] is { } page)
		{
			_work = _schedule(() => _decoder.Decode(page));
		}
	}

	public void Dispose()
	{
		if (_work is { } pending)
		{
			_ = pending.ContinueWith(t =>
			{
				_ = t.Exception;
				_decoder.Dispose();
			}, TaskScheduler.Default);
		}
		else
		{
			_decoder.Dispose();
		}
	}
}
