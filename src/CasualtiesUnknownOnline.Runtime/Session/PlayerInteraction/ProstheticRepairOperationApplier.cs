using System;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

internal sealed class ProstheticRepairOperationApplier(PlayerCharacterAccess characters, ItemKernelAuthority kernel, ISessionControl session)
{
	internal CharacterItemMsg? CurrentMaterial(ulong owner, ulong itemId) =>
		FindHeldMaterial(kernel, owner, itemId) is { } material ? ItemKernelAuthority.ToCharacterItem(material) : null;

	internal int AvailablePatches(ulong owner, CharacterItemMsg? item)
	{
		if (item is null || FindHeldMaterial(kernel, owner, item.InstanceId) is not { } live
			|| live.Identity.DefinitionId != item.ItemId)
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
			|| FindHeldMaterial(kernel, operation.ItemOwner, operation.ItemInstanceId) is not { Data.Condition: > 0f } stock
			|| stock.Identity.DefinitionId != operation.ItemId
			|| characters.GetCharacterData(operation.ItemOwner) is not { } operatorData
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
			: kernel.TryUpdateState(operation.ItemOwner, stock.Identity.InstanceId, itemAfter, out _, out _);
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

		var newTarget = operation.ItemOwner == operation.Target ? newOperator : PlayerCharacterAccess.CloneCharacter(targetData);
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
		if (operation.ItemOwner != operation.Target)
		{
			characters.SaveCharacterData(operation.ItemOwner, newOperator);
		}

		characters.SaveCharacterData(operation.Target, newTarget);
		state = OtherMedicalOperationApplier.BuildState(operation, newOperator, newTarget, consumed ? null : itemAfter);
		state.TargetHealth = null;
		state.TargetLimbs = [limb];
		state.ItemDestroyed = consumed;
		state.RepairsBone = repairBone;
		return true;
	}

	internal static ItemState? FindHeldMaterial(ItemKernelAuthority kernel, ulong owner, ulong itemId) =>
		kernel.FindItem(itemId) is { } stock && ProstheticRepairMaterial.For(stock.Identity.DefinitionId).PatchCount > 0
		&& ItemLocationChain.HolderOf(stock, kernel.FindItem) == owner ? stock : null;
}
