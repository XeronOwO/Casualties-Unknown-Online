using System.Collections;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Starts the native surface cutscene once for the current generated layer.</summary>
internal sealed class RunEndingPlayback(ISessionControl session, IWorldControl world, SurfaceExit exit, ILogger log)
{
	private static readonly AccessTools.FieldRef<WorldGeneration, Coroutine> NativeCoroutine =
		AccessTools.FieldRefAccess<WorldGeneration, Coroutine>("cutsceneCoroutine");

	private bool _startingNative;
	private WorldGeneration? _played;
	private Coroutine? _guestCoroutine;

	private bool IsGuest => session is { SessionActive: true, Role: SessionRole.Guest };

	internal bool Redirect(WorldGeneration scene, RunEnding candidate, ref IEnumerator result)
	{
		if (_startingNative)
		{
			return true;
		}

		if (IsGuest || _played == scene) // Unity object — ==
		{
			result = Empty();
			return false;
		}

		if (session.Role == SessionRole.None && !world.HasCommittedRunBaseline)
		{
			return true;
		}

		var choice = world.DecideRunEnding(exit.Choose(candidate));
		result = choice == RunEnding.None ? Empty() : CreateNative(scene, choice);
		return false;
	}

	internal void Update(WorldGeneration scene)
	{
		if (_played == scene || scene.biomeDepth != 10 || !scene.worldExists || scene.generatingWorld
			|| scene.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial || !session.SessionActive
			|| !HarmonyTraverse.HasLiveWorld || HarmonyTraverse.IsRegenerating())
		{
			return;
		}

		var choice = world.CurrentRunEnding;
		if (choice == RunEnding.None && session.Role == SessionRole.Host && !scene.savePanel.activeSelf
			&& PlayerCamera.main.body != null && !PlayerCamera.main.body.alive && exit.LivingMemberReached(scene.halfHeight - 5f))
		{
			// A spectator's own body can never trigger the native check.
			choice = world.DecideRunEnding(exit.Choose(RunEnding.SurfaceBreach));
		}
		if (choice == RunEnding.None)
		{
			return;
		}

		var playback = scene.StartCoroutine(CreateNative(scene, choice));
		NativeCoroutine(scene) = playback;
		if (IsGuest)
		{
			_guestCoroutine = playback;
		}
	}

	internal bool HandleDescent(WorldGeneration scene)
	{
		if (!IsGuest || _played != scene || world.CurrentRunEnding != RunEnding.SurfaceBreach)
		{
			return false;
		}

		if (!LayerAdvanceCoordinator.InHostEdgeDescent)
		{
			return true;
		}

		// The host may proceed while the member is still reading the cutscene.
		if (_guestCoroutine != null) // Unity object — ==
		{
			scene.StopCoroutine(_guestCoroutine);
			_guestCoroutine = null;
			NativeCoroutine(scene) = null!;
		}

		if (scene.cutsceneActive)
		{
			ScrollableText.ForceClose();
			scene.cutsceneUnder.gameObject.SetActive(false);
			scene.cutsceneOver.gameObject.SetActive(false);
			scene.cutsceneActive = false;
			PlayerCamera.main.body.forceNoMovement = false;
			MusicManager.main.StopSong();
			MusicManager.main.specialLoop = false;
		}

		GlobalDark.main.SetSpeedMultiplier(1f);
		return false;
	}

	internal void ResetLayer()
	{
		_played = null;
		_guestCoroutine = null;
	}

	private IEnumerator CreateNative(WorldGeneration scene, RunEnding choice)
	{
		_played = scene;
		_startingNative = true;
		try
		{
			var native = choice == RunEnding.Merc ? scene.MercEnding() : scene.SurfaceBreachCutscene();
			log.LogInformation("[RunEnding] starting native {Ending} as {Role} at depth {Depth}.",
				choice, session.Role, scene.biomeDepth);
			return native;
		}
		finally
		{
			_startingNative = false;
		}
	}

	private static IEnumerator Empty()
	{
		yield break;
	}
}
