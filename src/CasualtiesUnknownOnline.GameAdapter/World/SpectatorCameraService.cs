using System;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Projects a teammate or a free camera without transferring control of either body.
/// Ordinary observation ends on recovery or a rules change. Only an explicit game mode persists.</summary>
internal sealed class SpectatorCameraService(
	RunCoordinator run,
	StoryPlayback story,
	RemotePlayerRenderer renderer,
	ISessionControl session,
	IEntitySyncControl entities,
	ILocalizationService localization,
	IWorldControl world,
	RemoteVitalsService remoteVitals,
	HostRulesService hostRules,
	AnnouncedHostRules announced,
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
		IsCommandSpectator = false;
		_watchingSteamId = 0;
		ReleaseView();
	}

	public bool IsCommandSpectator { get; private set; }

	public bool IsSpectator => IsCommandSpectator || IsWatching;

	public bool IsFreeFly => _freeFlyWanted;

	private SpectatorAccess Access
	{
		get
		{
			var body = run.LocalBody;
			if (!session.SessionActive || !session.LocalInWorld || body == null || story.HoldsMercReceipt)
			{
				return default;
			}

			var rules = session.Role == SessionRole.Host ? hostRules.Current : announced.Current;
			var ending = story.CanSpectate || story.IsMercObserver;
			if (!IsCommandSpectator && !ending && (story.HasReceipt || !body.alive && PlayerCamera.main?.didDeathScreen != true))
			{
				return default;
			}

			return SpectatorAccess.Resolve(rules, IsCommandSpectator, body.alive, body.conscious, body.sleeping, ending, IsFreeFly);
		}
	}

	public bool CanWatch => Access.CanWatch && (IsWatching || FirstTarget() != 0);

	public bool CanCycleWatch => IsWatching && Access.CanWatch && FirstTarget(WatchingSteamId) != 0;

	public bool OffersWatchFromReceipt => _receiptMenu.OffersWatch;

	public bool CanFreeFly => Access.CanFreeFly;

	public bool TryToggleIndependentCamera(out bool enabled)
	{
		enabled = false;
		var camera = PlayerCamera.main;
		if (IsWatching || !session.SessionActive || !session.LocalInWorld || camera == null || ConsoleScript.instance == null)
		{
			return false;
		}

		enabled = !camera.isFreecam;
		if (enabled)
		{
			ConsoleScript.instance.freecamPos = camera.transform.position;
		}
		camera.isFreecam = enabled;
		_touchedCamera = enabled;
		return true;
	}

	public bool EnterSpectatorMode()
	{
		if (!session.SessionActive || !session.LocalInWorld || run.LocalBody == null)
		{
			return false;
		}

		IsCommandSpectator = true;
		RefreshGate();
		log.LogInformation("[Spectator] explicit game mode on.");
		return true;
	}

	public void ExitSpectatorMode()
	{
		IsCommandSpectator = false;
		if (IsWatching)
		{
			StopWatching();
		}
		else
		{
			ReleaseView();
		}
	}

	private void RefreshGate()
	{
		if (IsSpectator != SpectatorPresentationGate.IsActive)
		{
			SpectatorPresentationGate.Set(IsSpectator);
		}
	}

	private void ReleaseView()
	{
		_freeFlyWanted = false;
		_mirrorLogged = null;
		StopCrisisSound();
		SetWatchTarget(null);
		SpectatorPresentationGate.ClearWatched();
		SpectatorPresentationGate.ClearHudBody();
		RefreshGate();
		if (_touchedCamera && PlayerCamera.main != null)
		{
			Release(PlayerCamera.main);
		}
		_touchedCamera = false;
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
		if (!Access.CanWatch || steamId == 0 || steamId == session.LocalSteamId || !TryResolveAnyBody(steamId, out _))
		{
			return false;
		}

		if (WatchingSteamId == steamId)
		{
			return TrySetFreeFly(false);
		}

		if (IsWatching)
		{
			NotifyStopped();
			StopCrisisSound();
		}
		_watchingSteamId = steamId;
		_freeFlyWanted = false;
		RefreshGate();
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

		NotifyStopped();
		_watchingSteamId = 0;
		ReleaseView();
	}

	private void NotifyStopped()
	{
		log.LogInformation("[Spectator] stopped following {SteamId}.", _watchingSteamId);
		world.SendSpectatorNotice(new SpectatorNoticeMsg
		{
			WatcherSteamId = session.LocalSteamId,
			TargetSteamId = _watchingSteamId,
			Watching = false,
		});
	}

	public bool TrySetFreeFly(bool wanted)
	{
		if (!IsWatching || (wanted && !CanFreeFly))
		{
			return false;
		}

		_freeFlyWanted = wanted;
		if (wanted)
		{
			SetWatchTarget(null);
			StopCrisisSound();
			SpectatorPresentationGate.ClearWatched();
			SpectatorPresentationGate.ClearHudBody();
		}
		log.LogInformation("[Spectator] free camera {Enabled}.", wanted);
		return true;
	}

	internal void Update()
	{
		var camera = PlayerCamera.main;
		if (camera == null)
		{
			return;
		}

		var access = Access;
		if (IsWatching && !access.CanWatch)
		{
			log.LogInformation("[Spectator] observation ended after recovery or a change of visibility.");
			StopWatching();
		}
		else if (IsFreeFly && !access.CanFreeFly)
		{
			TrySetFreeFly(false);
		}
		UpdateReturningObserver(camera);
		_receiptMenu.Update(camera, !IsWatching && (run.LocalBody is { alive: false } || story.CanSpectate)
			&& CanWatch, story.HoldsMercReceipt);
		if (!IsWatching)
		{
			return;
		}

		if (!TryResolveAnyBody(_watchingSteamId, out var target))
		{
			log.LogInformation("[Spectator] {SteamId} is no longer followable here (dead, out of the world or dropped); releasing the camera.", _watchingSteamId);
			StopWatching();
			return;
		}

		var mirrorEffects = Access.MirrorEffects;
		var hud = IsFreeFly ? camera.body : target;
		SetWatchTarget(IsFreeFly ? null : target.transform);
		if (IsFreeFly)
		{
			SpectatorPresentationGate.ClearHudBody();
		}
		else
		{
			SpectatorPresentationGate.SetHudBody(target, mirrorEffects);
		}
		if (WoundView.view != null && !RemoteMedicalView.IsOpen && WoundView.view.body != hud)
		{
			WoundView.view.body = hud;
		}

		var reportedOut = mirrorEffects
			&& remoteVitals.TryGet(_watchingSteamId, out var watched)
			&& (!watched.Alive || !watched.Conscious);
		// The vignette follows the reported brain health even while the body is still up: the closer that member is to
		// going out, the redder the spectator's edges — a body fully out uses the bleed colour at full strength.
		var brainAlpha = mirrorEffects && remoteVitals.TryGet(_watchingSteamId, out var vitalsForVignette)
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
		var mirror = $"watched={_watchingSteamId} effects={mirrorEffects} reported={remoteVitals.TryGet(_watchingSteamId, out var probe)} alive={probe?.Alive} conscious={probe?.Conscious} brain={probe?.BrainHealth:F0} gateBlack={SpectatorPresentationGate.WatchedBlackAmount:F2} gateVignetteA={SpectatorPresentationGate.WatchedVignette.a:F2} worldSounds={worldSounds} worldSoundsTotal={SpectatorPresentationGate.TotalWorldSoundsHeard}";
		if (!string.Equals(mirror, _mirrorLogged, StringComparison.Ordinal))
		{
			_mirrorLogged = mirror;
			log.LogInformation("[Spectator] mirror {Mirror}.", mirror);
		}

		// The watched body's crisis sound, played on this client's speaker because the same ruling that mirrors its
		// screen asks the watcher to hear the player they follow: the crisis drone the game plays for a body that is
		// going out. It is the game's own clip (the MusicManager's critical source), started and stopped here, and the
		// gate's depth window is what lets it through the patch that silences everything else.
		var crisis = mirrorEffects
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

	private enum ObserverView { Receipt, SeekingTarget, Manual }
	private ObserverView _observerView;

	internal string? ObserverHint => _observerView != ObserverView.Receipt && !IsWatching && !PauseHandler.paused
		? localization.T(story.CanSpectate && CanWatch ? "story.watch_again" : "story.no_target")
		: null;

	private ulong FirstTarget(ulong except = 0)
	{
		foreach (var peer in session.InWorldRemoteSteamIds())
		{
			if (peer != except && TryResolveAnyBody(peer, out _))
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
		var target = FirstTarget();
		if (target != 0)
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
			&& !camera.endScreen.gameObject.activeSelf && Access.CanWatch)
		{
			_observerView = ObserverView.SeekingTarget;
		}
		if (_observerView == ObserverView.SeekingTarget && story.CanSpectate)
		{
			var target = FirstTarget();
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

		if (!session.IsRemoteInWorld(steamId) || renderer.HasLeftPlay(steamId) || entities.GetRemotePlayer(steamId) is not { Alive: true })
		{
			return false;
		}

		target = body;
		return true;
	}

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
	private void Release(PlayerCamera camera)
	{
		// The wound view belongs to the local body again as soon as the mode stops presenting anyone,
		// even if no other camera field was touched (the target can vanish before the first full frame).
		if (WoundView.view != null && !RemoteMedicalView.IsOpen && camera.body != null // Unity objects — ==
			&& WoundView.view.body != camera.body)
		{
			WoundView.view.body = camera.body;
		}

		_touchedCamera = false;
		camera.isFreecam = false;
		if (camera.body != null)
		{
			var position = camera.body.transform.position;
			camera.transform.position = new Vector3(position.x, position.y, -3f);
			if (!camera.body.conscious)
			{
				camera.blackAmount = camera.body.alive ? PlayerCamera.GetUnconsciousBlack() : 0.25f;
			}
		}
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
