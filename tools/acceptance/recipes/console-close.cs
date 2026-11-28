// recipe: console-close
// args: none
// returns: ok, wasActive
//
// Closes the game's console if a previous row left it open. The console's own `active` flag gates the camera's
// aim: `PlayerCamera.HandleInput` returns before it writes `targetLookPos` while the console is active
// (`reversing/release-1.0.2/Assembly-CSharp/PlayerCamera.cs:979-985`), so a row that aims with it open reads
// `lookX 0` however far it moves the pointer (measured 2026-11-29, full-70: `consoleActive:true` in all three
// tries of `world-fingerprint-after-mutation`, `lookX` 0 in each). This is the game's own field, not a patch.
//
// ONE LINE ON PURPOSE: the client's evaluator takes one top-level expression.
((System.Func<string>)(() => {
	var instance = ConsoleScript.instance;
	if (instance == null) { return "{\"ok\":false,\"error\":\"no-console\"}"; }
	var wasActive = instance.active;
	instance.active = false;
	return "{\"ok\":true,\"wasActive\":" + (wasActive ? "true" : "false") + "}";
}))()
