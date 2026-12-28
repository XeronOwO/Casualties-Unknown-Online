using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline;

/// <summary>Follow teammates without selecting a body or opening a roster.</summary>
internal static class OnlineUiSpectatorHudDrawer
{
	internal static OnlineUiPanelModel? Build(
		OnlineUiContext ctx,
		Dictionary<string, Action<OnlineUiIntent>> actions,
		bool canShowAmbientHud,
		bool riding)
	{
		if (!canShowAmbientHud || !ctx.CanWatch || ctx.NativeTaskVisible)
		{
			return null;
		}

		var buttons = new List<OnlineUiElementModel>();
		var width = 16f;
		if (ctx.WatchingSteamId == 0)
		{
			Add("spectator.watch", 158f, () => ctx.CycleWatch?.Invoke(1), ctx.T("spectator.watch"));
		}
		else
		{
			if (ctx.CanCycleWatch)
			{
				Add("spectator.previous", 90f, () => ctx.CycleWatch?.Invoke(-1), ctx.T("spectator.previous"));
				Add("spectator.next", 80f, () => ctx.CycleWatch?.Invoke(1), ctx.T("spectator.next"));
			}

			if (ctx.CanFreeFly)
			{
				Add("spectator.free", 136f, () => ctx.ToggleFreeFly?.Invoke(),
					ctx.IsFreeFly ? ctx.T("spectator.follow") : ctx.T("spectator.free"));
			}
			Add("spectator.stop", 92f, () => ctx.StopWatching?.Invoke(), ctx.T("spectator.stop"));
		}

		var anchor = riding ? OnlineUiPanelAnchor.AboveBottomCenter : OnlineUiPanelAnchor.BottomCenter;
		return new OnlineUiPanelModel("", "", anchor, 0f, 0f, width, [OnlineUiRowModel.Of([.. buttons])]);

		void Add(string id, float size, Func<bool?> invoke, string label)
		{
			width += size + 4f;
			buttons.Add(OnlineUiElementModel.Button(id, label, size));
			actions[id] = _ =>
			{
				if (invoke() != true)
				{
					ctx.Notify?.Invoke(ctx.T("spectator.answer.refused"));
				}
			};
		}
	}
}
