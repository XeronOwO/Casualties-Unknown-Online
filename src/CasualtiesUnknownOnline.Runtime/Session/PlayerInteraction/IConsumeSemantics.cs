namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Native content facts for cross-player use and two-item actions. The Game
/// Adapter reads the game's registry and item prefabs for the Runtime.
/// <para>
/// The question is the native dispatch's own gate, not a copy of it: an item is
/// drunk when its <c>ItemInfo</c> is a <c>LiquidItemInfo</c> whose
/// <c>usable</c> flag is set, because that flag is exactly what
/// <c>Body.UseItem</c> tests before it runs the item's <c>useAction</c> — and a
/// liquid container's own use action is the one that reaches
/// <c>WaterContainerItem.Drink</c>. The sibling limb-use chains ask their flag
/// on the same class (<c>usableOnLimb</c>, <see cref="ILimbUseSemantics"/>), so
/// the two families are separated by the item's own data rather than by an id
/// list.
/// </para>
/// </summary>
public interface IConsumeSemantics
{
	/// <summary>
	/// The item's own data says the game may USE it (its <c>ItemInfo.Stats</c> is
	/// a <c>LiquidItemInfo</c> with <c>usable</c> set), which is the gate
	/// <c>Body.UseItem</c> applies before running the item's <c>useAction</c>.
	/// False for an unknown id, for a solid item, and for the liquid containers
	/// the game only ever draws from a limb (a syringe's <c>usable</c> is false).
	/// </summary>
	bool IsUsableLiquidContainer(string itemId);

	/// <summary>Definition capacity for a pour. Unlike drinking, it does not require a use action.</summary>
	float LiquidCapacity(string itemId);

	/// <summary>Whether the active game and mod liquid registry recognizes this stack.</summary>
	bool IsKnownLiquid(string liquidId);

	/// <summary>The inventory action calls the game's DrawBlood; returns that definition's liquid capacity, or zero.</summary>
	float BloodDrawCapacity(string itemId);

	/// <summary>The tool tag takes precedence over battery insertion on release.</summary>
	bool IsTool(string itemId);

	/// <summary>The rated capacity of a loadable battery, or zero for any other item.</summary>
	float BatteryCapacity(string itemId);

	/// <summary>The largest battery the receiving item's socket accepts, or zero without a socket.</summary>
	float BatterySlotCapacity(string itemId);

	/// <summary>Two instances of this definition use the ordinary condition merge branch.</summary>
	bool CanMergeCondition(string itemId);
}
