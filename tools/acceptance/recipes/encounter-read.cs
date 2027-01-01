// recipe: encounter-read
// args: x=n y=n
// serves: locate native hazards and read the nearest instance of each kind, without changing their state.
// returns: ok, bodyX, bodyY, hearingLoss, internalBleeding, traps, countdowns
((System.Func<string>)(() => {
    var at = new UnityEngine.Vector2((float){{n:x}}, (float){{n:y}});
    var body = PlayerCamera.main.body;
    var traps = new System.Collections.Generic.List<object>();
    foreach (var type in new[] { typeof(SoundCannon), typeof(TurretScript), typeof(CeilingTurret), typeof(BearTrap), typeof(Openable) }) {
        UnityEngine.Component nearest = null;
        float distance = float.MaxValue;
        var count = 0;
        foreach (var o in UnityEngine.Object.FindObjectsOfType(type)) {
            var c = o as UnityEngine.Component;
            if (!c || (c is Openable && !((Openable)c).isKeypad)) { continue; }
            count++;
            var d = UnityEngine.Vector2.Distance(at, c.transform.position);
            if (d < distance) { nearest = c; distance = d; }
        }
        if (!nearest) { continue; }
        var pos = nearest.transform.position;
        var fields = HarmonyLib.Traverse.Create(nearest);
        var turret = nearest as TurretScript;
        var cannon = nearest as SoundCannon;
        var ceiling = nearest as CeilingTurret;
        var muzzle = turret ? turret.barrel.position : ceiling ? ceiling.lowerGun.position : pos;
        var sr = nearest.GetComponent<UnityEngine.SpriteRenderer>();
        var ray = new System.Collections.Generic.List<object>();
        if (turret) {
            var mask = UnityEngine.LayerMask.GetMask("Ground", "Body", "Limb");
            foreach (var hit in UnityEngine.Physics2D.RaycastAll(muzzle, turret.transform.right * turret.transform.localScale.x, 200f, mask)) {
                if (hit.transform == turret.transform) { continue; }
                ray.Add(new { hit.transform.name, hit.distance, layer = hit.transform.gameObject.layer });
                if (hit.transform.gameObject.layer == 6 || ray.Count >= 4) { break; }
            }
        }
        traps.Add(new { kind = type.Name, count, nearest.name, pos.x, pos.y, visible = sr != null && sr.isVisible,
            ray, body.temperature, bodyMin = body.col.bounds.min.y, bodyMax = body.col.bounds.max.y,
            targeting = ceiling ? fields.Field("timeSawMovement").GetValue<float>() : 0f,
            enabled = ((UnityEngine.Behaviour)nearest).enabled,
            alwaysSee = ceiling && ceiling.alwaysSee,
            wall = ceiling && System.Linq.Enumerable.Any(
                UnityEngine.Physics2D.LinecastAll(pos, body.transform.position, UnityEngine.LayerMask.GetMask("Ground")),
                h => h.transform != ceiling.transform),
            sinceShot = ceiling ? fields.Field("timeSinceShot").GetValue<float>() : 0f,
            distance = UnityEngine.Vector2.Distance(pos, body.transform.position), muzzleX = muzzle.x, muzzleY = muzzle.y,
            direction = nearest.transform.localScale.x, beep = turret && turret.didBeep,
            shot = turret && fields.Field("didShoot").GetValue<bool>(),
            charging = cannon && fields.Field("charging").GetValue<bool>(),
            clear = cannon && (bool)HarmonyLib.AccessTools.Method(typeof(SoundCannon), "CanSeePos")
                .Invoke(cannon, new object[] { (UnityEngine.Vector2)body.transform.position }),
            spent = cannon && fields.Field("spent").GetValue<bool>(),
            activated = nearest is BearTrap && fields.Field("activated").GetValue<bool>() });
    }
    // Look at the sources independently so an orphan is visible even after the last turret is gone.
    var countdowns = new System.Collections.Generic.List<object>();
    foreach (var source in UnityEngine.Object.FindObjectsOfType<UnityEngine.AudioSource>()) {
        if (!source.clip || source.clip.name != "turretcount") { continue; }
        var owner = source.transform.parent;
        var point = source.transform.position;
        countdowns.Add(new { point.x, point.y, source.isPlaying, source.spatialBlend,
            sourceId = source.GetInstanceID(), attached = owner && owner.GetComponent<TurretScript>() != null });
    }
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, bodyX = body.transform.position.x,
        bodyY = body.transform.position.y, body.hearingLoss, body.internalBleeding, traps, countdowns });
}))()
