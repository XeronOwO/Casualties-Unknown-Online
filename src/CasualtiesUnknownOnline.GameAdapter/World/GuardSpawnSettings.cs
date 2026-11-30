using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal static class GuardSpawnSettings
{
	internal static GuardSpawnSettingsMsg? Capture(BuildingEntity entity)
	{
		var guard = entity.id == "guard" ? entity.GetComponent<GuardScript>() : null;
		return guard != null && (guard.noMelee || guard.noShootRandomize) // Unity object — ==
			? new GuardSpawnSettingsMsg
			{
				NoMelee = guard.noMelee,
				FirstShotDelay = guard.noShootRandomize ? guard.shootTime : null,
			}
			: null;
	}

	internal static void Apply(BuildingEntity entity, GuardSpawnSettingsMsg? settings)
	{
		var guard = settings is null ? null : entity.GetComponent<GuardScript>();
		if (settings is null || guard == null) // Unity object — ==
		{
			return;
		}

		guard.noMelee = settings.NoMelee;
		if (settings.FirstShotDelay is { } delay)
		{
			guard.noShootRandomize = true;
			guard.shootTime = delay;
		}
	}
}
