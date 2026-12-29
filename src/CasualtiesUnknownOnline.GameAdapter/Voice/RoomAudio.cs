using System;
using System.Collections.Generic;
using System.Diagnostics;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using Microsoft.Extensions.Logging;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline.GameAdapter.Voice;

internal sealed class RoomAudio : IRoomAudio, ISessionReset, IDisposable
{
	private readonly ISessionControl _session;
	private readonly VoiceChannel _channel;
	private readonly VoiceEnvironment _space;
	private readonly Stopwatch _clock = Stopwatch.StartNew();
	private readonly ILocalizationService _text;
	private readonly ILogger _log;
	private readonly VoiceCapture _capture = new();
	private readonly VoiceHud _hud = new();
	private readonly Dictionary<ulong, VoiceSpeaker> _speakers = [];
	private readonly List<ulong> _finished = [];
	private long _failureUntil;

	public RoomAudio(ISessionControl session, VoiceChannel channel, VoiceEnvironment space,
		ILocalizationService text, ILogger<RoomAudio> log)
	{
		_session = session;
		_channel = channel;
		_space = space;
		_text = text;
		_log = log;
		_channel.Received += Receive;
		_channel.Silenced += Silence;
		_session.SessionEnded += ResetSessionState;
		UnityApp.focusChanged += FocusChanged;
	}

	public void Tick(ModKeybind talk, bool editing)
	{
		if (!_session.SessionActive)
		{
			return;
		}
		var now = _clock.ElapsedMilliseconds;
		try
		{
			if (!editing && talk.Pressed && !_capture.Live)
			{
				_capture.Start(_channel, now);
				_failureUntil = 0;
			}
			if (_capture.Live)
			{
				if (!editing && (talk.Held || talk.Released))
				{
					_capture.Pump(_channel, now, talk.Released);
				}
				if (editing || !talk.Held)
				{
					StopCapture();
				}
			}
		}
		catch (Exception ex)
		{
			StopCapture();
			_failureUntil = now + 3500;
			_log.LogWarning("[Voice] {Role} microphone unavailable ({Kind}). Release and press again to retry.",
				_session.Role, ex.GetType().Name);
		}

		_finished.Clear();
		foreach (var entry in _speakers)
		{
			var speaker = entry.Value;
			if (now - speaker.LastPacket > 600)
			{
				_finished.Add(entry.Key);
				continue;
			}
			try
			{
				speaker.Tick(_space, entry.Key, _channel.Level(entry.Key), now);
			}
			catch (Exception ex)
			{
				_log.LogWarning("[Voice] {Role} discarded an unplayable speech stream ({Kind}).",
					_session.Role, ex.GetType().Name);
				_finished.Add(entry.Key);
			}
		}
		foreach (var id in _finished)
		{
			Silence(id);
		}
		_hud.Show(_capture.Live ? _text.T("voice.live") : _failureUntil != 0 && now < _failureUntil
			? _text.T("voice.failed") : "");
	}

	private void Receive(VoiceFrameMsg frame)
	{
		if (!_speakers.TryGetValue(frame.Speaker, out var speaker))
		{
			try
			{
				speaker = new VoiceSpeaker();
				_speakers.Add(frame.Speaker, speaker);
			}
			catch (Exception ex)
			{
				_log.LogWarning("[Voice] Could not start playback ({Kind}).", ex.GetType().Name);
				return;
			}
		}
		speaker.Push(frame, _clock.ElapsedMilliseconds);
	}

	private void Silence(ulong id)
	{
		if (_speakers.TryGetValue(id, out var speaker))
		{
			_speakers.Remove(id);
			_log.LogDebug("[Voice] {Role} played {Frames} frames including {Lost} concealed gaps.",
				_session.Role, speaker.Decoded, speaker.Concealed);
			speaker.Dispose();
		}
	}

	private void FocusChanged(bool focused)
	{
		if (!focused)
		{
			StopCapture();
			_hud.Show("");
		}
	}

	private void StopCapture()
	{
		try
		{
			_capture.Stop();
		}
		catch (Exception ex)
		{
			_log.LogWarning("[Voice] Failed to release input ({Kind}).", ex.GetType().Name);
		}
	}

	public void ResetSessionState()
	{
		StopCapture();
		_failureUntil = 0;
		_hud.Show("");
		foreach (var speaker in _speakers.Values)
		{
			speaker.Dispose();
		}
		_speakers.Clear();
	}

	public void Dispose()
	{
		UnityApp.focusChanged -= FocusChanged;
		_session.SessionEnded -= ResetSessionState;
		_channel.Silenced -= Silence;
		_channel.Received -= Receive;
		ResetSessionState();
		_capture.Dispose();
		_hud.Dispose();
	}
}
