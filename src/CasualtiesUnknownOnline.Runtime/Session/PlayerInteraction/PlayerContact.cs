namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>The body handle never leaves its owning process.</summary>
public readonly record struct PlayerContact(int Body, int Limb, float X, float Y);
