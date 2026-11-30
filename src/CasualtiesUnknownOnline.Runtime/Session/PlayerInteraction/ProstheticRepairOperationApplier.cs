using System;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

internal sealed class ProstheticRepairOperationApplier(PlayerCharacterAccess characters, ItemKernelAuthority kernel, ISessionControl session)
{
	internal int AvailablePatches(ulong owner, CharacterItemMsg? item)
	{
		if (item is null || FindMaterial(owner, item.InstanceId, item.ItemId) is not { } live)
		{
			return 0;
		}

		return ProstheticRepairMaterial.For(item.ItemId).AvailablePatches(live.Data.Condition);
	}

	internal bool Apply(OtherMedicalOperationSession operation, bool repairBone, out MedicalOperationStateMsg? state)
	{
		state = null;
		var material = ProstheticRepairMaterial.For(operation.ItemId);
		if (operation.RepairPatchesRemaining <= 0
			|| FindMaterial(operation.Operator, operation.ItemInstanceId, operation.ItemId) is not { Data.Condition: > 0f } stock
			|| characters.GetCharacterData(operation.Operator) is not { } operatorData
			|| characters.GetCharacterData(operation.Target) is not { Health.Alive: true } targetData
			|| operation.LimbIndex < 0 || operation.LimbIndex >= targetData.Limbs.Count
			|| !ProstheticRepairMaterial.CanRepair(targetData.Limbs[operation.LimbIndex], material.ProsthesisId)
			|| targetData.Limbs[operation.LimbIndex].MuscleHealth >= 99.9f
			|| targetData.Limbs[operation.LimbIndex].Broken != repairBone)
		{
			return false;
		}

		var itemAfter = ItemKernelAuthority.ToCharacterItem(stock);
		itemAfter.Condition = material.SpendPatch(stock.Data.Condition);
		var consumed = itemAfter.Condition == 0f;
		var committed = consumed
			? kernel.TryDestroy(session.LocalSteamId, stock.Identity.InstanceId, TerminalKind.Consumed, out _, out _)
			: kernel.TryUpdateState(operation.Operator, stock.Identity.InstanceId, itemAfter, out _, out _);
		if (!committed)
		{
			return false;
		}

		var newOperator = PlayerCharacterAccess.CloneCharacter(operatorData);
		if (consumed)
		{
			CarriedItemUseTree.Remove(newOperator.Items, stock.Identity.InstanceId);
		}
		else if (CarriedItemUseTree.TryFind(newOperator.Items, stock.Identity.InstanceId, out var carried))
		{
			carried.Condition = itemAfter.Condition;
		}

		var newTarget = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newTarget.Limbs[operation.LimbIndex];
		var patch = 100f / limb.ProstheticMaxHoles!.Value;
		if (repairBone)
		{
			limb.BoneHealTimer -= patch;
			limb.Broken = limb.BoneHealTimer >= 5f;
		}
		else
		{
			limb.MuscleHealth = Math.Min(100f, limb.MuscleHealth + patch);
		}

		operation.RepairPatchesRemaining--;
		operation.Progress++;
		characters.SaveCharacterData(operation.Operator, newOperator);
		characters.SaveCharacterData(operation.Target, newTarget);
		state = OtherMedicalOperationApplier.BuildState(operation, newOperator, newTarget, consumed ? null : itemAfter);
		state.TargetHealth = null;
		state.TargetLimbs = [limb];
		state.ItemDestroyed = consumed;
		state.RepairsBone = repairBone;
		return true;
	}

	private ItemState? FindMaterial(ulong owner, ulong itemId, string definition) =>
		kernel.FindItem(itemId) is { } stock && stock.Identity.DefinitionId == definition
		&& ItemLocationChain.HolderOf(stock, kernel.FindItem) == owner ? stock : null;
}
