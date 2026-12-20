// recipe: encounter-stage
// args: prefab=s x=n y=n
// serves: stage one native hazard on the host only. EntitySpawnSync creates the peer's copy.
// returns: ok, name, x, y, error
((System.Func<string>)(() => {
    var name = {{s:prefab}};
    if (name != "turret" && name != "ceilingturret" && name != "soundcannon" && name != "beartrap") {
        return "{\"ok\":false,\"error\":\"unknown-hazard\"}";
    }
    var prefab = UnityEngine.Resources.Load<UnityEngine.GameObject>(name);
    if (!prefab) { return "{\"ok\":false,\"error\":\"no-prefab\"}"; }
    var point = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
    var entity = UnityEngine.Object.Instantiate(prefab, point, UnityEngine.Quaternion.identity);
    var ceiling = entity.GetComponent<CeilingTurret>();
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, entity.name, point.x, point.y,
        alwaysSee = ceiling && ceiling.alwaysSee,
        openLight = ceiling && HarmonyLib.Traverse.Create(ceiling).Field("openLight").GetValue<UnityEngine.Object>() != null });
}))()
