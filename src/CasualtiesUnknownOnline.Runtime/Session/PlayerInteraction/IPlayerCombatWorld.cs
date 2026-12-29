namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Trace on the attacker's screen. Only the struck body's owner applies an injury.</summary>
public interface IPlayerCombatWorld
{
	PlayerContact? Trace(ulong target, PlayerStrike strike);
	bool Injure(PlayerStrike strike, PlayerContact contact);
}
