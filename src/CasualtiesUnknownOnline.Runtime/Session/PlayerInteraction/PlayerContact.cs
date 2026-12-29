namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One contact in the attacker's view. The owner issues a new body token for each life.</summary>
public readonly record struct PlayerContact(ulong Target, ulong Body, int Limb, float X, float Y);
