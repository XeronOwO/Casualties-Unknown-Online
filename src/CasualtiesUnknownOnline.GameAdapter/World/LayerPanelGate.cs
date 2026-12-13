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
		if (!ControlsVisibility)
		{
			return localBodyAtFloor;
		}

		var world = WorldGeneration.world;
		return CanOfferLayerChoices(world, out _);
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

		var show = CanOfferLayerChoices(world, out var arrivals);
		if (panel.activeSelf == show)
		{
			return;
		}

		panel.SetActive(show);
		_log.LogInformation("[LayerChoice] the end-of-layer panel is {State}: {AtFloor}/{Living} living at the floor, {Unknown} awaiting status, threshold {Threshold:0.##}.",
			show ? "shown" : "hidden", arrivals.AtFloor, arrivals.Living, arrivals.Unknown, _domains.HostRules.LayerCompleteLivingShare);
	}

	// The Heart, surface and lab each own their progression from depth 9 onward.
	private bool CanOfferLayerChoices(WorldGeneration world, out LayerPanelVisibility.Arrivals arrivals)
	{
		arrivals = default;
		if (_domains.Session.Role != SessionRole.Host || world == null || !world.worldExists || world.generatingWorld
			|| HarmonyTraverse.IsRegenerating() || world.biomeDepth >= 9 || world.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial)
		{
			return false;
		}

		var me = _domains.Run.LocalBody;
		if (me == null) // Unity object — ==
		{
			return false;
		}

		var floor = -(float)(ulong)world.halfHeight + FloorMargin;
		arrivals = LayerPanelVisibility.CountArrivals(floor, me.alive, me.transform.position.y, _domains.Session, _domains.Entities, _vitals);
		return arrivals.Meets(_domains.HostRules.LayerCompleteLivingShare);
	}
}
