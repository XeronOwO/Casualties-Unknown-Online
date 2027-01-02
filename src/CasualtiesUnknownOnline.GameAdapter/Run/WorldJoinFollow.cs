using System;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>
/// The guest's world-join follow: the host's WorldJoin instruction becomes a local run start, with the two rules that make it safe — a duplicate instruction never
/// restarts the run, and a member following a descent does not take the invite (its baseline promise is undone and the follow keeps going).
/// </summary>
/// <remarks>
/// Its own type because the join is a small state machine of its own (wait for the pre-run script, start the run or the tutorial, never twice) that the coordinator
/// only pumps. It reads the run phase and the descent's activity through delegates and writes the phase through three narrow calls, so the phase stays owned by
/// one object while the rules live here.
/// </remarks>
internal sealed class WorldJoinFollow(
	IWorldControl world,
	GuestMenuGuard guestMenu,
	Func<bool> hasGuestCharacterRestore,
	Action discardGuestRestore,
	Func<RunPhase> phase,
	Func<bool> descentActive,
	Func<bool> inWorld,
	Action setJoinPending,
	Action setIdle,
	Action setStarting,
	ILogger log)
{
	private bool joinIsTutorial;
	private ulong joinEpoch;
	private readonly FreshRunChoiceIntent freshRunChoice = new();
	private int? startingMenuId;

	/// <summary>
	/// How long a join may sit waiting for the menu`s pre-run script before the instruction is dropped. The gate waits for an object a
	/// menu scene normally has within a frame; a client whose menu never loads it would otherwise hold the phase it entered forever — and
	/// only <see cref="RunPhase.Idle"/> accepts a fresh instruction, so the very join that could recover it could never be accepted
	/// (measured 2026-11-01: a member restarted while the host played stayed in JoinPending with no invite it could take).
	/// </summary>
	private const int JoinPendingTimeoutMs = 8_000;

	/// <summary>The tick the current join entered its wait (0 = none).</summary>
	private int joinPendingSinceMs;

	/// <summary>
	/// How long a guest may wait for the host's run baseline before the instruction is dropped. The
	/// baseline rides the checkpoint set that follows the WorldJoin instruction; a normal round trip is
	/// a frame or two, and this bound only turns a producer/delivery failure into a named refusal instead
	/// of a member starting from its own menu settings and generating a different run.
	/// </summary>
	private const int BaselineWaitTimeoutMs = 20_000;

	/// <summary>The tick the current join began waiting for the host's baseline (0 = not waiting).</summary>
	private int baselinePendingSinceMs;

	/// <summary>The "holding for the host's baseline" line fired for this wait, so the hold is observable once and not every frame.</summary>
	private bool baselineWaitLogged;

	/// <summary>
	/// Guest side: the host told us to enter the world (WorldJoin). The menu
	/// may still be loading when it arrives (a right-click "Join Game" launches
	/// a fresh process) — wait for PreRunScript, then start the run. The entry
	/// kind rides in the message (the world params do not exist yet at the
	/// moment the host clicks start, so the biome read would misjudge a
	/// tutorial for a run). Duplicate WorldJoin (a retried handshake answers
	/// each retry with a fresh copy) must not restart the run — a second
	/// StartRun starts a second WaitLoad/LoadScene coroutine over the first,
	/// corrupting the loading flow and diverging the generated world. The
	/// phase machine makes that structural: only Idle accepts a join.
	/// </summary>
	internal void OnJoin(bool isTutorial, bool isFreshRun)
	{
		var currentPhase = phase();
		var epoch = world.CurrentRunEpoch;
		freshRunChoice.Observe(epoch, isFreshRun);
		if (currentPhase == RunPhase.Idle)
		{
			log.LogInformation(
				"[Character] Accepted host world entry: fresh-run flag {FreshRun}, pending fresh-run choice {ChoicePending}, saved guest character {HasRestore}.",
				isFreshRun,
				freshRunChoice.RequiredFor(epoch),
				hasGuestCharacterRestore());
		}

		if (currentPhase != RunPhase.Idle)
		{
			// Already following a run — duplicate instruction ignored.
			world.CancelWorldJoinBaselineDrop();
			if (descentActive())
			{
				// This is the host's own world-entry invite, sent to members it still reads as out of
				// the world: this member is NOT following it (it is generating the same layer from the
				// descent). The invite's baseline promise dropped the params its generation is using —
				// put them back. The kernel checkpoint that follows is the host's current session state;
				// its world projections are deferred by their own generation guards until this member's
				// generation settles, so it cannot replay into the rebuilding world.
				log.LogInformation("[LayerDescent] ignored the host's world-entry invite while following the descent — the baseline its promise dropped was restored.");
			}

			return;
		}

		joinIsTutorial = isTutorial;
		joinEpoch = epoch;
		joinPendingSinceMs = Environment.TickCount;
		baselinePendingSinceMs = 0;
		baselineWaitLogged = false;
		setJoinPending();
		TryStart();
	}

	internal void Update()
	{
		switch (phase())
		{
			case RunPhase.JoinPending:
				TryStart();
				break;
			case RunPhase.Starting:
				CheckStartingMenu();
				break;
		}
	}

	private void CheckStartingMenu()
	{
		// A pending return to the menu can destroy the object hosting WaitLoad during its fade.
		// Only the existing re-entry window may request another invitation from the host.
		var menu = PreRunScript.instance;
		if (menu != null && ReentryPolicy.LostMenuStart(startingMenuId, menu.GetInstanceID(),
			HarmonyTraverse.HasStartedLoading(menu), inWorld() || HarmonyTraverse.HasWorld || HarmonyTraverse.IsGenerating()))
		{
			startingMenuId = null;
			setIdle();
			log.LogWarning("World join interrupted by a replacement menu before generation. Ready for a fresh invitation.");
		}
	}

	private void TryStart()
	{
		if (inWorld())
		{
			return;
		}

		if (HarmonyTraverse.IsGenerating())
		{
			// This client generates for a reason of its own (a run start, or a producer
			// that owns its descent): the instruction belongs to a layer this side is
			// already leaving. A member's end-of-layer choice is no longer such a
			// reason — it is delegated, and the session re-invites this client.
			setIdle();
			return;
		}

		var menu = PreRunScript.instance;
		if (menu == null) // Unity object — == (menu still loading)
		{
			// Bounded wait: a menu that never loads the pre-run script must not hold this phase forever. Only Idle accepts a fresh
			// instruction, so dropping back to Idle is what lets the bounded re-entry ask bring a new one instead of the member
			// waiting for a scene that is not coming (ticket the-pre-run-lobby-can-deadlock).
			if ((uint)(Environment.TickCount - joinPendingSinceMs) >= JoinPendingTimeoutMs)
			{
				setIdle();
				log.LogInformation("World join received but no pre-run script appeared within {Seconds} s — dropped the instruction and returned to Idle so a fresh one can be accepted.", JoinPendingTimeoutMs / 1000);
			}

			return; // stay in JoinPending — the pump retries
		}

		// The host's run baseline is the input the native Start derives the run's live switches from:
		// unchipped, the layer time limit, decay, temperature offset, liquid pushing and the depth-0 body
		// effects are all read once at WorldGeneration.Start (WorldGeneration.cs:253-331). Starting before
		// it is in hand makes Start read this guest's menu settings instead (PreRunScript.StartRun assigns
		// WorldGeneration.runSettings from PreRunScript.runSettings, PreRunScript.cs:400-416), and those
		// cached fields do not follow the baseline later applied at the generation boundary. Wait for the
		// baseline, then hand it to Start through the game's own field.
		WorldStartParams? baseline = null;
		if (!joinIsTutorial)
		{
			baseline = world.WorldParams;
			if (baseline is null)
			{
				if (baselinePendingSinceMs == 0)
				{
					baselinePendingSinceMs = Environment.TickCount;
				}

				if ((uint)(Environment.TickCount - baselinePendingSinceMs) >= BaselineWaitTimeoutMs)
				{
					baselineWaitLogged = false;
					setIdle();
					log.LogError(
						"World join refused: the host's run baseline did not arrive within {Seconds} s — starting now would derive the run's switches from this client's menu settings and generate a different run.",
						BaselineWaitTimeoutMs / 1000);
					return;
				}

				if (!baselineWaitLogged)
				{
					baselineWaitLogged = true;
					log.LogInformation(
						"World join received — holding the local start until the host's run baseline arrives (the game derives unchipped, the time limit, decay, temperature and liquid pushing from it at WorldGeneration.Start).");
				}

				return;
			}

			baselinePendingSinceMs = 0;
			baselineWaitLogged = false;
			if (baseline.IsTutorial)
			{
				setIdle();
				log.LogError("World join refused: the instruction says a run, but the host's baseline is a tutorial.");
				return;
			}

			if (baseline.RunSettings is null)
			{
				setIdle();
				log.LogError(
					"World join refused: the host's run baseline carries no run settings — starting from this client's menu settings would generate a different run.");
				return;
			}
		}
		else if (world.WorldParams is { IsTutorial: false })
		{
			setIdle();
			log.LogError("World join refused: the instruction says a tutorial, but the host's baseline is a run.");
			return;
		}

		// Only this call's false-to-true native latch proves we started following. A different
		// transition already loading, or a locked tutorial gate, must not claim the host's run.
		if (HarmonyTraverse.HasStartedLoading(menu))
		{
			setIdle();
			log.LogInformation("World join deferred: the local menu is already loading another entry.");
			return;
		}

		var freshRun = freshRunChoice.RequiredFor(joinEpoch);
		if (freshRun)
		{
			discardGuestRestore();
		}

		var restoring = !freshRun && hasGuestCharacterRestore();
		if (!guestMenu.Ready(menu, joinIsTutorial, restoring, joinEpoch, freshRun))
		{
			return;
		}

		guestMenu.FollowHostStart(menu, joinIsTutorial);
		if (!HarmonyTraverse.HasStartedLoading(menu))
		{
			setIdle();
			log.LogInformation("World join refused: the local menu did not start loading.");
			return;
		}

		freshRunChoice.Started(joinEpoch);
		startingMenuId = menu.GetInstanceID();
		setStarting();
		log.LogInformation("World join received — starting {Run} to follow.", joinIsTutorial ? "the tutorial" : "a run");
		if (!joinIsTutorial)
		{
			// StartRun copied the menu's table and kicked off WaitLoad, which yields during the fade.
			// Apply the host table now, before the new scene can read the local one.
			var runSettings = baseline!.RunSettings!;
			if (HarmonyTraverse.WriteRunSettings(runSettings))
			{
				log.LogInformation(
					"World join — applied the host's {SettingCount} run settings to WorldGeneration before the scene load, so the native Start derives the run's switches from the host's baseline.",
					runSettings.Count);
			}
			else
			{
				log.LogError(
					"World join — could not overwrite WorldGeneration.runSettings with the host's {SettingCount} run settings: the field was not found, so the guest may start from its local menu settings.",
					runSettings.Count);
			}
		}
	}

	internal void ResetSessionState() => freshRunChoice.Reset();
}
