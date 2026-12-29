namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Only the local player can observe contact and apply a wound. The host also checks cover.</summary>
public interface IPlayerCombatWorld
{
	PlayerContact? Observe(PlayerStrike strike);
	bool Clear(PlayerStrike strike, float x, float y);
	bool Injure(PlayerStrike strike, PlayerContact contact);
}
