using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesCraft;

/// <summary>The host chooses one non-trader pod per eligible visit until a living player finds it.</summary>
internal sealed class LimePod
{
	private const string Site = "lime.site";
	private const string Seen = "lime.seen";
	private const string Request = "lime.request";
	private const string Reply = "lime.reply";
	private readonly CasualtiesCraftMod _mod;
	private readonly IModContext _context;
	private (ulong Run, int Layer, int Depth, int Loop) _visit;
	private ModValue? _scene;
	private ModValue? _site;
	private LifepodController? _pod;
	private int? _requested;
	private int _heat;
	private bool _seen;

	internal LimePod(CasualtiesCraftMod mod)
	{
		_mod = mod;
		_context = mod.Context;
		if (!_context.Packets.Register(new ModPacket(Request, ModPacketSender.GuestOnly, ModPacketDelivery.HostOnly,
				new ModPacketHandler(ModPacketStage.Apply, Answer)))
			|| !_context.Packets.Register(new ModPacket(Reply, ModPacketSender.HostOnly, ModPacketDelivery.EveryOtherMember,
				new ModPacketHandler(ModPacketStage.Apply, Receive))))
		{
			throw new InvalidOperationException("Cannot register pod discovery.");
		}
		_context.SessionEnded += Reset;
	}

	private void Reset()
	{
		_visit = default;
		_pod = null;
		_scene = _site = null;
		_requested = null;
		_seen = false;
	}

	internal static int Select(int depth, bool seen, int count) =>
		depth is < 4 or > 8 || seen || count <= 0 ? -1 : (depth * 31 + 7) % count;

	internal static bool InSight(bool alive, float dx, float dy) => alive && dx * dx + dy * dy <= 40f * 40f;

	internal bool Locate(out float x, out float y)
	{
		x = y = 0;
		return _site != null && CraftScene.ReadNumber(_site, "x", out x) && CraftScene.ReadNumber(_site, "y", out y);
	}

	internal void Update(int now)
	{
		var session = _context.Session;
		if (!GameBindings.Playing || !session.SessionActive)
		{
			if (_scene != null)
			{
				Reset();
			}
			return;
		}
		if (!_context.GameState.TryGetRun(out var run) || run.RunId == 0)
		{
			return;
		}
		var visit = (run.RunId, run.LayerIndex, run.BiomeDepth, run.EndlessLoops);
		if (visit != _visit)
		{
			Reset();
			if (!_context.GameState.TryGetPlayerPosition(session.LocalSteamId, out _, out _)
				|| !CraftScene.TryGet(_context, out _scene))
			{
				return;
			}
			_visit = visit;
		}
		if (Select(run.BiomeDepth, false, 1) < 0 || run.IsTutorial)
		{
			return;
		}
		if (!session.IsHost)
		{
			if (_site == null && (!_requested.HasValue || unchecked((uint)(now - _requested.Value)) >= 750))
			{
				_requested = now;
				_context.Packets.SendToHost(Request, _scene!);
			}
			return;
		}
		if (!_context.WorldState.CanWrite)
		{
			return;
		}
		if (_site == null)
		{
			Enter(run);
		}
		if (_pod == null)
		{
			return;
		}
		if (_pod.heatState != _heat)
		{
			Save(_pod);
		}
		if (!_seen && Time.timeScale > 0 && Encounter(_pod.transform.position))
		{
			_seen = _context.WorldState.TrySet(Seen, ModValue.Boolean(true));
		}
	}

	private bool Encounter(Vector2 center)
	{
		var body = PlayerCamera.main.body;
		var delta = (Vector2)body.transform.position - center;
		if (InSight(body.alive, delta.x, delta.y))
		{
			return true;
		}
		foreach (var id in _context.Session.MemberSteamIds)
		{
			if (id != _context.Session.LocalSteamId && _context.GameState.TryGetPlayerPosition(id, out var x, out var y)
				&& InSight(true, x - center.x, y - center.y) && _context.GameState.TryGetPlayer(id, out var player)
				&& player.Vitals?.Alive == true)
			{
				return true;
			}
		}
		return false;
	}

	private string Visit => BuildingJournal.Prefix(_visit.Layer, _visit.Depth, _visit.Loop);

	private void Enter(IModRunState run)
	{
		var world = _context.WorldState;
		_seen = world.TryGet(Seen, out var flag) && flag != null && flag.TryGetBoolean(out var seen) && seen;
		if (world.TryGet(Site, out var saved) && saved != null && saved.TryGetField("visit", out var visit)
			&& visit.TryGetText(out var value) && value == Visit)
		{
			Restore(saved);
			return;
		}
		_site = ModValue.Boolean(false);
		if (_seen)
		{
			return;
		}

		var buildings = Object.FindObjectsOfType<BuildingEntity>();
		var choices = new List<LifepodController>();
		foreach (var pod in Object.FindObjectsOfType<LifepodController>())
		{
			if (Chest(buildings, pod.transform.position) != null)
			{
				choices.Add(pod);
			}
		}
		choices.Sort((first, second) =>
		{
			var a = first.transform.position;
			var b = second.transform.position;
			return a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
		});
		var index = Select(run.BiomeDepth, _seen, choices.Count);
		if (index < 0)
		{
			return;
		}
		var choice = choices[index];
		Vector2 center = choice.transform.position;
		if (!_mod.Tables.Spawn(center + new Vector2(0, -1.4f), 0, true))
		{
			return;
		}
		_pod = choice;
		Prepare(choice, buildings, 2);
		Save(choice);
		_context.EntitySpawn.TrySpawn("lime_note", center.x - 2.2f, center.y + 1.2f, 0);
		Fill("transparentsyringe", 2f, "blueblood", 150);
		Fill("quantitativeinjector", 2.5f, "highgradestimulant", 120);

		void Fill(string id, float offset, string liquid, int amount)
		{
			var vessel = Utils.Create(id, center + new Vector2(offset, 3f), 0);
			vessel.GetComponent<WaterContainerItem>().AddLiquid(liquid, amount);
		}
	}

	private void Save(LifepodController pod)
	{
		var pos = pod.transform.position;
		_heat = pod.heatState;
		_site = ModValue.Map(("visit", ModValue.Text(Visit)), ("x", ModValue.Number(pos.x)),
			("y", ModValue.Number(pos.y)), ("heat", ModValue.Integer(_heat)));
		_context.WorldState.TrySet(Site, _site);
	}

	private void Answer(IModPacketContext packet)
	{
		if (_scene != null && packet.Value == _scene && _site != null)
		{
			_context.Packets.SendToPeer(packet.SenderSteamId, Reply, ModValue.Map(("scene", _scene), ("site", _site)));
		}
	}

	private void Receive(IModPacketContext packet)
	{
		if (_site == null && _scene != null && packet.Value.TryGetField("scene", out var scene) && scene == _scene
			&& packet.Value.TryGetField("site", out var site))
		{
			Restore(site);
		}
	}

	private void Restore(ModValue site)
	{
		_site = site;
		if (!Locate(out var x, out var y) || !site.TryGetField("heat", out var heat)
			|| !heat.TryGetInteger(out var level) || level is < 0 or > 2)
		{
			return;
		}
		foreach (var pod in Object.FindObjectsOfType<LifepodController>())
		{
			if (((Vector2)pod.transform.position - new Vector2(x, y)).sqrMagnitude < 0.01f)
			{
				_pod = pod;
				_heat = (int)level;
				Prepare(pod, Object.FindObjectsOfType<BuildingEntity>(), _heat);
				break;
			}
		}
	}

	private static BuildingEntity? Chest(BuildingEntity[] buildings, Vector2 center)
	{
		BuildingEntity? closest = null;
		var limit = 100f;
		foreach (var building in buildings)
		{
			if (building == null || building.id != "lifepodchest")
			{
				continue;
			}
			var distance = ((Vector2)building.transform.position - center).sqrMagnitude;
			if (distance < limit)
			{
				limit = distance;
				closest = building;
			}
		}
		return closest;
	}

	private static void Prepare(LifepodController pod, BuildingEntity[] buildings, int heat)
	{
		Vector2 center = pod.transform.position;
		var chest = Chest(buildings, center);
		foreach (var building in buildings)
		{
			if (building != null && (building == chest || building.id is "LifePodLight" or "LoreNote"
				&& ((Vector2)building.transform.position - center).sqrMagnitude <= 400))
			{
				Object.Destroy(building.gameObject);
			}
		}
		pod.shower.activated = true;
		pod.disinfectSprite.color = pod.offColor;
		pod.heatState = heat;
		pod.heater.enabled = heat != 2;
		pod.heater.desiredTemp = heat == 0 ? 39f : 33f;
		pod.heatSprite.color = heat == 0 ? pod.hotColor : heat == 1 ? pod.coldColor : pod.baseColor;
		var key = heat == 0 ? "heaterhot" : heat == 1 ? "heatercold" : "heateroff";
		pod.heatButton.description = Locale.GetBuilding(pod.heatButton.id + "dsc").Replace("<>", Locale.GetOther(key));
	}
}
