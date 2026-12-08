using System;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Projects typed player-interaction result kernel events into the
/// <see cref="IPlayerInteractionControl"/> presentation events. Host operations
/// are raised from <see cref="ItemKernelAuthority.BatchCommitted"/>; guest
/// replay/restore is raised from <see cref="ItemKernelAuthority.BatchApplied"/>.
/// No legacy direct result wire remains.
/// </summary>
internal sealed class PlayerInteractionKernelProjection : IDisposable
{
	private readonly ItemKernelAuthority _kernelAuthority;
	private readonly IPlayerInteractionControl _interaction;
	private readonly ISessionControl _session;
	private readonly ILogger _log;

	public PlayerInteractionKernelProjection(
		ItemKernelAuthority kernelAuthority,
		IPlayerInteractionControl interaction,
		ISessionControl session,
		ILogger log)
	{
		_kernelAuthority = kernelAuthority;
		_interaction = interaction;
		_session = session;
		_log = log;
		_kernelAuthority.BatchCommitted += OnBatchCommitted;
		_kernelAuthority.BatchApplied += OnBatchApplied;
		_kernelAuthority.CheckpointRestored += OnCheckpointRestored;
	}

	public void Dispose()
	{
		_kernelAuthority.BatchCommitted -= OnBatchCommitted;
		_kernelAuthority.BatchApplied -= OnBatchApplied;
		_kernelAuthority.CheckpointRestored -= OnCheckpointRestored;
	}

	private void OnCheckpointRestored(GameCheckpoint checkpoint)
	{
		if (_session.Role != SessionRole.Guest || !_session.LocalInWorld || checkpoint.Run is not { } run
			|| checkpoint.Players?.Players.FirstOrDefault(row => row.SteamId == _session.LocalSteamId) is not { Alive: true, LastRebuilderTreatment: { } treatment }
			|| treatment.RunEpoch != checkpoint.RunEpoch.Value || treatment.LayerIndex != run.LayerIndex)
		{
			return;
		}

		_interaction.FireUseReceived(new PlayerItemUseResultMsg
		{
			TargetSteamId = _session.LocalSteamId,
			LimbIndex = treatment.HeadIndex,
			FleshRebuilder = treatment,
			FleshRebuilderGeneration = new WorldGenerationMsg { RunEpoch = checkpoint.RunEpoch.Value, LayerIndex = run.LayerIndex },
		});
	}

	private void OnBatchCommitted(CommittedBatch batch)
	{
		if (_session.Role == SessionRole.Host)
		{
			Project(batch);
		}
	}

	private void OnBatchApplied(CommittedBatch batch)
	{
		if (_session.Role == SessionRole.Guest)
		{
			Project(batch);
		}
	}

	private void Project(CommittedBatch batch)
	{
		foreach (var @event in batch.Events)
		{
			switch (@event)
			{
				case PlayerInventoryTransferEvent transfer:
					ProjectTransfer(transfer);
					break;
				case PlayerHealResultEvent heal:
					ProjectHeal(heal);
					break;
				case PlayerItemUseResultEvent use:
					ProjectUse(use, batch);
					break;
			}
		}
	}

	private void ProjectTransfer(PlayerInventoryTransferEvent e)
	{
		var local = _session.LocalSteamId;
		if (e.FromSteamId != local && e.ToSteamId != local)
		{
			return;
		}

		_interaction.FireTransferReceived(PlayerInteractionKernelCodec.ToTransferMessage(e));
		_log.LogDebug("[PlayerInteractionKernel] projected inventory transfer {From} -> {To} (item {ItemId}).",
			e.FromSteamId, e.ToSteamId, e.Item.Identity.InstanceId);
	}

	private void ProjectHeal(PlayerHealResultEvent e)
	{
		var local = _session.LocalSteamId;
		if (e.HealerSteamId != local && e.TargetSteamId != local)
		{
			return;
		}

		_interaction.FireHealReceived(PlayerInteractionKernelCodec.ToHealMessage(e));
		_log.LogDebug("[PlayerInteractionKernel] projected heal {Healer} -> {Target} (item {ItemId}).",
			e.HealerSteamId, e.TargetSteamId, e.ItemInstanceId);
	}

	private void ProjectUse(PlayerItemUseResultEvent e, CommittedBatch batch)
	{
		var local = _session.LocalSteamId;
		if (e.UserSteamId != local && e.TargetSteamId != local)
		{
			return;
		}

		var message = PlayerInteractionKernelCodec.ToUseMessage(e);
		if (e.FleshRebuilder is { } treatment)
		{
			var paid = batch.Events.OfType<ItemDestroyedEvent>()
				.Where(row => row.Kind == TerminalKind.Consumed
					&& row.Identity.DefinitionId == SpendFleshRebuilderLoadCommand.IngredientDefinition)
				.Select(row => row.Identity.InstanceId).ToArray();
			if (treatment.TreatmentId != batch.OperationId.Value || treatment.RunEpoch != batch.RunEpoch.Value
				|| treatment.HeadIndex != e.LimbIndex || batch.Actor.Value != e.UserSteamId
				|| paid.Length < SpendFleshRebuilderLoadCommand.MinimumIngredients
				|| paid.Contains(0ul) || paid.Distinct().Count() != paid.Length)
			{
				_log.LogWarning("[PlayerInteractionKernel] ignored rebuilder result without its paired payment.");
				return;
			}

			message.FleshRebuilder = treatment;
			message.FleshRebuilderGeneration = new WorldGenerationMsg
			{
				RunEpoch = batch.RunEpoch.Value,
				LayerIndex = treatment.LayerIndex,
			};
			message.FleshRebuilderPaidItems = Array.AsReadOnly(paid);
		}

		_interaction.FireUseReceived(message);
		_log.LogDebug("[PlayerInteractionKernel] projected item use {User} -> {Target} (item {ItemId}).",
			e.UserSteamId, e.TargetSteamId, e.ItemInstanceId);
	}
}
