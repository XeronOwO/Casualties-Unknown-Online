namespace CasualtiesUnknownOnline.GameState.Domains.Items;

/// <summary>
/// An existing item changed location and advanced its aggregate revision. The
/// optional payload carries a simultaneous saved-data change (drop, transfer);
/// when omitted the reducer preserves the existing data. Motion belongs to
/// the live departure only. A checkpoint does not launch an item a second time.
/// </summary>
public sealed record ItemRelocatedEvent(
	ItemIdentity Identity,
	ulong OldRevision,
	ulong NewRevision,
	ItemLocation OldLocation,
	ItemLocation NewLocation,
	ItemData? NewData = null,
	float VelocityX = 0f,
	float VelocityY = 0f,
	float Rotation = 0f,
	float AngularVelocity = 0f) : ItemTargetedEvent(Identity);
