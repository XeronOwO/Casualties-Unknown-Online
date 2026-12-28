using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Persistence;

public sealed class PersonalRecipes
{
	public HashSet<int> Blueprints { get; init; } = [];
	public HashSet<int> MadeBefore { get; init; } = [];
}
