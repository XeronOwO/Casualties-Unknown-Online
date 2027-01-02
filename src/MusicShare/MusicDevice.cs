using System;
using System.Linq;
using System.Threading.Tasks;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.Logging;
using MusicShare.Core;
using UnityEngine;
using UnityObject = UnityEngine.Object;

namespace MusicShare;

/// <summary>One audio source per item, independent of the background music and of the other players.</summary>
internal sealed class MusicDevice : IMusicOutput
{
	private readonly MusicMod _mod;
	private readonly ulong _device;
	private readonly MusicPcm? _pcm;
	private MusicEncoder? _encoder;
	private Task<byte[]>? _encoding;
	private float[]? _input;
	private AudioClip? _clip;
	private AudioSource? _source;
	private double _refresh;
	private double _elapsed;
	private readonly Func<float[], int, bool>? _write;
	private double _missingSince = double.PositiveInfinity;
	private double _nextEncode;
	private float _volume;
	private bool _started;

	internal MusicDevice(MusicMod mod, ulong device, MusicTrack? remote = null)
	{
		_mod = mod;
		_device = device;
		if (remote == null)
		{
			return;
		}
		if (remote.Installed)
		{
			_clip = Resources.LoadAll<AudioClip>("Sounds/music").FirstOrDefault(clip => clip.name == remote.Resource);
			Failed = _clip == null;
		}
		else
		{
			_pcm = new MusicPcm(remote);
			_clip = AudioClip.Create("MP3", MusicPcm.Capacity, remote.Channels, MusicTrack.Rate, false);
			_write = _clip.SetData;
		}
	}

	internal MusicTrack Select(AudioClip clip, bool installed)
	{
		_clip = clip;
		if (installed)
		{
			return new MusicTrack((int)Math.Round(clip.length * MusicTrack.Rate), clip.channels, 0, clip.name);
		}
		_encoder = new MusicEncoder(clip.frequency, clip.channels, clip.samples);
		_input = new float[clip.frequency * clip.channels];
		return _encoder.Track;
	}

	internal AudioSource? Source => _source;
	internal int FirstWrite => _pcm?.FirstWrite ?? -1;
	internal double Duration => _pcm?.Duration ?? (_clip == null ? 0 : _clip.length);
	internal float Gain { get; private set; }
	public bool Failed { get; private set; }
	public double BufferedUntil { get; private set; }
	public double Position => _source == null || _clip == null ? 0 : _pcm == null
		? _source.timeSamples / (double)_clip.frequency : MusicPcm.Position(_source.timeSamples, _elapsed);

	private int Sample(double position) => _pcm == null
		? (int)(position * _clip!.frequency) : MusicPcm.Offset((int)(position * MusicTrack.Rate));

	public void Tick(MusicBuffer buffer, double position)
	{
		if (Failed || _clip == null || _clip.loadState == AudioDataLoadState.Failed || (_started && _source == null))
		{
			Failed = true;
			return;
		}
		var now = Time.realtimeSinceStartupAsDouble;
		try
		{
			if (_clip.loadState != AudioDataLoadState.Loaded)
			{
				return;
			}
			if (_encoder != null)
			{
				Encode(buffer, _clip, _encoder, now);
			}
			_elapsed = position;
			_pcm?.Pump(buffer, position, _write!);
			BufferedUntil = _pcm?.BufferedUntil ?? buffer.Track.Duration;
		}
		catch (Exception exception)
		{
			_mod.Context.Logger.LogWarning(exception, "[Music] Device {Device} codec failure.", _device);
			if (_encoder != null)
			{
				MusicGate.Failure("unreadable");
			}
			Failed = true;
			return;
		}

		if (_source == null)
		{
			_source = new GameObject("MP3 player").AddComponent<AudioSource>();
			UnityObject.DontDestroyOnLoad(_source.gameObject);
			_source.playOnAwake = false;
			_source.loop = _pcm != null;
			_source.clip = _clip;
			_source.dopplerLevel = 0;
			_source.spatialBlend = 0;
			_source.volume = 0;
			_started = true;
		}
		if (now >= _refresh)
		{
			_refresh = now + 0.05;
			Place(_source, now);
		}
		_source.volume = Mathf.MoveTowards(_source.volume, _volume, Time.unscaledDeltaTime * 8);
	}

	private void Encode(MusicBuffer buffer, AudioClip clip, MusicEncoder encoder, double now)
	{
		if (_encoding != null)
		{
			if (!_encoding.IsCompleted)
			{
				return;
			}
			buffer.Add(buffer.Count, _encoding.GetAwaiter().GetResult());
			_encoding = null;
		}
		if (buffer.Count >= buffer.Track.Pages || now < _nextEncode)
		{
			return;
		}
		// Read a bounded slice on the Unity thread. GetData wraps at EOF, so zero the padded tail explicitly.
		var offset = buffer.Count * clip.frequency;
		var remaining = Math.Max(0, clip.samples - offset);
		var data = _input!;
		if (remaining > 0 && !clip.GetData(data, offset))
		{
			throw new InvalidOperationException("Cannot read selected clip.");
		}
		if (remaining < clip.frequency)
		{
			Array.Clear(data, remaining * clip.channels, data.Length - remaining * clip.channels);
		}
		_nextEncode = now + (buffer.Count < 4 ? 0.01 : 0.1);
		_encoding = Task.Run(() => encoder.Encode(data));
	}

	private void Place(AudioSource source, double now)
	{
		var state = _mod.Context.GameState;
		Gain = _volume = 0;
		if (!state.TryGetItem(_device, out var item))
		{
			_missingSince = Math.Min(_missingSince, now);
			Failed = now - _missingSince > 15;
			return;
		}
		_missingSince = double.PositiveInfinity;
		if (item.Location == ModItemLocation.Terminal || item.ItemId != "mp3player")
		{
			Failed = true;
			return;
		}
		if (MusicManager.main == null || !state.TryGetPlayerPosition(_mod.LocalId, out var x, out var y))
		{
			return;
		}
		var sx = item.X;
		var sy = item.Y;
		if (item.Location != ModItemLocation.World && !state.TryGetPlayerPosition(item.OwnerSteamId, out sx, out sy))
		{
			return;
		}
		source.transform.position = new Vector3(sx, sy, 0);
		var relative = new Vector2(sx - x, sy - y);
		Gain = 1f - Mathf.SmoothStep(0, 1, (relative.magnitude - 2f) / 16f);
		source.panStereo = Mathf.Clamp(relative.x / 12f, -0.8f, 0.8f);
		_volume = Gain * MusicManager.main.origVolume;
	}

	public void Schedule(double offset, double delay)
	{
		if (_source == null || _clip == null)
		{
			return;
		}
		_source.Stop();
		_source.pitch = 1;
		_source.timeSamples = Sample(offset);
		var start = AudioSettings.dspTime + delay;
		_source.PlayScheduled(start);
		if (_pcm != null)
		{
			_source.SetScheduledEndTime(start + Duration - offset);
		}
		_mod.Context.Logger.LogInformation("[Music] MP3 {Device} scheduled at {Offset:F3}s, lead {Lead:F3}s.", _device, offset, delay);
	}

	public void Correct(double position)
	{
		if (_source == null || _clip == null || position < 0 || position >= Duration)
		{
			return;
		}
		var drift = position - Position;
		if (Math.Abs(drift) > 0.18)
		{
			_source.timeSamples = Sample(position);
			_source.pitch = 1;
			return;
		}
		_source.pitch = Math.Abs(drift) < 0.02 ? 1 : 1 + Mathf.Clamp((float)drift * 0.15f, -0.01f, 0.01f);
	}

	public void Pause()
	{
		if (_source != null)
		{
			_source.Stop();
			_mod.Context.Logger.LogInformation("[Music] MP3 {Device} buffer exhausted. Following the live position.", _device);
		}
	}

	public void Clear()
	{
		if (_source != null)
		{
			_source.Stop();
			_source.clip = null;
			UnityObject.Destroy(_source.gameObject);
		}
		if (_pcm != null)
		{
			_pcm.Dispose();
			if (_clip != null)
			{
				UnityObject.Destroy(_clip);
			}
		}
		if (_encoding is { } pending && _encoder is { } encoder)
		{
			_ = pending.ContinueWith(t =>
			{
				_ = t.Exception;
				encoder.Dispose();
			}, TaskScheduler.Default);
		}
		else
		{
			_encoder?.Dispose();
		}
		_source = null;
		_clip = null;
	}
}
