using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>The route belongs to the run. Only the player who triggered it gets the native UI and XP.</summary>
internal sealed class MercenaryRunSync(ISessionControl session, RunDecisionService decisions, ItemKernelAuthority kernel,
	CarriedInventoryReporter carried, ITimeSource time, IItemControl items, MercenaryChipSite chipSite)
{
	private sealed record Gesture(WorldReportGeneration Generation, ulong Id, Body Body, Item Item, ItemInfo.Use Use, long Started);
	private Gesture? _pending;
	private WorldReportGeneration? _projected;

	internal void BindToSession()
	{
		decisions.CommandRejected += Rejected;
		items.ItemPickedUp += chipSite.PickedUp;
	}

	internal void Unbind()
	{
		decisions.CommandRejected -= Rejected;
		items.ItemPickedUp -= chipSite.PickedUp;
		ResetLayer();
	}

	internal void ResetLayer()
	{
		_pending = null;
		_projected = null;
		chipSite.Clear();
	}

	internal bool Handle(Body body, Item item)
	{
		var world = WorldGeneration.world;
		if (world == null || PlayerCamera.main == null || body != PlayerCamera.main.body || world.isMercRun || !world.canStartMercRun)
		{
			return false;
		}
		if (world.generatingWorld || _pending is not null || decisions.Generation is not { } generation)
		{
			return true;
		}
		if (decisions.Run?.MercenaryActive == true)
		{
			Update();
			return false;
		}

		// A radial drag can start on a world item, a slot or a container child. Never move the item.
		var id = session.Role == SessionRole.None ? 0 : carried.EnsureRegistered(item, kernel);
		_pending = new Gesture(generation, id, body, item, item.Stats.useAction, time.NowMs);
		if (!decisions.ActivateMercenary(generation, id))
		{
			_pending = null;
			PlayerCamera.main.DoAlert(Locale.GetOther("alertnanotechfail"), false);
		}
		Update();
		return true;
	}

	private void Rejected(WireCommandKind kind, ulong id, RejectionReason reason)
	{
		if (kind != WireCommandKind.ActivateMercenaryRun || _pending is not { } pending || pending.Id != id)
		{
			return;
		}
		_pending = null;
		if (decisions.Generation == pending.Generation && PlayerCamera.main != null && PlayerCamera.main.body == pending.Body)
		{
			PlayerCamera.main.DoAlert(Locale.GetOther(reason == RejectionReason.Conflict ? "alertnanotechrepeat" : "alertnanotechfail"), false);
		}
	}

	internal void Update()
	{
		var world = WorldGeneration.world;
		if (world == null || world.generatingWorld || PlayerCamera.main == null || PlayerCamera.main.body == null
			|| decisions.Generation is not { } generation)
		{
			return;
		}
		chipSite.Refresh();
		if (generation == _projected)
		{
			return;
		}
		if (_pending is { } gesture && (gesture.Generation != generation || gesture.Body != PlayerCamera.main.body || time.NowMs - gesture.Started >= 30_000))
		{
			_pending = null;
		}
		if (decisions.Run is not { MercenaryActive: true } run)
		{
			return;
		}

		var pending = _pending;
		_pending = null;
		if (pending is not null && run.MercenaryActivator == session.LocalSteamId && !world.isMercRun && world.canStartMercRun)
		{
			pending.Use(pending.Body, pending.Item);
			_projected = generation;
			return;
		}

		if (pending is not null && run.MercenaryActivator != session.LocalSteamId)
		{
			PlayerCamera.main.DoAlert(Locale.GetOther("alertnanotechrepeat"), false);
		}
		if (RecipeUnlockTable.ApplyMercRun(world, Recipes.recipes, true))
		{
			_projected = generation;
			RecipeUnlockApply.RefreshCraftingList();
		}
	}
}
