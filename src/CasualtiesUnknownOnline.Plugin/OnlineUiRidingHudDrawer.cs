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
		bool hiddenByModalSurface)
	{
		var localId = ctx.Session.LocalSteamId;
		if (hiddenByModalSurface
			|| !ctx.Session.SessionActive
			|| !ctx.Session.LocalInWorld
			|| localId == 0
			|| ctx.DropCarried is null
			|| !ctx.PlayerInteraction.TryGetCarrier(localId, out var carrierId))
		{
			return null;
		}

		actions[StopControlId] = actionIntent =>
		{
			if (ctx.PlayerInteraction.TryGetCarrier(localId, out _))
			{
				ctx.DropCarried?.Invoke(localId);
			}
		};

		var button = OnlineUiElementModel.Button(
			StopControlId,
			ctx.F("ride.get_down_from", ctx.DisplayName(carrierId)),
			320f);
		return OnlineUiPanelModel.BottomCenter("", 360f, [OnlineUiRowModel.Of(button)]);
	}
}
