using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The world-fluid domain (#129) — ONE coordinator owning the
/// host-authoritative fluid chain: the host simulates the world grid alone
/// (FluidSimulationAuthority — the game's per-side step is replaced by a
/// multi-member pass over every member's viewport) and streams each member's
/// viewport (adaptive changed-box diff and periodic full snapshot, absolute RLE
/// overwrites); the guest never simulates and renders the streamed regions
/// (FluidRegionApplication); the player's drinking is a report → host-execute →
/// relay chain (FluidInteractionSync). The patches are thin adapters calling
/// the fluid patch port's OnFluidFixedUpdate / OnFluidDrinkReported (and the
/// custom-liquid resolution) — the port, not the frozen patch-bridge aggregate
/// (<c>done/patch-bridge-domain-ports.md</c>).
/// </summary>
internal sealed class FluidWorldSync(
	IWorldControl world, ISessionControl session, IEntitySyncControl entities,
	AdaptiveStreamRateService adaptiveRates, GameAdapterLiquidTileContentProvider liquidTiles, ILoggerFactory loggerFactory)
{
	private readonly IWorldControl _world = world;
	private readonly FluidSimulationAuthority _authority = new(world, session, entities, adaptiveRates, loggerFactory.CreateLogger<FluidSimulationAuthority>());
	private readonly FluidRegionKernelSync _regionKernel = new(world, session, loggerFactory.CreateLogger<FluidRegionKernelSync>());
	private readonly FluidRegionApplication _application = new(loggerFactory.CreateLogger<FluidRegionApplication>());
	private readonly FluidPresentationApplication _presentation = new(loggerFactory.CreateLogger<FluidPresentationApplication>());
	private readonly FluidInteractionSync _interaction = new(world, session, liquidTiles, loggerFactory.CreateLogger<FluidInteractionSync>());
	private readonly FluidKernelViewSync _kernelView = new(world, loggerFactory.CreateLogger<FluidKernelViewSync>());

	// The generator owns the entire grid through the final fade, modifier draw and spawn cleanup.
	internal static bool Ready => HarmonyTraverse.HasLiveWorld && WorldGeneration.world.worldExists && !HarmonyTraverse.IsRegenerating();

	internal void BindToSession()
	{
		_world.FluidRegionReceived += _application.Apply;
		_world.FluidPresentationReceived += _presentation.Apply;
		_interaction.BindToSession();
		_kernelView.BindToSession();
	}

	internal void Unbind()
	{
		_world.FluidRegionReceived -= _application.Apply;
		_world.FluidPresentationReceived -= _presentation.Apply;
		_interaction.Unbind();
		_kernelView.Unbind();
	}

	internal void ResetSessionState()
	{
		_authority.ResetSessionState();
		_regionKernel.ResetSessionState();
	}

	internal void ResetLayer()
	{
		_authority.ResetLayer();
		_regionKernel.ResetSessionState();
	}

	/// <summary>Per physical frame: the host drives the multi-member simulation
	/// (guest: the authority's role guard makes this a no-op — the guest's grid
	/// only ever changes through the streamed regions and the local drink).</summary>
	internal void OnFluidFixedUpdate()
	{
		if (Ready)
		{
			_authority.Step();
		}
	}

	/// <summary>Per frame: the host streams the members' viewports and periodically commits the coarse kernel region checkpoint (no-op on guest).</summary>
	internal void Update()
	{
		if (!Ready)
		{
			return;
		}

		_authority.Update();
		_regionKernel.Update();
	}

	/// <summary>The local player drank (DrinkLiquid ran with the full local
	/// effect) — report the consumed cell (guest → host; host → broadcast).</summary>
	internal void OnDrinkReported(Vector2Int pos, byte liquid) => _interaction.OnDrinkReported(pos, liquid);
}
