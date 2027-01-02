using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using static CasualtiesUnknownOnline.Runtime.Session.World.StoryParty;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Each player reads the native scenes at their own pace. Only the host releases the next layer.</summary>
internal sealed class StoryPlayback(ISessionControl session, IWorldControl world, IEntitySyncControl entities, IPlayerInteractionControl interaction, StoryChannel channel, ILocalizationService localization, ILogger log)
{
	private Decision _decision;
	private enum LabPhase { Dialogue, AwaitingDoor, ReadyToShoot, Leaving, Escaping }

	private LabPhase _phase;
	private bool _breachRead;
	private bool _sentDescent;
	private bool _normalDoor;
	private bool _mercObserver;
	private int _receipt;
	private float _nextPoll;
	private readonly StoryWaitView _wait = new(session, channel, localization);
	internal bool ShowingWait => _wait.Visible;
	internal string WaitCaption => _wait.Caption;

	internal void ObserveNote(WorldGeneration scene, ScrollableText note)
	{
		// The surface and escape stories open their final note over the preceding
		// artwork. A Merc player sees the receipt before waiting. A personal
		// biopod outcome or a split party's door never waits for another reader.
		var overArt = scene.cutsceneUnder != null && scene.cutsceneUnder.gameObject.activeSelf;
		var shared = scene.biomeDepth switch
		{
			10 => overArt && !world.MercenaryEndingPlayers.Contains(session.LocalSteamId),
			11 => (_phase == LabPhase.Escaping && overArt) || (_normalDoor && !_decision.Mixed),
			_ => false,
		};
		_wait.Observe(shared ? note : null);
	}

	internal bool RetainNote(ScrollableText note, string text) =>
		session.SessionActive && session.LocalInWorld && _wait.Retain(note, text);

	internal string? Hint
	{
		get
		{
			if (_mercObserver || !_decision.RosterKnown || !_decision.Mixed || _receipt != 0 || _decision.Escaping
				|| PlayerCamera.main == null || PlayerCamera.main.body == null || !PlayerCamera.main.body.alive)
			{
				return null;
			}

			return _phase switch
			{
				LabPhase.ReadyToShoot => localization.T("story.escape_open"),
				LabPhase.AwaitingDoor when WorldGeneration.unchipped => localization.T("story.wait_door"),
				LabPhase.AwaitingDoor => localization.T("story.use_door"),
				_ => null,
			};
		}
	}

	internal bool Waiting { get; private set; }
	internal bool IsMercObserver => _mercObserver && session.SessionActive;
	internal bool HoldsMercReceipt => session.SessionActive && (_showingMercReceipt || (_mercObserver && !_decision.InLab));
	private bool _showingMercReceipt;
	internal bool CanSpectate => session.SessionActive && _decision.AllowsReceiptSpectating(_mercObserver, _receipt, Waiting);
	internal bool HasReceipt => (_mercObserver || (_receipt != 0 && !Waiting)) && session.SessionActive;

	internal void Bind()
	{
		session.MemberRemoved += Forget;
		session.RemoteSceneChanged += SceneChanged;
	}

	internal void Unbind()
	{
		session.MemberRemoved -= Forget;
		session.RemoteSceneChanged -= SceneChanged;
		Reset();
	}

	private void Forget(ulong id) => channel.Forget(id);

	private void SceneChanged(ulong id, bool present)
	{
		if (!present)
		{
			channel.Forget(id);
		}
	}

	internal void Reset()
	{
		_wait.Clear();
		_decision = default;
		_breachRead = _sentDescent = _normalDoor = _mercObserver = Waiting = false;
		_phase = LabPhase.Dialogue;
		_showingMercReceipt = false;
		_receipt = 0;
		_nextPoll = 0;
		channel.Reset();
	}

	internal void ResetForLayer(WorldGeneration? scene)
	{
		Reset();
		if (scene == null || scene.biomeDepth != 11)
		{
			return;
		}

		// The renderer runs before WorldGeneration.Update. Seed the full roster
		// on every client at this generation boundary so remote Merc clones are
		// excluded before their first render frame.
		channel.PrepareObservers(world.MercenaryEndingPlayers);
		if (!world.MercenaryEndingPlayers.Contains(session.LocalSteamId))
		{
			return;
		}

		_mercObserver = true;
		DisableMercObserverBody(scene);
	}

	internal void Update(WorldGeneration scene, bool breach)
	{
		_wait.Refresh(scene, Waiting);
		var lab = scene.biomeDepth == 11;
		if ((!lab && !breach && _receipt == 0) || !scene.worldExists || scene.generatingWorld || !session.SessionActive
			|| PlayerCamera.main == null || PlayerCamera.main.body == null || HarmonyTraverse.IsRegenerating())
		{
			return;
		}

		var now = Time.realtimeSinceStartup;
		if (now < _nextPoll)
		{
			return;
		}

		_nextPoll = now + 0.1f;
		var body = PlayerCamera.main.body;
		var mercenaryRoute = world.MercenaryEndingPlayers.Contains(session.LocalSteamId);
		if (lab && mercenaryRoute && !_mercObserver)
		{
			_mercObserver = true;
			DisableMercObserverBody(scene);
		}
		var unchipped = lab && _phase != LabPhase.Leaving && WorldGeneration.unchipped;
		var progress = new Progress(lab, unchipped, lab && _phase == LabPhase.Escaping, _breachRead, _receipt, _phase == LabPhase.Leaving);
		var next = channel.Update(progress, Living(body), world.MercenaryEndingPlayers, now);
		if (next != _decision)
		{
			// On a rejoin, the world checkpoint can install objects after
			// character restore. Seal this rig when lab membership is confirmed.
			if (_mercObserver && next.InLab && !_decision.InLab)
			{
				HideBody(body);
			}
			log.LogInformation("[Story] depth={Depth}, rosterKnown={Known}, mixed={Mixed}, attacks={Attacks}, escaping={Escape}, ready={Ready}, finished={Finished}.",
				scene.biomeDepth, next.RosterKnown, next.Mixed, next.AttacksOpen, next.Escaping, next.PartyReady, next.EveryoneFinished);
			_decision = next;
		}

		if (lab)
		{
			if (_mercObserver)
			{
				return;
			}

			var script = EndLabScript.instance;
			if (_phase is LabPhase.AwaitingDoor or LabPhase.ReadyToShoot && !scene.cutsceneActive && _receipt == 0)
			{
				RefreshLabActions(unchipped);
			}

			if (script != null && !script.doingEscape && _decision.Escaping)
			{
				if (_phase == LabPhase.Leaving || _receipt != 0)
				{
					ShowEscapeToObserver(script);
				}
				else if (unchipped && !scene.cutsceneActive && body.alive)
				{
					script.BeginEscapeSequence();
				}
			}
			return;
		}

		if (breach && !_sentDescent && session.Role == SessionRole.Host && _decision.PartyReady)
		{
			_sentDescent = true;
			log.LogInformation("[Story] All readers finished the surface breach; entering the laboratory.");
			scene.StartCoroutine(scene.RegenerateWorld(false));
		}
	}

	private IEnumerable<ulong> Living(Body body)
	{
		if (body.alive)
		{
			yield return session.LocalSteamId;
		}

		foreach (var id in session.InWorldRemoteSteamIds())
		{
			if (entities.GetRemotePlayer(id) is not { StateReceivedMs: not int.MinValue, Alive: false })
			{
				yield return id;
			}
		}
	}

	internal static void Freeze(WorldGeneration scene)
	{
		scene.cutsceneActive = true;
		FreezeBody(PlayerCamera.main.body);
	}

	private static void FreezeBody(Body body)
	{
		body.forceNoMovement = true;
		body.lastTimeStepVelocity = Vector2.zero;
		body.rb.velocity = Vector2.zero;
		body.rb.constraints = RigidbodyConstraints2D.FreezeAll;
	}

	internal bool HoldDescent(WorldGeneration scene, bool hostEdge)
	{
		if (!session.SessionActive)
		{
			return false;
		}

		if (_sentDescent || hostEdge)
		{
			Waiting = false;
			scene.cutsceneActive = false;
			PlayerCamera.main.body.forceNoMovement = false;
			return false;
		}

		Freeze(scene);
		_breachRead = Waiting = true;
		_nextPoll = 0;
		log.LogInformation("[Story] Finished reading the surface breach; waiting for the party.");
		return true;
	}

	internal bool BeforeEscape(EndLabScript lab)
	{
		if (!session.SessionActive || lab.doingEscape || lab != EndLabScript.instance)
		{
			return true;
		}

		if (_mercObserver || !_decision.AllowsLabAttack(WorldGeneration.unchipped, _phase != LabPhase.Dialogue)
			|| _phase == LabPhase.Leaving || _receipt != 0)
		{
			log.LogDebug("[Story] Ignored an early laboratory hit. Mixed={Mixed}, doorOpen={Open}.", _decision.Mixed, _decision.AttacksOpen);
			return false;
		}

		_phase = LabPhase.Escaping;
		_nextPoll = 0;
		// A partner can shoot before this client's dialogue releases item use.
		PlayerCamera.main.blockItemUsage = false;
		return true;
	}

	internal bool BlockItemUsage(bool native)
	{
		if (!session.SessionActive || native)
		{
			return native;
		}

		// Native item use opens during the subject's first thought, before the
		// researcher's last line. The mixed party gets instructions at the door check.
		return !_decision.AllowsLabAttack(WorldGeneration.unchipped, _phase != LabPhase.Dialogue);
	}

	private void RefreshLabActions(bool unchipped)
	{
		var allowed = _decision.AllowsLabAttack(unchipped, dialogueFinished: true);
		var next = allowed ? LabPhase.ReadyToShoot : LabPhase.AwaitingDoor;
		if (_phase != next)
		{
			_phase = next;
			PlayerCamera.main.blockItemUsage = !allowed;
		}
	}

	internal float DoorDistance(float distance)
	{
		if (!session.SessionActive)
		{
			return distance;
		}

		if (_phase == LabPhase.Dialogue)
		{
			RefreshLabActions(WorldGeneration.unchipped);
		}

		if (_decision.Mixed && EndLabScript.instance != null)
		{
			// The game's gun tip can contradict the door lock and duplicate the release hint.
			var tip = EndLabScript.instance.thoughtUi;
			if (tip != null && !string.IsNullOrEmpty(tip.text) && tip.text == Locale.GetOther("endsctip"))
			{
				tip.text = string.Empty;
			}
		}

		if (_mercObserver || !_decision.RosterKnown || (_decision.Mixed && WorldGeneration.unchipped))
		{
			return float.PositiveInfinity;
		}

		// This is the game's final door check, before the fade and the player's own note.
		if (distance < 4f)
		{
			_normalDoor = true;
		}
		if (_decision.Mixed && _normalDoor && _phase != LabPhase.Leaving)
		{
			_phase = LabPhase.Leaving;
			_nextPoll = 0;
			LeaveLab(WorldGeneration.world);
			log.LogInformation("[Story] Entered the biopod door. The party no longer waits for this player's note.");
		}

		return distance;
	}

	// Let the original Update drive the alarm lights and turret. Do not start the observer's
	// surgery, local dialogue, music or a second ending over their biopod cutscene.
	private static void ShowEscapeToObserver(EndLabScript lab)
	{
		lab.doingEscape = true;
		lab.thoughtUi.text = string.Empty;
		lab.scientistTalker.Skip();
		lab.scientistAnim.enabled = true;
		lab.scientistAnim.Play("ScientistShot");
		lab.scientistAnim.GetComponent<Collider2D>().enabled = false;
	}

	private void DisableMercObserverBody(WorldGeneration scene)
	{
		RemoveFromPlay();
		log.LogInformation("[Story] Merc-route player {Player} entered depth {Depth} as an observer.", session.LocalSteamId, scene.biomeDepth);
	}

	private void LeaveLab(WorldGeneration scene)
	{
		scene.cutsceneActive = true;
		RemoveFromPlay();
	}

	private void RemoveFromPlay()
	{
		var id = session.LocalSteamId;
		if (interaction.TryGetCarried(id, out var rider))
		{
			interaction.SendCarryStopRequest(rider);
		}
		if (interaction.TryGetCarrier(id, out _))
		{
			interaction.SendCarryStopRequest(id);
		}

		HideBody(PlayerCamera.main.body);
	}

	internal void OnCharacterRestored(Body body)
	{
		// Restoring wearables creates new renderers after the generation hook.
		if (IsMercObserver)
		{
			HideBody(body);
		}
	}

	private static void HideBody(Body body)
	{
		// Retain the native body for its receipt, but remove it from the shared layer's play space.
		FreezeBody(body);
		var rig = body.transform.root;
		foreach (var sprite in rig.GetComponentsInChildren<SpriteRenderer>(true))
		{
			sprite.forceRenderingOff = true;
		}
		foreach (var physics in rig.GetComponentsInChildren<Rigidbody2D>(true))
		{
			physics.simulated = false;
		}
	}

	internal IEnumerator Receipt(int type, IEnumerator native)
	{
		var scene = WorldGeneration.world;
		if (session.SessionActive && scene != null && scene.biomeDepth == 10 && type == Progress.Merc
			&& world.MercenaryEndingPlayers.Contains(session.LocalSteamId))
		{
			Freeze(scene);
			_showingMercReceipt = true;
			log.LogInformation("[Story] Personal Merc outcome reached; playing its receipt before the party barrier.");
			yield return native;
			if (!session.SessionActive || scene == null || WorldGeneration.world != scene)
			{
				yield break;
			}

			_receipt = Progress.Merc;
			_nextPoll = 0;
			Waiting = true;
			while (session.SessionActive && scene != null && _receipt != 0 && !_decision.PartyReady)
			{
				yield return null;
			}

			Waiting = false;
			yield break;
		}

		if (session.SessionActive && scene != null && scene.biomeDepth is 10 or 11 && type is 1 or 2 or 3)
		{
			_receipt = type == Progress.Biopod && !_normalDoor ? Progress.Personal : type;
			_nextPoll = 0;
			Freeze(scene);
			var personal = _receipt == Progress.Personal || (_receipt == Progress.Biopod && _phase == LabPhase.Leaving);
			log.LogInformation("[Story] Native outcome {Type} reached; door={Door}, individual={Personal}.", type, _normalDoor, personal);
			if (!personal)
			{
				Waiting = true;
				while (session.SessionActive && scene != null && _receipt != 0 && !_decision.PartyReady)
				{
					yield return null;
				}

				Waiting = false;
				_wait.Clear();
				if (scene == null || _receipt == 0)
				{
					yield break;
				}
			}
		}

		yield return native;
	}
}
