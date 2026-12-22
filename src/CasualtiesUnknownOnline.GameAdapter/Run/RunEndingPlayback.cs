using System.Collections;
using System.Linq;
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
internal sealed class RunEndingPlayback(ISessionControl session, IWorldControl world, StoryPlayback story, SurfaceExit exit, ILogger log)
{
	private static readonly AccessTools.FieldRef<WorldGeneration, Coroutine> NativeCoroutine =
		AccessTools.FieldRefAccess<WorldGeneration, Coroutine>("cutsceneCoroutine");

	private bool _startingNative;
	private WorldGeneration? _played;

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

		var choice = world.DecideRunEnding(exit.MercenaryEndingPlayers(candidate));
		result = choice == RunEnding.None ? Empty() : CreateNative(scene, LocalRoute());
		return false;
	}

	internal void Update(WorldGeneration scene)
	{
		story.Update(scene, _played == scene && world.CurrentRunEnding != RunEnding.None);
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
			choice = world.DecideRunEnding(exit.MercenaryEndingPlayers(RunEnding.SurfaceBreach));
		}
		if (choice == RunEnding.None)
		{
			return;
		}

		var playback = scene.StartCoroutine(CreateNative(scene, LocalRoute()));
		NativeCoroutine(scene) = playback;
	}

	internal bool HandleDescent(WorldGeneration scene) =>
		_played == scene && LocalRoute() == RunEnding.SurfaceBreach
		&& story.HoldDescent(scene, IsGuest && LayerAdvanceCoordinator.InHostEdgeDescent);

	internal void ResetLayer()
	{
		_played = null;
		story.ResetForLayer(WorldGeneration.world);
	}

	private RunEnding LocalRoute() => world.MercenaryEndingPlayers.Contains(session.LocalSteamId)
		? RunEnding.Merc
		: RunEnding.SurfaceBreach;

	private IEnumerator CreateNative(WorldGeneration scene, RunEnding route)
	{
		_played = scene;
		if (session.SessionActive)
		{
			StoryPlayback.Freeze(scene);
		}
		_startingNative = true;
		try
		{
			var native = route == RunEnding.Merc ? scene.MercEnding() : scene.SurfaceBreachCutscene();
			log.LogInformation("[RunEnding] starting native {Route} (aggregate={Ending}) as {Role} at depth {Depth}.",
				route, world.CurrentRunEnding, session.Role, scene.biomeDepth);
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
