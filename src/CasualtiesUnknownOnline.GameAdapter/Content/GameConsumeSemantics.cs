using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.GameAdapter.Content;

/// <summary>
/// The Game Adapter's answer to <see cref="IConsumeSemantics"/>: the game's own
/// registry, read through <see cref="GameConsumeFacts"/>. Registered as its own
/// singleton and replacing the Runtime's <see cref="NoConsumeSemantics"/>
/// default — the same standalone-service shape
/// <see cref="GameLimbUseSemantics"/> uses, and for the same reason: reaching it
/// through <c>GameAdapter</c> would close a DI constructor cycle.
/// </summary>
internal sealed class GameConsumeSemantics : IConsumeSemantics
{
	public bool IsUsableLiquidContainer(string itemId) => GameConsumeFacts.IsUsableLiquidContainer(itemId);

	public float LiquidCapacity(string itemId) => Definition(itemId) is LiquidItemInfo liquid ? liquid.capacity : 0f;

	public bool IsKnownLiquid(string liquidId) => !string.IsNullOrEmpty(liquidId) && Liquids.Registry.ContainsKey(liquidId);

	public float BloodDrawCapacity(string itemId) => GameConsumeFacts.BloodDrawCapacity(itemId);

	public bool IsTool(string itemId) => Definition(itemId) is { } info && info.GetTags() is not null && info.HasTag("tool");

	public float BatteryCapacity(string itemId) => Definition(itemId) is BatteryInfo battery
		&& battery.GetType() == typeof(BatteryInfo) && battery.GetTags() is not null && battery.HasTag("battery")
		? battery.maxCharge : 0f;

	public float BatterySlotCapacity(string itemId)
	{
		if (!ItemDefinitionTable.TryResolve(itemId, out var template, out _) || template == null || template.id != itemId
			|| !template.TryGetComponent<BatteryItem>(out var device)
			|| device.preset is not (BatteryItem.BatteryPreset.Small or BatteryItem.BatteryPreset.Medium or BatteryItem.BatteryPreset.Large))
		{
			return 0f;
		}

		// BatteryItem.Awake assigns maxAllowedCharge on the live instance. The prefab only has the preset.
		return CustomItemBehaviorApplier.PresetToMaxCharge((ModBatteryPreset)device.preset);
	}

	public bool CanMergeCondition(string itemId) => ItemDefinitionTable.TryResolve(itemId, out var template, out _)
		&& template != null && template.id == itemId && CanMergeCondition(template);

	internal static bool CanMergeCondition(Item item) => Definition(item.id) is { combineable: true } info
		&& info is not (LiquidItemInfo or BatteryInfo)
		&& !item.TryGetComponent<Container>(out _) && !item.TryGetComponent<BatteryItem>(out _)
		&& !item.TryGetComponent<WaterContainerItem>(out _) && !item.TryGetComponent<AmmoScript>(out _)
		&& !item.TryGetComponent<GunScript>(out _);

	private static ItemInfo? Definition(string itemId) => !string.IsNullOrEmpty(itemId)
		&& Item.GlobalItems is { } items && items.TryGetValue(itemId, out var info) ? info : null;
}
