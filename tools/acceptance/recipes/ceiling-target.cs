// recipe: ceiling-target
// args: mode=s x=n y=n
// serves: prime a stock ceiling turret on the host, then pass the selected player's moving body below its muzzle.
// returns: ok, mode, x, y, error
((System.Func<string>)(() => {
    var mode = {{s:mode}};
    var at = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
    if (mode == "find") {
        var ground = UnityEngine.LayerMask.GetMask("Ground");
        var size = new UnityEngine.Vector2(3f, 14f);
        var best = float.MaxValue;
        var slot = UnityEngine.Vector2.zero;
        for (var dx = -24; dx <= 24; dx += 2) {
            for (var dy = -42; dy <= 42; dy += 2) {
                var test = at + new UnityEngine.Vector2(dx, dy);
                var hit = UnityEngine.Physics2D.Raycast(test, UnityEngine.Vector2.down, 20f, ground);
                if (!hit.collider || hit.distance < 13f) { continue; }
                var center = hit.point + UnityEngine.Vector2.up * 7.3f;
                var distance = UnityEngine.Vector2.Distance(at, center);
                if (distance >= best || UnityEngine.Physics2D.OverlapBox(center, size, 0f, ground)) { continue; }
                best = distance;
                slot = hit.point + UnityEngine.Vector2.up * 10f;
            }
        }
        return System.Text.Json.JsonSerializer.Serialize(new { ok = best < float.MaxValue, mode, slot.x, slot.y });
    }
    if (mode == "prime") {
        foreach (var t in UnityEngine.Object.FindObjectsOfType<CeilingTurret>()) {
            if (UnityEngine.Vector2.Distance(t.transform.position, at) > 0.25f) { continue; }
            // Skip the first 0.7 s of tracking. The stock movement and visibility tests must still pass.
            HarmonyLib.Traverse.Create(t).Field("timeSawMovement").SetValue(0.701f);
            return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode, at.x, at.y });
        }
        return "{\"ok\":false,\"error\":\"no-turret\"}";
    }
    if (mode != "move") { return "{\"ok\":false,\"error\":\"unknown-mode\"}"; }
    var b = PlayerCamera.main.body;
    var pos = at + UnityEngine.Vector2.down * 5f;
    b.transform.position = new UnityEngine.Vector3(pos.x, pos.y, b.transform.position.z);
    b.rb.position = pos;
    b.rb.velocity = UnityEngine.Vector2.down * 19f;
    UnityEngine.Physics2D.SyncTransforms();
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode, pos.x, pos.y });
}))()
