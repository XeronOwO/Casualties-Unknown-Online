using CasualtiesUnknownOnline.GameAdapter.Character;
using System.Collections.Generic;

using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using Microsoft.Extensions.Logging;
using MapsterMapper;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// Online-UI bridge to the game's native WoundView medical panel. It resolves
/// the remote player's latest 1 Hz character snapshot, creates a display-only
/// body copy from the "Experiment" template and opens the native medical UI
/// focused on that copy. The live remote render clone is never used/mutated by
/// this path; the display copy is presentation-only and destroyed on close.
/// </summary>
internal sealed class RemoteMedicalCoordinator(
	ISessionControl session,
	CharacterDataSync characterData,
	IMapper mapper,
	ILogger<RemoteMedicalCoordinator> log)
{
	private readonly ISessionControl _session = session;
	private readonly CharacterDataSync _characterData = characterData;
	private readonly IMapper _mapper = mapper;
	private readonly ILogger<RemoteMedicalCoordinator> _log = log;

	internal bool HasHealth(ulong steamId) =>
		_characterData.CloneData.TryGetValue(steamId, out var data) && data.Health is not null;

	internal bool Open(ulong steamId, string displayName)
	{
		if (!_session.SessionActive || !_session.LocalInWorld)
		{
			return false;
		}

		if (!_session.IsRemoteInWorld(steamId))
		{
			_log.LogWarning("[MedicalView] refused open for {SteamId}: not in-world.", steamId);
			return false;
		}

		if (!_characterData.CloneData.TryGetValue(steamId, out var data) || data.Health is null)
		{
			_log.LogWarning("[MedicalView] refused open for {SteamId}: no character snapshot with health yet.", steamId);
			return false;
		}

		// The remote backpack and remote medical views are distinct native
		// surfaces; only one can own the interaction focus at a time. If the
		// remote backpack is currently open, close it (including the native
		// radial-open state) before opening the WoundView.
		if (RemoteBackpackView.IsOpen)
		{
			_log.LogInformation("[MedicalView] closing remote backpack view before opening medical for {SteamId}.", steamId);
			RemoteBackpackView.Close();
		}

		if (!TryCreateDisplayBody(steamId, data, out var displayBody))
		{
			return false;
		}

		RemoteMedicalView.Open(displayBody, steamId, displayName);

		if (RemoteMedicalView.IsNativeWoundViewOpen())
		{
			// Already open: keep it open and just re-point the body; do not
			// toggle it twice.
			if (WoundView.view != null) // Unity object — ==
			{
				WoundView.view.body = displayBody;
			}

			_log.LogInformation("[MedicalView] opened native medical view for {SteamId} ({Name}) on an already-open panel.", steamId, displayName);
		}
		else if (PlayerCamera.main != null) // Unity object — ==
		{
			PlayerCamera.main.WoundViewButton();
			if (!RemoteMedicalView.IsNativeWoundViewOpen())
			{
				_log.LogWarning("[MedicalView] native WoundView did not open for {SteamId} — local body is not alive/available.", steamId);
				RemoteMedicalView.Close();
				return false;
			}

			if (WoundView.view != null) // Unity object — ==
			{
				WoundView.view.body = displayBody;
			}

			_log.LogInformation("[MedicalView] opened native medical view for {SteamId} ({Name}).", steamId, displayName);
		}
		else
		{
			_log.LogWarning("[MedicalView] cannot open native medical view for {SteamId}: no PlayerCamera.", steamId);
			RemoteMedicalView.Close();
			return false;
		}

		// The panel's identity header names the character it shows, and the native panel was filled
		// with THIS client's character: take it over in the same call that opens the focus, so even
		// the first rendered frame shows the viewed player.
		RemoteMedicalHeader.ShowViewedIdentity(data.NativeFields?.CharacterInfo, _log);
		return true;
	}

	internal void Close()
	{
		if (!RemoteMedicalView.IsOpen)
		{
			return;
		}

		_log.LogInformation("[MedicalView] closed native medical view for {SteamId} ({Name}).",
			RemoteMedicalView.TargetSteamId, RemoteMedicalView.DisplayName);
		RemoteMedicalView.Close();
	}

	/// <summary>
	/// Pump: if the user closed the native WoundView by its own key/button, tear
	/// down the remote focus immediately so no stale display copy leaks.
	/// Also refreshes the display body when a newer snapshot arrives.
	/// </summary>
	internal void Update()
	{
		if (!RemoteMedicalView.IsOpen)
		{
			return;
		}

		if (!_session.SessionActive
			|| !_session.LocalInWorld
			|| !_session.IsRemoteInWorld(RemoteMedicalView.TargetSteamId))
		{
			Close();
			return;
		}

		if (!RemoteMedicalView.IsNativeWoundViewOpen())
		{
			Close();
			return;
		}

		if (_characterData.CloneData.TryGetValue(RemoteMedicalView.TargetSteamId, out var data)
			&& data.Health is not null
			&& RemoteMedicalView.DisplayBody is { } display) // Unity object — ==
		{
			var presentation = RemoteCharacterPresentation.State.From(data);
			ApplySnapshot(display, data, presentation);
			RemoteCharacterDisplayProjection.AdvanceMedicalDisplay(
				display,
				presentation,
				Time.deltaTime,
				Time.unscaledDeltaTime);
			// The panel's identity header belongs to the displayed player too: it follows the
			// snapshot's own identity values (the viewed client's WoundView.cInfo, carried on the
			// character snapshot's native fields), and is only rewritten when they change.
			RemoteMedicalHeader.ShowViewedIdentity(data.NativeFields?.CharacterInfo, _log);
			// The panel's alarm belongs to the DISPLAYED body: same heart phase the redirected ECG draws,
			// its critical state and its fibrillation damping. The native local-body thump is refused while
			// this focus is open (RemoteMedicalPatches.RemoteMedicalNativeHeartbeatPatch).
			RemoteMedicalHeartbeat.Play(display, _log);

			// The panel's other heart edge: the native flatline is tied to the VIEWER's body, so the displayed body's
			// stop has to be announced from here or the panel goes silent exactly when its patient dies.
			RemoteMedicalHeartbeat.PlayFlatline(display, _log);
		}
	}
	/// <summary>
	/// Apply an authoritative medical-operation progress/terminal snapshot to
	/// the active remote WoundView display (if it is focused on the same target).
	/// The display copy remains read-only; this only refreshes its presentation.
	/// </summary>
	internal void ApplyMedicalState(ulong targetSteamId, CharacterHealthMsg? health, IReadOnlyList<CharacterLimbMsg>? limbs)
	{
		if (!RemoteMedicalView.IsOpen
			|| RemoteMedicalView.TargetSteamId != targetSteamId
			|| RemoteMedicalView.DisplayBody is not { } display)
		{
			return;
		}

		if (health is not null)
		{
			_mapper.Map(health, display);
			RemoteCharacterDisplayProjection.ApplyMedicalDisplay(
				display,
				RemoteCharacterPresentation.State.From(health, limbs));
		}

		if (limbs is null)
		{
			return;
		}

		foreach (var limbData in limbs)
		{
			if (limbData.Index < 0 || limbData.Index >= display.limbs.Length)
			{
				continue;
			}

			var limb = display.limbs[limbData.Index]; // Unity object — ==
			if (limb == null)
			{
				continue;
			}

			ApplyDisplayLimb(display, limb, limbData);
		}

		// WoundView also reads averagePain, which the wire does not carry; rebuild it from the
		// synced limbs. totalBleedSpeed is NOT rebuilt: the wire carries the owner's own native
		// value (CharacterHealthMsg.TotalBleedSpeed), and a limb-only sum drops the native
		// bleedingSpeedMultiplier, the internal-bleeding term and the regen term — it read two
		// orders of magnitude high and feeds isCriticallyDying, so the panel would alarm on a
		// state the patient does not have.
		display.averagePain = ComputeAveragePain(display);
	}



	private bool TryCreateDisplayBody(ulong steamId, CharacterDataMsg data, out Body displayBody)
	{
		// The 1.0 build carries no scene object named "Experiment" (the demo's template), so the
		// display body clones the local player body — the same source RemoteBodyFactory uses for
		// its remote clones. The clone is inactive and moved out of the world below, so nothing of
		// the live body runs on it.
		var camera = PlayerCamera.main;
		var template = camera != null && camera.body != null ? camera.body.gameObject : GameObject.Find("Experiment");
		if (template == null) // Unity object — ==
		{
			displayBody = null!;
			_log.LogWarning("[MedicalView] cannot create display body for {SteamId}: no player body and no \"Experiment\" template.", steamId);
			return false;
		}

		var go = Object.Instantiate(template);
		go.name = $"MedicalDisplay_{steamId:X}";
		// Marks the copy as CUO's own display-only body: the limb-component codec's display half refuses a
		// body without it, which is what keeps the game's own components from running on a LIVE body the
		// focus was pointed at by mistake (batch 20261011-b's driver did that, one storm later).
		go.AddComponent<RemoteMedicalDisplayBody>();
		go.SetActive(false);

		var body = go.GetComponentInChildren<Body>();
		if (body == null) // Unity object — ==
		{
			Object.Destroy(go);
			displayBody = null!;
			_log.LogWarning("[MedicalView] cannot create display body for {SteamId}: no Body in template clone.", steamId);
			return false;
		}

		// The display copy is read by WoundView only; keep it out of the world
		// and out of all simulation/collision paths. Inactive hierarchy means
		// Unity never runs its Update/Physics while it is being inspected.
		body.transform.position = new Vector3(0f, -10000f, 0f);
		foreach (var rb in go.GetComponentsInChildren<Rigidbody2D>())
		{
			rb.simulated = false;
		}

		foreach (var col in go.GetComponentsInChildren<Collider2D>())
		{
			col.enabled = false;
		}

		ApplySnapshot(body, data);
		displayBody = body;
		return true;
	}

	private void ApplySnapshot(
		Body body,
		CharacterDataMsg data,
		RemoteCharacterPresentation.State? presentation = null)
	{
		presentation ??= RemoteCharacterPresentation.State.From(data);
		// WoundView reads the displayed body's flag, not the viewer's cloned value.
		body.hasCargo = data.HasCargo == true;
		if (data.Health is { } health)
		{
			_mapper.Map(health, body);
			RemoteCharacterDisplayProjection.ApplyMedicalDisplay(body, presentation);
		}

		if (data.Skills is { } skills)
		{
			_mapper.Map(skills, body.skills);
			body.skills.UpdateExpBoundaries();
		}

		for (var i = 0; i < data.Limbs.Count; i++)
		{
			var limbData = data.Limbs[i];
			if (limbData.Index < 0 || limbData.Index >= body.limbs.Length)
			{
				continue;
			}

			var limb = body.limbs[limbData.Index]; // Unity object — ==
			if (limb == null)
			{
				continue;
			}

			ApplyDisplayLimb(body, limb, limbData);
		}

		// WoundView also reads averagePain, which the wire does not carry; rebuild it from the
		// synced limbs. totalBleedSpeed stays the owner's own native value mapped from the wire
		// (see ApplyMedicalState above) — a limb-only sum would misstate isCriticallyDying.
		body.averagePain = ComputeAveragePain(body);
	}

	private void ApplyDisplayLimb(Body body, Limb limb, CharacterLimbMsg data)
	{
		_mapper.Map(data, limb);
		NativeProstheticState.Apply(limb, data);
		LimbComponentStateCodec.ApplyDisplay(limb, data.Components);
		RemoteMedicalDisplayIcons.Sync(body, limb);
	}

	private static float ComputeAveragePain(Body body)
	{
		var pain = 0f;
		foreach (var limb in body.limbs)
		{
			if (limb == null || limb.dismembered) // Unity object — ==
			{
				continue;
			}

			if (limb.pain > pain)
			{
				pain = limb.pain;
			}
		}

		return pain;
	}
}
