using System;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.Runtime.Time;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The speech domain coordinator: player bubbles report (guest → host) and fan
/// out (the handler relays, source excluded); trader bubbles are host-broadcast
/// (the host's trader is authoritative — the guests' traders are suppressed
/// from talking on their own by TalkPatch and only replay). The replay writes
/// the FINAL string into the peer's clone (currentString + elapsed display time
/// — the clone's own Update types it out and clears it exactly like the
/// speaking side, Talker.cs:380-414), wrapped in the RemoteApply scope so a
/// future talk path can never re-report it.
/// </summary>
internal sealed class SpeechSync(IWorldControl world, ISessionControl session, RemotePlayerRenderer renderer, ITimeSource time, ILogger<SpeechSync> log)
{
	private readonly IWorldControl _world = world;
	private readonly ISessionControl _session = session;
	private readonly ILogger<SpeechSync> _log = log;

	private readonly PendingPlayerSpeech _bubbles = new();

	internal void BindToSession()
	{
		_world.SpeechReceived += OnSpeechReceived;
		_session.MemberRemoved += OnMemberRemoved;
		_session.RemoteSceneChanged += OnSceneChanged;
	}

	internal void Unbind()
	{
		_world.SpeechReceived -= OnSpeechReceived;
		_session.MemberRemoved -= OnMemberRemoved;
		_session.RemoteSceneChanged -= OnSceneChanged;
		_bubbles.Clear();
	}

	private void OnMemberRemoved(ulong speaker) => _bubbles.Remove(speaker);

	private void OnSceneChanged(ulong speaker, bool inWorld)
	{
		if (!inWorld)
		{
			_bubbles.Remove(speaker);
		}
	}

	/// <summary>
	/// How long an identical trader bubble is suppressed after it was broadcast. A trader's line is
	/// host-broadcast because the host's trader is authoritative, and the game can re-run the same speech
	/// from state a descent, a menu or a hostility step leaves behind: measured 2026-11-02, one session
	/// logged 22,288 trader-bubble broadcasts of the same text at the same position, and the receiving
	/// member dropped every one of them. The wire must not carry a stuck game state.
	/// </summary>
	private const float TraderRepeatWindowSeconds = 2f;

	private string _lastTraderText = "";
	private Vector3 _lastTraderPosition;
	private float _lastTraderAt = float.NegativeInfinity;

	/// <summary>The patch-bridge entry: a bubble was spoken (the game method ran
	/// in full — the text is final). A trader's bubble is host-broadcast (the
	/// guests' traders are suppressed — this never fires there); a player's
	/// bubble reports on the guest and broadcasts on the host (its own bubble is
	/// local; there is no Steam self-connection, so the broadcast only reaches
	/// the other members).</summary>
	internal void OnSpeechReported(Talker talker, string text)
	{
		if (!_session.SessionActive || talker == null) // Unity object — ==
		{
			return;
		}

		if (talker.trader != null) // Unity object — ==
		{
			if (_session.Role != SessionRole.Host)
			{
				return; // a guest trader is suppressed by TalkPatch — defensive
			}

			var pos = talker.trader.transform.position;
			// The same line from the same trader inside the window is the game re-running a speech it
			// already made (see TraderRepeatWindowSeconds); broadcasting it again only makes the receiving
			// member drop it again.
			var sameLine = string.Equals(text, _lastTraderText, StringComparison.Ordinal)
				&& (pos - _lastTraderPosition).sqrMagnitude < 0.25f
				&& Time.realtimeSinceStartup - _lastTraderAt < TraderRepeatWindowSeconds;
			if (sameLine)
			{
				_log.LogDebug("[Speech] the trader repeated the same line at ({X:0.0},{Y:0.0}) — not broadcast again.", pos.x, pos.y);
				return;
			}

			_lastTraderText = text;
			_lastTraderPosition = pos;
			_lastTraderAt = Time.realtimeSinceStartup;
			_world.BroadcastSpeech(0, new SpeechMsg { SpeakerSteamId = 0, TraderPosition = new NetVector2Msg(pos.x, pos.y), Text = text });
			_log.LogInformation("[Speech] host trader bubble at ({X:0.0},{Y:0.0}) from {Owner} (body {Body}, {Length} chars): {Text}.", pos.x, pos.y, talker.gameObject.name, talker.body == null ? "none" : talker.body.name, text.Length, text);
			return;
		}

		// Scripted NPCs and the lab announcer have their own per-client lines.
		var camera = PlayerCamera.main;
		if (camera == null || camera.body == null || camera.body.talker != talker)
		{
			return;
		}

		var msg = new SpeechMsg { SpeakerSteamId = _session.LocalSteamId, Text = text };
		if (_session.Role == SessionRole.Host)
		{
			_world.BroadcastSpeech(0, msg);
			_log.LogInformation("[Speech] host player bubble broadcast.");
		}
		else
		{
			_world.SendSpeech(msg);
			_log.LogInformation("[Speech] player bubble reported.");
		}
	}

	/// <summary>A bubble arrived: the host — apply to its own clone of the
	/// speaker (the handler already relayed to the other guests); a guest —
	/// apply to its clone. Trader bubbles replay on the trader at the position.</summary>
	private void OnSpeechReceived(ulong sender, SpeechMsg msg)
	{
		if (msg.SpeakerSteamId == 0)
		{
			ReplayOnTrader(msg);
			return;
		}

		if (msg.Generation is { } visit)
		{
			_bubbles.Report(msg.SpeakerSteamId, new(visit.RunEpoch, visit.LayerIndex), msg.Text, time.NowMs);
		}
	}

	// The packet can precede the speaker's scene notification in the same
	// poll. Resolve against the renderer after it has applied that poll.
	internal void AfterRender()
	{
		if (_bubbles.HasPending)
		{
			_bubbles.Update(_world.Decisions.Generation, time.NowMs, TryShow);
		}
	}

	private bool TryShow(ulong speaker, string text, float age)
	{
		if (!_session.LocalInWorld || !HarmonyTraverse.HasLiveWorld || WorldGeneration.world.cutsceneActive
			|| !renderer.TryGetRemoteBody(speaker, out var body) || !body.gameObject.activeInHierarchy || body.talker == null)
		{
			return false;
		}

		Replay(body.talker, text, age);
		_log.LogInformation("[Speech] replayed on the clone of {Speaker} at age {Age:F2}s.", speaker, age);
		return true;
	}

	/// <summary>The trader at the position key (position-keyed like the trade
	/// domain — both sides generated the same trader at the same place).</summary>
	private void ReplayOnTrader(SpeechMsg msg)
	{
		var pos = msg.TraderPosition;
		if (pos == null)
		{
			return;
		}

		foreach (var trader in WorldSceneBatch.ActiveTraders())
		{
			if (Vector2.Distance(trader.transform.position, new Vector2(pos.X, pos.Y)) < 2f)
			{
				var talker = trader.talker;
				if (talker != null) // Unity object — ==
				{
					Replay(talker, msg.Text);
					_log.LogInformation("[Speech] replayed trader bubble at ({X:0.0},{Y:0.0}).", pos.X, pos.Y);
				}

				return;
			}
		}

		_log.LogInformation("[Speech] trader not found at ({X:0.0},{Y:0.0}) — dropped.", pos.X, pos.Y);
	}

	/// <summary>Write the final string into the talker — its own Update types it
	/// out and clears the bubble (Talker.cs:380-414), exactly like the speaking
	/// side. Never calls Talk() — that would re-roll the line/distortion locally.
	/// The TextMeshPro reference is touched dynamically (the TextMeshPro assembly
	/// is not referenced).</summary>
	private static void Replay(Talker talker, string text, float age = 0f)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var fields = Traverse.Create(talker);
			fields.Field("currentString").SetValue(text);
			fields.Field("timeSinceTalked").SetValue(age);
			var bubble = fields.Field("text").GetValue(); // the TextMeshPro — untouched if null (the bubble GameObject is lazily created)
			if (bubble != null)
			{
				Traverse.Create(bubble).Property("text").SetValue("");
			}
		}
	}
}
