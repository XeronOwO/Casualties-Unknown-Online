using CasualtiesUnknownOnline.GameAdapter.Character;

namespace CasualtiesUnknownOnline.GameAdapter;

internal interface IPlayerCombatPatchPort
{
	PlayerCombatSync PlayerCombat { get; }
}
