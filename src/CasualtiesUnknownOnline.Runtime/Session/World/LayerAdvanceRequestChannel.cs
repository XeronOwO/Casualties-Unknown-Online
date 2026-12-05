using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The end-of-layer choice's message flow: one guest → host request per member
/// click, arbitrated against the kernel run baseline's generation.
/// <para>
/// The choice belongs to the member — the native end-of-layer panel appears on
/// the client whose own body reached the layer's bottom, and that client's
/// "Continue" is its judgment that the layer is finished — while the layer stays
/// the host's to generate: the baseline (RNG state, world-defining fields, rarity
/// multipliers) is captured on the host's boundary, and a member's own
/// regeneration has nothing new to apply, because the params in its hand are the
/// layer it is leaving. The request is therefore an INTENT that drives the host's
/// own advance, and the exactly-once key is the identity every layer-relative
/// world report already carries: the kernel's (run epoch, layer index) generation.
/// </para>
/// <para>
/// Both refusals are conservative and named: a request from a peer that is not a
/// handshaken member of this session, and a request that does not name the
/// generation this host is in (the session already moved, or the requester holds
/// no committed run baseline and cannot be arbitrated at all). What an admitted
/// request means for the live world — driving the native entry, once — is the
/// world domain's decision, not this channel's.
/// </para>
/// </summary>
public sealed class LayerAdvanceRequestChannel(
	ISessionControl session,
	PacketSender sender,
	ItemKernelAuthority kernelAuthority,
	ILogger<LayerAdvanceRequestChannel> log) : ILayerAdvanceControl
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly KernelWorldGenerationSource _generations = new(kernelAuthority);
	private readonly ILogger<LayerAdvanceRequestChannel> _log = log;

	/// <summary>Host only: a member's choice was admitted (handshaken member, this host's own generation) — the world domain drives the layer's advance, at the step the request carries.</summary>
	public event Action<ulong, LayerAdvanceRequestMsg>? LayerAdvanceRequested;

	/// <summary>Guest: the host's refusal of this side's request, with the host's own reason sentence.</summary>
	public event Action<LayerAdvanceRefusedMsg>? LayerAdvanceRefused;

	/// <summary>
	/// Any role: report this side's end-of-layer choice to the host. Guest only (the host's and a solo
	/// player's own choice IS the session's advance, so nothing travels), and nothing is sent without a
	/// committed run baseline: an unstamped request names no layer to arbitrate against, and the caller
	/// must be told so it does not suppress a descent nobody was asked about.
	/// </summary>
	public bool TrySendLayerAdvanceRequest(bool twice, NetVector2? cargoPod = null, NetVector2? drillPod = null, ulong podAttempt = 0)
	{
		if (_session.Role != SessionRole.Guest || !_session.SessionActive)
		{
			return false;
		}

		if (_generations.Stamp() is not { } stamp)
		{
			_log.LogDebug("[LayerChoice] no committed run baseline — the end-of-layer choice is not sent: this side cannot name the generation it is asking about.");
			return false;
		}

		if (!_sender.TrySend(_session.HostSteamId, NetMsg.LayerAdvanceRequest, new LayerAdvanceRequestMsg
		{
			Generation = stamp,
			Twice = twice,
			CargoPod = cargoPod?.ToNetVector2Msg(),
			DrillPod = drillPod?.ToNetVector2Msg(),
			PodAttempt = podAttempt,
		}))
		{
			return false;
		}
		_log.LogInformation("[LayerChoice] sent this side's end-of-layer choice to the host ({Generation}, twice: {Twice}).",
			WorldReportGeneration.Describe(_generations.Current), twice);
		return true;
	}

	/// <summary>Host only: a member's end-of-layer choice arrived — admit it only from a handshaken member and only for the generation this host is in.</summary>
	public void HandleLayerAdvanceRequest(ulong sender, LayerAdvanceRequestMsg msg)
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		if (!_session.TryGetMember(sender, out var member) || !member.Handshaken)
		{
			_log.LogWarning("[LayerChoice] an end-of-layer choice from {Sender} was refused: not a handshaken member of this session.", sender);
			return;
		}

		var relation = WorldReportGeneration.Relate(_generations.Current, msg.Generation);
		if (relation != WorldGenerationRelation.Current)
		{
			// A second member choosing while the first request is already being driven
			// lands here as Stale once this host's capture has bumped the layer; inside
			// the advance itself the native entry's own re-entrancy clauses refuse the
			// drive, so the layer still moves exactly once.
			_log.LogInformation(
				"[LayerChoice] {Sender}'s choice names {Reported} while this host is at {Current} ({Relation}) — refused, so the layer cannot advance twice.",
				sender, WorldReportGeneration.Describe(msg.Generation), WorldReportGeneration.Describe(_generations.Current), relation);
			if (msg.PodAttempt != 0)
			{
				RefuseLayerAdvance(sender, "the host and rider are not on the same layer.", msg.PodAttempt);
			}

			return;
		}

		if (msg.Twice != (msg.DrillPod != null) || (msg.Twice && msg.CargoPod != null)
			|| !IsFinite(msg.DrillPod) || !IsFinite(msg.CargoPod))
		{
			RefuseLayerAdvance(sender, "the request does not name a valid pod for this descent.", msg.PodAttempt);
			return;
		}

		_log.LogInformation("[LayerChoice] {Sender} chose to continue at {Current} — the advance is this host's to drive (twice: {Twice}).",
			sender, WorldReportGeneration.Describe(_generations.Current), msg.Twice);
		LayerAdvanceRequested?.Invoke(sender, msg);
	}

	private static bool IsFinite(NetVector2Msg? position) => position == null
		|| (!float.IsNaN(position.X) && !float.IsInfinity(position.X) && !float.IsNaN(position.Y) && !float.IsInfinity(position.Y));

	/// <summary>Host only: the admitted request could not be driven — answer that requester with the host's own reason.</summary>
	public void RefuseLayerAdvance(ulong requester, string reason, ulong podAttempt = 0)
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		if (_sender.TrySend(requester, NetMsg.LayerAdvanceRefused, new LayerAdvanceRefusedMsg { Reason = reason, PodAttempt = podAttempt }))
		{
			_log.LogInformation("[LayerChoice] answered {Requester} with the refusal: {Reason}", requester, reason);
		}
	}

	/// <summary>Guest: the host's refusal arrived — trusted only from this session's host, like the rule-change answer.</summary>
	public void HandleLayerAdvanceRefused(ulong sender, LayerAdvanceRefusedMsg msg)
	{
		if (_session.Role != SessionRole.Guest || !_session.SessionActive)
		{
			return;
		}

		if (sender != _session.HostSteamId)
		{
			_log.LogWarning("[LayerChoice] dropped a layer-advance refusal from {Sender}: not this session's host.", sender);
			return;
		}

		var reason = string.IsNullOrWhiteSpace(msg.Reason) ? "the host refused the layer advance." : msg.Reason!;
		_log.LogWarning("[LayerChoice] the host refused this side's layer advance: {Reason}", reason);
		msg.Reason = reason;
		LayerAdvanceRefused?.Invoke(msg);
	}
}
