# Native opening settings and command overlay scale

## Artifact and scope

Release `0.1.0+71f16e2f26c66b5974f77386034af5f4f8360342`, 41 DLLs plus the install note, ZIP SHA-256 `1D923102640C9FF03BE99C3531E76129F0C5B48D34D9C0549EEB90433D159808`. Each DLL was matched to the ZIP on both sandbox copies before launch. The fixtures used retail 1.0.2 with disposable Unity identities and native achievement writes disabled in the copies. The acceptance DLL and evaluator were installed separately in those copies, not present in the player ZIP. The original game process was separate and the physical installation was not deployed to or used for these checks.

## What the two clients showed

| Check | Observation |
|---|---|
| Native opening | The host's config still contained `[Session] RunPreset = paradise`. The acceptance driver selected Desolate and changed the actual Endless toggle before Start. Both clients entered and independently read `endless=True`, `baselootdensity=0.4`, `basetrapdensity=1.5`, `ambientlight=0`, `timelimit=60`, `startingsupplies=0`, and `temperatureoffset=-15`. No world settings were set by the probe after Start. 32.1 s wall; host 2 warnings, member 6, zero errors. |
| Command overlay | Windowed viewport readings were 2560 × 1600 and 1920 × 1080. The code's 1280 × 720 reference gives respective scale factors 2.0 and 1.5. The two captured frames showed the bottom-centered history, input and visible suggestions at the corresponding sizes. The overlay accepted the first `/he` suggestion on each side (`/heal` on host, `/help` on member). The driver invoked the overlay's normal open and completion actions; this does not establish OS mouse hit-testing, IME behavior or exclusive fullscreen. |
| Normal console | In the existing world, `console-completion` accepted `/help` and refused an unknown name without throwing. The automated registry regression separately verifies that the removed trader fixture verb is unknown on both roles even when cheat verbs are granted. |
| Network fixture | After explicitly closing the fixture's command overlays, `net-conditions` passed: each side read 150 ms and 20% unreliable loss, the reliable death-count update arrived, both stayed in world, and both read the profile cleared at the end. 75.9 s wall; zero logged errors. An earlier attempt with a command overlay left open stopped at the member's menu/session reset, before the case applied shaping. |

The first opening attempt stopped at the native tutorial gate on the newly isolated guest (`didbasiccourse=0`); the successful opening test used `didbasiccourse=1` only in that guest fixture. This was not a bypass in the player package.

## Shipping boundary reviewed

Reviewed the package file list and the production start patch, BepInEx bindings, command registration and localization, patch installer and IP-direct send path. Normal play no longer has the preset override, the trader-report fixture command, installer fault injection, or persistent knobs for simulated delay/loss. The network model still ships as an internal in-process test seam; the separately installed driver attaches it, while ordinary sends do not create it. Save isolation and timing instrumentation remain distinct from gameplay setting overrides. The audit covers these entry points, not every shipped behavior.

Release build passed; 6,939 behavior tests and 843 normative gates passed. The solution whitespace check passed. Whole-solution style verification reported unrelated existing style diagnostics. Steam, a third client, and a full live sweep were not run for this artifact.
