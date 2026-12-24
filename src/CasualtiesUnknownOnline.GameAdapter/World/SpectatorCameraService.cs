using System;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The dead player's camera, using the game's own mechanisms and nothing else: <c>PlayerCamera.following</c> is
/// the follow target (<c>PlayerCamera.cs</c> reads its position whenever it is set), <c>PlayerCamera.isFreecam</c>
/// is the free camera, and the death screen is hidden and restored through <c>PlayerCamera.endScreen</c> with
/// <c>PlayerCamera.didDeathScreen</c> respected — all four are public fields on the game's own camera, so there
/// is no CUO camera, no CUO death screen and no new window.
///
/// <para>
/// It runs on EVERY client and decides from its own facts: the local body's own liveness, the member rows the
/// session already publishes, and the host's spectator rules. A member's body here is its display clone, which
/// this client already renders — following it reads nothing it was not already sent.
/// </para>
///
/// <para>
/// The exits are the reason the release path is not "just clear the field": the game's own
/// <c>HandleDeathScreen</c> re-arms itself when the body is alive again (<c>PlayerCamera.cs</c>, the second
/// <c>if</c> in that method), so a revive is native — but a player who stops watching while still dead has to
/// get the screen back, and that only happens when the death screen was already latched.
/// </para>
/// </summary>
internal sealed class SpectatorCameraService(
	RunCoordinator run,
	StoryPlayback story,
	RemotePlayerRenderer renderer,
	ISessionControl session,
	IEntitySyncControl entities,
	ILocalizationService localization,
	IWorldControl world,
	RemoteVitalsService remoteVitals,
	ILogger<SpectatorCameraService> log) : ISpectatorControl, ISessionReset
{
	internal void BindToSession()
	{
		session.SessionEnded += ResetSessionState;
		session.LocalSceneReported += OnLocalSceneReported;
	}

	internal void Unbind()
	{
		session.LocalSceneReported -= OnLocalSceneReported;
		session.SessionEnded -= ResetSessionState;
	}

	private void OnLocalSceneReported(SceneStateType scene)
	{
		// A room can outlive its run. Stopping the follow alone leaves the
		// spectator sound gate active, including for a living Merc observer.
		if (scene != SceneStateType.InMenu || run.IsDescending || HarmonyTraverse.IsGenerating())
		{
			return;
		}

		StopWatching();
		ResetSessionState();
	}

	/// <inheritdoc />
	public void ResetSessionState()
	{
		_receiptMenu.Restore();
		_observerView = ObserverView.Receipt;
		if (!IsWatching && !IsSpectator && !_touchedCamera)
		{
			return;
		}

		log.LogInformation("[Spectator] left the world or session, releasing the camera and sound gate.");
		StopCrisisSound();
		_enteredWhileDead = false;
		_mirrorLogged = null;
		_watchingSteamId = 0;
		_spectatorMode = false;
		SpectatorPresentationGate.Set(false);
		SetWatchTarget(null);
		_freeFlyWanted = false;
		_touchedCamera = false;
	}

	/// <summary>Whether this client is in the spectator MODE (the death screen's button or the cheat verb).</summary>
	private bool _spectatorMode;

	/// <inheritdoc />
	public bool IsSpectator => _spectatorMode;

	/// <inheritdoc />
	public bool IsFreeFly => _freeFlyWanted;

	/// <inheritdoc />
	public bool MirrorEffects { get; set; } = true;

	/// <inheritdoc />
	public bool EnterSpectatorMode()
	{
		if (_spectatorMode)
		{
			return true;
		}

		if (!session.SessionActive || !session.LocalInWorld || run.LocalBody == null) // Unity object — ==
		{
			return false;
		}

		_spectatorMode = true;
		_enteredWhileDead = run.LocalBody != null && !run.LocalBody.alive; // Unity object — ==
		SpectatorPresentationGate.Set(true);
		log.LogInformation("[Spectator] spectator mode on (local body {Local}).", session.LocalSteamId);
		return true;
	}

	/// <inheritdoc />
	public void ExitSpectatorMode()
	{
		if (!_spectatorMode)
		{
			return;
		}

		_spectatorMode = false;
		SpectatorPresentationGate.Set(false);
		StopWatching();
		_freeFlyWanted = false;
		log.LogInformation("[Spectator] spectator mode off; normal play.");
	}


	private ulong _watchingSteamId;

	/// <summary>
	/// The watched body's transform, read by <c>PlayerCameraHandleCameraPositionPatch</c>. 1.0 has no
	/// <c>PlayerCamera.following</c> field any more (the camera computes its position from
	/// <c>body.transform.position</c> directly, <c>PlayerCamera.cs:2144</c>), so the follow target is carried here
	/// and the patch skips the game's own computation while it is set.
	/// </summary>
	internal static Transform? WatchTarget { get; private set; }

	/// <summary>Points the camera at a watched body (null returns it to the game's own computation).</summary>
	internal static void SetWatchTarget(Transform? target) => WatchTarget = target;

	/// <summary>Whether this client's camera is currently carrying CUO's follow state. Released only after it was taken: the free-camera field has a second owner in the game itself.</summary>
	private bool _touchedCamera;

	/// <summary>Whether this client asked for the free camera. The RULE decides whether it may have it; this is the player's own choice inside that.</summary>
	private bool _freeFlyWanted;

	/// <inheritdoc />
	public bool IsWatching => _watchingSteamId != 0;

	/// <inheritdoc />
	public ulong WatchingSteamId => _watchingSteamId;

	/// <inheritdoc />
	public bool TryWatch(ulong steamId)
	{
		// Possession is a spectator's act (the ruling: the right-click menu offers it only in spectator mode, no
		// distance or reachability check). The old dead-only gate is gone: a spectator whose body is a passive
		// target in the world may watch anyone whose body this client renders.
		if (!_spectatorMode || steamId == 0 || steamId == session.LocalSteamId)
		{
			return false;
		}

		if (!TryResolveAnyBody(steamId, out _))
		{
			return false;
		}

		_watchingSteamId = steamId;
		_freeFlyWanted = false;
		// The watched player is TOLD (the ruling): the host relays this to that member alone.
		world.SendSpectatorNotice(new SpectatorNoticeMsg
		{
			WatcherSteamId = session.LocalSteamId,
			TargetSteamId = steamId,
			Watching = true,
		});
		log.LogInformation("[Spectator] following {SteamId} (local body {Local} is {State}).",
			steamId, session.LocalSteamId, Describe(run.LocalBody));
		return true;
	}

	/// <inheritdoc />
	public void StopWatching()
	{
		if (!IsWatching)
		{
			return;
		}

		log.LogInformation("[Spectator] stopped following {SteamId}.", _watchingSteamId);
		// The watched player is told it ended, by the same targeted path the start took.
		world.SendSpectatorNotice(new SpectatorNoticeMsg
		{
			WatcherSteamId = session.LocalSteamId,
			TargetSteamId = _watchingSteamId,
			Watching = false,
		});
		_watchingSteamId = 0;
		_freeFlyWanted = false;
		StopCrisisSound();
	}

	/// <inheritdoc />
	public bool TrySetFreeFly(bool wanted)
	{
		if (!IsWatching)
		{
			log.LogInformation("[Spectator] free-fly {State} refused: this client is not watching anyone.", wanted ? "on" : "off");
			return false;
		}

		// No host rule any more: the user's ruling made free movement a capability OF THE MODE, and the three
		// spectator switches are superseded by the cheat-gated verb and the receipt's button.
		log.LogInformation("[Spectator] free-fly {State} by this client's own request.", wanted ? "on" : "off");
		_freeFlyWanted = wanted;
		return true;
	}

	/// <summary>
	/// One frame of the camera's own state. Called from the adapter's pump, so it runs on every client and only
	/// touches this client's camera.
	/// </summary>
	internal void Update()
	{
		var camera = PlayerCamera.main;
		if (camera == null)
		{
			return;
		}

		// The ruling: a revived player returns to normal play IMMEDIATELY, whichever revive path woke them. Only a
		// mode entered from the death screen ends this way — a spectator's body staying ALIVE is the ruling's own
		// shape (the body remains in the world), so "alive" alone is not a revive; the transition from the death
		// state is what this watches, recorded at entry.
		if (_spectatorMode && _enteredWhileDead && run.LocalBody != null && run.LocalBody.alive) // Unity objects — ==
		{
			log.LogInformation("[Spectator] the body that died is alive again; leaving spectator mode.");
			ExitSpectatorMode();
		}

		// The death screen's own menu-return button is the mode's second entrance (the user's ruling): a dead
		// player on the receipt may watch instead of leaving the run.
		UpdateReturningObserver(camera);
		if (_spectatorMode && !_enteredWhileDead && story.HasReceipt && !story.CanSpectate && _observerView == ObserverView.Receipt)
		{
			ExitSpectatorMode();
		}

		_receiptMenu.Update(camera, run.LocalBody is { alive: false }
			|| (story.CanSpectate && !IsWatching && FirstStoryTarget() != 0), story.HoldsMercReceipt);

		// The watch lives and dies with the MODE: leaving spectator mode (a revive or the verb) releases the camera,
		// and a followed member who dies, leaves or drops gives it up as well (the choice of who to watch next
		// belongs to the player).
		if (!_spectatorMode || !IsWatching)
		{
			Release(camera);
			return;
		}

		// The followed member died, left the layer or dropped — the case the ticket insists must not leave the
		// camera nowhere. The choice of who to watch next belongs to the player (the member list is the chooser
		// they already have), so this reports it and gives the screen back rather than picking for them.
		if (!TryResolveAnyBody(_watchingSteamId, out var target))
		{
			log.LogInformation("[Spectator] {SteamId} is no longer followable here (dead, out of the world or dropped); back to the death screen.", _watchingSteamId);
			StopWatching();
			Release(camera);
			return;
		}

		SetWatchTarget(target.transform);
		// The game's own status icons read this field: point them at the WATCHED body while the mode is on, so the
		// HUD presents the player being watched (the ruling's "looks like I am playing them").
		SpectatorPresentationGate.SetHudBody(target);

		// WoundView.UpdateView draws the limb strip (including the prosthetic icon at WoundView.cs:502) from
		// WoundView.view.body, not from the camera. Point it at the watched clone too, unless the remote medical
		// focus owns the panel — that focus has its own display body and must win while it is open.
		if (WoundView.view != null && !RemoteMedicalView.IsOpen && WoundView.view.body != target) // Unity objects — ==
		{
			WoundView.view.body = target;
		}

		// The watched body's own screen state, mirrored for the effects patch — from the REPORTED vitals, never the
		// render clone: the clone's own `alive`/`blood` are its local template values (blood reads 100 for everyone),
		// which is exactly why the first mirror never moved. A body reported out blacks the screen and a body reported
		// bleeding reddens the vignette; when this client holds no snapshot yet the screen stays clear.
		var reportedOut = MirrorEffects
			&& remoteVitals.TryGet(_watchingSteamId, out var watched)
			&& (!watched.Alive || !watched.Conscious);
		// The vignette follows the reported brain health even while the body is still up: the closer that member is to
		// going out, the redder the spectator's edges — a body fully out uses the bleed colour at full strength.
		var brainAlpha = MirrorEffects && remoteVitals.TryGet(_watchingSteamId, out var vitalsForVignette)
			? Mathf.Clamp01((100f - vitalsForVignette.BrainHealth) / 100f) * MaxVignetteAlpha
			: 0f;
		SpectatorPresentationGate.SetWatched(
			reportedOut ? UnconsciousBlackAmount : 0f,
			new Color(BleedVignette.r, BleedVignette.g, BleedVignette.b, brainAlpha));

		// The mirror's own probe: prints the SOURCE values (the reported snapshot), the values written into the gate and
		// what the camera will be given — once per change, so a still body does not flood the log.
		// The world's audible half, sampled here: the count of sounds the gate let through since the last frame that
		// changed the mirror line, so a reading can prove the observed players are not silent rather than trusting it.
		var worldSounds = SpectatorPresentationGate.WorldSoundsHeard;
		SpectatorPresentationGate.ResetWorldSounds();
		var mirror = $"watched={_watchingSteamId} effects={MirrorEffects} reported={remoteVitals.TryGet(_watchingSteamId, out var probe)} alive={probe?.Alive} conscious={probe?.Conscious} brain={probe?.BrainHealth:F0} gateBlack={SpectatorPresentationGate.WatchedBlackAmount:F2} gateVignetteA={SpectatorPresentationGate.WatchedVignette.a:F2} worldSounds={worldSounds} worldSoundsTotal={SpectatorPresentationGate.TotalWorldSoundsHeard}";
		if (!string.Equals(mirror, _mirrorLogged, StringComparison.Ordinal))
		{
			_mirrorLogged = mirror;
			log.LogInformation("[Spectator] mirror {Mirror}.", mirror);
		}

		// The watched body's crisis sound, played on this client's speaker because the same ruling that mirrors its
		// screen asks the watcher to hear the player they follow: the crisis drone the game plays for a body that is
		// going out. It is the game's own clip (the MusicManager's critical source), started and stopped here, and the
		// gate's depth window is what lets it through the patch that silences everything else.
		var crisis = MirrorEffects
			&& remoteVitals.TryGet(_watchingSteamId, out var watchedVitals)
			&& watchedVitals.Alive
			&& (!watchedVitals.Conscious || watchedVitals.BrainHealth <= CriticalBrainHealth);
		UpdateCrisisSound(crisis);

		// The free camera is given a position the first frame it is asked for: the game's own /freecam command
		// seeds it from wherever the camera is, and without that the follow target is dropped and the view jumps
		// to whatever freecamPos last held — the layer origin on a fresh session.
		var fly = _freeFlyWanted;
		if (fly && !camera.isFreecam && ConsoleScript.instance != null) // Unity object — ==
		{
			ConsoleScript.instance.freecamPos = camera.transform.position;
		}

		camera.isFreecam = fly;
		_touchedCamera = true;

		// The death screen is the entry point, so it is hidden only while a follow target is actually set.
		if (camera.endScreen != null && camera.endScreen.gameObject.activeSelf) // Unity object — ==
		{
			camera.endScreen.gameObject.SetActive(false);
		}
	}

	private readonly ReceiptMenuButton _receiptMenu = new(localization, log);

	/// <summary>Whether the mode was entered from a DEAD body: only that mode ends when the body comes back to life
	/// (a spectator whose body was alive at entry is already in the ruling's shape and leaves by the verb).</summary>
	private bool _enteredWhileDead;
	private enum ObserverView { Receipt, SeekingTarget, Manual }
	private ObserverView _observerView;

	internal string? ObserverHint => _observerView != ObserverView.Receipt && !IsWatching && !PauseHandler.paused
		? localization.T(story.CanSpectate && FirstStoryTarget() != 0 ? "story.watch_again" : "story.no_target")
		: null;

	private ulong FirstStoryTarget()
	{
		foreach (var peer in session.InWorldRemoteSteamIds())
		{
			if (entities.GetRemotePlayer(peer) is { Alive: true } && TryResolveAnyBody(peer, out _))
			{
				return peer;
			}
		}
		return 0;
	}

	internal bool TryWatchFromReceipt()
	{
		if (story.HoldsMercReceipt)
		{
			return true;
		}

		if (!_receiptMenu.OffersWatch)
		{
			return false;
		}

		// A disconnect between rendering and the click must never turn Watch
		// into an unintended exit. The next frame restores the menu label.
		var target = story.CanSpectate ? FirstStoryTarget() : 0;
		if (target != 0 && EnterSpectatorMode())
		{
			TryWatch(target);
		}
		return true;
	}

	private void UpdateReturningObserver(PlayerCamera camera)
	{
		if (!story.IsMercObserver)
		{
			_observerView = ObserverView.Receipt;
			return;
		}

		// A new camera after Continue or reconnect has no native paper to restore.
		if (_observerView == ObserverView.Receipt && !_touchedCamera && !IsWatching && camera.endScreen != null
			&& !camera.endScreen.gameObject.activeSelf && EnterSpectatorMode())
		{
			_observerView = ObserverView.SeekingTarget;
		}
		if (_observerView == ObserverView.SeekingTarget && story.CanSpectate)
		{
			var target = FirstStoryTarget();
			if (IsWatching || (target != 0 && TryWatch(target)))
			{
				_observerView = ObserverView.Manual;
			}
		}
	}

	/// <summary>The last mirror line logged, so the per-frame write reports once per change rather than every frame.</summary>
	private string? _mirrorLogged;

	/// <summary>
	/// The body to follow, or false when there is nobody to follow. The clone's OWN <c>alive</c> is its brain
	/// health, which CUO never writes, so the session's published liveness is the authority — but DEATH IS NOT A
	/// REFUSAL any more (the user's KrokMP-aligned rule): a corpse stays watchable, and the watch moves on only when
	/// the body is not here at all (left the world, dropped, or was never rendered on this client).
	/// </summary>
	private bool TryResolveAnyBody(ulong steamId, out Body target)
	{
		target = null!;
		if (!renderer.TryGetRemoteBody(steamId, out var body) || body == null) // Unity object — ==
		{
			return false;
		}

		if (!session.IsRemoteInWorld(steamId) || renderer.HasLeftPlay(steamId) || entities.GetRemotePlayer(steamId) is null)
		{
			return false;
		}

		target = body;
		return true;
	}

	/// <summary>
	/// Give the camera back: no follow target, no free camera, and the death screen restored if the game latched
	/// it. It gives back only what it took (<see cref="_touchedCamera"/>): <c>isFreecam</c> has a second owner in
	/// the game's own <c>/freecam</c> command, and clearing it on every frame of every session would switch that
	/// command off for everyone.
	/// </summary>
	/// <summary>The black amount an unconscious body's screen sits at; the watched body's own screen effect.</summary>
	private const float UnconsciousBlackAmount = 0.8f;

	/// <summary>The colour the watched body's screen vignette reddens to as its brain health runs out.</summary>
	private static readonly Color BleedVignette = new(0.65f, 0.05f, 0.05f, 0f);

	/// <summary>The vignette's strongest alpha: at a reported brain health of zero the edges are half red.</summary>
	private const float MaxVignetteAlpha = 0.5f;

	/// <summary>The reported brain health at which the watched body counts as going out: the crisis drone starts here.</summary>
	private const float CriticalBrainHealth = 35f;

	/// <summary>The watched body's crisis drone, owned here so the same body does not stack a source per frame.</summary>
	private AudioSource? _crisisSource;

	/// <summary>
	/// Starts or stops the watched body's crisis drone. The clip is the game's own (the MusicManager's critical
	/// source, read rather than hardcoded), the play goes through the normal sound path inside the gate's depth window
	/// so the spectator's silence does not swallow it, and it stops the moment the body recovers or the watch ends.
	/// </summary>
	private void UpdateCrisisSound(bool wanted)
	{
		if (!wanted)
		{
			StopCrisisSound();
			return;
		}

		if (_crisisSource != null) // Unity object — ==
		{
			return;
		}

		var clip = MusicManager.main != null ? MusicManager.main.critSource : null; // Unity objects — ==
		if (clip == null || clip.clip == null)
		{
			return;
		}

		SpectatorPresentationGate.BeginWatchedSound();
		try
		{
			_crisisSource = Sound.Play(clip.clip, Vector2.zero, true, false, null, 0.6f, 1f, true, true);
			if (_crisisSource != null) // Unity object — ==
			{
				_crisisSource.loop = true;
			}
		}
		finally
		{
			SpectatorPresentationGate.EndWatchedSound();
		}

		log.LogInformation("[Spectator] crisis sound started for the watched body.");
	}

	private void StopCrisisSound()
	{
		if (_crisisSource == null) // Unity object — ==
		{
			return;
		}

		_crisisSource.Stop();
		Object.Destroy(_crisisSource.gameObject);
		_crisisSource = null;
		log.LogInformation("[Spectator] crisis sound stopped for the watched body.");
	}

	/// <summary>The vignette alpha for a blood volume: full at nothing left, clear at the whole five litres.</summary>
	private static Color OpacityFor(Color colour, float bloodVolume) =>
		new(colour.r, colour.g, colour.b, Mathf.Clamp01((5f - bloodVolume) / 5f) * 0.5f);

	private void Release(PlayerCamera camera)
	{
		// The wound view belongs to the local body again as soon as the mode stops presenting anyone,
		// even if no other camera field was touched (the target can vanish before the first full frame).
		if (WoundView.view != null && !RemoteMedicalView.IsOpen && camera.body != null // Unity objects — ==
			&& WoundView.view.body != camera.body)
		{
			WoundView.view.body = camera.body;
		}

		if (!_touchedCamera)
		{
			return;
		}

		_touchedCamera = false;
		SpectatorPresentationGate.ClearWatched();
		SpectatorPresentationGate.ClearHudBody();
		SetWatchTarget(null);

		camera.isFreecam = false;
		if (camera.endScreen != null // Unity object — ==
			&& (camera.didDeathScreen || (story.HasReceipt && _observerView == ObserverView.Receipt))
			&& !camera.endScreen.gameObject.activeSelf)
		{
			camera.endScreen.gameObject.SetActive(true);
		}
	}

	private static string Describe(Body? body) =>
		body == null ? "gone" : body.alive ? "alive" : body.conscious ? "dead" : "dead and unconscious";
}
