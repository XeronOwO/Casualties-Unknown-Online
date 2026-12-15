using System;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>
/// The character-data surface packet handlers operate on — implemented by
/// CharacterDataStore. Handlers depend on this narrow interface instead of the
/// concrete service, which keeps the constructor graph acyclic (abstract
/// extraction, user rule).
/// </summary>
public interface ICharacterDataControl
{
	/// <summary>
	/// Host: store an authoritative snapshot this side itself authored — an event the host
	/// arbitrated (revive, amputation, heal, a limb latch, a restore from the world archive).
	/// The owned continuous values in it are kept as written.
	/// </summary>
	void SaveCharacterData(ulong steamId, CharacterDataMsg msg);

	/// <summary>
	/// Host: store a member's plain 1 Hz REPORT and answer whether it was usable. It may refresh
	/// the model's inputs, but the three continuous values the host owns (blood volume, total
	/// bleeding speed, per-limb bleed) are preserved from the current snapshot — a member never
	/// states them (the 2026-10-18 ruling). A report with a non-finite physiological field is
	/// refused whole and the previous snapshot stays, so the caller must not relay or render it.
	/// </summary>
	bool SaveReportedCharacterData(ulong steamId, CharacterDataMsg msg);

	/// <summary>
	/// Host only: which physiological field the current report refusal names for this member, or
	/// null when the store is not refusing that member's reports. The 10 Hz vitals row carries the
	/// name back, so a refusal is answered instead of silent.
	/// </summary>
	string? GetReportRefusal(ulong steamId);

	/// <summary>
	/// Host only: the adapter's simulated body for this member completed an advance at
	/// <paramref name="nowMs"/>. The 10 Hz row is gated on a fresh mark, so a clone that cannot be
	/// seeded, a refused snapshot or a stopped FixedUpdate cannot keep pinning the owner's body to
	/// stale values.
	/// </summary>
	void MarkHostModelAdvancing(ulong steamId, long nowMs);

	/// <summary>Host only: whether the member's simulated body advanced within <paramref name="maxAgeMs"/>.</summary>
	bool IsHostModelAdvancing(ulong steamId, long nowMs, long maxAgeMs);

	/// <summary>
	/// Host: hand a member its stored character. <paramref name="runEntry"/> marks a send that
	/// belongs to the current run's entry announcement (the host may still be generating and the
	/// member is still outside the world): it is allowed outside a live world and is one shot per
	/// entry (see <see cref="BeginRunEntry"/>), because re-staging a hand-over restarts the
	/// receiver's two-pass apply.
	/// </summary>
	void SendSavedCharacter(ulong steamId, bool runEntry = false);

	/// <summary>Host: a run entry is being announced — every entering member's hand-over is due again.</summary>
	void BeginRunEntry();

	/// <summary>
	/// Host: a send found no character for this peer. Raised so an archive the restore could
	/// not bind (the peer was out of the session at the cut) can be claimed and seeded before
	/// the send answers — the store does not read the save layer itself, because the save
	/// service already depends on this one (a cycle the container refuses).
	/// </summary>
	event Action<ulong>? CharacterDataMissing;

	/// <summary>Host: seed a character an archive still held for this peer, under its current id.</summary>
	void SeedSavedCharacter(ulong steamId, CharacterDataMsg msg, string? displayName);

	/// <summary>Host: the latest report per SteamID (clone inventory rendering on body creation).</summary>
	CharacterDataMsg? GetSavedCharacter(ulong steamId);

	/// <summary>Complete the host-owned part of the winning guest's live medical station treatment.</summary>
	void CompleteStationHealing(ulong steamId);

	/// <summary>
	/// Host: how many present members the store's snapshot for is older than their next report would
	/// make it. A cut that writes such a row writes facts from before the member's last change (measured
	/// 2026-11-24: a pickup younger than the 1 Hz report was missing from the archive), so the cut's
	/// transient policy waits for a fresh glance. Members whose reports stopped long ago are not counted:
	/// a stalled client must never hold the cut.
	/// </summary>
	int StaleMemberSnapshots { get; }

	/// <summary>Host only: the host's own latest character snapshot (the cross-player interaction service's authority for host-owned carried items).</summary>
	CharacterDataMsg? GetHostCharacterData();

	/// <summary>Host only: record the host's own character snapshot (cross-player transfer result — the in-memory fact for host-owned items).</summary>
	void SaveHostCharacterData(CharacterDataMsg msg);

	/// <summary>Host only: broadcast the host's own character snapshot (the guests render the host's clone inventory from it).</summary>
	void BroadcastHostCharacterData(CharacterDataMsg msg);

	/// <summary>Guest side: report the local character snapshot to the host (1-2 Hz, driven by the Game Adapter).</summary>
	void ReportCharacterData(CharacterDataMsg msg);

	/// <summary>Host only: a NEW run started — the previous run's saved characters are void (a stale restore would wipe the new run's starting supplies).</summary>
	void ClearSavedCharacters();

	/// <summary>Host: the saved-character table was cleared (new run / world restore) — dependent per-run state must die with it.</summary>
	event Action? SavedCharactersCleared;

	/// <summary>A character snapshot arrived (host: guest report; guest: host restore) — the Game Adapter applies/renders it.</summary>
	event Action<ulong, CharacterDataMsg>? CharacterDataReceived;

	/// <summary>Guest: the host's own snapshot arrived — render the host clone inventory.</summary>
	event Action<CharacterDataMsg>? HostCharacterDataReceived;

	/// <summary>A limb-latch event arrived — the Game Adapter applies the limb's terminal state to the owner's clone.</summary>
	event Action<ulong, LimbStateEventMsg>? LimbStateEventReceived;

	/// <summary>A character action sound arrived — the Game Adapter replays it on the owner's clone.</summary>
	event Action<ulong, CharacterSoundMsg>? CharacterSoundReceived;

	/// <summary>A character attack-animation event arrived — the Game Adapter replays it on the owner's clone.</summary>
	event Action<ulong, CharacterAttackAnimMsg>? CharacterAttackAnimReceived;

	/// <summary>A character landing-visual event arrived — the Game Adapter replays the Grounded clip/dust on the owner's clone.</summary>
	event Action<ulong, CharacterLandingVisualMsg>? CharacterLandingVisualReceived;

	/// <summary>A character ragdoll-toggle event arrived — the Game Adapter replays the lying pose on the owner's clone.</summary>
	event Action<ulong, CharacterRagdollMsg>? CharacterRagdollReceived;

	/// <summary>Guest: a host-computed continuous-vitals row arrived — the Game Adapter applies it to the body it names (its own).</summary>
	event Action<PlayerVitalsMsg>? PlayerVitalsReceived;

	/// <summary>Surface an arrived vitals row for the Game Adapter to apply.</summary>
	void FirePlayerVitalsReceived(PlayerVitalsMsg msg);

	/// <summary>Host only: relay a guest's report to the other guests (OwnerSteamId stamped, source excluded) — their clones of the reporter render its carried state.</summary>
	void RelayCharacterData(ulong ownerSteamId, CharacterDataMsg msg);

	void FireCharacterDataReceived(ulong sender, CharacterDataMsg msg);

	/// <summary>Guest: the host's own character snapshot arrived — render its clone inventory (never apply to the local body).</summary>
	void FireHostCharacterDataReceived(CharacterDataMsg msg);

	/// <summary>Host side: merge an enemy bite's post-bite terminal state into the victim's saved snapshot.</summary>
	void ApplyEnemyBite(EnemyBiteMsg msg);

	/// <summary>Host side: merge a crystal-lunge terminal state into the victim's saved snapshot.</summary>
	void ApplyEnemyLunge(EnemyLungeMsg msg);

	/// <summary>Host side: merge an enemy-proximity side effect terminal state into the victim's saved snapshot.</summary>
	void ApplyEnemyEffect(EnemyEffectMsg msg);

	/// <summary>
	/// Host side: merge a limb-latch/injury event's full limb + body terminal state into the owner's
	/// saved snapshot (the trigger rides the event, the snapshot is the fallback). Returns false when
	/// the event was refused (non-finite); the caller must then skip the adapter event and the relay,
	/// because the fact table shares the stored object reference and would otherwise apply and relay
	/// the refused values.
	/// </summary>
	bool ApplyLimbStateEvent(LimbStateEventMsg msg);

	/// <summary>Surface an arrived limb-latch event (report or relay) for the Game Adapter to apply to the owner's clone.</summary>
	void FireLimbStateEventReceived(ulong sender, LimbStateEventMsg msg);

	/// <summary>Report/broadcast a limb-latch event: a guest reports its own limb latch to the host; the host broadcasts its own to every guest. Reliable — the trigger rides the event, never the snapshot.</summary>
	bool SendLimbStateEvent(LimbStateEventMsg msg);

	/// <summary>Offer the native self-fit and its exact payment on the reliable owner-limb stream.</summary>
	bool TrySendProstheticFit(LimbStateEventMsg msg);

	/// <summary>Judge one native self-fit and return the correlated decision; only a new commit changes presentation.</summary>
	LimbStateEventMsg? ResolveProstheticFit(LimbStateEventMsg offer, out bool committed);

	/// <summary>
	/// Target client: offer the reset the host instructed as the AUTHORITY event, carrying the
	/// resulting full health/limb state (the three continuous values included — the ordinary
	/// character report may not state them). True when the transport accepted the frame; false when
	/// it did not send at all (the transport suppressed it locally, or this client is no longer a
	/// guest in an active session), so the caller can re-offer it on the report cadence and can drop
	/// it with the body/session it belongs to. The owner is stamped here from this client's own
	/// session, so the event cannot name another body.
	/// </summary>
	bool TrySendHealResetApplied(HealResetAppliedMsg msg);

	/// <summary>
	/// Host side: merge a heal reset event's full health/limb state into the owner's saved snapshot
	/// through the authority path — the reset's blood volume and bleeds are kept as written, unlike
	/// the plain report, which may never state them. Returns false when the event was refused WHOLE: a
	/// non-finite field, no health record, no limbs, no saved snapshot to merge into, or one of the
	/// three host-owned values that is not the reset table's healthy constant (the host's own anchor).
	/// The caller must then write nothing and say which.
	/// </summary>
	bool ApplyHealResetEvent(HealResetAppliedMsg msg);

	/// <summary>Surface an arrived character-sound event (report or relay) for the Game Adapter to replay on the owner's clone.</summary>
	void FireCharacterSoundReceived(ulong sender, CharacterSoundMsg msg);

	/// <summary>Report/broadcast a character action sound: a guest reports its own sound to the host; the host broadcasts its own to every guest. One sound = one message.</summary>
	void SendCharacterSound(CharacterSoundMsg msg);

	/// <summary>Surface an arrived character attack-animation event (report or relay) for the Game Adapter to replay on the owner's clone.</summary>
	void FireCharacterAttackAnimReceived(ulong sender, CharacterAttackAnimMsg msg);

	/// <summary>Report/broadcast a character attack animation: a guest reports its own visual to the host; the host broadcasts its own to every guest. One animation = one message.</summary>
	void SendCharacterAttackAnim(CharacterAttackAnimMsg msg);

	/// <summary>Surface an arrived character landing-visual event (report or relay) for the Game Adapter to replay on the owner's clone.</summary>
	void FireCharacterLandingVisualReceived(ulong sender, CharacterLandingVisualMsg msg);

	/// <summary>Report/broadcast a character landing visual: a guest reports its own landing to the host; the host broadcasts its own to every guest. One landing = one message.</summary>
	void SendCharacterLandingVisual(CharacterLandingVisualMsg msg);

	/// <summary>Surface an arrived character ragdoll-toggle event (report or relay) for the Game Adapter to replay on the owner's clone.</summary>
	void FireCharacterRagdollReceived(ulong sender, CharacterRagdollMsg msg);

	/// <summary>Report/broadcast a character ragdoll toggle: a guest reports its own collapse to the host; the host broadcasts its own to every guest. One collapse = one message.</summary>
	void SendCharacterRagdoll(CharacterRagdollMsg msg);

}
