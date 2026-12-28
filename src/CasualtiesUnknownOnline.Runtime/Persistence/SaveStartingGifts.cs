using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>A site exists only if the run actually generated a holiday present.</summary>
public sealed class SaveStartingGifts
{
	public float X { get; init; }
	public float Y { get; init; }

	/// <summary>Owner key to reserved world item. Zero means the gift has left the site.</summary>
	public Dictionary<string, ulong> Allocations { get; init; } = [];
}
