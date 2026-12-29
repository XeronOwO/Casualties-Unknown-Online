using System;
using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCraft;

internal sealed partial class ArrowFlight : MonoBehaviour
{
	private Item _item = null!;
	private Rigidbody2D _rigid = null!;
	private ArcherySession.Shot _shot;
	private ulong _id;
	private float _age;
	private bool _pinned;
	private (Vector2 Block, int At)? _wall;
	private bool _spent;
	private Vector2 _incoming;
	private static readonly int Targets = LayerMask.GetMask("Body", "Limb", "Descriptor", "Ground");

	internal bool Launching { get; set; }

	private void Awake()
	{
		_item = GetComponent<Item>();
		_rigid = GetComponent<Rigidbody2D>();
	}

	private void OnTransformParentChanged()
	{
		if (transform.parent == null || _rigid == null)
		{
			return;
		}
		if (_pinned)
		{
			GameBindings.Active?.Pins.Release(_id);
			Unstick();
		}
		ForgetFlight();
		_id = 0;
		_incoming = Vector2.zero;
		_age = 0f;
	}

	private static bool Playing() => WorldGeneration.world != null && WorldGeneration.world.worldExists
		&& !WorldGeneration.world.generatingWorld;

	private void FixedUpdate()
	{
		if (transform.parent != null || _spent || !_rigid.simulated || !Playing() || GameBindings.Active is not { } mod)
		{
			return;
		}
		var host = mod.Context.Session.IsHost;
		if (_id == 0)
		{
			_id = GetComponent<IModItemIdentity>()?.Id ?? 0;
			if (_id == 0)
			{
				return;
			}
			if (host)
			{
				mod.Pins.Restore(_id);
			}
		}
		if (mod.Pins.TryGet(_id, out var pin))
		{
			_wall = null;
			if (host && WorldGeneration.world.GetBlock(new Vector2(pin.SupportX, pin.SupportY)) == 0)
			{
				mod.Pins.Release(_id);
				Unstick();
				return;
			}
			Stick(pin);
			return;
		}
		if (_wall is { } pending)
		{
			if (!host && WorldGeneration.world.GetBlock(pending.Block) != 0
				&& unchecked((uint)(Environment.TickCount - pending.At)) <= 2 * ArrowPassage.Window)
			{
				return;
			}
			_wall = null;
			_rigid.bodyType = RigidbodyType2D.Dynamic;
		}
		if (_pinned)
		{
			Unstick();
		}
		if (_shot.Owner == 0 && _age < 3f)
		{
			_shot = mod.Bows.Take(_id);
		}
		_age += Time.fixedDeltaTime;
		if (!host || Resolve(mod) || _obstacle != null || _rigid.bodyType != RigidbodyType2D.Dynamic)
		{
			return;
		}
		var speed = _rigid.velocity.magnitude;
		if (speed <= Archery.StrikeSpeed)
		{
			_traced = null;
			if (_path is { Empty: true })
			{
				mod.Bows.End(_id, _path);
				_path = null;
			}
			return;
		}
		_incoming = _rigid.velocity.normalized;
		_rigid.MoveRotation(Vector2.SignedAngle(Vector2.right, _rigid.velocity) - 90f);
		if (_age > Archery.Grace)
		{
			Trace(mod, speed);
		}
	}

	private void Trace(CasualtiesCraftMod mod, float speed)
	{
		var velocity = _rigid.velocity;
		var half = velocity * (Time.fixedDeltaTime * 0.5f);
		var start = _traced ?? _rigid.position - half;
		var end = _rigid.position + half;
		foreach (var hit in Physics2D.LinecastAll(start, end, Targets))
		{
			if (hit.collider.TryGetComponent<BuildingEntity>(out var building) && !building.cantHit)
			{
				Track(mod, start, hit.point, velocity);
				Obstacle(mod, () => Strike(mod, building, hit.point, speed));
				return;
			}
			if (hit.collider.gameObject.layer == LayerMask.NameToLayer("Ground"))
			{
				Track(mod, start, hit.point, velocity);
				return;
			}
			var victim = mod.Context.Session.LocalSteamId;
			if (mod.Bows.Allowed(_shot, victim) && TryLocalContact(hit, out var body, out var limb))
			{
				Track(mod, start, hit.point, velocity);
				var motion = body.rb.velocity;
				var relative = Archery.RelativeSpeed(velocity.x, velocity.y, motion.x, motion.y);
				var patient = body.GetInstanceID();
				Obstacle(mod, () => Consume(mod, victim, hit.point, Damage(relative), patient, limb));
				return;
			}
		}
		Track(mod, start, end, velocity);
	}

	private float Damage(float speed) =>
		Archery.Damage(_shot.Power > 0f ? _shot.Power : 10f, speed, _item.condition);

	private void Strike(CasualtiesCraftMod mod, BuildingEntity building, Vector2 point, float speed)
	{
		if (building == null)
		{
			ForgetFlight();
			return;
		}
		var damage = Damage(speed);
		building.health -= damage;
		if (building.animal)
		{
			building.gameObject.SendMessage("AnimalHit", damage);
		}
		Consume(mod, 0, point, damage);
	}

	private void Consume(CasualtiesCraftMod mod, ulong victim, Vector2 point, float damage, int patient = 0, int limb = -1)
	{
		_spent = true;
		mod.Bows.Impact(_id, _shot, victim, patient, limb, point.x, point.y, _incoming.x, _incoming.y, damage);
		ForgetFlight();
		// The native zero-condition path owns the particles and the one terminal item report.
		_item.SetCondition(0f);
	}

	private void OnCollisionEnter2D(Collision2D collision)
	{
		if (_spent || _pinned || _id == 0 || !Playing() || transform.parent != null || collision.contactCount == 0
			|| GameBindings.Active is not { } mod || _rigid.bodyType != RigidbodyType2D.Dynamic)
		{
			return;
		}
		var speed = collision.relativeVelocity.magnitude;
		if (speed <= Archery.StrikeSpeed)
		{
			return;
		}
		var contact = collision.GetContact(0);
		var block = contact.point - contact.normal * 0.5f;
		if (!mod.Context.Session.IsHost)
		{
			// A predicted impact can precede both the contact window and the host's reply.
			// Hold the visible impact without creating a pin, writing wear or damaging the cell.
			if (_shot.Owner != 0 && WorldGeneration.world.GetBlock(block) != 0)
			{
				_wall = (block, Environment.TickCount);
				StopAtContact();
			}
			return;
		}
		if (_traced is { } start && Vector2.Dot(contact.point - start, _incoming) > 0f)
		{
			Track(mod, start, contact.point, _incoming * speed);
		}
		if (WorldGeneration.world.GetBlock(block) == 0)
		{
			if (collision.gameObject.TryGetComponent<SpiderHandler>(out var spider)
				&& spider.TryGetComponent<BuildingEntity>(out var building))
			{
				Obstacle(mod, () => Strike(mod, building, contact.point, speed));
			}
			return;
		}
		Obstacle(mod, () => HitWall(mod, contact, block, speed));
	}

	private void HitWall(CasualtiesCraftMod mod, ContactPoint2D contact, Vector2 block, float speed)
	{
		var damage = Damage(speed);
		ForgetFlight();
		if (WorldGeneration.world.GetBlock(block) == 0)
		{
			return;
		}
		WorldGeneration.world.DamageBlock(block, damage * 0.5f, hitSound: false);
		_item.SetCondition(Archery.AfterWall(_item.condition, damage));
		if (_item.condition <= 0f)
		{
			_spent = true;
			if (Item.GlobalItems.ContainsKey(_item.id + "_broken"))
			{
				Utils.Create(_item.id + "_broken", transform.position, transform.eulerAngles.z);
			}
			return;
		}
		if (WorldGeneration.world.GetBlock(block) == 0)
		{
			return;
		}
		// The collision solver may already have spun the body. Keep the incoming
		// angle when the tip reaches this cell, otherwise align to the surface.
		var direction = _incoming;
		var world = WorldGeneration.world;
		if (Vector2.Dot(direction, contact.normal) >= -0.1f
			|| world.WorldToBlockPos(contact.point + direction * 0.5f) != world.WorldToBlockPos(block))
		{
			direction = -contact.normal;
		}
		var point = contact.point - direction * 0.5f;
		var angle = Vector2.SignedAngle(Vector2.up, direction);
		var pin = new ArrowPins.Pin(point.x, point.y, angle, block.x, block.y, _item.condition);
		mod.Pins.Set(_id, pin);
		Stick(pin);
	}

	private void StopAtContact()
	{
		if (_rigid.bodyType != RigidbodyType2D.Static)
		{
			_rigid.velocity = Vector2.zero;
			_rigid.angularVelocity = 0f;
			_rigid.bodyType = RigidbodyType2D.Static;
		}
	}

	private void Stick(ArrowPins.Pin pin)
	{
		_pinned = true;
		StopAtContact();
		// A static Rigidbody2D does not push its pose back into the visible
		// transform. A guest may still be drawing the final moving sample.
		var position = new Vector2(pin.X, pin.Y);
		if ((Vector2)transform.position != position || Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.z, pin.Angle)) > 0.001f)
		{
			transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, pin.Angle));
		}
		if (_rigid.position != position || Mathf.Abs(Mathf.DeltaAngle(_rigid.rotation, pin.Angle)) > 0.001f)
		{
			_rigid.position = position;
			_rigid.rotation = pin.Angle;
		}
		_item.condition = pin.Condition;
	}

	private void Unstick()
	{
		_pinned = false;
		_rigid.bodyType = RigidbodyType2D.Dynamic;
		_rigid.velocity = Vector2.zero;
		_rigid.angularVelocity = 0f;
		_shot = default;
		_incoming = Vector2.zero;
	}

	[HarmonyPatch(typeof(Container), nameof(Container.LoadItem))]
	private static class Quiver
	{
		private static void Postfix(Container __instance, Item item)
		{
			if (GameBindings.Active == null || item == null || item.transform.parent != __instance.transform
				|| !__instance.TryGetComponent<Item>(out var gear) || gear.id != "quiver")
			{
				return;
			}
			var sprite = item.GetComponent<SpriteRenderer>();
			sprite.enabled = Archery.Shaft(item.id);
			if (sprite.enabled)
			{
				item.transform.localPosition = new Vector2(-0.7f, 0.7f);
				item.transform.localEulerAngles = new Vector3(0f, 0f, -195f);
				sprite.sortingOrder = gear.GetComponent<SpriteRenderer>().sortingOrder - 1;
			}
		}
	}
}
