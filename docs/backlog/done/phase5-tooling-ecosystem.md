# Mod developer tools and diagnostics

- Status: Done
- Priority: Medium
- Category: Mod API / tooling

## Design

Use the custody rules in `docs/design/model/item-custody.md` as a sample mod's test contract and the
authority rules in `docs/design/model/authority-and-judgement.md` for tests of host-only operations.

The [starter](../../en/start/your-first-mod.md) and [Chinese guide](../../zh/start/your-first-mod.md)
use ModTool. It loads trusted assemblies through the production registry and command service with
an in-process lobby. Only the generated plugin build needs the game's managed references. The API
reference uses the reviewed public contract. Installation scanning uses metadata and leaves all files in place.

## Verification

`tools/test-mod-tool.ps1 -GameDir <install>` passed with a fresh project outside the checkout.
The starter built both ways. The host refused a command outside a session and distinguished the
current holder of a nested item, a dropped pack and an unknown item. The API page included the item
query. The JSON report identified invalid SemVer, a missing dependency and a content class without a
contract. The ZIP contained one matching DLL. A renamed copy prevented a second package. Native
bindings, distribution, installation and dedicated hosting are outside the offline runner.
