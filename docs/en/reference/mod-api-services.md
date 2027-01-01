# Mod commands, UI and game-state services

[Documentation](../README.md) > [Reference](README.md) > Mod commands, UI and game-state services

---

Look up permissions, results and failure behavior for the services available to a running mod.

## Host commands

```csharp
context.Commands.Register(new ModCommand("heal", ctx =>
    $"healed {string.Join(" ", ctx.Arguments)} for {ctx.RequesterSteamId}",
    description: "Heal a member", isHostAction: true));
context.Commands.TryExecute("heal", new[] { "alice" }, result => { /* ... */ });
```

- **Host-authoritative execution**: the handler runs only on the host's copy of the mod. A host call
  completes synchronously (callback before return); a guest call sends `ModCommandRequest`
  (`NetMsg` 86), the host validates and executes its own copy, and answers with a directed
  `ModCommandResult` (`NetMsg` 87) that settles the guest's pending callback by request id.
- Framework checks before execution: request shape caps (name ≤64, ≤16 arguments, each ≤256
  characters, total ≤4 KiB), sender is a handshaken member, mod id/command registered, permission
  flags, per-guest request rate limit (4/s, burst 8). The mod's handler remains the semantic validator
  and can authorize per-guest behaviour from `ctx.RequesterSteamId`.
- Handler exceptions become `Success=false` results carrying the exception message; output is capped at
  32 KiB (error 4 KiB). Pending guest callbacks are settled with a failure when the session ends or the
  framework shuts down; the deadline below settles the rest earlier.
- **Request deadline and a bounded pending map**: a guest request is settled by the result frame, by
  the requester's deadline (`ModCommandPolicy.CommandRequestTimeoutMs`, 10 s, swept once per frame), or
  by the session-end/shutdown failure. The deadline is the answer to every silent loss: a request the
  host dropped (rate limit, shape caps, not a handshaken member) and one whose result was lost both
  fail the caller with `Success=false` and a `timed out` error instead of hanging until the session
  ends. The host never answers an over-burst frame — answering would let a flooding peer drive the
  host's outbound past the token bucket that bounds one member — so a dropped frame and a lost result
  reach the caller as one observable reason. Per mod, at most `ModCommandPolicy.MaxPendingRequests`
  (32) requests may be outstanding; a call over the cap is refused at the sender (`false`, no callback,
  the same contract as the other sender-side refusals).
- Guest-side result callbacks are directed to the requester only. A result for an unknown request id
  (a request that already timed out, or one this copy never sent) is dropped with a log, and a failure
  result names its request id and command name.

## Mod UI

```csharp
context.Ui.Register("status", "My Mod Status", window =>
{
    window.Label($"session active: {context.Session.SessionActive}");
    if (window.Button("ping"))
    {
        context.Network.Broadcast(ModValue.Text("ping"));
    }
    var text = window.TextField(_lastText);
    _lastText = text; // the mod owns persistent UI state
});
context.Ui.Unregister("status");
```

- **Scope**: `IModUi` is a per-mod, local-only UI registry. Register an id, title and draw callback in
  `Bind`. CUO invokes the callback while its surface is visible. Unity types stay inside CUO.
- **No permission**: a UI window cannot touch network, session or game-authoritative state by itself,
  so every network mode may use it. Shared UI state still flows through `IModNetwork` /
  `IModCommands`; the window only projects that state locally.
- **Floating window**: `Register` passes `IModUiWindow` with `Label`, `Button` (true on click),
  `TextField` (returns the edited text) and `Separator`.
- **Online tab (experimental)**. `RegisterOnlineTab`, `ToggleOnlineTab`, `Preview`, `PreviewButton` and `ScrollPage` support a [dedicated task page](../how-to/add-a-ui-panel.md).
- **Native section (experimental)**: `context.Ui.RegisterLayout(id, title, draw)` adds a section to the
  [Mods page](../how-to/add-a-ui-panel.md), which appears on demand.
  `IModUiLayout` offers `Row`, `Label`, `Button`, `TextField`, `Toggle`, `Dropdown` and `Slider`.
  Supply unique control ids per section and retain changes in the mod's input handlers.
- **Rules**: an empty id/title or a null draw callback is refused; a duplicate id within the same mod
  is refused across both kinds. `WindowIds`, `IsRegistered` and `Unregister` cover both.
- **Failure isolation**: a draw callback that throws shows an inline error in the window and is logged
  by the plugin; it never breaks the UI frame.
- **No wire change**: local presentation only.

## Mod configuration

Register settings once in `Bind` through `context.Configuration` (experimental).
Keep the returned `IModSetting<T>`. Read `Value` where the setting takes effect.
Use `CanEdit` to decide whether to offer an action. `TrySet(value)` returns false
for invalid input, a read-only rule, an unloaded mod or a failed write.
Pass `DefaultValue` to reset an entry.

For a rebindable action, call `context.Configuration.Keybind("Inspect", "K", () => "Inspect item")`
in `Bind`. Keep the experimental `IModKeybind` handle. In `Update` use `Pressed` for
a single action or `Held` for continuous use. Show `KeyName` in hints. Use Unity
key names. The game's Input tab shows the mod name and your label. Changing
or resetting the binding updates `[Input]` in that mod's BepInEx file. Text entry,
rebinding and loss of focus interrupt a hold. A fresh press resumes it.

| Scope | File section | Who controls the value |
|---|---|---|
| `ModSettingScope.Local` (default) | `[General]` | Each player. The value stays on that installation. |
| `ModSettingScope.Rule` | `[Rules]` | The host. Members see the declared default until the first announcement, then the session value. |

Hosts publish a complete set on join and on changes. Members keep their own
hosting defaults on disk and use them again after leaving. Unknown optional
mods are skipped. A missing rule loses its session override. An invalid value
for a known rule rejects the update as a whole. Rule templates include mod
rules under `[Mod.<id>]`. Only mods in `HostOnly`, `Synchronized`,
`Authoritative` or `RequiresAllPlayers` mode can register rules.

- Each mod gets its [own BepInEx file](configuration.md). A standalone
  BepInEx plugin that already owns entries can pass its existing `Config` to
  `IModConfigurationFile<ConfigFile>.UseFile` on `context.Configuration`
  before the first registration. Use the same section, key and type.
  Only this optional bridge needs a reference to `BepInEx.Configuration`.
- Use 1–96 ASCII letters, digits, underscores, hyphens or dots for ids and
  keys. Avoid leading, trailing or consecutive dots. Keys in a scope must
  be unique even when compared without case. The session supports 96 mod
  rules, each with up to 512 characters in its serialized value.
- `Toggle` stores a boolean. `Slider` uses a finite float and inclusive
  bounds. `Dropdown` stores a stable option key. `Text` takes a positive
  length limit. Strings must fit on one line without control characters
  or surrounding whitespace. Supply labels and optional hover help as
  functions so a language change updates the next draw.
- `Custom<T>` accepts a predicate and a layout callback for `bool`, `int`,
  `float` or `string`. Pass a localized `valueLabel` for a custom rule so guests
  see its meaning instead of an encoded value. A failing editor is isolated. See the
  [editor example](../how-to/add-a-ui-panel.md) for the write path.

## Read game state

```csharp
if (context.GameState.CanRead)
{
    if (context.GameState.TryGetPlayer(steamId, out var player))
    {
        var hp = player.Vitals?.BrainHealth;
        var items = player.Inventory?.Items;
    }

    if (context.GameState.TryGetItem(itemId, out var item))
    {
        var where = item.Location;   // World, Carried, Contained, Applied or Terminal
        var limb = item.LimbIndex;   // the limb, when the location is Applied
    }
}
```

- **Scope**: a read-only projection of the latest framework-held state, from the sources the built-in
  Online UI already draws on — the 1 Hz character stream for a player, and the framework's own item
  facts for an item read by id. The deterministic kernel supplies the run baseline.
- **Permission**: reading requires `ModPermission.ReadGameState`. `CanRead` reflects whether this mod
  copy declared the flag. Every read checks it and logs a denial before returning false.
- **Exposed shape**: `IModPlayerState` carries `SteamId`, `InWorld`, `Vitals` (`BrainHealth`, `Hunger`,
  `Thirst`, `Stamina`, `Energy`, `Temperature`, `Alive`, `Conscious`) and `Inventory` (a recursive
  `IModInventoryEntry` tree: instance id, item id, slot/wear index, condition, favourite flag,
  container contents). A missing half is null until its snapshot arrives.
- **Run and layer**. `TryGetRun(out run)` returns the current committed baseline on this client. It gives the run ID, zero-based layer index, biome depth, tutorial state and the completed endless-reset count (`EndlessLoops`). A drill pod can advance the depth by two and the layer index by one. Older baselines without a loop count read zero. The call returns false until a baseline is available. This API is `Experimental`.
- **An item by id**: `TryGetItem(instanceId, out item)` answers "what is this item, and where is it
  now" for an id the mod already holds, wherever that item has moved since — including somewhere no
  inventory projection reaches. `IModItemState` carries the instance id, the item id, `Location`, the
  condition and the item's own favourite flag, plus the facts its location uses: `OwnerSteamId` and
  `LimbIndex` for an [applied item](glossary.md), `OwnerSteamId` for a carried or contained one, `X`/`Y`
  for a world item, and `ParentItemId` whenever the item belongs to a container — a contained item is
  inside it, and a world item can sit in one too, so a non-zero parent is not the same fact as being
  contained. Every other member carries its neutral value — `0`, or `-1` for the limb — so `Location` is
  what tells a caller which of them mean something.
- **Live read, immutable snapshot**: each call returns the latest cached facts at that moment; the
  returned objects are copies and can be held safely. A remote leaving the world or the session ending
  clears the player cache.
- **Not in this slice**: the local player's own character state is not exposed here; it is available
  through the native API's read-only local-player projection. Block and entity tables are not exposed,
  and the only world fact the by-id read carries is a known item's position.
- **No wire change**: this surface only projects data that already arrives.

### What an item's id means across a transform

**An instance id names one item for its whole life, and is never issued again.** Where that item is can
change any number of times, and the id goes with it:

| What happens to the item | What the id does |
|---|---|
| picked up, dropped, worn, moved into a container, handed to another player | unchanged; `Location` says where it went |
| applied to a limb as a splint, a carcass splint or a tourniquet | unchanged; `Location` is `Applied` on that player's limb, and the item is **not** an inventory entry — the player does not carry it |
| taken back off that limb | unchanged; `Location` is `Carried` by whoever took it off |
| consumed, destroyed, cooked or crafted away | `Location` becomes `Terminal`, and the id is finished |

- **Only those three definitions keep the id across a transform** — the items `splint`, `carcasssplint`
  and `tourniquet` — because the game decides it: they are the components the game turns back into an
  item.
- **The other limb tools do not turn the item into anything.** No component holds it and no path turns it
  back into an item, so it never becomes applied: it stays where it is and only its condition is spent —
  the ice pack, the bandage, the analgesic gauze and the suture all behave this way. "Not form-preserving"
  is the absence of a path back, not the item's death.
- **Cooking and crafting are the transforms that really end the source row**, and what comes out gets a
  **new** id: the raw steak's id is not the cooked steak's, and nothing links the two.
- **`Terminal` is not "unknown".** The row stays readable so that "that id ended" and "that id never
  existed" stay apart: `TryGetItem` answers `true` for the first and `false` for the second. Because an
  id is never re-issued, a terminal id can never be mistaken for a later item.
- **`0` is not an item, and a `false` means "this client holds no such fact".** `0` is the "not yet
  allocated" value `IModInventoryEntry.InstanceId` reports before the framework has stamped one, so
  `TryGetItem(0, …)` is `false`. A guest that has not yet received the join checkpoint holds no item
  facts at all, so every id answers `false` until it does — which is a second reason a `false` is never
  the same answer as `Terminal`.
- **An applied item's condition is the framework's record of it**, kept in step with the limb component
  the game decays, so it can trail what is on screen by at most a step. What taking it off hands over is
  the component itself, untouched by that lag.

## Spawn and placement

| Surface | Permission | Preconditions and replication |
|---|---|---|
| `IModEntitySpawn` (`context.EntitySpawn`) | `SpawnEntity` | Creates a runtime world entity by the game's prefab id (`BuildingEntity.id`, the same id `Utils.Create` accepts) — `CanSpawn` and `TrySpawn(prefabId, worldX, worldY, rotation)` are the whole public surface. Requires an active session and the local player in-world. The adapter creates the local `BuildingEntity` through `Utils.Create` and the normal `BuildingEntity.Start` report path sends the existing `EntitySpawned` message, so every side creates the same prefab at the same position and rotation with the same creation-time data handling (geyser liquid type, keypad code, crystal tint). Vanilla prefabs and custom building definitions registered as static content are supported; it is a spawn/replication surface, not a generic component- or state-injection mechanism. |
| `IModItemSpawn` (`context.ItemSpawn`) | `SpawnEntity` | Creates one world-item prefab by the game's item id or a custom id registered through `ModContentKind.Item` — `CanSpawn` and `TrySpawn(itemId, worldX, worldY, rotation)`. The adapter creates the local `Item` through `Utils.Create` and the normal `Item.Start` report path sends the existing `ItemSpawned` channel. Vanilla and custom item prefabs are supported; mod state still belongs in `IModState` or explicit `IModNetwork`/`IModCommands` coordination. |
| `IModTilePlacement` (`context.TilePlacement`) | `SpawnEntity` | Places one custom terrain tile at integer block coordinates, addressed by the stable content id registered as `ModContentKind.Tile` — `CanPlace` and `TryPlaceBlock(tileId, blockX, blockY)` are the surface; the adapter resolves it to the deterministic custom block index and calls the vanilla `WorldGeneration.SetBlock` path, which the CUO `BlockPlaced` relay already monitors (guest → host report plus host arbitration/broadcast). Requires an active in-world session and the target block to be air; it writes one block cell — not a structure and not a worldgen distribution. Vanilla block indices are not addressable. |
| `IModStructurePlacement` (`context.StructurePlacement`) | `SpawnEntity` | Places one static structure at integer block coordinates (`originX`, `originY` is the bottom-left block) by its `ModContentKind.Structure` id — `CanPlace` and `TryPlaceStructure(structureId, originX, originY)` are the surface; every non-air cell resolves to a vanilla block index or a custom tile content id and goes through the same `SetBlock` path. The adapter preflights the whole structure before the first write — every non-air cell must be inside the current world and on air — so a failed request never leaves a partial structure. This runtime surface does not apply worldgen distribution or spawn counts: automatic placement is a separate generation-time seam. |
| `IModLiquidPlacement` (`context.LiquidPlacement`) | `SpawnEntity` | Places one custom world-liquid cell (`TryPlaceLiquid`) or starts a flood fill (`TryFloodFill`) by its `ModContentKind.LiquidTile` id, through the vanilla `FluidManager.SetLiquid` / `StartFill` path. `CanPlace` reports the declared flag and every call enforces it again. Requires an active in-world session: `TryPlaceLiquid` needs an in-world air cell and `TryFloodFill` an in-world seed cell (a non-positive `maxFill` uses the definition's authored `MaxFloodFill` cap), and the adapter refuses an unknown or unmapped liquid tile before any write. CUO's fluid grid is host-authoritative, so this surface writes only on the host/solo copy — a guest call is refused with a log and guest-initiated placement belongs in a host-authoritative `IModCommands` call. Vanilla fluid bytes and asset-backed visual modes are not addressable, and automatic worldgen distribution remains a separate generation-time seam. |

Every surface here reuses the flag named in the table: `CanSpawn` and `CanPlace` report whether this mod
copy declared it, and every call enforces it again (false with a log otherwise). The policy already
refuses those flags on `ClientOnly`/`Cosmetic`, so only state-bearing mods may spawn or place.

Invalid prefab ids, non-finite positions, an out-of-world session, a missing permission or an adapter
rejection (unknown or non-`BuildingEntity` prefab) return false and are logged; a non-entity prefab
created by the adapter is destroyed, never left as a local-only ghost. No new `NetMsg` is used by any
of these surfaces.

### Explosions in a shared world

`context.Explosions` requires `AuthorEffects`, `SpawnEntity` and an active world
in `Synchronized`, `Authoritative` or `RequiresAllPlayers` mode. The host validates
the trigger and calls `TryDetonate(blast)` once. On success, send a live event with
a unique ID and the agreed damage profile through the mod's host-only packet route.
Each guest calls `TryReplay(blast)` once for that event. This plays the sound and
visuals and affects the local body. The host's terrain and building changes follow
CUO's usual channels. Neither method sends packets. Keep expired blasts out of
join snapshots and saves.

`ModExplosion` uses world coordinates and the game's default damage values. Supply
finite numbers, a positive radius up to 100, velocity from 0 to 1,000, probabilities
from 0 to 1 and damage and bleeding amounts from 0 to 100,000. The minimum bleeding
amount cannot exceed the maximum. Invalid inputs and calls on the wrong peer return
`false`.

### Treating a bleeding limb

During an item or liquid callback, use `SetVital` or `AddVital` on the
patient's `IModEffectLimb` with `ModLimbVital.Bleed`. CUO reports the amount
actually stopped on the local body. The host accounts for each reduction
once and continues to simulate clotting. A raw write to the game's
`bleedAmount` field bypasses that report.

For a timed procedure outside a callback, run
`context.Treatments.TryReduceBleeding(limb.GetInstanceID(), 0.8f)` on the
patient's game thread to stop 80% of the current bleeding. The experimental
service needs `AuthorEffects`, a shared mod and an active world. Use the live
Limb component on this client's own body. Never transmit its instance ID.
The method returns false for an invalid fraction (the range is greater than
zero through one), a missing or severed limb, a remote copy or no bleeding.
Use one method per dose. Do not repeat care when replaying an event.

## Native operations

```csharp
if (context.NativeApi.CanAccess)
{
    // The registered operation set (Game Adapter-curated, not arbitrary reflection):
    // the probe answers whether this adapter build provides an operation at all.
    if (context.NativeApi.CanInvoke(ModNativeApiOperations.LocalPlayerState))
    {
        // ... and every operation is reached through its own typed projection.
        if (context.NativeApi.TryGetLocalPlayerState(out var local))
        {
            var x = local.X;
            var y = local.Y;
            var hp = local.BrainHealth;
        }
    }
}
```

The Game Adapter registers read-only operations by name. Each method on
`IModNativeApi` checks both `ModPermission.AccessNativeApi` and registration.
`CanAccess` checks the permission. Use `CanInvoke` to check both before relying
on an operation. A denied read returns false and logs the missing permission.

- `local.player.state` (`ModNativeApiOperations.LocalPlayerState`) returns the
  local body's position, vitals, consciousness and alive and conscious flags
  through `IModNativeLocalPlayerState`.
- `player.body.owner` (`ModNativeApiOperations.PlayerBodyOwner`) identifies the
  member represented by an active local or remote body. On the game thread,
  call `TryGetPlayerBodyOwner(body.GetInstanceID(), out var playerId)` with the
  **Body component's** instance ID. Negative IDs are valid. The temporary
  display copy in the medical panel resolves to the patient while the panel
  has focus. Other inactive, missing or unowned bodies return false and zero,
  as does any query outside play.
  The instance ID belongs to the current scene on this client. Never persist
  or transmit it. Use the result for presentation. Verify the sender of any
  network request independently.

Results may be scalar IDs, typed snapshots or [values](mod-api-network.md#values).
Unity objects and game types stay outside the API. To add an operation, define
its typed method, implement it in the runtime and Game Adapter, declare a
constant in `ModNativeApiOperations` and register it through `IsRegistered`.
Update `docs/contracts/abstractions-api-baseline.txt`. A write operation needs
a concrete use case, an authority model and a synchronization design.

## Console completion

`IArgumentCompleter` returns a list of `CommandCompletion` candidates for a single parameter. By default, Tab cycles
through that list. Set `ResetCycle = true` (experimental) on a candidate that opens a new set of choices, such as a
compound key. The next query uses the inserted prefix as `ICompletionContext.Partial`. See
[Write console commands](../how-to/write-console-commands.md) for a worked example.

## Resource completion

`IModResourceCompletion` (`context.ResourceCompletion`) lets a mod register its own completion stages
for the console's resource-location argument (`CommandArgumentKind.ResourceLocation`). It is the
console's completion extension point promoted to the mod surface: a stage receives a
`ResourceLocationEntry` (canonical id, content kind and the owning source's display name) and answers
exactly one question — does this entry match this prefix?

```csharp
[CuoMod("cuo.pinyinsearch", "Pinyin Search", "0.1.0", NetworkMode = NetworkMode.ClientOnly,
    NativeBinding = "PlayerCamera.RefreshRecipeList")]
public sealed class PinyinSearchMod : ICuoMod
{
    public void Bind(IModContext context) =>
        context.ResourceCompletion.TryRegisterMatchStage("pinyin", new PinyinSearchStage());

    public void Initialize() { } public void Start() { } public void Update() { }
    public void Stop() { } public void Dispose() { }
}

internal sealed class PinyinSearchStage : IResourceLocationMatchStage
{
    public bool Matches(ResourceLocationEntry entry, string prefix) =>
        entry.DisplayName.Length > 0 && PinyinMatcher.Contains(entry.DisplayName, prefix);
}
```

- **Match order** follows the canonical ID first, then prefixes of the ID, path and display name.
  Substrings in paths and display names come next, followed by mod stages in registration order.
  For example, both `jam` and `example:jam` find `example:chipjammer`. The latter restricts every
  stage to the `example` namespace.
  Only the visible rows are limited. Players can scroll or use the arrow keys to reach
  every match. Accepting a suggestion inserts the canonical ID.
- **Per-mod and local**: the stage table belongs to the registering mod (the same id in two mods is two
  registrations), lives in the local process and is never sent anywhere — the console completes on the
  client the player is typing on, so a stage never needs to exist on the host.
- **No permission flag**: a stage can only widen what the local player's own console offers, so
  registration is open to every mod. `ModPermission` gates the surfaces that change shared or other
  players' state, not this one.
- **Lifetime and query snapshot**: the table lives as long as the process (a mod is discovered once per
  process, like its content registrations) and `TryUnregisterMatchStage` is the only way a stage leaves
  it. A completion query ranks the stages that were registered when it started, so a stage that
  registers or unregisters while it is being asked changes the next query, not the running one. (A
  stage that calls back into the catalog's own query from inside `Matches` is the mod's own recursion —
  the catalog promises nothing there.)
- **Rails**: a mod may hold at most 8 stages. A null stage, a blank id, an id longer than 128 characters,
  a duplicate id and the cap all return `false` and are logged (`[ContentId]`);
  `TryUnregisterMatchStage` only ever removes the calling mod's own stage.
- **Failure isolation**: the catalog contains a stage that throws — that entry counts as "no match",
  the remaining stages still run, and the failure is logged at debug, because this path runs per
  keystroke per entry. A mod's exception never breaks the console.
- **Stability**: `IModResourceCompletion`, `IResourceLocationMatchStage` and `ResourceLocationEntry` are
  `Experimental` (see [The modification policy](modification-policy.md)); the shipped pinyin search mod is the
  first consumer and the worked example
  (`src/CasualtiesUnknownOnline.PinyinSearch.Core/PinyinSearchMod.cs`).

## Related reading

- [The mod API contract](mod-api.md)
- [The modification policy](modification-policy.md)
- [Glossary](glossary.md)
- [Read game state](../how-to/read-game-state.md)
- [Write console commands](../how-to/write-console-commands.md)

---

[Documentation](../README.md) > [Reference](README.md) > Mod commands, UI and game-state services
