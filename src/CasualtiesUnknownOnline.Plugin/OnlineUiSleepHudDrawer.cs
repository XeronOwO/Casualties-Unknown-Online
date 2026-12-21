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

	internal static OnlineUiPanelModel? Build(
		OnlineUiContext ctx,
		Dictionary<string, Action<OnlineUiIntent>> actions,
		bool hiddenByModalSurface)
	{
		if (hiddenByModalSurface || !ctx.Session.SessionActive || !ctx.Session.LocalInWorld)
		{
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
		var rows = new List<OnlineUiRowModel>
		{
			OnlineUiRowModel.Of(OnlineUiElementModel.Label(ctx.T("sleep.roster"), OnlineUiTextStyle.Section)),
			OnlineUiRowModel.Of(OnlineUiElementModel.Label(ctx.F("sleep.roster.sleeping", Names(sleeping)))),
			OnlineUiRowModel.Of(OnlineUiElementModel.Label(ctx.F(
				"sleep.roster.awake",
				awake.Length == 0 ? ctx.T("sleep.roster.nobody") : Names(awake)))),
		};

		if (localSleeping && localWake == LocalVoluntaryWakeResult.Available)
		{
			actions[WakeControlId] = _ => ctx.LocalVoluntaryWake?.TryWake();
			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Button(WakeControlId, ctx.T("sleep.wake_button"), 130f)));
		}
		else if (localSleeping && localWake is LocalVoluntaryWakeResult.HostDisabled or LocalVoluntaryWakeResult.ForcedSleep)
		{
			var reason = localWake == LocalVoluntaryWakeResult.HostDisabled
				? "sleep.wake_refused_host"
				: "sleep.wake_refused_forced";
			rows.Add(OnlineUiRowModel.Of(OnlineUiElementModel.Label(ctx.T(reason), OnlineUiTextStyle.Muted)));
		}

		return OnlineUiPanelModel.TopCenter("", 440f, rows);
	}

	private sealed record SleepingMember(ulong SteamId, string Name, bool Sleeping);
}
