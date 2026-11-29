using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Owns the co-op layer panel. The host sees and can use Continue when the required share of
/// living players reaches the floor, including when the host is above it or dead.
/// </summary>
internal sealed class LayerPanelGate(
	GameAdapterDomains domains,
	RemoteVitalsService vitals,
	ILogger<LayerPanelGate> log)
{
	/// <summary>The native floor probe: the panel's own condition (<c>WorldGeneration.cs</c>'s Update).</summary>
	private const float FloorMargin = 3.1f;

	private readonly GameAdapterDomains _domains = domains;
	private readonly RemoteVitalsService _vitals = vitals;
	private readonly ILogger<LayerPanelGate> _log = log;

	internal bool ControlsVisibility => _domains.Session is { SessionActive: true, Role: SessionRole.Host or SessionRole.Guest };

	internal bool CanContinue(bool localBodyAtFloor)
	{
		if (_domains.Session is not { SessionActive: true, Role: SessionRole.Host })
		{
			return localBodyAtFloor;
		}

		var world = WorldGeneration.world;
		return CanOfferLayerChoices(world) && TheShareIsMet(world, out _, out _);
	}

	/// <summary>Show the co-op host panel when the group's share is met, and keep the guest panel closed.</summary>
	internal void Update()
	{
		if (!ControlsVisibility)
		{
			return;
		}

		var world = WorldGeneration.world;
		if (world == null) // Unity object — ==
		{
			return;
		}

		var panel = world.savePanel;
		if (panel == null) // Unity object — ==
		{
			return;
		}

		var atFloor = 0;
		var living = 0;
		var show = _domains.Session.Role == SessionRole.Host && CanOfferLayerChoices(world) && TheShareIsMet(world, out atFloor, out living);
		if (panel.activeSelf == show)
		{
			return;
		}

		panel.SetActive(show);
		_log.LogInformation("[LayerChoice] the end-of-layer panel is {State}: {AtFloor}/{Living} living body/bodies at the floor, threshold {Threshold:0.##}.",
			show ? "shown" : "hidden", atFloor, living, _domains.HostRules.LayerCompleteLivingShare);
	}

	// The Heart, surface and lab each own their progression from depth 9 onward.
	private static bool CanOfferLayerChoices(WorldGeneration world) =>
		world != null && world.worldExists && !world.generatingWorld && !HarmonyTraverse.IsRegenerating()
			&& world.biomeDepth < 9 && world.biomeOverride != WorldGeneration.OverrideSceneType.Tutorial;

	/// <summary>Whether the living group's share at the floor has reached the host rule, with the counts for a log line.</summary>
	private bool TheShareIsMet(WorldGeneration world, out int atFloor, out int living)
	{
		atFloor = 0;
		living = 0;

		var floor = -(float)(ulong)world.halfHeight + FloorMargin;

		if (_domains.Run.LocalBody is { } me) // Unity object — ==
		{
			if (me.alive)
			{
				living++;
				if (me.transform.position.y < floor)
				{
					atFloor++;
				}
			}
		}

		var remotes = _domains.Entities.RemotePlayers;
		for (var i = 0; i < remotes.Count; i++)
		{
			var remote = remotes[i];
			if (remote.IsLocal || !_domains.Session.IsRemoteInWorld(remote.SteamId))
			{
				continue;
			}

			if (!_vitals.TryGet(remote.SteamId, out var vitals) || !vitals.Alive)
			{
				continue;
			}

			living++;
			if (remote.Position.Y < floor)
			{
				atFloor++;
			}
		}

		return LayerPanelVisibility.ShouldShow(living, atFloor, _domains.HostRules.LayerCompleteLivingShare);
	}
}
