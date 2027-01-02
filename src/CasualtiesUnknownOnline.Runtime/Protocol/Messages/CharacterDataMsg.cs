using System.Collections.Generic;
using ProtoBuf;

namespace CasualtiesUnknownOnline.Runtime.Protocol.Messages;

/// <summary>
/// Full character snapshot for save/restore (character-data-plan, decision 178):
/// the guest reports it periodically (1-2 Hz), the host keeps the latest per
/// SteamID in memory (the world archive is what persists it) and hands it back
/// when the same player reconnects, so the guest can rebuild its character after
/// the game spawned a fresh default one.
/// One message serves both directions (report and restore); the host also
/// relays a guest's report to the OTHER guests (OwnerSteamId set) so every
/// side renders that guest's clone inventory — without the relay a guest can
/// never see what another guest carries or wears.
/// The field set mirrors the game's own save system (SaveSystem's [JsonProperty]
/// reflection over Body and Limb, Body.cs:3779+ / Limb.cs:656+) so a restore is
/// complete — deliberately no piecemeal additions later.
/// </summary>
[ProtoContract]
public sealed class CharacterDataMsg
{
	[ProtoMember(1)]
	public CharacterSkillsMsg? Skills { get; set; }

	[ProtoMember(2)]
	public CharacterHealthMsg? Health { get; set; }

	[ProtoMember(3)]
	public List<CharacterLimbMsg> Limbs { get; set; } = [];

	[ProtoMember(4)]
	public List<CharacterItemMsg> Items { get; set; } = [];

	[ProtoMember(5)]
	public int HandSlot { get; set; } // wire encoding: handSlot + 1, 0 = none — NOT the raw index (protobuf-net omits 0-valued ints, and hand slot 0 is a valid raw index)

	/// <summary>
	/// 0 = ownerless (host-originated restore); otherwise the SteamId of the
	/// character this snapshot belongs to — the host sets it when relaying a
	/// guest's report to the other guests (the transport's sender is the host
	/// on the receiving side, so the original owner has to ride in the payload).
	/// </summary>
	[ProtoMember(6)]
	public ulong OwnerSteamId { get; set; }

	/// <summary>
	/// The body's world position at capture — a reconnect restores the
	/// character where it LEFT, not where the fresh world placed it (observed:
	/// rejoin spawned at the landing spot instead of the disconnect spot).
	/// Null = an old-version sender or no position claim (the restore then
	/// leaves the body where it is).
	/// </summary>
	[ProtoMember(7)]
	public NetVector2Msg? Position { get; set; }

	/// <summary>
	/// The local body's inventory slot count (Body.slots.Length). The cross-player
	/// interaction service uses it to pick a concrete empty slot before sending a
	/// transfer; old senders default to 0, which the service falls back to the
	/// known game minimum (3) for compatibility.
	/// </summary>
	[ProtoMember(8)]
	public int SlotCount { get; set; }

	/// <summary>
	/// The native character fields the game's own save carried for this character
	/// (<c>lastHappiness</c>, <c>caloriesConsumed</c>, <c>WoundView.cInfo</c>) —
	/// null for an old sender or a capture that could not read them, which the
	/// restore names rather than defaulting (§6). See
	/// <see cref="CharacterNativeFieldsMsg"/>.
	/// </summary>
	[ProtoMember(9)]
	public CharacterNativeFieldsMsg? NativeFields { get; set; }

	/// <summary>
	/// The favourite marks THIS player made on other players' items — the local,
	/// personal act of user ruling 2026-10-11, carried here because this record is
	/// the only store scoped to the world the mark was made in. Null for an old
	/// sender, which the restore reads as "this character brought no marks" (see
	/// <see cref="LocalFavouriteMarks.Seed"/>). See
	/// <see cref="CharacterFavouriteMarkMsg"/>.
	/// </summary>
	[ProtoMember(10)]
	public List<CharacterFavouriteMarkMsg>? FavouriteMarks { get; set; }

	/// <summary>
	/// This handback is the next-level RESPAWN of a dead character, not a snapshot handed back to a
	/// member that left. The receiver applies it even to a body that never left the world: the
	/// descent follow preserves a body that came through the host's regeneration, and the
	/// respawn is the one handback that body still needs (its revive is a real state change).
	/// It is set on the respawn snapshot itself and stays there until the member's next report
	/// replaces the snapshot, so a re-send of that same snapshot is still the respawn. False for
	/// every report and for a reconnect/re-entry restore of an ordinary snapshot.
	/// </summary>
	[ProtoMember(11)]
	public bool Respawn { get; set; }

	/// <summary>
	/// The world/layer generation this snapshot was CAPTURED in (the capturing client's kernel run
	/// baseline: run epoch + layer). The position is a coordinate in that layer; a receiver that is
	/// no longer in that layer must not apply it, or a member re-entering after a descent would land
	/// at the previous layer's coordinates. Set on every report and on a local cut; null = the sender
	/// had no committed run baseline (unknown, never treated as another layer).
	/// </summary>
	[ProtoMember(12)]
	public WorldGenerationMsg? Generation { get; set; }

	/// <summary>
	/// The player character this snapshot belongs to, wire-encoded as index + 1
	/// (0 = not reported — the same encoding rule <see cref="HandSlot"/> follows).
	/// The index is the game's own spawn table (<c>PlayerCamera.SpawnCharacter</c>,
	/// release 1.0): 0 Experiment, 1 Milky, 2 Dune. A remote clone renders the
	/// character this names instead of the viewer's own body.
	/// </summary>
	[ProtoMember(13)]
	public int Character { get; set; }

	/// <summary>
	/// How many times this character has DIED in the current run — the owner's own count (the game's
	/// <c>Body.alive</c> edge, not a damage estimate), carried here because a death count is a durable fact
	/// of the character like its skills and limbs: the cut persists this snapshot, so a continue resumes
	/// the count, and the host's store can answer it for any member (decision 2026-11-14).
	/// 0 = a character that has not died yet, and also an old sender's default — the same reading, because
	/// the count is a fact rather than a capability, so no <c>+1</c> encoding is needed (unlike
	/// <see cref="HandSlot"/>, where 0 is a legal raw index).
	/// </summary>
	[ProtoMember(14)]
	public int Deaths { get; set; }

	/// <summary>The owner's implanted cargo state. Null leaves the native body unchanged when an older archive has no reading.</summary>
	[ProtoMember(15)]
	public bool? HasCargo { get; set; }

	/// <summary>Body slot indices marked as hands by this character's native rig.</summary>
	[ProtoMember(16)]
	public List<int> HandSlots { get; set; } = [];

	/// <summary>The native achievement restriction on this owner at the time of the save.</summary>
	[ProtoMember(17)]
	public bool AchievementsDisabled { get; set; }

	/// <summary>
	/// LOCAL-ONLY mutation counter, never serialized (no <c>ProtoMember</c>): the host's stored
	/// snapshot is mutated in place by the event appliers (a bite, a limb latch, an injury), and a
	/// host clone's input map must notice that mutation even though the object reference did not
	/// change. A new report or restore is a new object and carries the counter at 0; the host's
	/// store increments it after each in-place event merge. Receiver-side objects are independent,
	/// so no wire meaning is implied.
	/// </summary>
	internal int LocalRevision { get; set; }

	/// <summary>Host-only. A grant leaves this set when the recipient reports it or custody changes.</summary>
	internal HashSet<ulong>? PendingGrants { get; set; }
}
