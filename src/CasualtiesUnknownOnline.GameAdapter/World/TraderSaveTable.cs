using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal static class TraderSaveTable
{
	internal static IReadOnlyList<SaveTraderState> Capture() =>
		[.. Object.FindObjectsOfType<TraderScript>().Where(trader => trader.items is not null).Select(CaptureTrader)];

	private static SaveTraderState CaptureTrader(TraderScript trader)
	{
		var stock = TradeExecutor.Read(trader);
		return new SaveTraderState
		{
			Position = TraderLocator.OriginOf(trader),
			MoveTarget = TraderLocator.ToPosition(Traverse.Create(trader).Field("desiredPos").GetValue<Vector2>()),
			Character = stock.Character,
			Reputation = stock.Reputation,
			Hostility = stock.Hostility,
			ValueGiven = trader.valueGiven,
			TotalValueGiven = trader.totalValueGiven,
			FreeAmount = stock.FreeAmount,
			FreeDressing = stock.FreeDressing,
			DidHug = stock.DidHug,
			DidMove = stock.DidMove,
			StartedConvo = stock.StartedConvo,
			HaggleAmount = stock.HaggleAmount,
			Items = [.. stock.Items],
		};
	}

	internal static LiveWorldWriteOutcome Apply(IReadOnlyList<SaveTraderState> rows, ILogger log)
	{
		var liveByOrigin = Object.FindObjectsOfType<TraderScript>()
			.ToLookup(trader => TraderLocator.Key(TraderLocator.OriginOf(trader)));
		var applied = 0;
		foreach (var saved in rows.GroupBy(row => TraderLocator.Key(row.Position)))
		{
			var candidates = liveByOrigin[saved.Key];
			if (saved.Count() != 1 || candidates.Count() != 1)
			{
				log.LogWarning("[SaveFacts] trader at {Position}: expected one saved row and one generated trader, found {Saved} and {Live}.",
					saved.Key, saved.Count(), candidates.Count());
				continue;
			}

			var row = saved.First();
			var trader = candidates.First();
			if (trader.items is null || trader.character != row.Character
				|| row.Items.Any(item => !Item.GlobalItems.ContainsKey(item.Id)))
			{
				log.LogWarning("[SaveFacts] trader at {Position}: the generated trader or its available item definitions do not match the save.",
					saved.Key);
				continue;
			}

			TradeExecutor.Write(trader, new TradeStockState
			{
				Reputation = row.Reputation,
				Hostility = row.Hostility,
				ValueGiven = row.ValueGiven,
				TotalValueGiven = row.TotalValueGiven,
				FreeAmount = row.FreeAmount,
				FreeDressing = row.FreeDressing,
				DidHug = row.DidHug,
				DidMove = row.DidMove,
				StartedConvo = row.StartedConvo,
				HaggleAmount = row.HaggleAmount,
				Items = [.. row.Items],
			});
			var destination = new Vector2(row.MoveTarget.X, row.MoveTarget.Y);
			Traverse.Create(trader).Field("desiredPos").SetValue(destination);
			trader.transform.position = destination;
			applied++;
		}

		return new LiveWorldWriteOutcome(applied, rows.Count - applied);
	}
}
