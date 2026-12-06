using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Runs the native layer transition for the host and its followers. Runtime admits a request against the
/// current generation; the adapter resolves its native trigger and guards against overlapping regeneration.
/// The host announces the descent before generation starts. Guests follow the same coroutine against the
/// new host baseline instead of progressing independently or re-entering through the menu.
/// </summary>
internal sealed class LayerAdvanceCoordinator(
	ISessionControl session,
	IWorldControl world,
	ILayerAdvanceControl layerAdvance,
	IEntitySyncControl entities,
	RemoteVitalsService vitals,
	CargoTeamReadiness cargo,
	ILogger<LayerAdvanceCoordinator> log)
{
	private readonly ISessionControl _session = session;
	private readonly IWorldControl _world = world;
	private readonly ILayerAdvanceControl _layerAdvance = layerAdvance;
	private readonly IEntitySyncControl _entities = entities;
	private readonly RemoteVitalsService _vitals = vitals;
	private readonly ILogger<LayerAdvanceCoordinator> _log = log;

	/// <summary>The panel whose choices this client already hid (Unity object); a new activation is a new panel object.</summary>
	private GameObject? _choicesHiddenFor;
	private DrillPod? _requestedDrillPod;
	private ulong _nextPodAttempt;
	private ulong _pendingPodAttempt;
	private int _podRequestedAt;
	private (ulong Rider, ulong Attempt) _drivingPod;
	private const int PodReplyTimeoutMs = 8_000;
	private static readonly AccessTools.FieldRef<DrillPod, bool> PodLatched = AccessTools.FieldRefAccess<DrillPod, bool>("didTeleport");
	private static readonly AccessTools.FieldRef<DrillPod, float> PodTimeHeld = AccessTools.FieldRefAccess<DrillPod, float>("timeHeld");

	internal void BindToSession()
	{
		_layerAdvance.LayerAdvanceRequested += OnLayerAdvanceRequested;
		_layerAdvance.LayerAdvanceRefused += OnLayerAdvanceRefused;
		cargo.Bind();
	}

	internal void Unbind()
	{
		_layerAdvance.LayerAdvanceRequested -= OnLayerAdvanceRequested;
		_layerAdvance.LayerAdvanceRefused -= OnLayerAdvanceRefused;
		cargo.Unbind();
		ClearPodRequest();
	}

	/// <summary>
	/// The end-of-layer panel's two choices belong to the HOST (the user's 2026-10-24 ruling): on a member both
	/// buttons are hidden rather than refused, because a control the player may not use should not be there to
	/// press. The buttons are found by what they CALL (<c>WorldGeneration.ContinueRun</c> / <c>SaveAndExit</c>), so a
	/// renamed or re-skinned panel object still resolves; the work happens once per panel activation, not per frame.
	/// </summary>
	internal void Update()
	{
		if (_pendingPodAttempt != 0 && unchecked(Environment.TickCount - _podRequestedAt) >= PodReplyTimeoutMs)
		{
			ClearPodRequest();
			_log.LogInformation("[PodTrigger] no host decision arrived; this member can try the pod again.");
		}

		UpdatePanelChoices();
	}

	private void UpdatePanelChoices()
	{
		if (!LayerPanelChoicePolicy.HidesMemberChoices(_session.Role, _session.SessionActive))
		{
			return;
		}

		var world = WorldGeneration.world;
		if (world == null) // Unity object — ==
		{
			return;
		}

		var panel = world.savePanel;
		if (panel == null || !panel.activeInHierarchy) // Unity objects — ==
		{
			return;
		}

		if (_choicesHiddenFor == panel) // Unity object — the same panel already had its choices hidden
		{
			return;
		}

		_choicesHiddenFor = panel;
		var hidden = 0;
		foreach (var button in panel.GetComponentsInChildren<Button>(true))
		{
			if (!CallsAnEndOfLayerEntry(button))
			{
				continue;
			}

			button.gameObject.SetActive(false);
			hidden++;
		}

		if (hidden > 0)
		{
			_log.LogInformation("[LayerChoice] this member does not own the end-of-layer choices: {Count} button(s) hidden (the host presses them).", hidden);
		}
	}

	/// <summary>Whether this button's own click invokes one of the native end-of-layer entries.</summary>
	private static bool CallsAnEndOfLayerEntry(Button button)
	{
		var calls = button.onClick;
		for (var i = 0; i < calls.GetPersistentEventCount(); i++)
		{
			var name = calls.GetPersistentMethodName(i);
			if (name is "ContinueRun" or "SaveAndExit")
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The local player chose to continue and the game's own entry has run its guard
	/// and its local steps — see the type comment for why the local regeneration must
	/// not follow YET. Returns true when the caller must suppress it.
	/// <para>
	/// No progression step is taken here. The member's own regeneration runs for the
	/// session's descent at the host's edge (<see cref="BeginLocalDescent"/>), and that
	/// is the native coroutine's own <c>IncreaseDepthByLayer</c> — granting one at the
	/// click as well would pay the member twice. A click whose edge is later lost (the
	/// degraded path, re-entered through the host's world join and <c>StartRun</c>) is
	/// the one path that does not take the step; that cost is named in the ticket's
	/// Limits.
	/// </para>
	/// </summary>
	internal bool TryDelegateLocalAdvance()
	{
		if (!LayerAdvancePolicy.ShouldDelegateLocalAdvance(_session.Role, _session.SessionActive))
		{
			_log.LogDebug("[LayerChoice] this side keeps its own descent ({Role}, session active: {SessionActive}).", _session.Role, _session.SessionActive);
			return false; // the host's own click, solo play, or no live session: the game's own descent is the session's
		}

		// Nothing to report (no committed run baseline on this side) means nothing to suppress either: a
		// descent nobody was asked about moves neither the session nor the member, so the game's own
		// descent stands — the pre-change behaviour, which is the conservative side of this gap.
		if (!_layerAdvance.TrySendLayerAdvanceRequest(twice: false))
		{
			_log.LogWarning("[LayerChoice] this member's choice could not be reported — it keeps the game's own descent.");
			return false;
		}

		return true;
	}

	/// <summary>
	/// Host only: a local regeneration this side owns is starting. The members in the world are told NOW —
	/// this hook runs at the regeneration's sink, before its scene transition can reach a member as an exit
	/// — so each generates its own new layer in parallel. Solo play and a guest's own descent are not the
	/// session's step and send nothing.
	/// </summary>
	internal void OnHostDescent(bool twice)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			_log.LogDebug("[LayerDescent] this side's descent ({Role}, session active: {SessionActive}) is not the session's to announce.", _session.Role, _session.SessionActive);
			return;
		}

		_world.SendLayerDescent(twice, _drivingPod.Rider, _drivingPod.Attempt);
	}

	/// <summary>
	/// Guest: the host announced its descent and the run state accepted it. Run the native entry's own
	/// local steps and the game's own regeneration locally: the baseline is the host's (dropped from this
	/// side so the generation boundary holds for the kernel layer-advance), so the member builds the same
	/// layer as the host while keeping its body and carried items — it never loads the menu.
	/// </summary>
	internal void BeginLocalDescent(bool twice, ulong podAttempt)
	{
		var world = WorldGeneration.world;
		if (world == null) // Unity object — ==
		{
			_log.LogWarning("[LayerDescent] the host descended but this member has no world to regenerate — it follows through the ordinary entry instead.");
			return;
		}

		// The native entry's own steps, in its own order (WorldGeneration.cs:1015-1018), minus its
		// local-body clause: that clause ties the descent to the body standing at the layer's bottom,
		// and the body there is the host's, not this member's.
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity object — ==
		if (body != null)
		{
			body.forceWalk = false;
		}

		world.savePanel.SetActive(false);
		PlayerPrefs.SetInt("deepestlayer", Math.Max(HarmonyTraverse.ReadBiomeDepth() + 1, PlayerPrefs.GetInt("deepestlayer")));
		var wonPod = podAttempt != 0; // Only the winning rider receives a nonzero attempt on this layer's edge.
		if (wonPod && !twice)
		{
			PlayCargoPodSound();
		}

		// Pending local gestures never own this flag. Only the accepted ordinary rider gets native arrival effects.
		world.doPod = wonPod && twice;
		ClearPodRequest();

		InHostEdgeDescent = true;
		try
		{
			world.StartCoroutine(world.RegenerateWorld(twice));
		}
		finally
		{
			InHostEdgeDescent = false;
		}
		_log.LogInformation("[LayerDescent] this member starts its own new-layer generation (twice: {Twice}) from the host's descent edge.", twice);
	}

	/// <summary>Marks a followed descent so the ending code does not treat it as a local initial choice.</summary>
	internal static bool InHostEdgeDescent { get; private set; }

	internal bool CanTickOrdinaryPod() => !_session.SessionActive || _session.Role == SessionRole.None
		|| (WorldGeneration.world != null && WorldGeneration.world.worldExists && !HarmonyTraverse.IsGenerating() && !HarmonyTraverse.IsRegenerating()
			&& PlayerCamera.main != null && PlayerCamera.main.body != null);

	/// <summary>
	/// At the drill pod's native call site: the native pod fires after ONE body crouches under it for 5 s
	/// (<c>DrillPod.cs:18-33</c>), but a session must not take the whole party down from one player's press. Every
	/// living, connected member has to stand inside the pod's own 1.5 x 5 area; dead and disconnected members are not
	/// counted, and a living member whose body the host cannot place yet counts as missing. The panel's own
	/// all-living rule (<see cref="LayerPanelGate"/>) is separate and unchanged.
	/// </summary>
	internal bool SuppressLocalPodDescent(DrillPod pod)
	{
		if (!_session.SessionActive || _session.Role == SessionRole.None)
		{
			return false;
		}

		var center = ToNet(pod.transform.position);
		if (_session.Role == SessionRole.Guest)
		{
			// Native just set the local arrival flag. In a session only the host's accepted edge may grant it.
			WorldGeneration.world.doPod = false;
			if (_pendingPodAttempt == 0 && TryRequestPod(center, twice: true))
			{
				_requestedDrillPod = pod;
			}
			else
			{
				ResetDrillPodLatch(pod);
			}

			return true;
		}

		if (TryPodTeam(center, out var gate))
		{
			return false;
		}

		ResetDrillPod(pod);
		_log.LogWarning(
			"[PodTrigger] the descent waits for every living member at the drill pod: {Living} living, {AtPod} at the pod; missing: {Missing}.",
			gate.Living, gate.AtPod, string.Join(", ", gate.Missing));
		return true;
	}

	internal bool AllowCargoPodUse(CargoDrillPod pod)
	{
		if (!_session.SessionActive || _session.Role == SessionRole.None)
		{
			return true;
		}

		var world = WorldGeneration.world;
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity object — ==
		var position = ToNet(pod.transform.position);
		var radius = CargoUseRadius(pod);
		if (world == null || !world.worldExists || HarmonyTraverse.IsGenerating() || HarmonyTraverse.IsRegenerating()
			|| body == null || !body.alive || !body.hasCargo || !PodTeamGate.IsWithinCargoRange(ToNet(body.transform.position), position, radius))
		{
			return false;
		}

		if (_session.Role == SessionRole.Guest)
		{
			if (_pendingPodAttempt == 0)
			{
				TryRequestPod(position, twice: false);
			}

			return false;
		}

		return CheckCargoTeam(position, radius, ReadPodMembers(), requester: null);
	}

	private bool TryRequestPod(NetVector2 position, bool twice)
	{
		var attempt = ++_nextPodAttempt;
		if (!_layerAdvance.TrySendLayerAdvanceRequest(twice, cargoPod: twice ? null : position, drillPod: twice ? position : null, podAttempt: attempt))
		{
			_log.LogInformation("[PodTrigger] the pod request could not be sent; this member stays on the current layer.");
			return false;
		}

		_pendingPodAttempt = attempt;
		_podRequestedAt = Environment.TickCount;
		return true;
	}

	private static float CargoUseRadius(CargoDrillPod pod) =>
		pod.TryGetComponent<UsableObject>(out var usable) ? 10f * usable.rangeMultiplier : 0f;

	private bool CheckCargoTeam(NetVector2 position, float radius, IReadOnlyList<PodMember> members, ulong? requester, ulong podAttempt = 0)
	{
		var gate = PodTeamGate.EvaluateCargo(position, radius, members);
		var waiting = gate.CanFire ? cargo.WaitingFor(members) : null;
		if (gate.CanFire && waiting is null)
		{
			return true;
		}

		var reason = waiting is not null
			? "every living member must finish the Blue Heart implantation; still waiting for: " + waiting + "."
			: "every living member must be at the cargo drill pod; still waiting for: " + string.Join(", ", gate.Missing) + ".";
		_log.LogInformation("[CargoPod] {Reason}", reason);
		if (requester is { } sender)
		{
			_layerAdvance.RefuseLayerAdvance(sender, reason, podAttempt);
		}

		return false;
	}

	private void DriveRequestedCargoPod(WorldGeneration world, ulong sender, NetVector2 reported, ulong podAttempt)
	{
		// Resolve the member's pod against this layer's actual entities. A small tolerance covers placement rounding.
		var pod = Array.Find(Object.FindObjectsOfType<CargoDrillPod>(true),
			candidate => PodTeamGate.IsWithinCargoRange(ToNet(candidate.transform.position), reported, 0.5f));
		if (pod == null) // Unity object — ==
		{
			_layerAdvance.RefuseLayerAdvance(sender, "the cargo drill pod is absent from this layer.", podAttempt);
			return;
		}

		var position = ToNet(pod.transform.position);
		var radius = CargoUseRadius(pod);
		var members = ReadPodMembers();
		var rider = members.Find(member => member.SteamId == sender);
		if (!rider.InWorld || !rider.Alive)
		{
			_layerAdvance.RefuseLayerAdvance(sender, "the carrier must be alive and in the current world.", podAttempt);
			return;
		}

		if (CheckCargoTeam(position, radius, members, sender, podAttempt))
		{
			DriveDescent(world, twice: false, sender, podAttempt);
			PlayCargoPodSound();
			_log.LogInformation("[CargoPod] every living member has cargo; accepted one shared descent.");
		}
	}

	private static void PlayCargoPodSound() => Sound.Play("drillpoduse", Vector2.zero, true, false, null, 1f, 1f, true, false);

	/// <summary>Whether every living, connected member is inside the drill pod's area.</summary>
	private bool TryPodTeam(NetVector2 pod, out PodGateResult gate)
	{
		gate = PodTeamGate.Evaluate(pod, ReadPodMembers());
		return gate.CanFire;
	}

	private List<PodMember> ReadPodMembers()
	{
		var members = new List<PodMember>();
		var hostBody = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity object — ==
		if (hostBody != null) // Unity object — ==
		{
			members.Add(new PodMember(
				_session.LocalSteamId,
				NameOf(_session.LocalSteamId),
				InWorld: true,
				Alive: hostBody.alive,
				Position: ToNet(hostBody.transform.position)));
		}

		foreach (var steamId in _session.InWorldRemoteSteamIds())
		{
			if (steamId == _session.LocalSteamId)
			{
				continue;
			}

			var entity = _entities.GetRemotePlayer(steamId);
			var alive = entity?.Alive ?? true;
			if (_vitals.TryGet(steamId, out var snapshot))
			{
				alive = snapshot.Alive;
			}

			members.Add(new PodMember(
				steamId,
				NameOf(steamId),
				InWorld: true,
				Alive: alive,
				Position: entity is { StateReceivedMs: not int.MinValue } ? entity.Position : null));
		}

		return members;
	}

	private bool AllowRequestedDrillPod(ulong sender, NetVector2 reported, ulong podAttempt)
	{
		// The existing cargo resolution tolerates placement rounding. For an ordinary pod,
		// ambiguity must refuse rather than choosing another pod's area.
		DrillPod? matched = null;
		foreach (var candidate in Object.FindObjectsOfType<DrillPod>())
		{
			if (!PodTeamGate.IsWithinCargoRange(ToNet(candidate.transform.position), reported, 0.5f))
			{
				continue;
			}

			if (matched != null)
			{
				_layerAdvance.RefuseLayerAdvance(sender, "the drill pod is ambiguous on this layer.", podAttempt);
				return false;
			}

			matched = candidate;
		}

		if (matched == null)
		{
			_layerAdvance.RefuseLayerAdvance(sender, "the drill pod is absent from this layer.", podAttempt);
			return false;
		}

		var members = ReadPodMembers();
		var rider = members.Find(member => member.SteamId == sender);
		if (!rider.InWorld || !rider.Alive)
		{
			_layerAdvance.RefuseLayerAdvance(sender, "the rider must be alive and in the current world.", podAttempt);
			return false;
		}

		// Repair readiness is still native on the rider's client; only the pod identity and team rule are host-owned.
		var gate = PodTeamGate.Evaluate(ToNet(matched.transform.position), members);
		if (gate.CanFire)
		{
			return true;
		}

		var waiting = gate.Missing.Count == 0 ? "the group" : string.Join(", ", gate.Missing);
		_log.LogInformation(
			"[PodTrigger] {Sender}'s pod request waits for every living member: {Living} living, {AtPod} at the pod; missing: {Missing}.",
			sender, gate.Living, gate.AtPod, waiting);
		_layerAdvance.RefuseLayerAdvance(sender, "every living member must be at the drill pod; still waiting for: " + waiting + ".", podAttempt);
		return false;
	}

	private string NameOf(ulong steamId) =>
		_session.TryGetMember(steamId, out var member)
			? PodTeamGate.Label(steamId, member.DisplayName)
			: PodTeamGate.Label(steamId, null);

	/// <summary>A refusal resets only its own gesture, never a retry or the winner's arrival flag.</summary>
	private void OnLayerAdvanceRefused(LayerAdvanceRefusedMsg refusal)
	{
		if (refusal.PodAttempt == 0 || refusal.PodAttempt != _pendingPodAttempt)
		{
			return;
		}

		ClearPodRequest();
		_log.LogInformation("[PodTrigger] the host refused the descent: {Reason}", refusal.Reason);
	}

	internal void ClearPodRequest()
	{
		var pod = _requestedDrillPod;
		_requestedDrillPod = null;
		_pendingPodAttempt = 0;
		if (pod != null)
		{
			ResetDrillPodLatch(pod);
		}
	}

	private static void ResetDrillPod(DrillPod pod)
	{
		var world = WorldGeneration.world;
		if (world != null)
		{
			world.doPod = false;
		}

		ResetDrillPodLatch(pod);
	}

	private static void ResetDrillPodLatch(DrillPod pod)
	{
		PodLatched(pod) = false;
		PodTimeHeld(pod) = 0f;
		if (PlayerCamera.main != null) // Unity object — ==
		{
			PlayerCamera.main.bonusActionBarTime = 0f;
		}
	}

	private static NetVector2 ToNet(Vector3 value) => new(value.x, value.y);

	/// <summary>Host only: an admitted member choice (handshaken member, this host's generation) — drive the layer's advance unless the world cannot take it.</summary>
	private void OnLayerAdvanceRequested(ulong sender, LayerAdvanceRequestMsg request)
	{
		var world = WorldGeneration.world;
		if (world == null) // Unity object — ==
		{
			_log.LogWarning("[LayerChoice] {Sender} chose to continue but this host has no live world — nothing to advance.", sender);
			_layerAdvance.RefuseLayerAdvance(sender, "this host has no live world.", request.PodAttempt);
			return;
		}

		var decision = LayerAdvancePolicy.DecideDrive(
			_session.Role, _session.SessionActive, world.worldExists, HarmonyTraverse.IsGenerating(), HarmonyTraverse.IsRegenerating());
		if (decision != LayerAdvanceDecision.Drive)
		{
			_log.LogInformation("[LayerChoice] {Sender}'s choice did not drive an advance ({Decision}) — the layer stays where it is.", sender, decision);
			_layerAdvance.RefuseLayerAdvance(sender, LayerAdvancePolicy.DescribeRefusal(decision), request.PodAttempt);
			return;
		}

		if (request.CargoPod is { } cargoPod)
		{
			DriveRequestedCargoPod(world, sender, cargoPod.ToNetVector2(), request.PodAttempt);
			return;
		}

		if (request.DrillPod is null && world.biomeDepth >= 9)
		{
			_layerAdvance.RefuseLayerAdvance(sender, "the floor panel cannot advance this layer.", request.PodAttempt);
			return;
		}
		if (request.DrillPod is { } drillPod && !AllowRequestedDrillPod(sender, drillPod.ToNetVector2(), request.PodAttempt))
		{
			return;
		}

		// The native entry's own steps, in its own order (WorldGeneration.cs:1015-1018).
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity object — ==
		if (body != null)
		{
			body.forceWalk = false;
		}

		world.savePanel.SetActive(false);
		PlayerPrefs.SetInt("deepestlayer", Math.Max(HarmonyTraverse.ReadBiomeDepth() + 1, PlayerPrefs.GetInt("deepestlayer")));
		// The step is the requester's own: the drill pod's descent is two layers, the panel's is one. The
		// members follow through BeginLocalDescent with the same flag, so the rider's pod arrival effects run
		// once on the body that rode.
		DriveDescent(world, request.Twice, sender, request.PodAttempt);
		_log.LogInformation("[LayerChoice] {Sender}'s choice drives the layer advance (twice: {Twice}) — this host regenerates the layer and the members follow its baseline.", sender, request.Twice);
	}

	private void DriveDescent(WorldGeneration world, bool twice, ulong rider, ulong podAttempt)
	{
		_drivingPod = (rider, podAttempt);
		try
		{
			world.StartCoroutine(world.RegenerateWorld(twice));
		}
		finally
		{
			_drivingPod = default;
		}
	}
}
