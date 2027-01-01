using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline;

/// <summary>Offers the local player a direct way to leave a carried or piggyback state.</summary>
internal static class OnlineUiRidingHudDrawer
{
	private const string StopControlId = "riding.get_down";

	internal static OnlineUiPanelModel? Build(
		OnlineUiContext ctx,
		Dictionary<string, Action<OnlineUiIntent>> actions,
		bool canShowAmbientHud)
	{
		var localId = ctx.Session.LocalSteamId;
		if (!canShowAmbientHud
			|| !ctx.Session.SessionActive
			|| !ctx.Session.LocalInWorld
			|| localId == 0
			|| ctx.DropCarried is null
			|| !ctx.Entities.LocalPlayer.CanControlRide
			|| !ctx.PlayerInteraction.TryGetCarrier(localId, out var carrierId))
		{
			return null;
		}

		actions[StopControlId] = _ =>
		{
			if (ctx.Session.SessionActive && ctx.Session.LocalSteamId == localId && ctx.Session.LocalInWorld
				&& ctx.Entities.LocalPlayer.CanControlRide
				&& ctx.PlayerInteraction.TryGetCarrier(localId, out var current) && current == carrierId)
			{
				ctx.DropCarried?.Invoke(localId);
			}
		};

		var button = OnlineUiElementModel.Button(
			StopControlId,
			ctx.F("ride.get_down_from", ctx.PlayerLabel(carrierId)),
			100f);
		return OnlineUiPanelModel.BottomCenter("", 0f, [OnlineUiRowModel.Of(button)]);
	}
}
