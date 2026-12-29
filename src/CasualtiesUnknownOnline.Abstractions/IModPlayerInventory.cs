using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Abstractions;

/// <summary>
/// The read-only carried/worn inventory projection carried by
/// <see cref="IModPlayerState"/>. Container contents are projected recursively
/// into <see cref="IModInventoryEntry.Contents"/>, matching the same
/// character-data stream the clone renderer uses.
/// </summary>
public interface IModPlayerInventory
{
	/// <summary>The top-level carried/worn items in snapshot order.</summary>
	IReadOnlyList<IModInventoryEntry> Items { get; }

	/// <summary>One plus the selected slot index, or zero for no slot. Use HeldItem to inspect the selection.</summary>
	int HandSlot { get; }

	/// <summary>The item occupying the selected top-level slot, or null for an empty hand.</summary>
	IModInventoryEntry? HeldItem { get; }

	/// <summary>The number of top-level carried/worn items.</summary>
	int Count { get; }
}
