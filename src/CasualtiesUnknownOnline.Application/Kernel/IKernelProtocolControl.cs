using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Protocol.Wire;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>
/// Control surface for the Phase C four-envelope kernel protocol. The packet
/// handler and the item domain use this narrow interface; the ownership and
/// wiring live in <see cref="KernelProtocolService"/>.
/// </summary>
public interface IKernelProtocolControl
{
	void HandleFrame(ulong sender, ProtocolFrame frame);

	void SendCommand(WireCommand command, WirePayloadType payloadType);

	void SendCommandRejected(ulong targetSteamId, ulong itemId, RejectionReason reason);

	void SendItemStateStreamTo(ulong targetSteamId, IReadOnlyList<WireWorldItemState> items, WirePayloadType payloadType, bool reliable = true, int layerModifierIndex = 0, byte[]? layerModifierRandomState = null);

	void BroadcastItemStateStream(IReadOnlyList<WireWorldItemState> items, WirePayloadType payloadType, bool reliable = false, int layerModifierIndex = 0, byte[]? layerModifierRandomState = null);

	void BroadcastItemStateStreamTo(IEnumerable<ulong> targets, IReadOnlyList<WireWorldItemState> items, WirePayloadType payloadType, bool reliable = false, int layerModifierIndex = 0, byte[]? layerModifierRandomState = null);

	void SendStateStreamTo(ulong targetSteamId, WireStateStream stream, WirePayloadType payloadType, bool reliable = false);

	void BroadcastStateStream(WireStateStream stream, WirePayloadType payloadType, bool reliable = false);

	void BroadcastStateStreamTo(IEnumerable<ulong> targets, WireStateStream stream, WirePayloadType payloadType, bool reliable = false);

	void BroadcastCommittedBatch(CommittedBatch batch);

	void SendCheckpoint(ulong targetSteamId, bool rebaseline = false, bool entryRetry = false);

	/// <summary>The guest needs a baseline for a world entry, even if it restored the same revision earlier.</summary>
	void ExpectWorldEntryCheckpoint();

	/// <summary>Host: the kernel run epoch this side is serving — the run identity a world-join instruction announces to the members.</summary>
	ulong CurrentRunEpoch { get; }

	/// <summary>
	/// Guest: the host announced the run identity this member must serve (the
	/// enter-the-world instruction). Every later checkpoint chunk set is
	/// validated against it before a chunk is buffered: a set from another run
	/// is refused, and the partial set already buffered is dropped the moment a
	/// different identity's chunk arrives. Zero means "no announcement" — the
	/// receiver keeps the identity it holds.
	/// </summary>
	void AdoptHostRunEpoch(ulong runEpoch);

	/// <summary>A restored checkpoint set carried a run this side had no entry instruction for, and the run was adopted from the set (the run coordinator takes the member out of the previous run's world on this edge).</summary>
	event Action<ulong>? RunAdoptedWithoutInstruction;

	event Action<IReadOnlyList<WireItemMoveEntry>>? ItemMovesReceived;

	event Action<WirePayloadType, WireStateStream>? ItemStateStreamReceived;

	event Action<ulong, WirePayloadType, WireStateStream>? EntityStateStreamReceived;

	/// <summary>
	/// The host refused one of this member's reports. The first argument is the
	/// KIND of the report it answered (<c>WireCommand.RefusedKind</c>): a member can
	/// have more than one report in flight for the same item, and each family
	/// settles its refusal in its own way, so a consumer switches on the kind
	/// instead of assuming the item id identifies the report.
	/// </summary>
	event Action<WireCommandKind, ulong, RejectionReason>? CommandRejected;

}
