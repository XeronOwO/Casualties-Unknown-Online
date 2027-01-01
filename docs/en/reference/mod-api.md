# The mod API contract

[Documentation](../README.md) > [Reference](README.md) > The mod API contract

---

**After this page** you can look up what a mod may declare, what CUO enforces, which surfaces exist and
what each one promises. This is the contract a mod author codes against; the reasoning behind it is in
[The life of a mod](../internals/mod-loading-lifecycle.md) and
[Permissions and what they enforce](../internals/permissions-and-security.md). Read
[Your first mod](../start/your-first-mod.md) first if you have not built one.

## What a mod may reference

Reference `CasualtiesUnknownOnline.Abstractions.dll` for CUO's public services. The plugin shell
also needs BepInEx and Unity to load. A mod that calls private game code declares its
[native binding](glossary.md). A [patch](glossary.md) that targets CUO internals by name depends
on the particular build. See [the modification policy](modification-policy.md) for the tiers,
compatibility promises and diagnostics.

## How a mod is loaded

BepInEx loads each plugin and calls its `Awake`. CUO waits until the first
update so all declarations are available. It reads the local startup choices,
resolves dependencies among the enabled entries, then calls `Bind`, `Initialize`
and `Start` in order. It calls `Update` each frame and shuts down in reverse order.

Keep a CUO mod's BepInEx shell empty. A disabled entry must remain inert even
though BepInEx has loaded the assembly. Install patches, commands and other
features only in the selected entry. For a dual-mode mod such as Pinyin Search,
use a soft dependency to detect CUO. The standalone path can install patches
when CUO is absent. With CUO present, let the mod entry activate them.

Two traps the layout has to respect:

- **The double-instance trap.** BepInEx instantiates the shell (the `BaseUnityPlugin`), CUO
  instantiates the `[CuoMod]` class. A single type playing both roles yields two instances with
  independent state, so the shell and the mod class are always separate types;
  `src/CasualtiesUnknownOnline.ModExample/` is the canonical layout.
- **Build the shell with its loader dependencies.** The repository example references the
  `BepInEx.Core` package. The generated starter uses the installed `BepInEx.dll` when you set
  `GameDir`. Both also reference the Unity types required by `BaseUnityPlugin`.

## The manifest

`[CuoMod]` is the single manifest source: id, display name, version, `NetworkMode`, `Permissions`,
`Dependencies`, description, `Namespace` and `NativeBinding`.

```csharp
[CuoMod("com.example.mymod", "My Mod", "1.0.0", NetworkMode = NetworkMode.Synchronized,
        Permissions = ModPermission.SendNetworkMessage | ModPermission.RegisterCommand,
        Dependencies = new[] { "com.example.dependency" }, Description = "...")]
public sealed class MyMod : ICuoMod   // ICuoService lifecycle + Bind
{
    public void Bind(IModContext context) { ... }   // once, before Initialize
    // ICuoService: Initialize / Start / Update / Stop / Dispose
}
```

**`NetworkMode`** defaults to `Unspecified` and is rejected at discovery. Other rejection causes:
a duplicated id, an abstract or non-public type, a missing public parameterless constructor, a
non-SemVer version, unknown permission bits, host/state permissions on `ClientOnly`/`Cosmetic`, and
malformed or unsatisfiable dependencies (missing target, self, duplicate, cycle — a transitive failure
propagates to the dependent). A declared `Namespace` adds three more: an invalid grammar, the reserved
built-in namespace `casualties_unknown`, or a namespace another loaded mod already declared. One rejected mod never
blocks the scan: per-mod fail-closed.

**`Permissions`** are never implicit — the default is `ModPermission.None`. The ten declared flags
and their live enforcement points:

| Flag | What it gates |
|---|---|
| `SendNetworkMessage` | `IModNetwork` send **and** receive |
| `RegisterCommand` | host command registration (`IModCommands`) |
| `RegisterLocalCommand` | registers a slash command on this machine (`IModConsoleCommands`); `ClientOnly` and `Cosmetic` mods may register one too. `HostRelayed` requires a matching registration on the host. |
| `ExecuteHostAction` | additionally gates `ModCommand.IsHostAction` |
| `WriteGameState` | host-persistent writes to `IModState` and the active world's experimental `IModWorldState` / item data |
| `RegisterContent` | mod content registration (`IModContent`) |
| `ReadGameState` | the read-only game-state projection (`IModGameState`) |
| `SpawnEntity` | world entity spawn (`IModEntitySpawn`), world item spawn (`IModItemSpawn`), and the tile/block, structure and liquid placement surfaces (`IModTilePlacement`, `IModStructurePlacement`, `IModLiquidPlacement`) |
| `AccessNativeApi` | the curated native/game-private operation registry (`IModNativeApi`) |
| `AuthorEffects` | the mod-authored effect and item-action faces (`IModLiquidEffects`, `IModItemActions`): writing a LIVE player's body, limb or item through the named operations of `IModEffectBody` / `IModEffectLimb` / `IModEffectItem` |

**`Dependencies`** are mod ids loaded before the dependent. **`NativeBinding`** names the game's own
code a mod binds — the declared Tier 2 of [The modification policy](modification-policy.md). It is a
declared FACT, not a permission and not a rejection cause: `ModPermission` is what CUO enforces, and
CUO enforces nothing here, so an undeclared binding is undetectable and the declaration is opt-in
honesty whose only force is another peer's parity policy. Discovery normalizes a blank value (empty or
whitespace-only) to "no declaration" and reports it in the `[Mods] discovered …` line, so a host's log
answers "which mod binds the game's own code" without reading any mod's source. It buys visibility,
never stability: what it names belongs to the game, and a game update may break it with no CUO
decision. The declaration also rides the handshake (each `ModInfoMsg` carries it), where the host's
`NativeBindingParity` rule judges it per mod id — see [Handshake consistency](mod-api-network.md#handshake-consistency).

## Lifecycle and the context

`ICuoMod : ICuoService` — the standard lifecycle driven by the framework's pump on the Unity main
thread, every stage exception-isolated. `IModContext` is what `Bind` receives:

| Member | Semantics |
|---|---|
| `Session` | Each read captures the current room. Keep one snapshot for a callback, then read again for the next callback. `MemberSteamIds` lists peers and `LocalSteamId` identifies this client. Check `SessionActive` before `IsHost` because a disconnected host can still own the Steam lobby. |
| `Logger` | mod-scoped logger; its lines carry the mod id (`[Mod:<id>]`). |
| `Network` | the mod message channel (the [anonymous tunnel](glossary.md) form). |
| `Packets` | [declared packets](glossary.md): a mod-owned message id with its own policy and chain (**experimental**). |
| `Commands` | host-authoritative commands. |
| `ConsoleCommands` | [Slash commands](../how-to/write-console-commands.md) use `ConsoleCommandDefinition` for names, aliases, syntax, completion, permission and scope. `Local` runs here. `HostRelayed` runs on the host's copy of the same mod and returns a directed reply. `ICommandInvocation.LocalSteamId` identifies the executing peer and `RequesterSteamId` the caller. `ResolvePlayers(selector)` requires `ReadGameState` and returns player IDs relative to the caller. Use `PlayerName(id)` to label each result. For a host-relayed cheat, pair `AwaitPlayer` with `ConfirmPlayerResult` on the recipient so success follows application. |
| `Localisation` | `RegisterCatalog(language, json)` accepts flat tables under the mod's namespace and preserves built-in entries. `Format(key, args)` renders local UI text in the reader's language, falling back to English and then the key. |
| `State` | host-persistent per-mod state. |
| `WorldState` | experimental per-Mod values saved with the active CUO world; item values use existing CUO item ids. |
| `Data` | runtime scope-declared per-mod data. |
| `StatusRuntime` | runtime per-player/per-limb mod status values. |
| `MoodleRuntime` | local per-status moodle-presentation resolvers. |
| `BuildingRuntime` | per-mod building prefab/instance hooks. |
| `Configuration` | [Persistent settings and host rules](mod-api-services.md#mod-configuration) for this mod, including custom editors (experimental). |
| `Ui` | local floating windows and [native settings sections](../how-to/add-a-ui-panel.md) (`RegisterLayout`, experimental). |
| `Content` | mod content registration. |
| `LiquidEffects` | mod-authored effect functions for the liquid content this mod registered (**experimental**). |
| `ContentOwners` | framework-wide content-ownership lookup. |
| `ResourceCompletion` | per-mod resource-completion stages. |
| `GameState` | read-only projection: player state, and any item by its [instance id](glossary.md). |
| `EntitySpawn` / `ItemSpawn` | world entity spawn / world item spawn. |
| `TilePlacement` / `StructurePlacement` / `LiquidPlacement` | world tile-block / multi-block structure / liquid-tile placement. |
| `NativeApi` | curated native/game-private operation registry. |
| `SessionActivated` | the first member handshake completed. **Host side: never** — read the snapshot. |
| `PlayerJoined` / `PlayerLeft` | a member's handshake completed / a member was removed (host side). Not the in-world entity join. Each member exactly once, including yourself. |
| `SessionEnded` | the session tore down. A guest's `PlayerLeft` for the host is not fired on host exit — only `SessionEnded`. |

## Find an API contract

For a side-by-side inventory of supported work and open gaps, see the [Mod API capability map](mod-api-capabilities.md).

- [Mod networking and session compatibility](mod-api-network.md)
- [Mod commands, UI and game-state services](mod-api-services.md)
- [Mod content registration](mod-api-content.md)
- [Mod-authored gameplay behavior](mod-api-behavior.md)
- [Mod state, data and status](mod-api-data.md)

## The layout of a mod

```text
BepInEx/plugins/MyMod/MyMod.dll        <- BepInEx loads this (the shell)
```

The shell (`[BepInPlugin]` plus an empty `BaseUnityPlugin`), the `[CuoMod]` class and the manifest
metadata travel in ONE assembly. Copy the example: `src/CasualtiesUnknownOnline.ModExample/` registers
`echo`/`whoami` commands and remains the two-process verification target.

## Versioning discipline

- The wire version is whatever `ProtocolVersion.Current` declares
  (`src/CasualtiesUnknownOnline.Runtime/Protocol/ProtocolVersion.cs`). That constant's own comment
  carries the policy and the retired pre-release wire-change log — this page deliberately names no
  number, and a gate fails a live governance document that restates the value.
- How the number moves is decision 241, and it is not "every wire change": before the first official
  release the constant is a FROZEN baseline (`UnreleasedBaseline`) that no wire change moves, so a
  pre-release wire change ships with its commit and its ticket; from that release each behavioral wire
  change bumps it in the same change. A mod that adds wire behaviour follows the same schedule, and a
  mod surface that adds no wire change never touches it. A declared packet is a mod's own message on the
  existing mod frame, so declaring one adds no CUO wire KIND of its own, and the packet's own version is
  the mod's version, compared at the handshake like every other mod behaviour. The frame itself is CUO's:
  when the framework adds a member to it — as it did for the packet id — that is a CUO wire change like any
  other and is recorded the same way.
- Mod versions are strict SemVer strings, validated at discovery and compared by precedence for
  state-bearing modes.
- The 64 KiB cap is a policy constant (`ModChannel.MaxPayloadBytes`); raising it is a protocol-adjacent
  decision, not a wire format change.

## How you know it works

Every mod behaviour above is covered by pure-managed tests over the production stack
(`tests/.../Mods/`): discovery and dependency ordering, permission policy, SemVer, lifecycle, message
routing and the permission/rate gates, the declared-packet policy matrix and its failure story
(`ModPacketsTests`, `ModPacketsFailureTests`, `ModPacketsRailsTests`), host commands, mod-state saves, the local mod UI, content
registration and the content catalog, runtime mod data and status, the building runtime hooks, read game state, entity/item spawn,
tile placement, the native API and its GameAdapter contract, the handshake matrix, the rate limiter,
direction rows and wire round-trips.

Green tests are not a session. The example mod doubles as the two-process verification target: deploy
it to both machines and join — the logs show `[Mods] discovered …`, the handshake admitting the pair,
the guest → host command results and the echo round-trip. Two real clients are judged by the agent's
acceptance run ([Agent acceptance workflow](../../acceptance/workflow.md)).

## Related reading

- [The life of a mod](../internals/mod-loading-lifecycle.md) — the load order, the pump and the failure isolation
- [Permissions and what they enforce](../internals/permissions-and-security.md) — what a declaration buys, and what CUO refuses to defend
- [Your first mod](../start/your-first-mod.md) — the smallest working mod, built step by step
- [Send a message to the other players](../how-to/send-a-network-message.md) — the network surface in use
- [Register content](../how-to/register-content.md) — the content seam in use
- [Glossary](glossary.md) — permission, network mode, native binding, content id, schema version

---

[Documentation](../README.md) > [Reference](README.md) > The mod API contract
