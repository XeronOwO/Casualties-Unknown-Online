using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Host-side enemy combat director. The enemy simulation is host-authoritative,
/// but the game's AI discovers players through PHYSICS queries that only see
/// colliders — and every remote render clone has its colliders disabled by
/// <see cref="RemoteBodyFactory"/> (they must never participate in physics).
/// The original single-player code therefore only ever targets the host body:
/// SpiderHandler.Update's OverlapCircle (SpiderHandler.cs:72) and
/// CrystalEnemy.body = PlayerCamera.main.body (CrystalEnemy.cs:15). This
/// director resolves the missing multiplayer targeting without re-enabling
/// clone colliders:
///  - the native overlap point competes with in-world member positions. The
///    game uses the selected point for both chase and retreat;
///  - CrystalEnemy.body resolves to the nearest in-world player body within the
///    game's own 64-unit "close" radius (CrystalEnemy.cs:25);
///  - when the host's spider reaches a player or the crystal begins a lunge, the
///    host ANNOUNCES the attack to every in-world guest. The host owns the
///    enemy's action and its timing; whether the attack connected is judged by
///    each client against its own view (the 2026-09-18 ruling), so a spider
///    lunging at air is a legal outcome.
/// Local-host collisions stay on the game's native path (real colliders).
/// </summary>
internal sealed class EnemyCombatDirector(
	ISessionControl session,
	IEntitySyncControl entities,
	EnemySyncService enemies,
	EnemySyncCoordinator enemySync,
	RemotePlayerRenderer renderer,
	ILogger<EnemyCombatDirector> log)
{
	private static readonly AccessTools.FieldRef<SpiderHandler, float> BiteCooldown =
		AccessTools.FieldRefAccess<SpiderHandler, float>("biteCooldown");

	private readonly ISessionControl _session = session;
	private readonly EnemySyncService _enemies = enemies;
	private readonly EnemySyncCoordinator _enemySync = enemySync;
	private readonly EnemyTargetResolver _targets = new(session, entities, renderer);
	private readonly ILogger<EnemyCombatDirector> _log = log;

	/// <summary>Per-frame pump: host spider-bite announcements (the crystal lunge rides the Lunge patch callback).</summary>
	internal void Update()
	{
		if (!_session.SessionActive || _session.Role != SessionRole.Host)
		{
			return;
		}

		var spiders = _enemySync.BoundSpiders;
		for (var index = 0; index < spiders.Count; index++)
		{
			var (enemyId, _, spider) = spiders[index];
			if (spider != null && spider.gameObject.activeInHierarchy) // Unity object — ==
			{
				TryAnnounceSpiderBite(spider, enemyId);
			}
		}
	}

	internal Vector3? ResolveSpiderTarget(Vector2 origin, float radius, Vector3? nativeHit)
	{
		var remote = EnemyCombatPolicy.CloserRemote(_targets.Facts(), (origin.x, origin.y), radius,
			nativeHit is { } hit ? (hit.x, hit.y) : null);
		return remote is { } target ? new Vector3(target.Position.X, target.Position.Y, 0f) : nativeHit;
	}

	internal float ItemContactDistance(Vector2 origin, float localDistance) =>
		EnemyCombatPolicy.ItemContactDistance(_targets.Facts(), (origin.x, origin.y), localDistance);

	internal void OnSpiderChase(SpiderHandler spider)
	{
		EnemyAttackLocalProbe.PlayVisibleChaseMusic(spider);
		var entity = spider.GetComponentInParent<BuildingEntity>();
		if (entity != null && _enemySync.TryGetHostEnemyId(entity, out var id))
		{
			_enemies.SendEnemyAttack(id, EnemyAttackKind.SpiderChase);
		}
	}

	internal Vector3? SelectTargetPosition(Vector3 origin, Vector3 fallback, float range)
	{
		var nearest = EnemyCombatPolicy.SelectNearest(_targets.Facts(), (origin.x, origin.y), range);
		if (nearest is { } target)
		{
			return new Vector3(target.Position.X, target.Position.Y, fallback.z);
		}

		return NoClipFlight.Active ? null : fallback;
	}

	internal (Vector2 Position, Vector2 Velocity, bool CanFire)? ResolveGuardAim(GuardScript guard)
	{
		var origin = (Vector2)guard.transform.position;
		var best = GuardScript.MAX_ACTIVE_DISTANCE * GuardScript.MAX_ACTIVE_DISTANCE;
		EnemyTarget? aim = null;
		foreach (var candidate in _targets.BuildCandidates())
		{
			var distance = (candidate.Position - origin).sqrMagnitude;
			if (candidate.Conscious && distance <= best)
			{
				best = distance;
				aim = candidate;
			}
		}
		return aim is { } target ? (target.Position, target.Velocity, true) : null;
	}

	internal void OnGuardAction(GuardScript guard, FireInfo? shot)
	{
		if (_session.Role == SessionRole.Host && _enemySync.TryGetHostEnemyId(guard.GetComponent<BuildingEntity>(), out var id))
		{
			_enemies.SendEnemyAttack(id, shot == null ? EnemyAttackKind.GuardSwing : EnemyAttackKind.GuardShot,
				GuardPresentation.Describe(guard, shot));
		}
	}

	internal (Vector2 Position, Vector2 Velocity, bool CanFire)? ResolveCeilingTurretAim(CeilingTurret turret) =>
		CeilingTurretTargeting.Resolve(turret, _targets.BuildCandidates());

	/// <summary>
	/// CrystalEnemy.body getter (the private property the whole AI reads) — return
	/// the nearest in-world player body inside the game's own 64-unit close radius.
	/// When no remote player is that close, the original PlayerCamera.main.body
	/// stays (the game's far behavior is unchanged).
	/// </summary>
	internal void ResolveCrystalTargetBody(CrystalEnemy crystal, ref Body body)
	{
		if (!_session.SessionActive || _session.Role != SessionRole.Host)
		{
			return;
		}

		var origin = crystal.transform.position;
		var fact = EnemyCombatPolicy.SelectNearest(_targets.Facts(), (origin.x, origin.y),
			EnemyCombatPolicy.CrystalCloseRange, requireBody: true);
		var targetBody = _targets.Find(fact)?.Body;
		if (targetBody != null)
		{
			body = targetBody;
		}
	}

	/// <summary>
	/// CrystalEnemy.Lunge is starting on the host. The crystal is aimed at the
	/// nearest player (the property override above) and the native Lunge applies
	/// whatever its own raycast finds on the host (real colliders only), so the
	/// pre-lunge trace still lets the postfix report the host's own terminal
	/// state. The attack itself is ANNOUNCED to every in-world guest, which judges
	/// on its own view whether the lunge ray reached its body.
	/// </summary>
	internal object? OnCrystalLungeBegin(CrystalEnemy crystal)
	{
		if (!_session.SessionActive || _session.Role != SessionRole.Host)
		{
			return null;
		}

		var building = crystal.GetComponentInParent<BuildingEntity>();
		if (building != null && _enemySync.TryGetHostEnemyId(building, out var enemyId)) // Unity object — ==
		{
			_enemies.SendEnemyAttack(enemyId, EnemyAttackKind.CrystalLunge);
			_log.LogInformation("[Enemy] host crystal {Enemy} lunge announced to the session.", enemyId);
		}

		var body = _targets.LocalBody();
		return body != null ? CrystalLungeTrace.Capture(body) : null; // Unity object — ==; the native raycast handles a local hit
	}

	/// <summary>
	/// CrystalEnemy.Lunge just finished on the host. The native method already
	/// applied the damage to the local body; the pre/post limb diff identifies
	/// the limb the game actually hit (it picks a random non-dismembered limb)
	/// and reports its post-lunge terminal state. No diff = no report.
	/// </summary>
	internal void OnCrystalLungeEnd(object? state)
	{
		if (state is not CrystalLungeTrace trace)
		{
			return;
		}

		var changed = trace.FindChangedLimb();
		if (changed == null) // Unity object — ==
		{
			_log.LogInformation("[Enemy] host-local crystal lunge produced no limb diff — no EnemyLunge report.");
			return;
		}

		_enemySync.ReportLocalCrystalLunge(changed);
	}

	// ---- Spider bite (the host's collision callback can never touch a remote clone) ----

	/// <summary>
	/// The spider's bite ACTION fired on the HOST's view — announce it to the
	/// session. The host does not decide who was hit or which limb: every in-world
	/// guest judges the announcement against its own screen and its own body.
	/// <para>
	/// The action is edge-triggered per spider (<see cref="EnemyBiteAnnouncementState"/>):
	/// it announces once while the game's own gate holds (cooldown open, no stun, a
	/// player in range) and the latch clears when that gate closes, so the cadence
	/// follows the enemy's own cooldown instead of the frame rate. The local body
	/// keeps its native path — the game's own collision callback damages it and
	/// writes the cooldown, and this method must not touch either — while a remote
	/// nearest candidate makes the host mirror <c>CheckForLimbDamage</c>'s post-bite
	/// retreat + cooldown (SpiderHandler.cs:185-192) so its own spider backs off
	/// exactly like after a native bite.
	/// </para>
	/// <para>
	/// Every in-world guest is announced to, never only the nearest candidate: the
	/// nearest is the host's stale picture, and whether a screen shows the bite
	/// connecting is the judging client's question alone.
	/// </para>
	/// </summary>
	private void TryAnnounceSpiderBite(SpiderHandler spider, NetworkEntityId enemyId)
	{
		var origin = (Vector2)spider.transform.position;
		var fact = EnemyCombatPolicy.SelectBiteVictim(_targets.Facts(), (origin.x, origin.y), BiteCooldown(spider), spider.stunTime);
		var state = AnnouncementState(spider);
		if (fact is not { } victim)
		{
			state.Announced = false; // the action ended — the next one announces again
			return; // cooldown/stun closed, or nobody in bite range
		}

		if (state.Announced)
		{
			return; // this bite action is already announced
		}

		state.Announced = true;
		_enemies.SendEnemyAttack(enemyId, EnemyAttackKind.SpiderBite);

		if (victim.IsLocal)
		{
			// The native collision path owns the local body's bite — it damages the limb and
			// writes the cooldown itself — so nothing is mirrored here. The action is announced
			// anyway: the guests judge their OWN screens, and the host's own view (a stale
			// picture that merely has the host body nearest) must not decide that for them.
			_log.LogInformation("[Enemy] host spider {Enemy} bite action announced — the host's nearest bite candidate is its own body.",
				enemyId);
			return;
		}

		BiteCooldown(spider) = spider.biteCoolToSet;
		var biteDirection = new Vector2(victim.Position.X, victim.Position.Y) - origin;
		spider.target = origin - biteDirection.normalized * 15f;
		spider.moveTime = spider.retreatMoveTime;
		SpiderClawReplay.Play(spider, biteDirection);

		_log.LogInformation("[Enemy] host spider {Enemy} bite action announced — the host's nearest bite candidate is {Victim}.",
			enemyId, victim.PlayerId);
	}

	/// <summary>The per-spider announcement latch — added on first use, since the spider prefab carries none.</summary>
	private static EnemyBiteAnnouncementState AnnouncementState(SpiderHandler spider)
	{
		var state = spider.GetComponent<EnemyBiteAnnouncementState>();
		return state != null ? state : spider.gameObject.AddComponent<EnemyBiteAnnouncementState>(); // Unity object — ==
	}
}
