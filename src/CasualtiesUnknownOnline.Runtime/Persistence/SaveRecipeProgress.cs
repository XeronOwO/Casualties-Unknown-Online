using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

/// <summary>Only explicit blueprint uses enter these sets. A native zero cost has no provenance.</summary>
public sealed class SaveRecipeProgress
{
	public string? NativeOwner { get; init; }
	public List<int> Shared { get; init; } = [];
	public Dictionary<string, PersonalRecipes> Players { get; init; } = [];
}
