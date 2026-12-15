namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Only a solid line that destroys the item needs an empty candidate. Check
/// contents at selection time so the next matching item remains available.
/// </summary>
internal static class CraftingContentsGuard
{
	internal static bool ShouldExclude(RecipeItem line, Item item)
	{
		if (!line.destroyItem || line.isLiquid || (line.specific && line.specificId != item.id))
		{
			return false;
		}

		return ShouldExclude(line.destroyItem, line.isLiquid,
			item.battery != null && item.battery.hasBattery,
			item.container != null && item.container.itemCount > 0,
			item.TryGetComponent<WaterContainerItem>(out var water) && water.stack.Count > 0);
	}

	internal static bool ShouldExclude(bool destroyItem, bool isLiquid, bool hasBattery, bool hasContainerChildren, bool hasLiquidStack) =>
		destroyItem && !isLiquid && (hasBattery || hasContainerChildren || hasLiquidStack);
}
