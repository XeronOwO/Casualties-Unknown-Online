using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Only the blueprint action can publish a recipe. Skill, visibility and native costs are never reports.</summary>
internal sealed class RecipeKnowledgeSyncService(
	ISessionControl session, PacketSender sender, ItemKernelAuthority kernel,
	ILogger log, ITransportIdentity identity, IHostRules rules, INativeWorldFacts? nativeWorldFacts) : IDisposable
{
	private const int MaxReports = 3;
	private readonly PendingReportFallback _fallback = new(session);
	private readonly Dictionary<(int Index, bool Personal, bool FirstCraft), PendingRead> _pending = [];
	private readonly HashSet<(ulong Peer, string Id)> _privateDecisions = [];
	private readonly HashSet<int> _learned = [];
	private readonly HashSet<int> _made = [];
	private ulong _epoch = kernel.CurrentRunEpoch.Value;

	public event Action<int>? RecipeUnlockReceived;
	public event Action<IReadOnlyList<int>>? RecipeUnlockSetReceived;
	public event Action<IReadOnlyList<int>>? MadeBeforeReceived;

	public void SendRecipeUnlock(int recipeIndex) => Record(recipeIndex, false);

	public void RecordFirstCraft(int recipeIndex) => Record(recipeIndex, true);

	private void Record(int index, bool firstCraft)
	{
		ObserveRun();
		if (index < 0)
		{
			return;
		}

		var report = new RecipeUnlockMsg
		{
			RecipeIndex = index,
			RunEpoch = _epoch,
			Personal = firstCraft || !rules.ShareBlueprintUnlocks,
			FirstCraft = firstCraft,
			ReadId = Guid.NewGuid().ToString("N"),
		};
		if (session.Role != SessionRole.Guest)
		{
			Accept(session.LocalSteamId, report);
			return;
		}

		// Native use is irreversible on the reader. Keep it through table replacements even before the reply.
		(firstCraft ? _made : _learned).Add(index);
		_pending[(index, report.Personal, firstCraft)] = new PendingRead(report);
		if (session.SessionActive)
		{
			sender.Send(session.HostSteamId, NetMsg.RecipeUnlock, report);
		}
	}

	public void FireRecipeUnlockReceived(ulong peer, RecipeUnlockMsg report)
	{
		ObserveRun();
		if (report.RunEpoch != _epoch || report.RecipeIndex < 0)
		{
			return;
		}

		if (session.Role == SessionRole.Guest)
		{
			if (peer == session.HostSteamId && !report.FirstCraft && !report.Personal && _learned.Add(report.RecipeIndex))
			{
				RecipeUnlockReceived?.Invoke(report.RecipeIndex);
			}
			return;
		}

		if (session.Role == SessionRole.Host && ValidReport(report))
		{
			Accept(peer, report);
		}
	}

	private bool ValidReport(RecipeUnlockMsg report)
	{
		if (report.RunEpoch != _epoch || report.RecipeIndex < 0 || !Guid.TryParseExact(report.ReadId, "N", out _))
		{
			return false;
		}

		var table = nativeWorldFacts?.CaptureRunFields();
		if (table is not null && (table.Value.Failure is not null || !table.Value.Recipes.Any(row => row.Index == report.RecipeIndex)))
		{
			log.LogWarning("[Crafting] cannot verify recipe {Index} in run {Epoch}: {Reason}.",
				report.RecipeIndex, _epoch, table.Value.Failure ?? "index missing");
			return false;
		}
		return true;
	}

	private void Accept(ulong peer, RecipeUnlockMsg report)
	{
		var index = report.RecipeIndex;
		// A reader who already saw the rule switch off never republishes on a retry.
		// A host who switched it off before the first delivery also pins that decision.
		var operation = (peer, report.ReadId);
		if (report.Personal || report.FirstCraft || !rules.ShareBlueprintUnlocks || _privateDecisions.Contains(operation))
		{
			if (!report.Personal && !report.FirstCraft)
			{
				_privateDecisions.Add(operation);
			}

			var personal = kernel.Recipes.Personal(identity.CharacterOwners(peer), true);
			if (personal is null)
			{
				log.LogWarning("[Crafting] cannot bind personal recipe {Index} for {Peer} to one verified owner.", index, peer);
				return;
			}

			(report.FirstCraft ? personal.MadeBefore : personal.Blueprints).Add(index);
			log.LogInformation("[Crafting] recorded personal recipe {Index} for {Peer}, first craft={FirstCraft}.", index, peer, report.FirstCraft);
			return;
		}

		if (!kernel.Recipes.Shared.Add(index))
		{
			return;
		}

		RecipeUnlockReceived?.Invoke(index);
		log.LogInformation("[Crafting] shared blueprint {Index} in run {Epoch}.", index, _epoch);
		if (!session.SessionActive)
		{
			return;
		}

		if (peer == session.LocalSteamId)
		{
			session.Broadcast(NetMsg.RecipeUnlock, report);
		}
		else
		{
			session.BroadcastExcept(peer, NetMsg.RecipeUnlock, report);
		}
	}

	public void SendRecipeUnlockSnapshot(ulong targetSteamId)
	{
		ObserveRun();
		if (session.Role != SessionRole.Host || targetSteamId == 0)
		{
			return;
		}

		var snapshot = kernel.Recipes.ForRecipient(_epoch, identity.CharacterOwners(targetSteamId));
		if (snapshot.RecipeIndexes.Count + snapshot.PrivateRecipeIndexes.Count + snapshot.MadeBeforeIndexes.Count > 0)
		{
			sender.Send(targetSteamId, NetMsg.RecipeUnlockSnapshot, snapshot);
		}
	}

	public void FireRecipeUnlockSnapshotReceived(ulong peer, RecipeUnlockSnapshotMsg snapshot)
	{
		ObserveRun();
		if (snapshot.RunEpoch != _epoch)
		{
			log.LogWarning("[Crafting] ignored recipe snapshot from {Peer} for run {Other}, current run is {Epoch}.",
				peer, snapshot.RunEpoch, _epoch);
			return;
		}

		if (session.Role == SessionRole.Host)
		{
			// Untrusted recipients cannot write a world set or select an owner.
			foreach (var report in snapshot.Pending)
			{
				if (ValidReport(report))
				{
					Accept(peer, report);
				}
			}
			SendRecipeUnlockSnapshot(peer);
			return;
		}

		if (session.Role != SessionRole.Guest || peer != session.HostSteamId)
		{
			return;
		}

		var shared = new HashSet<int>(snapshot.RecipeIndexes);
		var personal = new HashSet<int>(snapshot.PrivateRecipeIndexes);
		var crafted = new HashSet<int>(snapshot.MadeBeforeIndexes);
		foreach (var key in _pending.Keys.ToArray())
		{
			if (key.FirstCraft ? crafted.Contains(key.Index) : shared.Contains(key.Index) || (key.Personal && personal.Contains(key.Index)))
			{
				_pending.Remove(key);
			}
		}
		if (_pending.Count == 0)
		{
			_fallback.Reset();
		}

		shared.UnionWith(personal);
		Apply([.. shared.Where(_learned.Add)], [.. crafted.Where(_made.Add)]);
	}

	public void ReapplyRecipeProgress()
	{
		ObserveRun();
		if (session.Role == SessionRole.Guest)
		{
			Apply([.. _learned], [.. _made]);
			return;
		}

		var snapshot = kernel.Recipes.ForRecipient(_epoch, identity.CharacterOwners(session.LocalSteamId));
		Apply([.. snapshot.RecipeIndexes.Union(snapshot.PrivateRecipeIndexes)], snapshot.MadeBeforeIndexes);
	}

	private void Apply(List<int> learned, List<int> made)
	{
		if (made.Count > 0)
		{
			MadeBeforeReceived?.Invoke(made);
		}
		if (learned.Count > 0)
		{
			RecipeUnlockSetReceived?.Invoke(learned);
		}
	}

	public void PumpRecipeUnlockFallback(long nowMs)
	{
		ObserveRun();
		_fallback.Pump(nowMs, _pending.Count, Retry);
	}

	private void Retry()
	{
		foreach (var entry in _pending.ToArray())
		{
			if (++entry.Value.Attempts > MaxReports)
			{
				_pending.Remove(entry.Key);
				log.LogWarning("[Crafting] recipe {Index} remains unconfirmed after {Attempts} retries.", entry.Key.Index, MaxReports);
			}
		}
		SendRecipeUnlockSetToHost();
	}

	public void SendRecipeUnlockSetToHost()
	{
		ObserveRun();
		if (session.Role != SessionRole.Guest || !session.SessionActive || _pending.Count == 0)
		{
			return;
		}

		sender.Send(session.HostSteamId, NetMsg.RecipeUnlockSnapshot, new RecipeUnlockSnapshotMsg
		{
			RunEpoch = _epoch,
			Pending = [.. _pending.Values.Select(value => value.Report)],
		});
	}

	private void ObserveRun()
	{
		if (_epoch == kernel.CurrentRunEpoch.Value)
		{
			return;
		}

		_epoch = kernel.CurrentRunEpoch.Value;
		_learned.Clear();
		_made.Clear();
		_pending.Clear();
		_privateDecisions.Clear();
		_fallback.Reset();
	}

	public void Dispose() => _fallback.Unbind();

	private sealed class PendingRead(RecipeUnlockMsg report)
	{
		internal RecipeUnlockMsg Report { get; } = report;
		internal int Attempts { get; set; }
	}
}
