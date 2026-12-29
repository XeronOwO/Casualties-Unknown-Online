using UnityEngine;

namespace CasualtiesCraft;

internal sealed class WallCharge : MonoBehaviour
{
	private BuildingEntity _building = null!;
	private ChargeFuse _fuse;
	private bool _live;
	private bool _reported;

	private void Awake()
	{
		_building = GetComponent<BuildingEntity>();
		var use = gameObject.AddComponent<UsableObject>();
		use.didLangString = true;
		use.toggleString = GameBindings.Active!.Translate("building", "plasticexplosive_use");
	}

	private void Start()
	{
		if (GameBindings.Active?.Game is { } game)
		{
			game.Charges.Add(this);
			GameBindings.Active.Buildings.Track(_building);
		}
	}

	private static bool Playing() => WorldGeneration.world != null && WorldGeneration.world.worldExists
		&& !WorldGeneration.world.generatingWorld && PlayerCamera.main != null && PlayerCamera.main.body != null;

	private void Update()
	{
		if (!Playing() || GameBindings.Active is not { } mod)
		{
			return;
		}
		_live = true;
		if (mod.Context.Session.IsHost && _fuse.Tick(Time.deltaTime))
		{
			gameObject.layer = 0;
			_building.health = 0f;
			mod.Blasts.Publish(BlastSession.Charge, transform.position.x, transform.position.y);
		}
	}

	private void OnDestroy()
	{
		var mod = GameBindings.Active;
		mod?.Game?.Charges.Remove(this);
		mod?.Buildings.Forget(_building);
		if (_live && mod != null && mod.Context.Session.IsHost && _building != null
			&& _building.health < 0.5f && Playing() && _fuse.Finish())
		{
			gameObject.layer = 0;
			mod.Blasts.Publish(BlastSession.Charge, transform.position.x, transform.position.y);
		}
	}

	private void OnCollisionEnter2D(Collision2D collision)
	{
		var hit = collision.collider.attachedRigidbody;
		if (_reported || _fuse.Armed || _fuse.Finished || hit == null || hit.bodyType != RigidbodyType2D.Dynamic
			|| !Playing() || GameBindings.Active is not { } mod)
		{
			return;
		}

		var point = transform.position;
		var localDistance = Vector2.Distance(point, PlayerCamera.main.body.transform.position);
		if (!mod.Context.Session.IsHost)
		{
			if (localDistance <= 5f)
			{
				_reported = mod.Blasts.RequestHost(BlastSession.Arm, point.x, point.y);
			}
			return;
		}
		if (localDistance < 50f)
		{
			Apply(BlastSession.Arm);
			return;
		}
		foreach (var member in mod.Context.Session.MemberSteamIds)
		{
			if (CraftScene.Nearby(mod.Context, member, point.x, point.y, 50f))
			{
				Apply(BlastSession.Arm);
				return;
			}
		}
	}

	public void OnUse()
	{
		if (!Playing() || GameBindings.Active is not { } mod || _fuse.Finished)
		{
			return;
		}
		var body = PlayerCamera.main.body;
		if (body.skills.INT < 10 || !body.HoldingItem(body.handSlot) || body.GetItem(body.handSlot).id != "wrench")
		{
			return;
		}
		if (mod.Context.Session.IsHost)
		{
			Apply(BlastSession.Remove);
		}
		else
		{
			mod.Blasts.RequestHost(BlastSession.Remove, transform.position.x, transform.position.y);
		}
	}

	internal void Apply(string action)
	{
		var mod = GameBindings.Active;
		if (mod == null || _building.health < 0.5f)
		{
			return;
		}
		if (action == BlastSession.Arm)
		{
			if (!_fuse.Press())
			{
				return;
			}
			Sound.Play("mine", transform.position);
		}
		else if (_fuse.Finish())
		{
			gameObject.layer = 0;
			_building.health = 0f;
		}
		else
		{
			return;
		}
		if (mod.Context.Session.IsHost)
		{
			mod.Blasts.Publish(action, transform.position.x, transform.position.y);
		}
	}
}
