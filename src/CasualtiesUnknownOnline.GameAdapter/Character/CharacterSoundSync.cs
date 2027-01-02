using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// The player-character action-presentation chain (attack swing / throw
/// swing / exert / gun fire / footstep / landing impact / PantSound
/// vocalizations / direct placeable placement / ingest, meal-end, limb-treatment,
/// world-drink, inventory-gesture and body one-shot sounds): the source side's
/// <c>Sound.Play</c> call is captured by the patches (call-identity scope for
/// the swings/exert/footstep/landing/vocalizations, the GunScript.Fire postfix
/// for gun fire), the exact clip + position + volume/follow + recoil facts travel as
/// one dedicated reliable <see cref="CharacterSoundMsg"/>. Each listener
/// applies the contact range before playback. The receiver's replay runs
/// inside a RemoteApply scope, so the capture patches can never echo the
/// replay. No state is held across calls; a lost message is a lost one-shot
/// presentation (acceptable degradation — there is no persistent fact to heal).
/// </summary>
internal sealed class CharacterSoundSync(
	ICharacterDataControl characterData,
	ISessionControl session,
	RemotePlayerRenderer renderer,
	ILogger<CharacterSoundSync> log)
{
	private readonly ICharacterDataControl _characterData = characterData;
	private readonly ISessionControl _session = session;
	private readonly RemotePlayerRenderer _renderer = renderer;
	private readonly ILogger<CharacterSoundSync> _log = log;

	internal void BindToSession() => _characterData.CharacterSoundReceived += OnReceived;

	internal void Unbind() => _characterData.CharacterSoundReceived -= OnReceived;

	/// <summary>
	/// The patch verified the game played a character action sound (the exact
	/// <c>Sound.Play</c> call ran — the fact is committed by construction).
	/// Report it: a guest sends to the host; the host broadcasts to every
	/// handshaken guest (it already heard its own sound).
	/// </summary>
	internal void Report(CharacterSoundKind kind, string clip, Vector2 pos, float volume,
		bool followOwner, bool twoDimensional, float recoilDegrees = 0f)
	{
		if (!_session.SessionActive || string.IsNullOrEmpty(clip))
		{
			return;
		}

		if (kind == CharacterSoundKind.Consume)
		{
			_log.LogInformation("[CharacterSound] captured consume {Clip} at ({X},{Y}) — reporting to the peers.", clip, pos.x, pos.y);
		}

		_characterData.SendCharacterSound(new CharacterSoundMsg
		{
			OwnerSteamId = _session.LocalSteamId,
			Kind = kind,
			Clip = clip,
			Position = new NetVector2Msg { X = pos.x, Y = pos.y },
			Volume = volume,
			FollowOwner = followOwner,
			TwoDimensional = twoDimensional,
			RecoilDegrees = recoilDegrees,
		});
	}

	internal static float ContactGain(Vector2 position)
	{
		var camera = PlayerCamera.main;
		return camera == null ? 0f : CharacterSoundPolicy.ContactGain(Vector2.Distance(position, camera.transform.position));
	}

	/// <summary>
	/// A report (host) or relay (guest) arrived — replay the exact sound on
	/// the owner's clone. FollowOwner re-parents the played sound to the
	/// remote body when it exists (the clone may not be created yet at a
	/// world-entry edge — the position fallback still plays the sound).
	/// </summary>
	private void OnReceived(ulong sender, CharacterSoundMsg msg)
	{
		if (msg.OwnerSteamId == _session.LocalSteamId)
		{
			// Star topology never sends an owner's sound back to the owner;
			// if one arrives anyway it is stale/misrouted — never double-play.
			_log.LogWarning("[CharacterSound] own sound echo from {Sender} dropped.", sender);
			return;
		}

		var pos = new Vector2(msg.Position.X, msg.Position.Y);
		var volume = msg.Volume;
		var twoDimensional = msg.TwoDimensional;
		if (msg.Kind is CharacterSoundKind.AttackSwing or CharacterSoundKind.ThrowSwing or CharacterSoundKind.Exert)
		{
			volume *= ContactGain(pos);
			if (volume <= 0f)
			{
				return;
			}

			// The owner's effort is dry on their own client. Other players
			// hear a voice in the world, just like the swing beside it.
			twoDimensional = false;
		}

		if (msg.Kind == CharacterSoundKind.Consume)
		{
			_log.LogInformation("[CharacterSound] replay consume {Clip} at ({X},{Y}) from {Owner}.", msg.Clip, pos.x, pos.y, msg.OwnerSteamId);
		}

		var hasBody = _renderer.TryGetRemoteBody(msg.OwnerSteamId, out var body);
		// The clip is resolved the way the side that PLAYED it did: the resource path first, then the owner body's own PantSound arrays, because the bark
		// and pain vocalizations are AudioClip picks whose names are not resource paths (measured 2026-11-01: a bark played `pain1` on the acting client and
		// nothing on any peer, because `Sounds/pain1` does not exist while the clip sits in the owner's `barkSounds`).
		var clip = CharacterSoundClipResolution.Resolve(msg.Clip, hasBody ? body : null);
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var follow = msg.FollowOwner && hasBody && body != null ? body.transform : null; // Unity object — ==
			if (clip != null) // Unity object — ==
			{
				Sound.Play(clip, pos, twoDimensional, true, follow, volume, 1f, false, false);
			}
			else
			{
				Sound.Play(msg.Clip, pos, twoDimensional, true, follow, volume, 1f, false, false);
			}
		}

		// GunFire: the owner's Fire added knockBack * 8 to gunangle
		// (GunScript.cs:221) — mirror the same one-shot kick on the clone's
		// arms animator. Body.HandleVisuals lerps gunangle back to the synced
		// aim on the next frame (Body.cs:3271), so this is a natural transient.
		if (msg.Kind == CharacterSoundKind.GunFire && hasBody && body != null && msg.RecoilDegrees != 0f) // Unity object — ==
		{
			body.armsAnimator.SetFloat("gunangle", body.armsAnimator.GetFloat("gunangle") + msg.RecoilDegrees);
		}

		// GunFire: the source's GunScript.Fire also played the muzzle particle
		// (GunScript.cs:191). A render clone never runs Fire, so replay the
		// particle by finding the clone gun nearest to the reported fire point.
		if (msg.Kind == CharacterSoundKind.GunFire && hasBody && body != null) // Unity object — ==
		{
			var played = MuzzleFlashReplay.TryPlay(body, pos);
			_log.LogDebug("[CharacterSound] muzzle flash replay {Result} for owner {Owner} at ({X:F1},{Y:F1}).",
				played ? "ok" : "no gun", msg.OwnerSteamId, pos.x, pos.y);
		}

		_log.LogDebug("[CharacterSound] replayed {Kind} {Clip} for owner {Owner} at ({X:F1},{Y:F1}).",
			msg.Kind, msg.Clip, msg.OwnerSteamId, pos.x, pos.y);
	}
}
