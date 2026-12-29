using CasualtiesUnknownOnline.Abstractions;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCraft;

internal sealed class PoweredEquipment : MonoBehaviour
{
	private Item _item = null!;
	private RebootTimer _timer;
	private float _nextReport;

	private void Awake()
	{
		_item = GetComponent<Item>();
		if (_item.id == "antigravcoil")
		{
			// The coil only needs the weight and loading hooks.
			enabled = false;
		}
	}

	private void OnDisable() => _timer = default;

	private void Update()
	{
		var mod = GameBindings.Active;
		if (mod == null)
		{
			return;
		}

		switch (_item.id)
		{
			case "rechargebelt":
				UpdateBelt(mod);
				break;
			case "mindrebootdevice":
				UpdateReboot(mod);
				break;
			case "largegravbag":
				_item.container.encumberanceMult = Powered(_item) ? 0f : 1f;
				CheckBag(mod);
				break;
		}
	}

	private void CheckBag(CasualtiesCraftMod mod)
	{
		var id = _item.GetComponent<IModItemIdentity>()?.Id ?? 0;
		if (id == 0)
		{
			return;
		}
		if (mod.Blasts.Spent(id))
		{
			Destroy(gameObject);
			return;
		}
		if (!EquipmentRules.UnstableBag(_item.battery != null && _item.battery.hasBattery, _item.condition)
			|| Time.time < _nextReport || !CanSimulate(mod.Context))
		{
			return;
		}
		var pos = transform.position;
		if (mod.Context.Session.IsHost)
		{
			if (mod.Blasts.Publish(BlastSession.Bag, pos.x, pos.y, id))
			{
				Destroy(gameObject);
			}
		}
		else
		{
			// The owner's condition report may arrive after the first request.
			_nextReport = Time.time + 0.5f;
			mod.Blasts.RequestHost(BlastSession.Bag, pos.x, pos.y, id);
		}
	}

	private bool CanSimulate(IModContext context)
	{
		if (WorldGeneration.world == null || !WorldGeneration.world.worldExists || WorldGeneration.world.generatingWorld)
		{
			return false;
		}

		var parent = transform.parent;
		while (parent != null && parent.TryGetComponent<Container>(out _))
		{
			parent = parent.parent;
		}
		var owner = parent == null ? null : parent.TryGetComponent<Limb>(out var limb) ? limb.body
			: parent.TryGetComponent<InventorySlot>(out var slot) ? slot.body : parent.GetComponentInParent<Body>();
		if (owner != null && (PlayerCamera.main == null || owner != PlayerCamera.main.body))
		{
			return false;
		}

		var id = _item.GetComponent<IModItemIdentity>()?.Id ?? 0;
		if (id == 0 || !context.GameState.TryGetItem(id, out var state) || state.ItemId != _item.id)
		{
			return false;
		}
		var session = context.Session;
		return EquipmentRules.CanSimulate(session.IsHost, state.Location, state.OwnerSteamId, session.LocalSteamId, owner != null);
	}

	private void UpdateBelt(CasualtiesCraftMod mod)
	{
		var container = _item.container;
		var show = mod.ShowBelt.Value;
		var changed = container.itemsVisible != show;
		container.itemsVisible = show;
		var seconds = Time.deltaTime;
		var charge = _item.condition > 0f && seconds > 0f && transform.childCount > 0 && CanSimulate(mod.Context);
		if (!changed && !charge)
		{
			return;
		}

		for (var i = 0; i < transform.childCount; i++)
		{
			if (!transform.GetChild(i).TryGetComponent<Item>(out var child))
			{
				continue;
			}
			if (changed)
			{
				var sprite = child.GetComponent<SpriteRenderer>();
				sprite.enabled = show;
				if (show)
				{
					sprite.sortingOrder = GetComponent<SpriteRenderer>().sortingOrder;
					child.transform.localEulerAngles = new Vector3(0f, 0f, 180f);
				}
				Container.UpdateItemLight(child.gameObject, !show);
			}
			if (charge && _item.condition > 0f && child.condition < 1f)
			{
				var capacity = child.Stats is BatteryInfo cell ? cell.maxCharge :
					child.battery != null && child.battery.hasBattery ? child.battery.maxCharge : 0f;
				EquipmentRules.Charge(ref _item.condition, ref child.condition, capacity, seconds);
			}
		}
	}

	private void UpdateReboot(CasualtiesCraftMod mod)
	{
		if (!Powered(_item) || transform.parent == null || !transform.parent.TryGetComponent<Limb>(out var limb)
			|| limb.body == null || !limb.body.alive || !CanSimulate(mod.Context))
		{
			_timer = default;
			return;
		}
		var body = limb.body;
		if (!_timer.Tick(body.GetInstanceID(), !body.conscious, Time.deltaTime))
		{
			return;
		}

		Sound.Play("zap", transform.position);
		body.consciousness = 80f;
		limb.pain = Mathf.Min(limb.pain + 50f, 80f);
		limb.muscleHealth = Mathf.Max(limb.muscleHealth - 10f, 20f);
		body.adrenaline = 50f;
		body.shock = 0f;
		body.sleeping = false;
		body.Stand();
		_item.battery.DrainCharge(0.05f);
		_item.condition = Mathf.Max(0f, _item.condition);
	}

	private static bool Powered(Item item) => item.battery != null && item.battery.hasBattery
		&& item.battery.maxCharge > 0f && item.condition > 0f;

	private static bool Coil(Item item) => item.id == "antigravcoil" && item.TryGetComponent<PoweredEquipment>(out _);

	[HarmonyPatch(typeof(Item), nameof(Item.totalWeight), MethodType.Getter)]
	private static class CoilWeight
	{
		private static void Postfix(Item __instance, ref float __result)
		{
			if (Coil(__instance) && Powered(__instance))
			{
				__result = -5f;
			}
		}
	}

	[HarmonyPatch(typeof(Container), nameof(Container.LoadItem))]
	private static class LoadCoil
	{
		private static bool Prefix(Item item)
		{
			// Native nesting protection only checks for positive weight.
			if (item.container != null && item.container.GetActualItemCount() > 0 && item.container.GetHoldingWeight() <= 0f)
			{
				PlayerCamera.main.DoAlert(Locale.GetOther("alertcontainerstacking"), false);
				return false;
			}
			return true;
		}

		private static void Postfix(Container __instance, Item item)
		{
			if (item.transform.parent != __instance.transform || !Coil(item))
			{
				return;
			}
			// Restore coils before the items that depend on their weight allowance.
			var next = 0;
			for (var i = 0; i < __instance.transform.childCount; i++)
			{
				var child = __instance.transform.GetChild(i);
				if (child.TryGetComponent<Item>(out var candidate) && Coil(candidate))
				{
					child.SetSiblingIndex(next++);
				}
			}
		}
	}
}
