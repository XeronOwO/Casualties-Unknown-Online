using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;

namespace CasualtiesUnknownOnline;

/// <summary>Builds the independent, automatically shown sleep coordination HUD.</summary>
internal static class OnlineUiSleepHudDrawer
{
	private const string WakeControlId = "sleep.wake";
	private const string ToggleControlId = "sleep.roster.toggle";

	internal static OnlineUiPanelModel? Build(
		OnlineUiContext ctx,
		Dictionary<string, Action<OnlineUiIntent>> actions,
		bool canShowAmbientHud,
		OnlineUiSleepRosterDisclosure disclosure)
	{
		if (!ctx.Session.SessionActive || !ctx.Session.LocalInWorld)
		{
			disclosure.Reset();
			return null;
		}

		var localWake = ctx.LocalVoluntaryWake?.Readiness();
		var localSleeping = localWake switch
		{
			LocalVoluntaryWakeResult.Available or LocalVoluntaryWakeResult.HostDisabled or LocalVoluntaryWakeResult.ForcedSleep => true,
			LocalVoluntaryWakeResult.NotSleeping => false,
			_ => ctx.Entities.LocalPlayer.Sleeping,
		};
		var players = new List<SleepingMember>
		{
			new(ctx.Session.LocalSteamId, ctx.DisplayName(ctx.Session.LocalSteamId), localSleeping),
		};

		var inWorldIds = ctx.Session.Members
			.Where(member => member.InWorld)
			.Select(member => member.SteamId)
			.ToHashSet();
		foreach (var remote in ctx.Entities.RemotePlayers)
		{
			if (inWorldIds.Contains(remote.SteamId))
			{
				players.Add(new SleepingMember(remote.SteamId, ctx.DisplayName(remote.SteamId), remote.Sleeping));
			}
		}

		if (!players.Any(player => player.Sleeping))
		{
			disclosure.Reset();
			if (!canShowAmbientHud || !ctx.CanWatch)
			{
				return null;
			}

			return new OnlineUiPanelModel(string.Empty, string.Empty, OnlineUiPanelAnchor.TopCenter,
				0f, 0f, ctx.WatchingSteamId == 0 ? 180f : 340f, [WatchRow(ctx, actions)]);
		}

		var rosterState = string.Join(",", players
			.OrderBy(player => player.SteamId)
			.Select(player => $"{player.SteamId}:{(player.Sleeping ? 1 : 0)}"));
		disclosure.ObserveRoster(rosterState);
		if (!canShowAmbientHud)
		{
			disclosure.Collapse();
			return null;
		}

		var duplicateNames = players
			.GroupBy(player => player.Name.Trim(), StringComparer.OrdinalIgnoreCase)
			.Where(group => group.Count() > 1)
			.Select(group => group.Key)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		string Names(IEnumerable<SleepingMember> members) => string.Join(", ", members.Select(player =>
			duplicateNames.Contains(player.Name.Trim()) ? $"{player.Name} ({player.SteamId})" : player.Name));

		var sleeping = players.Where(player => player.Sleeping).ToArray();
		var awake = players.Where(player => !player.Sleeping).ToArray();
		actions[ToggleControlId] = _ => disclosure.Toggle();
		var rows = new List<OnlineUiRowModel>();
		var wakeButton = localSleeping && localWake == LocalVoluntaryWakeResult.Available
			? OnlineUiElementModel.Button(WakeControlId, ctx.T("sleep.wake_button"), 86f)
			: (OnlineUiElementModel?)null;
		var wakeRefusal = localSleeping && localWake is LocalVoluntaryWakeResult.HostDisabled or LocalVoluntaryWakeResult.ForcedSleep
			? ctx.T(localWake == LocalVoluntaryWakeResult.HostDisabled ? "sleep.wake_refused_host" : "sleep.wake_refused_forced")
			: null;

		if (disclosure.IsExpanded)
		{
			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(
				ctx.T("sleep.roster"),
				OnlineUiTextStyle.Title)));
			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(ctx.F("sleep.roster.sleeping", Names(sleeping)))));
			var awakeNames = awake.Length == 0 ? ctx.T("sleep.roster.nobody") : Names(awake);
			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(ctx.F("sleep.roster.awake", awakeNames))));
			if (wakeButton is { } expandedWakeButton)
			{
				actions[WakeControlId] = _ => ctx.LocalVoluntaryWake?.TryWake();
				rows.Add(OnlineUiRowModel.Of(expandedWakeButton));
			}
			else if (wakeRefusal is not null)
			{
				rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(wakeRefusal, OnlineUiTextStyle.Muted)));
			}

			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Button(
				ToggleControlId,
				ctx.T("sleep.roster.collapse"),
				90f)));
		}
		else
		{
			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(
				ctx.F("sleep.roster.summary", sleeping.Length, players.Count),
				OnlineUiTextStyle.Title)));
			var compact = new List<OnlineUiElementModel>
			{
				OnlineUiElementModel.Button(ToggleControlId, ctx.T("sleep.roster.details"), 82f),
			};
			if (wakeButton is { } compactWakeButton)
			{
				actions[WakeControlId] = _ => ctx.LocalVoluntaryWake?.TryWake();
				compact.Add(compactWakeButton);
			}

			rows.Add(OnlineUiRowModel.Of([.. compact]));
			if (wakeRefusal is not null)
			{
				rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(wakeRefusal, OnlineUiTextStyle.Muted)));
			}
		}

		if (ctx.CanWatch)
		{
			rows.Add(WatchRow(ctx, actions));
		}

		return new OnlineUiPanelModel(
			string.Empty,
			string.Empty,
			OnlineUiPanelAnchor.TopCenter,
			0f,
			0f,
			disclosure.IsExpanded ? 380f : 340f,
			rows);
	}

	private static OnlineUiRowModel WatchRow(OnlineUiContext ctx, Dictionary<string, Action<OnlineUiIntent>> actions)
	{
		if (ctx.WatchingSteamId == 0)
		{
			actions["spectator.watch"] = _ => ctx.CycleWatch?.Invoke(1);
			return OnlineUiRowModel.Of(OnlineUiElementModel.Button("spectator.watch", ctx.T("spectator.watch"), 154f));
		}

		actions["spectator.stop"] = _ => ctx.StopWatching?.Invoke();
		var buttons = new List<OnlineUiElementModel>
		{
			OnlineUiElementModel.Button("spectator.stop", ctx.T("spectator.stop"), 86f),
		};
		if (ctx.Session.Members.Any(m => m.InWorld && m.SteamId != ctx.Session.LocalSteamId
			&& m.SteamId != ctx.WatchingSteamId && ctx.AnchorQuery?.HasLeftPlay(m.SteamId) != true
			&& ctx.Entities.GetRemotePlayer(m.SteamId) is { Alive: true }))
		{
			actions["spectator.next"] = _ => ctx.CycleWatch?.Invoke(1);
			buttons.Add(OnlineUiElementModel.Button("spectator.next", ctx.T("spectator.next"), 86f));
		}
		if (ctx.CanFreeFly)
		{
			actions["spectator.free"] = _ => ctx.ToggleFreeFly?.Invoke();
			buttons.Add(OnlineUiElementModel.Button("spectator.free",
				ctx.T(ctx.IsFreeFly ? "member.freefly.off" : "member.freefly.on"), 122f));
		}
		return OnlineUiRowModel.Of([.. buttons]);
	}

	private sealed record SleepingMember(ulong SteamId, string Name, bool Sleeping);
}
