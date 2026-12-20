// recipe: trader-corpse
// args: mode=s x=n y=n
// serves: distinguish a protected living trader from a corpse the native unarmed attack can break.
// returns: ok, found, x, y, health, before, cantHit, indestructible, animal, colliders, death, usable, stock, fresh
((System.Func<string>)(() => {
    var mode = {{s:mode}};
    var body = PlayerCamera.main.body;
    var at = mode == "nearest" ? (UnityEngine.Vector2)body.transform.position : new UnityEngine.Vector2((float){{n:x}}, (float){{n:y}});
    TraderScript trader = null;
    var best = mode == "nearest" ? float.MaxValue : 1f;
    foreach (var candidate in UnityEngine.Object.FindObjectsOfType<TraderScript>()) {
        var distance = UnityEngine.Vector2.Distance(candidate.transform.position, at);
        if (distance < best) {
            trader = candidate;
            best = distance;
        }
    }
    var fresh = UnityEngine.Object.FindObjectsOfType<FreshItemDrop>().Length;
    if (!trader) { return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found = false, fresh }); }
    var pos = trader.transform.position;
    var build = trader.GetComponent<BuildingEntity>();
    var before = build.health;
    var colliders = new System.Collections.Generic.List<object>();
    var aim = trader.torso.position;
    foreach (var c in trader.GetComponentsInChildren<UnityEngine.Collider2D>()) {
        var center = c.bounds.center;
        colliders.Add(new { c.name, c.enabled, c.isTrigger, center.x, center.y, layer = c.gameObject.layer });
        if (c.enabled && c.GetComponent<BuildingEntity>() == build) { aim = center; }
    }
    if (mode == "weaken" && before > 200f) { build.health = 15f; }
    if (mode == "swing") {
        body.targetLookPos = aim;
        HarmonyLib.AccessTools.Method(typeof(Body), "DoUnarmedAttack").Invoke(body, null);
    }
    var death = HarmonyLib.Traverse.Create(trader).Field("didDeathMoodDebuff").GetValue<bool>();
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found = true, pos.x, pos.y, before, build.health,
        build.cantHit, build.indestructible, build.animal, trader.hostile, colliders, death, usable = trader.GetComponent<UsableObject>() != null,
        stock = trader.items == null ? -1 : trader.items.Count, fresh, distance = UnityEngine.Vector2.Distance(body.transform.position, aim) });
}))()
