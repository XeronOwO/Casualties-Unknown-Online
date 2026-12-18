using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Creates remote player bodies by cloning the scene's player character
/// ("Experiment" GameObject — same template KrokMP uses). Every remote body is
/// a frozen render proxy that reflects the owner's synced state; on the HOST
/// only, that same body is also the per-player vitals model (HostVitalsBodies),
/// and the factory's <c>hostSimulated</c> pass additionally disables the
/// owner-local component behaviours that state comes from the wire instead. The
/// clone spawns exactly at the peer's position (reported spawn point /
/// PlayerJoin anchor) — no offset: a constant offset would keep the two
/// presentations permanently divergent.
///
/// <para>
/// Both ways an attempt can produce nothing are reported through a repetition
/// window the caller passes in (<see cref="LogRepetitionGuard"/>, one subject =
/// one member and one failure): the caller retries once per member PER FRAME,
/// and a failure that does not resolve — a member out of the world keeps its
/// clone unbuildable — used to write one line per frame per member, which batch
/// `20261007-a` measured at 7.25 MB/min (58,148 identical lines in ~90 s). The
/// first lines still carry the whole diagnostic; its end reports the count.
/// </para>
/// </summary>
internal static class RemoteBodyFactory
{
	/// <summary>Why an attempt failed when the scene holds no "Experiment" object to clone — the window's subject text and the line's own wording.</summary>
	internal const string NoTemplateWhy = "\"Experiment\" player object not found in scene";

	/// <summary>Why an attempt failed when the template cloned but carries no Body component.</summary>
	internal const string NoBodyComponentWhy = "no Body component in \"Experiment\" clone";

	/// <summary>Why a clone fell back to the viewer's own body: the member's character prefab did not load on this client.</summary>
	internal const string NoCharacterPrefabWhy = "the member's character prefab did not load; the viewer's body is used";

	/// <summary>
	/// The prefab a remote clone instantiates: the character the member's snapshot names when this
	/// client can load it and it is not the viewer's own; otherwise the local body. A load failure
	/// falls back to the local body and names itself — a wrong character must be visible in the
	/// evidence, not silently the old body.
	/// </summary>
	private static GameObject? PrefabFor(int character, GameObject? local, PlayerEntity remote, LogRepetitionGuard failures, ILogger log, out string source)
	{
		source = "the viewer's own body";
		if (character == CharacterIndex.Unknown)
		{
			return local;
		}

		var localIndex = local == null ? CharacterIndex.Unknown : CharacterIndex.IndexOfName(local.transform.root.name);
		if (localIndex == character)
		{
			return local;
		}

		var path = CharacterIndex.PrefabPath(character);
		var prefab = path == null ? null : Resources.Load<GameObject>(path);
		if (prefab != null)
		{
			source = path!;
			return prefab;
		}

		if (failures.TryLog(new RemoteCloneFailureKey(NoCharacterPrefabWhy, remote.SteamId), null, out var repeat))
		{
			log.LogWarning(FailureLine, NoCharacterPrefabWhy, remote.SteamId, repeat);
		}

		source = "the viewer's own body (the member's character prefab did not load)";
		return local;
	}

	/// <summary>
	/// One clone attempt's line, written only when its window still reports this subject. The window's
	/// index is printed so a reader can tell a first line from the third identical one, and the caller
	/// reports what the window swallowed once the run ends.
	/// </summary>
	private const string FailureLine = "Remote body: {Why} for {SteamId} (repeat {Repeat}).";

	public static Body? CreateRemoteBody(PlayerEntity remote, Vector2 anchor, LogRepetitionGuard failures, ILogger log,
		out string source, bool hostSimulated = false, int character = CharacterIndex.Unknown)
	{
		// 1.0 renamed the player object: the demo's scene object was "Experiment", and in the
		// release the local player's own body object is the template (measured 2026-11-10: the
		// demo name resolves to null in a 1.0 world and every remote body logged "not found",
		// so no teammate was ever rendered). The live player object is preferred; the old name
		// stays as the fallback for a scene that still carries it. When the member's snapshot
		// names another character, that character's own prefab is the template instead.
		var camera = PlayerCamera.main;
		var local = camera != null && camera.body != null ? camera.body.gameObject : GameObject.Find("Experiment");
		var template = PrefabFor(character, local, remote, failures, log, out source);
		if (template == null) // Unity object — == (is null misses destroyed)
		{
			// Asked per frame per member: the line is written INSIDE the ask, so one
			// unchanged failure costs the window and nothing after it. The caller
			// reports what the window swallowed when the member's run ends.
			if (failures.TryLog(new RemoteCloneFailureKey(NoTemplateWhy, remote.SteamId), null, out var noTemplateRepeat))
			{
				log.LogWarning(FailureLine, NoTemplateWhy, remote.SteamId, noTemplateRepeat);
			}

			return null;
		}

		var clone = Object.Instantiate(template);
		clone.name = $"Character_{remote.SteamId:X}";
		clone.SetActive(true);

		var body = clone.GetComponentInChildren<Body>();
		if (body == null) // Unity object — == (is null misses destroyed)
		{
			Object.Destroy(clone);
			if (failures.TryLog(new RemoteCloneFailureKey(NoBodyComponentWhy, remote.SteamId), null, out var noBodyRepeat))
			{
				log.LogWarning(FailureLine, NoBodyComponentWhy, remote.SteamId, noBodyRepeat);
			}

			return null;
		}

		body.transform.position = anchor;
		// A FacialExpression caches its Body: on a clone whose body the framework destroys while
		// the head survives, the cache points at a dead component and the game's own Update
		// throws Body.get_peekingBehind every frame (measured 2026-11-14). Point every facial
		// in the clone at this clone's own body.
		foreach (var facial in clone.GetComponentsInChildren<FacialExpression>(true))
		{
			facial.body = body;
		}

		body.targetLookPos = new Vector2(1000f, 460f);
		// MUST go on the Body component's GameObject: the proxy-detection
		// patches query GetComponent<RemoteBodyDriver>() on the Body (which is a
		// CHILD of the root "Experiment" clone). On the root it was never found
		// and the clone ran the full original simulation (HandleBody → Ragdoll
		// → physics re-enabled → limbs falling).
		body.gameObject.AddComponent<RemoteBodyDriver>();

		// InventorySlot.Update runs independently of Body.Update. Only the owner
		// drops items on collapse, even before the first snapshot replaces the
		// template's inventory. Keep Start enabled to assign the slot indices.
		foreach (var slot in clone.GetComponentsInChildren<InventorySlot>(includeInactive: true))
		{
			slot.dropWhenUnconscious = false;
		}

		// Visual-input fields the clone copies from the template at Instantiate
		// time are stale (the simulation that would keep them current is skipped
		// — Body.Update is replaced by the render-only patch). Zero the pose
		// state so the clone stands: crouch amount, water/climb flags, and the
		// facing auto-flip inputs (Body.HandleVisuals flips on moveDir/attackCooldown
		// — Body.cs:3131). The per-frame neutralizer in BodyUpdatePatch is the
		// invariant, but zeroing at creation removes the one-frame window before
		// the first Body.Update.
		body.crouchAmount = 0f;
		body.inWater = false;
		body.currentClimbable = null;
		body.attackCooldown = 0f;
		body.moveDir = Vector2.zero;
		body.eatTime = 0f; // FacialExpression uses this for the mouth/head sprite; stale on a frozen clone

		// Freeze ALL physics and joints — the limbs are separate
		// Rigidbody2D+HingeJoint rigs that would otherwise keep simulating and
		// convulse the proxy while the session overwrites the root transform.
		foreach (var rb in clone.GetComponentsInChildren<Rigidbody2D>())
		{
			rb.simulated = false;
		}

		// Strip instance ids from the clone's carried items (the template may
		// carry the local player's runtime items, copied by the Instantiate):
		// the clone is a render proxy — its items must never be found by the
		// world-item lookup (a pickup/drop of the original would otherwise
		// roll back or move the clone's copy instead of materializing the
		// real item). The clone's item DISPLAY is rendered separately by
		// CloneInventoryRenderer from the owner's 1 Hz character snapshot.
		foreach (var idComp in clone.GetComponentsInChildren<ItemInstanceId>())
		{
			Object.Destroy(idComp);
		}

		foreach (var hinge in clone.GetComponentsInChildren<HingeJoint2D>())
		{
			hinge.enabled = false;
		}

		// Disable ALL colliders on the proxy: it must never participate in
		// physics — contacts/queries can re-activate frozen rigidbodies
		// (observed: limb Rigidbody2D.simulated flipping back to true and
		// gravity dragging the clone apart), and the proxy should be
		// intangible anyway (players pass through it — BodyStartPatch).
		foreach (var col in clone.GetComponentsInChildren<Collider2D>())
		{
			col.enabled = false;
		}

		// IKHandle.Update (IKHandle.cs:43-57) lerps targetPos to
		// Camera.main.ScreenToWorldPoint(Input.mousePosition) and draws a
		// LineRenderer toward it — a clone would draw "aim lines" at the LOCAL
		// player's mouse. Disable: it is single-player interaction visuals.
		foreach (var ik in clone.GetComponentsInChildren<IKHandle>())
		{
			ik.enabled = false;
		}

		// Owner-local body auto-event components must not run on a render
		// clone. Vomiter/SelfHarmer/PantSound are mounted on the Body object
		// (Body.cs:1074/1077/3434) and their own Update methods are NOT part of
		// Body.Update/Limb.Update, so the render-proxy patch does not skip them.
		// MoodChangeSounds/SleepingBagUse additionally read PlayerCamera.main.body
		// (the local player), so leaving them enabled on a clone would double
		// local mood sounds or even destroy the clone from the local player's
		// sleeping-bag state. These effects remain owner-local by design; remote
		// presentation, if ever wanted, belongs in a dedicated future event path.
		foreach (var component in clone.GetComponentsInChildren<Vomiter>())
		{
			component.enabled = false;
		}

		foreach (var component in clone.GetComponentsInChildren<SelfHarmer>())
		{
			component.enabled = false;
		}

		foreach (var component in clone.GetComponentsInChildren<PantSound>())
		{
			component.enabled = false;
		}

		foreach (var component in clone.GetComponentsInChildren<MoodChangeSounds>())
		{
			component.enabled = false;
		}

		foreach (var component in clone.GetComponentsInChildren<SleepingBagUse>())
		{
			component.enabled = false;
		}

		if (hostSimulated)
		{
			// The host's clone is also the simulated body (stage 2 of the health-authority ticket):
			// the medication components' Updates are owner-local (they ramp happiness, sleep and
			// mood on the owner's own machine) and their state rides the health block instead; the
			// limb components' Updates are owner-local too, and their state rides the mapped limb
			// fields. Disabled rather than destroyed for the limb components: their visual children
			// stay, only the native behaviour stops. Painkillers keeps its fields (the circulation
			// and temperature stages read them) but never advances its own reception ramp on the
			// host.
			foreach (var component in clone.GetComponentsInChildren<SleepingPills>())
			{
				Object.Destroy(component);
			}

			foreach (var component in clone.GetComponentsInChildren<Antidepressants>())
			{
				Object.Destroy(component);
			}

			foreach (var component in clone.GetComponentsInChildren<MindwipeScript>())
			{
				Object.Destroy(component);
			}

			body.mindWipe = null;

			foreach (var component in clone.GetComponentsInChildren<SplintLimb>(includeInactive: true))
			{
				component.enabled = false;
			}

			foreach (var component in clone.GetComponentsInChildren<TourniquetScript>(includeInactive: true))
			{
				component.enabled = false;
			}

			foreach (var component in clone.GetComponentsInChildren<ChilledLimb>(includeInactive: true))
			{
				component.enabled = false;
			}

			foreach (var component in clone.GetComponentsInChildren<Painkillers>())
			{
				component.enabled = false;
			}
		}

		return body;
	}
}
