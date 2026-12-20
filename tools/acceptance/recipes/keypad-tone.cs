// recipe: keypad-tone
// args: mode=s x=n y=n
// serves: open the native airdrop keypad and pass one selected UI hit through its normal cast handler.
// returns: ok, x, y, active, length, error
((System.Func<string>)(() => {
    var mode = {{s:mode}};
    var at = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
    var game = MinigameBase.main;
    if (mode == "open") {
        if (game.currentMinigame != null) { return "{\"ok\":false,\"error\":\"busy\"}"; }
        foreach (var crate in UnityEngine.Object.FindObjectsOfType<Openable>()) {
            if (!crate.isKeypad || UnityEngine.Vector2.Distance(at, crate.transform.position) > 0.25f) { continue; }
            crate.OnUse();
            break;
        }
    }
    var pad = game.currentMinigame as KeypadMinigame;
    if (pad == null || !pad.toDestroy) { return "{\"ok\":false,\"error\":\"no-keypad\"}"; }
    var pos = pad.toDestroy.transform.position;
    if (mode == "close") {
        game.EndMinigame();
    } else if (mode != "open" && mode != "read") {
        UnityEngine.GameObject button = null;
        if (mode == "clear") {
            button = HarmonyLib.Traverse.Create(pad).Field("clearButton").GetValue<UnityEngine.GameObject>();
        } else {
            foreach (var key in pad.inputButtons) {
                var label = key.transform.GetChild(0).GetComponent("TextMeshProUGUI");
                if (label && HarmonyLib.Traverse.Create(label).Property("text").GetValue<string>() == mode) { button = key; break; }
            }
        }
        if (!button) { return "{\"ok\":false,\"error\":\"missing-button\"}"; }
        var cast = new UnityEngine.EventSystems.RaycastResult { gameObject = button };
        pad.CheckCasts(new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> { cast });
    }
    return System.Text.Json.JsonSerializer.Serialize(new { ok = true, pos.x, pos.y, active = game.currentMinigame == pad,
        length = pad.current == null ? -1 : pad.current.Length });
}))()
