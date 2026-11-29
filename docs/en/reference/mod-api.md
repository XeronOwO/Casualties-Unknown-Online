# The mod API contract

[Documentation](../README.md) > [Reference](README.md) > The mod API contract

---

**After this page** you can look up what a mod may declare, what CUO enforces, which surfaces exist and
what each one promises. This is the contract a mod author codes against; the reasoning behind it is in
[The life of a mod](../internals/mod-loading-lifecycle.md) and
[Permissions and what they enforce](../internals/permissions-and-security.md). Read
[Your first mod](../start/your-first-mod.md) first if you have not built one.

## What a mod may reference

`CUO.Abstractions` is the only assembly a mod references, and that is a statement about the contract,
not a fence around what a mod may do: patching CUO's own implementation by name is allowed and carries
no promise, and a mod that needs the game's own code binds it through the declared
[native binding](glossary.md) tier. Which surface is a promise, which is only an implementation, what a
mod may patch and what diagnostics an author can expect are
[The modification policy](modification-policy.md); its tiers section is the one to read.

## How a mod is loaded

BepInEx 5 loads plugins one by one, load-then-`Awake`, in a single loop. Two rules follow:

1. **Discovery runs on the framework's first update frame**, not in its `Awake` — a scan in `Awake`
   would miss every plugin loaded after it. `ModService` scans `AppDomain.GetAssemblies()` once, finds
   every `[CuoMod]`-declared `ICuoMod` type, validates it, orders the accepted set topologically by
   dependencies and binds it. The discovery frame runs `Bind` → `Initialize` → `Start` → `Update`;
   `Update` runs every frame after that, and `Stop`/`Dispose` run in reverse load order.
2. **A mod's BepInEx shell `Awake` stays empty** — it may run before or after the CUO plugin's `Awake`
   and must not touch any CUO API.

Two traps the layout has to respect:

- **The double-instance trap.** BepInEx instantiates the shell (the `BaseUnityPlugin`), CUO
  instantiates the `[CuoMod]` class. A single type playing both roles yields two instances with
  independent state, so the shell and the mod class are always separate types;
  `src/CasualtiesUnknownOnline.ModExample/` is the canonical layout.
- **The BepInEx reference reconciliation.** BepInEx.Core is referenced only as the loading mechanism
  (the shell derives `BaseUnityPlugin` and nothing else); every line of business logic references
  `CUO.Abstractions` only.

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
built-in namespace `cu`, or a namespace another loaded mod already declared. One rejected mod never
blocks the scan: per-mod fail-closed.

**`Permissions`** are never implicit — the default is `ModPermission.None`. The ten declared flags
and their live enforcement points:

| Flag | What it gates |
|---|---|
| `SendNetworkMessage` | `IModNetwork` send **and** receive |
| `RegisterCommand` | host command registration (`IModCommands`) |
| `RegisterLocalCommand` | local console command registration (`IModConsoleCommands`); local-only, so a `ClientOnly`/`Cosmetic` mod may own it |
| `ExecuteHostAction` | additionally gates `ModCommand.IsHostAction` |
| `WriteGameState` | host-persistent mod-state writes (`IModState`) |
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
`NativeBindingParity` rule judges it per mod id — see [Handshake consistency](#handshake-consistency).

## Lifecycle and the context

`ICuoMod : ICuoService` — the standard lifecycle driven by the framework's pump on the Unity main
thread, every stage exception-isolated. `IModContext` is what `Bind` receives:

| Member | Semantics |
|---|---|
| `Session` | a **snapshot at bind time**, not a live view — the host never fires `SessionActivated` (it activated at lobby creation) and events fired before discovery are lost. The snapshot is the only reliable "current state"; `MemberSteamIds` is the peer member set and the local peer is `LocalSteamId`. |
| `Logger` | mod-scoped logger; its lines carry the mod id (`[Mod:<id>]`). |
| `Network` | the mod message channel (the [anonymous tunnel](glossary.md) form). |
| `Packets` | [declared packets](glossary.md): a mod-owned message id with its own policy and chain (**experimental**). |
| `Commands` | host-authoritative commands. |
| `ConsoleCommands` | in-game console commands, registered as a definition (`ConsoleCommandDefinition`: name, aliases, parameters with completers, permission, scope). The same shape a built-in command produces, so one vocabulary — see [the console contract](../../backlog/done/the-command-console-is-a-contract.md). A `Local` command runs in this process; a `HostRelayed` one is sent to the host, run there against the host's copy of the mod, and answered with a directed reply the requester prints in its own language. |
| `Localisation` | the mod's own sentences: `RegisterCatalog(language, json)` in the built-in flat format, every key under the mod's own namespace, and never overwriting a framework entry. |
| `State` | host-persistent per-mod state. |
| `Data` | runtime scope-declared per-mod data. |
| `StatusRuntime` | runtime per-player/per-limb mod status values. |
| `MoodleRuntime` | local per-status moodle-presentation resolvers. |
| `BuildingRuntime` | per-mod building prefab/instance hooks. |
| `Ui` | local immediate-mode mod UI windows. |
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

## Values

Every mod-authored datum that crosses a CUO surface — a message, a packet's payload, a runtime status
value, a runtime data slot, a mod-state entry — is a **`ModValue`**, the framework's own typed data model.
Bytes are never the contract: where CUO
defines the shape a contract is typed, and where the MOD defines it the framework still has to be able to
validate it, bound it structurally, log it and show it, which an opaque blob prevents.

```csharp
context.Network.Broadcast(ModValue.Map(
    ("kind", ModValue.Text("ping")),
    ("count", ModValue.Integer(3)),
    ("tags", ModValue.List(ModValue.Text("a"), ModValue.Text("b")))));
```

- **Kinds**: `Boolean`, `Integer` (`long`), `Number` (`double`), `Text`, `Binary`, `List`, `Map`. Two
  numeric kinds because one `double` cannot carry a Steam id past 2^53 without silently rounding it, and
  there is no null kind: absence is structural — a `false` from a `Try`, a map field that is not there.
- **Build**: `ModValue.Boolean` / `.Integer` / `.Number` / `.Text` / `.Binary` / `.List(params …)` /
  `.Map(params (string Key, ModValue Value)[])`. A value is immutable and copies what it is handed, so it
  is safe to share and to cache. A null argument is an `ArgumentNullException`; a null `params` array
  means an empty container.
- **Read**: `Kind`, `TryGetBoolean` / `TryGetInteger` / `TryGetNumber` / `TryGetText` / `TryGetBinary`,
  `TryGetField(name, out value)`, and `Items` / `Fields` — **null** unless the kind is `List` / `Map`, so
  a wrong kind cannot read as "empty". An integer reads as a number as well; a number never reads as an
  integer.
- **The binary leaf**: `Binary` is the one place a mod says "this value really is bytes", on purpose. A mod
  with its own compact encoding puts it there; the framework never interprets it.
- **Budgets**: depth 8, 4096 values per graph, 1024 entries per list or map, 16 KiB of text, 256 bytes per
  field name, 32 KiB per binary leaf — plus the surface's own cap on the encoded total (64 KiB on the
  wire).
- **Refusals**: nothing validates a value except the framework's encoder, so accepting a value IS being
  able to encode it. A refusal names the path inside the model and the budget it broke —
  `$.targets[3].hp: a number must be finite to travel` — in the same shape every other refusal takes.
- **Logging**: `ToString()` renders a bounded, JSON-shaped form, so a framework log line never scales with
  a payload.

## Mod messages

`IModNetwork` — report/directed semantics, star topology, **no auto-relay**:

| Call | Host | Guest | Notes |
|---|---|---|---|
| `SendToHost(value)` | no-op | reports to the host's copy of the mod | outside a session: no-op |
| `SendToPeer(steamId, value)` | sends to one member's copy | no-op | |
| `Broadcast(value)` | every member **including** the host's own copy (local fire with its own SteamId) | no-op | the "all sides run this" call |
| `MessageReceived` | `(senderSteamId, value)` — a report (guest) or the host's own broadcast | a directed or broadcast frame | |

The mod must declare `SendNetworkMessage`: undeclared sends are refused at the sender (no-op plus a
log) and undeclared receives are dropped. The [value](glossary.md) is a typed `ModValue` (see
[Values](#values)), never opaque bytes; unknown mod ids are dropped with a log. Frames are reliable at the
transport; the per-sender rate limit is 20/s sustained with a 40-frame burst (`ModRateLimitPolicy`).

**A drop is accepted loss.** An over-burst frame is dropped with a log and never queued, and nothing is
re-sent: `ModMessage` and the mod-status transport (`ModStatusTransport`) are loss-tolerant by design —
they carry values with no backfill, so the next message, never a retry, is the recovery. Only
the command request/result pair has a settlement, and it is the requester's own deadline.

**64 KiB value cap** — framework policy (`ModChannel.MaxPayloadBytes`), not a line limit: measured on the
ENCODED value, refused at the sender and re-checked at the receiver. A value the framework cannot encode —
the budgets in [Values](#values) — is refused with one log line naming the path inside it.

The tunnel is the *anonymous* form of the mod frame: one value per mod and one callback. A mod
that has more than one message type, or wants the host to fan a report out, declares packets instead —
see [Declared packets](#declared-packets) below. Both forms ride the same frame and the same rate limit.

## Declared packets

`IModContext.Packets` (`IModPackets`, **experimental**) is the surface a mod with behaviour of its own
builds its messages on. The mod declares a packet once — an id it owns, who may send it, which copies run
its chain, and the chain itself — and CUO owns everything else: the frame, the routing, the relay and the
refusal story.

```csharp
context.Packets.Register(new ModPacket("machine.use",
    ModPacketSender.GuestOnly,        // who may start it
    ModPacketDelivery.HostOnly,       // which copies run the chain
    new ModPacketHandler(ModPacketStage.Validate, ctx =>
    {
        if (!ctx.Value.TryGetInteger(out var step) || step is < 1 or > 10)
        {
            ctx.Refuse($"a use carries one charge step in 1..10; this value was {ctx.Value}");
        }
    }),
    new ModPacketHandler(ModPacketStage.Apply, ctx => machine.Charge(ctx, ctx.SenderSteamId))));

context.Packets.SendToHost("machine.use", ModValue.Integer(3));   // a guest reports; the framework routes it
```

**The identity is the mod's.** The packet id rides the frame beside the mod id (`ModMessageMsg.PacketId`),
so the receiving copy routes by the mod's own name for its message instead of a convention inside the
value. A packet id the receiving copy has not declared is dropped with a log — never guessed at — and an
EMPTY id means the anonymous tunnel form above. The declaration is the same on every side that runs the
mod, so a packet's shape is part of what the mod's version identifies.

**Who may start it** is declared, and enforced twice — at the sender before the frame leaves, and again at
the host when a member's frame arrives. The two `HostOnly` spellings below are different axes: this one is
about who may START the packet, the delivery table's is about which copies RUN it:

| `ModPacketSender` | A guest's `SendToHost` | A host-side send | A member's frame, at the host |
|---|---|---|---|
| `AnyMember` | accepted | accepted | accepted |
| `GuestOnly` | accepted | refused | accepted (it is the report the declaration asks for) |
| `HostOnly` | refused | accepted | refused |

A guest never re-judges it on an inbound frame: the only peer a guest hears from is the host, and the host
already judged the report before relaying it. `ctx.SenderSteamId` follows the same rule — a relayed
delivery carries the relaying host, not the member that reported it, so a mod that needs the original
reporter puts it in its own payload (an `EveryMember` reporter sees its own id in its own local run, which
is the only place that identity is visible).

**Who runs the chain** is declared as the packet's delivery, and it is the rule the host relays by. The
sender's own copy runs it only under `EveryMember`; a relay always goes to every member except the frame's
sender:

| Call | `HostOnly` | `EveryOtherMember` | `EveryMember` |
|---|---|---|---|
| `SendToHost` (guest) | the host | the host, then the other members | the reporter, then the host and the other members |
| `SendToHost` (host) | the host's own copy | refused — the declaration excludes the sender, and the host has no other copy | the host's own copy |
| `SendToPeer` (host) | refused — no member copy may run it | that member | the host, then that member |
| `Broadcast` (host) | refused | every other member (not the host's own copy) | every member, the host's own copy included |
| `SendToPeer` / `Broadcast` (guest) | refused | refused | refused — the star has no member-to-member channel |

**The chain runs in stages.** `Validate` runs before the framework relays or applies, `Apply` runs the
effect, `Observe` runs after it and cannot refuse. The stages run in that fixed order whatever order they
were declared in, and the declared order is kept inside one stage — so the two boundaries a mod orders its
own handlers against are the framework's own steps. `ctx.Refuse(reason)` is a `Validate`-stage call: the
first refusal ends the delivery, so no later handler runs and the host relays nothing. Calling it in a
later stage is a logged no-op, because the packet has already been applied.

**The failure story is explicit.** A handler that throws is isolated and logged with the mod id, the packet
id and the stage, and the chain continues — one broken handler cannot wedge the receive path or swallow the
other members' delivery. A frame from a peer that never completed a handshake reaches no chain, an
undeclared packet id is dropped, and a declaration retired mid-chain still finishes the run it started.

**Rails**: declaring and sending require `SendNetworkMessage`; ids use the canonical lower-case grammar
content ids use; at most 64 declared packets per mod, 16 handlers per packet and 64 KiB per payload; frames
ride the tunnel's own per-sender rate limit (20/s, burst 40), which bounds what a PEER can make a copy do —
a local run is the mod's own call in its own frame and spends no budget. A packet this copy is already
running is refused rather than run again, because a chain that sends its own packet would otherwise recurse
until the stack ends the process, and a packet id that is not a legal id is dropped before anything echoes
it. Every call that can refuse answers false with one framework log line naming the reason, and nothing is
queued or re-sent.

**A declared packet is transient.** The framework never buffers, replays or persists one, and it adds no
late-join state: a mod that needs a late joiner to know something re-sends it on
[`PlayerJoined`](#lifecycle-and-the-context), or keeps it in `State` / `Data`.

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

## Mod state

```csharp
context.State.TrySet("loadout", ModValue.Map(                // host-only + WriteGameState
    ("weapon", ModValue.Text("rifle")),
    ("mags", ModValue.Integer(3))));
context.State.TryGet("loadout", out var loadout);
context.State.TrySetSchemaVersion(2);
```

- **Scope**: `IModState` is scoped to the mod id — a mod can only read and write its own entry. A value
  is a `ModValue` (see [Values](#values)), so the framework can encode, bound and log it while the mod
  keeps owning what its fields mean: the format, the schema and the migration are the mod's.
- **Host-only save authority**: `TrySet` / `TrySetSchemaVersion` / `TryRemove` / `TryClear` require the
  host role **and** `ModPermission.WriteGameState`. A guest copy sees `CanWrite = false` and cannot
  read the host's table; a synchronized mod that needs host state coordinates through `IModNetwork` /
  `IModCommands`.
- **Persistence**: the host writes a versioned protobuf file under
  `BepInEx/config/CasualtiesUnknownOnline.mod-state.bin` (atomic temp plus replace). Each write
  persists the full table; the in-memory table is process-scoped and loaded once before
  discovery/`Bind`. Each entry is stored as the value's canonical encoding. A missing file is empty; a
  corrupt or unknown-version file degrades to empty with a warning, a single stored value the framework
  cannot read back is dropped by name with its reason, and the file's version 1 — which held whatever
  bytes the mod chose — is refused whole rather than reinterpreted. Never a startup crash, never a
  guessed migration.
- **Metadata**: the file carries the mod id, the mod version (last writer) and the mod-declared schema
  version. `SchemaVersion` defaults to 1; the framework stores it verbatim and does not migrate.
- **Missing-mod policy**: an entry for a mod that is not currently loaded is preserved untouched, so
  the data is still there if the mod returns.
- **Safety rails**: key ≤128 characters, ≤1024 keys per mod, a value's encoding ≤64 KiB plus the model's
  own structural budgets. Errors are refused with a log naming the path inside the model, never silently
  truncated.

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

- **Scope**: `IModUi` is a per-mod, local-only immediate-mode window registry. A mod registers an id,
  a title and a draw callback in `Bind`; CUO invokes the callback every frame and the Unity plugin owns
  all IMGUI/Unity details.
- **No permission**: a UI window cannot touch network, session or game-authoritative state by itself,
  so every network mode may use it. Shared UI state still flows through `IModNetwork` /
  `IModCommands`; the window only projects that state locally.
- **Control alphabet**: `Label`, `Button` (returns true on click), `TextField` (returns the edited
  value; the mod owns persistence) and `Separator`. The set is deliberately tiny — no Unity types leak
  into `CUO.Abstractions`.
- **Rules**: an empty id/title or a null draw callback is refused; a duplicate id within the same mod
  is refused; `Unregister` removes the window.
- **Failure isolation**: a draw callback that throws shows an inline error in the window and is logged
  by the plugin; it never breaks the UI frame.
- **No wire change**: local presentation only.

## Content registration

```csharp
// Declared next to the mod: the class IS the declaration, and the kind is the
// contract it implements — nothing registers it, discovery does.
[ModContent]
public sealed class HealingRecipe : IModRecipeDefinition
{
    public string Id => "healing.recipe";
    public string Kind => ModContentKind.Recipe;
    public int SchemaVersion => 2;
    public string ResultItemId => "bandage";
    public bool ResultIsLiquid => false;
    public int ResultAmount => 1;
    public float ResultCondition => 1f;
    public bool DontDrainResultLiquid => false;
    public int Intelligence => 0;
    public string Category => ModRecipeCategory.Medicine;
    public bool IsRepair => false;
    public List<IModRecipeIngredient> Ingredients => [new ModRecipeIngredient { ItemId = "cloth" }];
}

// Or registered by code, which is what generated or bulk content does.
if (context.Content.CanRegister)
{
    context.Content.TryRegister(new ModItemDefinition
    {
        Id = "wooden.sword",
        DisplayName = "Wooden Sword",
        Description = "A simple wooden sword.",
        Weight = 1f,
        Value = 5,
        Usable = true,
        Tags = "weapon",
        TemplateId = "stone",
        SpawnComponents = ["Example.WoodenSwordBehaviour, ExampleMod"]
    });

    context.Content.TryRegister(new ModRecipeDefinition
    {
        Id = "healing.recipe",
        SchemaVersion = 2,
        ResultItemId = "bandage",
        Ingredients = [new ModRecipeIngredient { ItemId = "cloth" }]
    });
}
var itemDefs = context.Content.Definitions; // the registered instances, not copies
context.Content.TryUnregister("wooden.sword");
```

- **Declarations by attribute**: a class next to the mod carries a bare `[ModContent]` — no data, not even
  the id — and the framework registers it, so a declaration lives where the code that owns it lives and no
  registration call is written. At discovery the scan reads every assembly that references this surface,
  takes each declaration's KIND from the kind CONTRACT the class implements (`ModContentContract` is the
  one place that maps `IModItemDefinition` to `ModContentKind.Item`), instantiates the class and hands it to
  the same `IModContent.TryRegister` the code path uses — one registry, one permission rail, one binder,
  whichever way content arrives. The scan runs BEFORE `ICuoMod.Bind`, so a mod's own bind already sees what
  it declared.
- **What the scan requires, and what it refuses by name**: a public concrete class with a public
  parameterless constructor; exactly ONE kind contract — a class that reaches two of them, none of them, or
  one whose `Kind` member disagrees with the contract it implements is refused with a log naming the class,
  because a kind is never guessed; and members that can be read — the scan reads every member of the
  contract, so a getter that THROWS refuses that ONE declaration and leaves its siblings binding. A class
  that carries `[CuoMod]` and `[ModContent]` together is refused as well: a mod is not its own content.
- **Ownership is nesting**: a declaration NESTED inside a mod class belongs to that mod; a declaration that
  is not nested in a mod belongs to the mod its assembly declares, so that assembly has to declare exactly
  one — a top-level declaration in an assembly that declares several mods has no owner and is refused with
  a log naming it, while the mods themselves still load. This repository's own example assembly declares
  two mods and nests its declarations for exactly that reason. An assembly that declares `[ModContent]`
  classes but no `[CuoMod]` mod registers nothing and says so at load time.
- **A definition is code, not data**: registering one executes the mod's code, so a member may compute its
  value from the mod's own state, and the number the game carries is the one that was read when the table
  was built — a rebuilt world re-reads it, and a fresh world can carry different numbers under the same id
  and the same mod version. Nothing serializes a definition (see *Process-local*), and the scan adds no id
  rule of its own: an id declared twice inside one mod, or by two mods, is refused exactly as the code path
  refuses it.
- **Scope**: `IModContent` is a per-mod registry of typed content definitions. A mod either fills in one of
  the ready-made data classes below or implements that kind's interface itself when a member is computed,
  gives it its id and an optional positive `schemaVersion` (default 1), and registers the object itself in
  `Bind`. The definition carries its own kind — fixed by its type in the data classes — so the kind cannot
  disagree with the data, and the framework never interprets the mod's members: the provider registered for
  that kind is what reads them. The registry keeps the instance the mod handed over and never writes to it,
  so a mod registers a definition it does not mutate afterwards.
- **The kind vocabulary names exactly what binds**: `ModContentKind` lists the nine kinds a CUO content
  provider materializes — `item`, `recipe`, `liquid`, `liquidtile`, `tile`, `building`, `structure`,
  `status`, `moodle` — and each of them is the kind of one typed DTO below. A kind is still a
  mod-defined tag and the policy checks its shape rather than its membership, so a mod may register a
  kind of its own; but nothing materializes a kind no provider claims. Such a registration is accepted
  and stays enumerable — the runtime catalog, the ownership query and the console's resource-id
  completion all list it — while the runtime binder reports it at load time at warning level, naming
  the kind and the definition, so an Information-level "registered content" line is not the last word
  on it. There is deliberately no `entity`, `setting` or `locale` kind: settings and localization are
  mod-local concerns and a mod entity type is a parked capability, so the vocabulary leaves each of
  them out until the provider that binds it exists.
- **Namespaced [content ids](glossary.md)**: every CUO content id is a canonical `namespace:path`.
  Declare the mod's [namespace](glossary.md) in the manifest (`[CuoMod(..., Namespace = "mymod")]`);
  its content is then addressable as `mymod:wooden.sword`, while built-in game content is
  `cu:<item id>` (for example `cu:fentanyl`). The grammar is `[a-z][a-z0-9_]{0,31}` for the namespace
  and `[a-z0-9][a-z0-9_.-]{0,94}` for the path; `ContentId` in Abstractions parses and formats it and
  normalises input case. A mod without a declared namespace keeps the bare id (mod-scoped; cross-mod
  duplicates are still reported as conflicts). The bare id is also the game-table key that content
  providers materialise, so two mods in different namespaces registering the same bare id for the same
  kind are still a conflict — the canonical addresses resolve, but only one game entry can exist. The
  console's `ResourceLocation` completion accepts a canonical id prefix, the bare id or the localized
  display name, and always inserts the canonical id.
- **Permission**: registration requires `ModPermission.RegisterContent`. `CanRegister` reflects
  whether this mod copy declared the flag; every `TryRegister` call also enforces it. The permission
  policy already refuses that flag on `ClientOnly`/`Cosmetic`, so only state-bearing mods may register
  content.
- **Process-local**: a content definition does not travel over the wire. Content is part of the mod
  assembly, so the handshake (mod id / SemVer / permissions / network mode) is the consistency boundary; a
  mod that needs client-specific dynamic content coordinates through `IModNetwork` / `IModCommands`
  instead.
- **Rules**: a null definition, an empty id or kind, a kind over 64 characters, a non-positive schema
  version, or a duplicate id within the same mod is refused; `TryUnregister` removes a definition. A
  content id must already be a canonical lower-case path segment (`ContentId.IsValidPath`): upper case,
  whitespace, the `:` separator and ids longer than 95 characters are refused. Rails: kind ≤64
  characters, schema version positive, ≤1024 definitions per mod. Errors are refused with a log, never
  silently truncated.
- **Framework read view**: `IModContentControl.Entries` exposes every mod's registered definitions to
  other CUO layers (the plugin, future native-content consumers) as a read-only snapshot. The runtime
  content catalog (`IModContentCatalog`) adds kind filtering, unique kind+id resolution and cross-mod
  duplicate/schema-version conflict diagnostics without reading a definition's typed members; it is the
  intended base for a future native-content binder.
- **Content ownership query**: `context.ContentOwners.TryGetOwner(kind, id, out owner)` resolves the
  owning mod id for any framework-wide content registration. It is the migration replacement for
  CUCoreLib's per-kind `TryGetOwnerModGuid`; the query is read-only, needs no permission, and follows
  the same ordinal matching and ambiguity policy as the runtime catalog — a duplicate kind+id returns
  false.
- **Shared-content binding boundary**: the runtime content binder only routes content from mods whose
  network mode guarantees a matching copy on every player that can receive the content instances
  (`Synchronized`, `Authoritative`, `RequiresAllPlayers`). `HostOnly`, `ClientOnly` and `Cosmetic`
  content is never bound into shared world state: a guest without the same mod cannot safely
  materialise a host-only item. This is the first concrete implementation of the local-only versus
  public/shared mod-data distinction for static content.

**Typed definitions.** Abstractions ships one KIND INTERFACE per well-known kind — `IModItemDefinition` and
its eight siblings — plus the framework's ready-made implementation of it (`ModItemDefinition`, …). A mod
registers either shape and the framework treats them alike: fill in the data class when every value is a
constant, implement the interface when one is computed. The provider reads the INTERFACE, so nothing about
the binding depends on the framework's class; the data classes fix `Kind` to their kind's constant, so
exactly the provider that reads them is the one that binds them, and a mod that wants a kind of its own
implements `IModContentDefinition` directly. A class that implements a contract declares EVERY member of
it — interface implementation requires an exact return type, so a collection member is the same
`List<T>`/`Dictionary<K,V>` type the data class uses — and partial customisation is COMPOSITION: hand back
a filled default for the members you do not touch, never inherit from a data class, which stays `sealed`.
The table below describes each kind through its ready-made implementation; the interface carries the same
members.

**Nested members are contracts too.** The values a kind's behaviour slices carry — `Tool`, `Gun`,
`Container`, `Battery`, `Light`, `Visual` and the frame animations inside it, the `Qualities` and
`Ingredients` entries, a building's `DropOnDestroy`/`AlwaysDrop`, a tile's `Drops`, a moodle's
`IconAnimation`, a limb binding — are interfaces as well, each with its own ready-made data class
(`IModItemTool`/`ModItemTool`, `IModCraftingQuality`/`ModCraftingQuality`, `IModRecipeIngredient`/
`ModRecipeIngredient`, `IModItemSpriteAnimation`/`ModItemSpriteAnimation`, `IModItemLimbWornSprite`/
`ModItemLimbWornSprite`, `IModBuildingDrop`/`ModBuildingDrop`, `IModTileDrop`/`ModTileDrop`,
`IModMoodleAnimation`/`ModMoodleAnimation`, `IModLimbMoodleBinding`/`ModLimbMoodleBinding`,
`IModItemGun`/`ModItemGun`, `IModItemContainer`/`ModItemContainer`, `IModItemBattery`/`ModItemBattery`,
`IModItemLight`/`ModItemLight`, `IModItemVisual`/`ModItemVisual`). A computed nested value therefore
travels the same way a computed declaration does — implement the nested interface and return it from the
member — while the collection members are typed as lists of those interfaces, so an ingredient, a quality
label or a drop entry can be the mod's own implementation too. With no second behaviour layered on a nested
value, the framework's own answers for it stay where they are: a drop's condition roll clamps into the
authored range inside the provider, not through a member a definition could override.

`Tags` is a comma-separated string and may be left empty, which declares that the item carries no tag: the
game's derived tag array still exists, so its own `HasTag` answers `false` for every tag a caller asks for
rather than throwing on a missing array, and a declaration never has to invent a tag to be safe.

| DTO (kind) | What it carries, and how the adapter binds it |
|---|---|
| `ModItemDefinition` (`Item`, first) | display name, description, category, weight, value, usability/destruction flags, the recognition gate (`RecognitionMinimum`), the item's own behaviour flags (`OnlyHoldInHands`, `Combineable`, `IgnoreDepression`, `ScaleWeightWithCondition`, `AutoAttack`), its two authored numbers (`JumpHeightMultiplierChange`, `SlotRotation`), tags, optional `Qualities` (the crafting-quality labels the item carries, so a quality-based recipe can match it), spawn frequency, an optional vanilla `TemplateId` (the runtime prefab base), optional `SpawnComponents` (component type names attached at template build time), optional `WorldSpawnPerChunk` (loose world-gen distribution), optional `DropSources` (explicit fixed corpse/crate/trader loot pools), optional `DecayMinutes` with the game's own `DecayConditions` flags, optional `Container` / `Battery` / `Light` / `Tool` / `Gun` / `Wearable` behaviour DTOs, optional `Visual` (worn sprite, liquid-mask resource paths, frame animations for the base, worn and liquid-fill sprites) and an extensible `CustomData` dictionary. The provider registers the item into `Item.GlobalItems` and, when `TemplateId` is set, builds an inactive runtime template from that prefab, renames it to the custom id, attaches the requested components and serves it through CUO's item prefab resolution seam — so CUO's restore/spawn paths, a narrow `Utils.Create` prefix and targeted transpilers for `BuildingEntity.Update` and `SaveSystem.TryLoadGame` resource loads can materialise it. `DropSources` opts the item into explicit vanilla loot containers instead of (or beside) the generic category pool, registered under stable synthetic `ItemLootPool` categories for corpse, built-in medical/food/container crates, drop capsules, capsule containers and trader 1-3 stock; narrow `CorpseScript.Start`, `BuildingEntity.Start` and host-side `TraderScript.GenerateSingleItemList` patches add those categories to the vanilla loot flow, and the item is removed from its generic pool — "fixed source" means the authored sources are authoritative. `Container` / `Battery` / `Light` / `Tool` / `Gun` / `Visual` author the minimal vanilla behaviour and visual slice: numeric values are validated, tool/gun static use defaults and battery decay flags are applied to `ItemInfo`, components are configured on the runtime template, `Light` uses the GameAdapter reflection convention for the URP `Light2D` type (URP is not in the reference graph), and `Visual` resolves sprites into a per-instance visual state component whose worn-sprite hooks apply and restore the sprite on wear/drop and on remote clone/restore paths while liquid-mask hooks reapply the fill sprite after `WaterContainerItem.Start`. `Visual.MultiWornSprites` authors additive sprites on named vanilla limbs through `Wearable.CreateSprites`, with missing limbs filtered at wear time and per-limb offsets/sorting applied after creation; `Visual.BaseSpriteAnimation`, `WornSpriteAnimation` and `LiquidMaskAnimation` accept ordered frame paths plus frames-per-second and loop settings into a local sprite animator. `Wearable` authors where the garment hangs — `Limb` is the vanilla limb name the game's own `Body.WearWearable` resolves with `Body.LimbByName`, `SlotId` is what its occupancy check compares — and the wearable flag is installed only together with that placement. |
| `ModRecipeDefinition` (`Recipe`, second) | result item/liquid, result amount and condition, intelligence requirement, recipe category, repair flag and an ordered list of `IModRecipeIngredient` entries (specific item id or crafting quality, liquid flag, minimum condition, destroy flag). The provider waits for `Recipes.recipes`, deduplicates against the existing table and injects each accepted recipe with its game-category mapping; a quality ingredient whose label no provider in its own direction can reach at the asked amount is refused with a warning rather than injected as a recipe that can never be crafted. |
| `ModLiquidDefinition` (`Liquid`, third) | display and description text, RGBA tint, value per liter, health/injection flags, injection sickness, locale-from-item flag, crafting qualities. The provider waits for `Liquids.Registry`, refuses to overwrite a known liquid, and applies the static fields plus local locale entries. |
| `ModLiquidTileDefinition` (`LiquidTile`, the static world-liquid half of the liquid family) | logical `LiquidId`, fill liquid, buoyancy and drag, per-second body-touch rates, visual base byte and tint, spawn amount and layers, flood-fill cap, consume-on-drink. The provider allocates deterministic custom world-fluid bytes starting at 7 in stable id order, maps them through `FluidManager.WorldFluidToLiquidID`, and supplies local projection surfaces (water info, display colour and name, body touch, drink, render) plus host-authoritative runtime placement and flood fill (`IModLiquidPlacement`). `LiquidTileWorldGenDistribution` runs from the same vanilla `GenerateOres` postfix as tile ore, inside CUO's isolated generation stream, and the grid changes ride the existing `FluidRegion`/`FluidInteraction` sync. |
| `ModBuildingDefinition` (`Building`, fourth) | display and description text, a vanilla `TemplateId` base prefab, optional `BuildingEntity` field overrides, optional `SpawnComponents`, authored `DropOnDestroy`/`AlwaysDrop`/`ItemCategoriesToAdd` drop rules, optional worldgen density (`SpawnMinPerChunk`, `SpawnMaxPerChunk`, `SpawnLayers`, `GenerationStyle`, `Placement`, `SpawnInGround`, `SurfaceOffset`, `RandomFlip`) and an extensible `CustomData` dictionary. The provider builds an inactive runtime template from the base prefab, applies the drop tables to the `BuildingEntity` and serves it through the existing `Utils.Create` / `EntitySpawned` materialisation path; enabled worldgen definitions are distributed deterministically from the `PlaceCrystals` generation stream, with generation-time starts suppressed so no wire message is needed. |
| `ModTileDefinition` (`Tile`, fifth) | display and description text, an optional sprite resource path, an optional vanilla tile index used as the visual base, `BlockInfo`-style static fields (health, hit/step sounds, sleep quality, metallic/toxicity/slippery flags, variation flag, RGBA tint, collider type) and an extensible `CustomData` dictionary. The provider allocates a deterministic custom block index starting at 36, injects a Unity `Tile` into the current `WorldGeneration.tiles` palette and supplies the matching `BlockInfo` through a narrow `GetBlockInfo` prefix. `SpawnAmount`, `SpawnLayers` and `GenerationStyle` are consumed by `TileWorldGenDistribution` from the vanilla `GenerateOres` postfix inside the isolated generation stream, so both peers generate the same custom ore deposits; `Drops` are spawned when a local custom tile breaks and ride the existing block-break/drop report. Mods choose where static tiles appear — no random world generation and no wire message are involved. |
| `ModStructureDefinition` (`Structure`, sixth) | display and description text, a width/height grid of rows, marker maps from single-character markers to vanilla block indices or custom tile content ids, per-depth spawn counts and an extensible `CustomData` dictionary. The provider validates and compiles the grid; non-empty per-depth spawn counts are consumed during world generation by `StructureWorldGenDistribution`, which runs inside `WorldGenRandomIsolation`, writes through the vanilla `SetBlock` path while `generatingWorld` is true (so the existing block relay treats it as baseline) and refuses tutorial worlds. Multi-block runtime placement is `IModStructurePlacement`. |
| `ModStatusDefinition` (`Status`, seventh) | display and description text, a body/limb scope, save-enabled metadata, an optional moodle id, optional per-limb moodle routing (`ShowPerLimbMoodles` plus `LimbMoodles`) and an extensible `CustomData` dictionary. The provider validates the scope/id/save fields and stores the static descriptor as migration base; it does not create a per-player or per-limb status bag — dynamic runtime values belong to the status runtime seam. |
| `ModMoodleDefinition` (`Moodle`, eighth) | display and description text, a vanilla moodle intensity, a stable icon/resource id key, critical/chipped/important presentation flags, hold seconds, an optional `ModMoodleAnimation` frame-path icon animation, optional per-limb display/description templates (`LimbDisplayNameFormat` / `LimbDescriptionFormat`) and an extensible `CustomData` dictionary. The provider stores the static descriptor; `ModStatusMoodleProjection` feeds active status-linked moodles into the vanilla moodle manager, and a `Moodle.Start` patch drives the vanilla moodle UI image from the authored frames. Moodle content is still never a wire feature. |

**Null means empty.** Every collection member of every declaration above — a list or a dictionary — means
"none" when it is null, and the read seam answers for that: a mod that assigns null to a data-class member
builds a declaration whose list reads empty, and a class that implements a kind interface and returns null
for a member it does not carry is read as "none" as well (`ModDeclarationCollections` is where a consumer
asks, so neither shape can throw inside a provider). That is the whole rule, and it has one half now: the
registry keeps the typed object and nothing serializes a declaration, so there is no decode step for a
payload to repair and no second place the rule could be decided. A member that is genuinely required is not
an exception: an empty collection flows into that provider's own validation, which refuses the definition
with a reason it names — an item's sprite animation with no frame paths, a recipe with no ingredients, a
structure whose grid has no rows. The same rule covers the collections a mod builds in code
(`CuoModAttribute.Dependencies`, `ModConsoleCommand.ArgumentKinds`, `ModManifest.Dependencies`,
`ModPacket.Handlers`), and the `ModNullCollectionRuleTests` census discovers every collection member of the
assembly's public classes — the declarations a mod fills in plus the four it can only build through a
constructor with arguments — driving a null write for each of them, so a new member cannot be added without
the rule. A declaration's own value model member is not a collection: a `ModValue` carries its items and
fields as read-only views, which the census names rather than counts.

**Crafting-quality labels.** A quality id is a *label*: either a vanilla one — a bare lower-case token
such as `rippable`, which is how a mod says "this content provides that vanilla label" — or a
mod-authored one namespaced with the content-id grammar (`mymod:material`), which keeps two mods'
vocabularies apart. The game matches labels with an ordinal string comparison and asks for at least the
amount an ingredient declares, so what a mod writes is what gets compared: a declared label that is neither
a canonical namespaced id nor a bare vanilla-style token is refused at bind with a warning, instead of being
stored as a label that can never match. `IModItemDefinition.Qualities` and `IModLiquidDefinition.Qualities`
are written into the game's own quality list for their kind, so a quality-based recipe matches a mod item
or liquid exactly as it matches a vanilla one.

The same rule closes the other end of the reference, in the ingredient's own direction: the game matches an
item ingredient against item qualities and a liquid ingredient against liquid qualities, and the two
vanilla vocabularies do not overlap, so a label the other direction carries does not count. A recipe
ingredient that asks for a quality no provider in its own direction can reach — vanilla or mod-authored, at
the amount it asks for — is refused at load time with a warning naming the recipe, the label and the
direction, instead of being injected as a recipe that can never be crafted. Two reach limits stay: a LIQUID
label's amount is not checked, because its amounts scale with the volume in a container, and a definition
whose id collides with an entry already in the game table is never injected at all, so a label only it
declares leaves its recipes uncraftable — that collision is reported when the definition is skipped.

**A declared behaviour with no function.** Two declarations reach a game delegate, and the framework
answers for both of them instead of letting the game call a null one. `IModItemDefinition.Usable` /
`UsableWithLmb` reach `ItemInfo.useAction`, which the game's own `Body.UseItem` and `Body.UseItemInHand`
run behind the item's `usable` flag (`usableWithLMB` too, for the hand): a definition that declares
usability without a `Tool` or `Gun` behaviour is registered with a use action that names the content and
changes nothing, and the declaration is reported at load. `IModLiquidDefinition.HealthUsable` /
`Injectable` reach the liquid's `onHealthUse` (`WaterContainerItem.ApplyToLimb` and `Inject`), and EVERY
mod liquid's `onDrink` is reachable through `WaterContainerItem.Drink`, which no flag gates at all: every
liquid the provider builds carries both delegates. So a mod liquid is drunk, applied and injected normally
and consumes what it would have consumed — and what its delegates RUN is either the function the liquid's
owner registered in code ([Mod-authored liquid effects](#mod-authored-liquid-effects)) or, when none is
registered, a no-op that names the content and changes nothing. A declared effect flag with no registered
function is reported when the liquid is injected into the game's registry, and an effect always runs on the
client that owns the state.

**Authoring that function** is a capability of its own with its own permission, its own contract and its
own operation surface — the next section.

**A wearable needs a placement.** `IModItemDefinition.Wearable` is the whole declaration, not a flag:
`Limb` is the vanilla limb NAME the game's own `Body.WearWearable` resolves with `Body.LimbByName`, and
`SlotId` is what its occupancy check compares (`Body.GetWearableBySlotID`). Those are the two fields the
native flow reads with no null check, and it dereferences the resolved limb on the very next line, so the
item provider installs the wearable flag and both fields TOGETHER: a declaration naming no limb or no slot
is registered without the flag and reported at load, instead of handing the game a call that would throw.
The rest of the slice maps onto the same `ItemInfo` fields the wear flow reads — `wearableArmor`,
`wearableIsolation`, `wearableHitDurabilityLossMultiplier`, `wearableCanBeHeld` (the inventory drag) and
`wearableVisualOffset` (the worn sprite's sorting offset, whose vanilla default is 5) — and negative
numbers are refused with the rest of the item's numeric validation. The one state the provider cannot see
is a limb name the BODY does not carry, because it needs a live body: CUO's own wear guard answers at the
moment the game asks, refuses that wear with a log line instead of letting the native call throw, and asks
the same rule the cross-player wear chain places with — so a mod garment is carried between players with
no id table, exactly like a vanilla one.

**Every field the game's own item type carries is declarable.** `ItemInfo` is what the game reads — the
inventory hover and the held-item HUD (`PlayerCamera.ItemHoverDescription`), the slot pickup and the
combine rule (`Body`), the medical cutoff, the framework's own encumbrance calculation, the held-button
loop, the decay tick (`Item.HandleDecay`) — and every one of its public fields has a declaration behind
it, so a mod item is a vanilla item rather than a second-class one. `ItemDeclarationParityTests` drives the
build site with a definition that declares each member and fails if any public field of the game's own type
is left undeclarable, so a game update that adds one is answered rather than inherited. Three of them
refuse instead of installing: a negative `RecognitionMinimum`; a `SlotRotation` that is not finite; and a
`JumpHeightMultiplierChange` at or below `-1`, which the game's `height *= value + 1` turns into a factor
of zero or less. The decay vocabulary deliberately carries no battery bit — declaring `Battery` is what
sets it, because the game's decay tick drains that component — and a value with any bit outside the
vocabulary is refused, while conditions declared with no positive `DecayMinutes` are registered and
reported as gating nothing.

`RecognitionMinimum` defaults to **0**. The game's own data class leaves 2 behind (`public Recognition rec
= new Recognition(2)`); 201 of its 218 locally built item definitions overwrite that and 24 inherit it — the
bags and the clothing set among them — and a mod author had no member either way, so what a mod item kept
was the initialiser. The consequence was player-visible: the hover and the HUD read `unknownobject`, and the
tooltip printed an INT requirement of 2 that the declaration never chose and no member could change, for any
player below INT 2 — which a mindwipe reaches. Declaring a positive value opts into the game's own mechanic,
and the number the tooltip prints is the declared one.

**Building runtime hooks.** `context.BuildingRuntime` lets a mod register one prefab hook and/or one
instance hook per custom building id. A prefab hook receives a plain `ModBuildingPrefabRequest`
(building/template id) and returns component type names; the Game Adapter attaches them to the inactive
runtime template before it is cached. An instance hook receives a `ModBuildingInstanceRequest`
(building/template id plus world X/Y/rotation) and returns component type names; the Game Adapter
attaches them to each custom building clone before it becomes active. Only the owning mod's hooks are
consulted. No live `GameObject`, game type or Unity type crosses Abstractions, no wire message is added,
and a mod-authored component owns its own initialization.

No content bytes and no new `NetMsg` travel for any of these: the Game Adapter binds them locally on
every side that has the mod.

## Mod-authored liquid effects

A content payload travels to every peer as DATA, so it cannot carry a function. The function is therefore
registered in CODE, keyed by the content id it belongs to: what travels stays the liquid's data (id,
colour, value, flags, qualities), and the behaviour is code each peer already has, looked up by the id it
was registered under. That is also why the cross-player drink, topical and injection chains need no new
message — they already send the liquid id and the amount, and the affected player's own client runs the
liquid's own delegate, which is where the registered effect lands.

```csharp
[CuoMod("field.chemistry", Permissions = ModPermission.RegisterContent | ModPermission.AuthorEffects)]
public sealed class ChemistryMod : ICuoMod
{
    private IModContext _context = null!;

    public void Bind(IModContext context) => _context = context;

    public void Initialize()
    {
        // The liquid's content goes first — only its owner may author its effect.
        _context.Content.TryRegister(new ModLiquidDefinition { Id = "solvent", HealthUsable = true });

        _context.LiquidEffects.TryRegisterDrink("solvent", context =>
        {
            var ml = context.AmountMl / 100f;
            context.Body.AddVital(ModBodyVital.Sickness, 30f * ml);
            context.Body.AddVital(ModBodyVital.Happiness, -4f * ml);
            context.Body.PlaySound("pills");
        });

        _context.LiquidEffects.TryRegisterLimbUse("solvent", context =>
        {
            if (context.Limb is not { } limb)
            {
                return; // the native limb call always names one; this is the compiler's null, not the game's
            }

            limb.Disinfect(200f);
            limb.AddVital(ModLimbVital.Pain, 10f);
        });
    }

    public void Start() { }
    public void Update() { }
}
```

- **Registration**: `context.LiquidEffects` (`IModLiquidEffects`), one function per native delegate —
  `TryRegisterDrink` stands where `LiquidType.onDrink` stands (a body and a volume) and
  `TryRegisterLimbUse` where `LiquidType.onHealthUse` stands (a limb and a volume, for the topical apply
  AND the injection). Registering one and not the other is supported: the other half keeps the reporting
  no-op, so the action is well-defined rather than a null the game would throw on.
- **Permission**: registration requires `ModPermission.AuthorEffects`. `CanRegister` reflects whether this
  mod copy declares it, and every registration call enforces it again.
- **Ownership**: the liquid's content must be registered FIRST, by this mod, as
  `ModContentKind.Liquid` — an effect whose liquid this mod has not registered is refused, and so is a
  second function for a half already registered (refused, never replaced, so two call sites cannot
  disagree about which one runs). A vanilla liquid is not addressable: authoring over the game's own
  content is a different capability.
- **The function**: `ModLiquidEffect` — `(IModLiquidEffectContext) → void`. It runs on the main thread,
  once per native call, on the client that owns the affected body, and it must not throw: the framework
  catches and logs with the mod id, and the action then completes without the effect. An exception
  escaping into the game's own `WaterContainerItem` frame is not an option a mod gets.
- **The context**: `LiquidId`, `AmountMl` (the game's own millilitre unit, unscaled), `OwnerSteamId` (the
  local player, read live — 0 while the local identity is not established yet), `Body`, `Limb` (the limb
  the effect landed on, or null on the drink path), and `NativeObject`. The limb is what the native call
  carried, so the effect sees exactly what the game's own `onHealthUse` delegate sees: the injection
  entry's request may name no limb, and CUO's applier then resolves it with the game's own auto-select rule
  (the operator's pick when it is a real attached limb of this body, otherwise the most injured one), while
  the topical and limb-tool entries refuse such a request instead (decision 246). No flag says which case
  it was, because the game's own delegate carries none either.
- **The named operations** are the primary path. `context.Body` (`IModEffectBody`) carries the game's own
  actions (`Drink`, `Eat`, `Vomit`, `Burp`, `Ragdoll`, `StartFibrillation`, `StartMindWipe`,
  `AddLimbVelocity`), the reads (`Alive`, `Standing`, `InCardiacArrest`, `Limbs`, `GetVital`), one
  add/set pair over `ModBodyVital`'s 33 members, the component doses (`AddOpiate`,
  `AddOpiateAntagonist`, `AddOpiateTolerance`, `TakeAntidepressant`, `AddSleepingPill`), the timed body
  (`StartTimedEffect` / `TimedEffectRemaining` / `TimedEffectHighest`) and `PlaySound`.
  `context.Limb` (`IModEffectLimb`) carries `Index`, `Name`, the classification flags, `Body`,
  `ConnectedLimbs`, an add/set/get pair over `ModLimbVital`'s nine members, and `Disinfect`. Every member
  is one of the writes the game's own shipped liquids perform — the census behind the list is in
  `docs/backlog/done/mod-authored-effects.md`. The engine's own semantics run, not an approximation:
  `Drink` and `Eat` are the game's methods with their side effects, the doses go through the game's
  components, and a timed body ticks once immediately and then once per game second through the game's own
  `CoUtils` clock — where calling it again under a live key EXTENDS the duration and keeps the tick
  registered first, exactly as the game's own liquids rely on.
- **Time keys are namespaced by the framework** (`cuo:<mod id>:<key>`), because the game's clock is one
  flat table shared with vanilla's own timed bodies and a collision there is silent.
- **`NativeObject`** is the engine-typed escape hatch: the body's `GameObject` on both paths, and
  `IModEffectLimb.NativeObject` the limb's. Every body and limb in this game is a `MonoBehaviour`, so a
  cast or a `GetComponent` recovers the game's own objects. Its price is stated in the contract: it is the
  object of the state THIS client owns, Unity null semantics apply (`== null`), and a mod that uses it is
  outside the API's promise — it declares what it binds (`NativeBinding`) like any other native binding.
- **Consistency**: the registration is LOCAL to each peer's copy of the mod, and no wire message is added.
  What makes two peers agree is the handshake — id, version and permission parity for a mod both sides
  list ([Handshake consistency](#handshake-consistency)) — and the affected side judging on its own
  picture and timeline, never the sender's.
- **Stability**: `IModLiquidEffects`, `ModLiquidEffect` and `IModLiquidEffectContext` are
  **experimental**; `IModEffectBody`, `IModEffectLimb`, `ModBodyVital`, `ModLimbVital` and every
  `NativeObject` member are **advanced**, because they follow the game's own fields and objects, and a
  game update that moves one may move them with no CUO decision involved.

## Mod-authored item actions

The item half of the same surface, on the same reasoning: a content payload travels to every peer as DATA,
so it cannot carry a function, and the function is registered in CODE, keyed by the id of an item this mod
registered. What an item's own declaration carries is the flag; what a mod authors in code — a
[mod-authored action](glossary.md) — is what runs behind it.

```csharp
[CuoMod("field.medicine", Permissions = ModPermission.RegisterContent | ModPermission.AuthorEffects)]
public sealed class MedicineMod : ICuoMod
{
    private IModContext _context = null!;

    public void Bind(IModContext context) => _context = context;

    public void Initialize()
    {
        // The item's content goes first — only its owner may author its action, and
        // the two flags are what the game's own gates read.
        _context.Content.TryRegister(new ModItemDefinition
        {
            Id = "field_dressing",
            DisplayName = "Field dressing",
            Usable = true,
            UsableOnLimb = true,
        });

        _context.ItemActions.TryRegisterUse("field_dressing", context =>
        {
            context.Item.AddCondition(-0.25f);
            context.Body.AddVital(ModBodyVital.Happiness, 2f);
        });

        _context.ItemActions.TryRegisterLimbUse("field_dressing", context =>
        {
            if (context.Limb is not { } limb)
            {
                return; // the native limb call always names one; this is the compiler's null, not the game's
            }

            limb.AddVital(ModLimbVital.BandageSlow, 0.5f);
            limb.SetVital(ModLimbVital.Bleed, 0f);
            context.Item.AddCondition(-0.25f);
        });
    }

    public void Start() { }
    public void Update() { }
}
```

- **Registration**: `context.ItemActions` (`IModItemActions`), one function per native delegate —
  `TryRegisterUse` stands where `ItemInfo.useAction` stands (the using body and the item, run by
  `Body.UseItem` / `Body.UseItemInHand`) and `TryRegisterLimbUse` where `ItemInfo.useLimbAction` stands (the
  treated limb and the item, run by the wound view). Registering one and not the other is supported: the
  other half keeps the reporting no-op, so the gesture is well-defined rather than a null the game would
  throw on.
- **Permission**: the same `ModPermission.AuthorEffects` the liquid half uses — it is the "this mod authors
  behaviour" capability, not a per-content-kind one. `CanRegister` reflects whether this mod copy declares
  it, and every registration call enforces it again.
- **Ownership**: the item's content must be registered FIRST, by this mod, as `ModContentKind.Item` — an
  action whose item this mod has not registered is refused, and so is a second function for a half already
  registered (refused, never replaced). A vanilla item is not addressable: that is a content override, a
  different capability.
- **Reachability**: both native calls sit behind a flag on the definition, so an action the game's gate can
  never reach is refused rather than filed — a use action needs `Usable`, the flag BOTH of the game's use
  call sites require (`Body.UseItem` behind `if (item.Stats.usable)`, `Body.UseItemInHand` behind
  `usable && usableWithLMB`), where `UsableWithLmb` only adds the left-mouse entry point; a limb action
  needs `UsableOnLimb`, which is also the flag that makes the game offer the item on a limb at all. The
  liquid half carries the same rule on its limb side — `healthUsable` or `injectable` gate `onHealthUse` —
  and none on its drink side, whose call site no flag of the liquid's gates; what differs between the two
  families is the ANSWER, a refusal here against a load-time report there, because here it is the
  registration that mismatches the definition.
- **Isolation**: the use half is refused when the definition already carries a `Tool` or `Gun` behaviour,
  because one item has one use action and the definition's own data is what decides which one stands —
  never which registration happened to run last.
- **The function**: `ModItemAction` — `(IModItemActionContext) → void`, the same delegate for both halves.
  It runs on the main thread, once per native call, on the client the gesture was performed on, and it must
  not throw: the framework catches and logs with the mod id, and the gesture then completes without the
  action.
- **The context**: `ItemId`, `OwnerSteamId` (the local player, read live — 0 while the local identity is
  not established yet), `Item` (`IModEffectItem`), `Body` (`IModEffectBody`, the very accessor a liquid
  effect gets, because the game hands both families the same body), `Limb` (the limb the native call
  named, null on the use path), and `NativeObject`.
- **The item's named operations** are small on purpose, and the census is why: of the 195 delegates in the
  game's own item registry, the only ITEM field they write is `Item.condition` (78 of the use actions and
  22 of the limb actions; one item drives `decayMultiplier`, which is a mechanism rather than an effect).
  So `context.Item` carries `Condition`, `AddCondition` (the plain field arithmetic the game's own items
  perform) and `SetCondition` (through the game's own `Item.SetCondition`, which scales a liquid
  container's contents to match). Everything else those delegates touch on the item — a sprite swap, a
  sound, a replacement object, a component lookup — is engine work and is reached through
  `context.NativeObject`. The census is in `docs/backlog/done/mod-item-authored-actions.md`.
- **The body and limb write surface is shared with the liquid effects** — the same `IModEffectBody` /
  `IModEffectLimb`, grown from what the game's own shipped liquids AND items write, so an item action is
  not limited to a second, smaller list.
- **Cross-player use follows the game's own data.** A mod limb item enters CUO's cross-player limb-tool
  chain with no id table and no wire change, because that chain asks exactly the pair this surface
  installs (`usableOnLimb` and a non-null `useLimbAction`) and runs the delegate on the treated player's
  own client. The cross-player solid-food chain asks a different question — it reads the item's own
  delegate BODY for a call to `Body.Eat` / `Body.Drink` — so a mod-authored use action is not claimed by
  it; a mod item that feeds a body is used locally.
- **A mod item stays a plain `ItemInfo`.** The item content provider never builds a `LiquidItemInfo`, and
  that type is what the drink, injection and topical chains select by — which is also what keeps a mod item
  off the one CUO path that runs an item's own `useAction` against ANOTHER player's body on the OPERATOR's
  client (`RemoteDrinkUseHandler`, whose subject is a liquid container), and therefore what makes
  `OwnerSteamId` always the local player on this surface. A mod limb action that installs a `SplintLimb` or
  a `TourniquetScript` is a different matter: that item then becomes an
  [applied item](glossary.md) — a family the framework decides by component type, with everything that
  family carries.
- **`NativeObject`** is the engine-typed escape hatch: the item's `GameObject`, with the body's on
  `IModEffectBody.NativeObject` and the limb's on `IModEffectLimb.NativeObject`. Same rules as the liquid
  half's: the object of the state THIS client owns, Unity null semantics (`== null`), and a mod that uses
  it declares what it binds (`NativeBinding`).
- **Consistency**: the registration is LOCAL to each peer's copy of the mod, and no wire message is added —
  the handshake's id, version and permission parity is what makes "same content, same code" true.
- **Stability**: `IModItemActions`, `ModItemAction` and `IModItemActionContext` are **experimental**;
  `IModEffectItem` and `IModItemActionContext.NativeObject` are **advanced**, because they follow the
  game's own item field and objects.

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
- **Run and layer**. Call `TryGetRun(out run)` to read the current committed run baseline on this client. It gives the run ID, zero-based layer index, biome depth and tutorial state. A drill pod can advance the depth by two and the layer index by one. The read returns false until a baseline is available. This API is `Experimental`.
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

- **Scope**: `IModNativeApi` is a permission-gated registry of named native operations, each reached
  through its own typed projection. The Runtime never exposes arbitrary reflection or direct access
  to game assemblies; only the Game Adapter registers operations, and only those operation ids are
  invokable. There is no untyped way in: an operation's result is declared by the signature of the
  method that reaches it, never as an `object` the caller has to downcast.
- **Permission**: invoking requires `ModPermission.AccessNativeApi`. `CanAccess` reflects the declared
  flag; every projection also enforces it (false with a log otherwise).
- **Values**: an operation's result is a framework DTO (`IModNativeLocalPlayerState`) or a `ModValue`
  (see [Values](#values) — its `Binary` leaf is where a byte payload belongs); a raw `byte[]` appears
  in no signature. Unity objects, game-assembly objects and arbitrary object graphs never cross the
  Game Adapter seam.
- **Registered operation in this slice**: `local.player.state`
  (`ModNativeApiOperations.LocalPlayerState`) returns the local player body's position, vitals,
  consciousness and derived alive/conscious flags as `IModNativeLocalPlayerState`. It is read-only and
  local-only: no wire message, no authority change.
- **Adding an operation**: it costs one typed method on `IModNativeApi`, its counterpart on the
  Runtime → Game Adapter seam, a constant in `ModNativeApiOperations`, and the id recognised in the Game
  Adapter's `IsRegistered` — that last one is what keeps `CanInvoke` truthful. That is deliberate — the
  reviewed contract shape, not a string, is what puts an operation in front of mod authors, and the
  baseline gate (`docs/contracts/abstractions-api-baseline.txt`) fails until the new signature is
  reviewed and recorded.
- **Policy boundary**: the first slice is deliberately read-only. Write and native-mutation operations
  are not registered until a concrete consumer exists and its sync/authority boundary is designed —
  the explicit escape-hatch policy decision: a curated allowlist, never open reflection.

## Runtime mod data

```csharp
// Local-only presentation/config/debug state: never leaves this process.
if (context.Data.TryDeclare("settings", ModDataScope.LocalOnly))
{
    context.Data.TrySet("settings", ModValue.Map(("volume", ModValue.Number(0.8))));
    context.Data.TryGet("settings", out var current);
}

// Shared state: the host owns the value; a guest keeps a mirror only after
// applying a host-originated value received over context.Network.
if (context.Data.TryDeclare("score", ModDataScope.Shared))
{
    var score = ModValue.Integer(42);
    context.Data.TrySet("score", score);                        // host only
    context.Network.Broadcast(score);                           // the same value, typed
    context.Data.TryApplyShared("score", value, senderSteamId);  // guest, in MessageReceived
}

// Host-authoritative state: the framework keeps no guest mirror.
if (context.Data.TryDeclare("hostSecret", ModDataScope.HostAuthoritative))
{
    if (context.Session.IsHost)
    {
        context.Data.TrySet("hostSecret", ModValue.Binary(secret));
    }
}
```

- **Scope**: `IModData` is a per-mod, process-local, **ephemeral** runtime store. It is not `IModState`
  and not a generic snapshot service. The mod declares each slot's scope once and then reads/writes
  `ModValue` values with the same caps as the durable state store (key ≤128, a value's encoding
  ≤64 KiB, ≤1024 slots per mod). A value is immutable, so a read hands back the value itself and a
  caller's later write to its own array cannot reach the stored slot — nothing to copy, in either
  direction.
- **No persistence and no automatic sync**: values exist only for the current process. Durable values
  belong in `IModState`; cooperative gameplay facts belong in CUO's typed kernel domains. The framework
  never sends a runtime data value — shared mirrors are applied explicitly by the mod from a value it
  received over `IModNetwork`, so there is no hidden JToken/JObject snapshot protocol.
- **Scopes**: `LocalOnly` — every network mode; any role may set/get/remove. `Shared` — only
  state-bearing modes (`Synchronized`, `Authoritative`, `RequiresAllPlayers`) and only when the mod
  declares `SendNetworkMessage` (the transport that makes a mirror meaningful); the host is the only
  writer and guests call `TryApplyShared` with the session host's SteamId to store a local mirror.
  `HostAuthoritative` — state-bearing modes plus `HostOnly`; the host is the only writer and reader in
  the framework store, guests get no mirror and must coordinate through `IModCommands` / `IModNetwork`.
- **Role gates**: `TrySet` and `TryRemove` on `Shared`/`HostAuthoritative` slots require the host role.
  `TryApplyShared` requires a guest copy, a `Shared` slot and a sender that equals the session host.
  These checks are logged and return false; nothing is silently ignored.
- **Migration mapping**: CUCoreLib's ad-hoc custom data and snapshot modules map to this seam by
  declaring a scope and then using the existing typed `IModNetwork` / `IModCommands` surfaces for
  transport. Do not port a generic JObject snapshot registry.

## Runtime mod status

```csharp
// Declare a typed body-formula status the GameAdapter knows how to project:
if (context.StatusRuntime.TryDeclare(
        "strength.potion",
        ModStatusScope.Body,
        ModDataScope.Shared,
        projectionKind: ModStatusProjectionKind.BodyFormula))
{
    var projection = new ModBodyFormulaProjection { MaxEncumbrance = 2f, Immunity = 5f, HeartRateOffset = 12f };
    context.StatusTransport.TryBroadcastBodyStatus(
        "strength.potion", playerSteamId, projection.ToValue());
}

if (context.StatusRuntime.TryDeclare("bleeding", ModStatusScope.Limb, ModDataScope.Shared))
{
    context.StatusTransport.TryBroadcastLimbStatus("bleeding", playerSteamId, limbSlot, value); // host only
    context.Network.MessageReceived += (sender, value) =>
    {
        if (context.StatusTransport.TryHandleStatusUpdate(sender, value))
        {
            return; // other mod-message traffic continues here
        }
    };
}
```

- **Scope**: `IModStatusRuntime` is the per-mod runtime counterpart to static `ModStatusDefinition`
  content. Values are ephemeral, process-local and keyed by `(status id, player SteamId, optional limb
  slot)`. The mod owns the value's own shape and version.
- **Scopes**: the same `ModDataScope` rules as `IModData` — `LocalOnly` for any role, `Shared` for
  host-write plus explicit guest apply, `HostAuthoritative` for host-only with no guest mirror.
- **Typed transport**: `IModStatusTransport` publishes committed shared values as versioned
  `ModStatusUpdate` frames over the existing `IModNetwork` channel. The host calls
  `TryBroadcastBodyStatus` / `TryBroadcastLimbStatus` (and the remove overloads); every side calls
  `TryHandleStatusUpdate` from its mod-message handler so guest mirrors are applied and removed
  automatically from a host-originated frame. The host consumes its own broadcast echo without
  re-applying. The frame itself is a value of the model whose field names are its contract (`id`,
  `scope`, `player`, `limb`, `schema`, `remove`, `value`), so a receiver that does not know a field
  ignores it and a frame missing one it needs is refused by name.
- **Guest request path**: this seam adds no framework command. A guest that needs the host to change a
  shared or host-authoritative status still uses `IModCommands`; the host command handler is the
  semantic validator and then calls a `TryBroadcast*` helper to publish the committed result.
- **Typed projection**: `TryDeclare` accepts an optional `ModStatusProjectionKind` (`BodyFormula` or
  `LimbPhysiology`). When set, the mod's status value should be the matching typed projection
  (`ModBodyFormulaProjection` / `ModLimbProjection`, built with `ToValue()`); the GameAdapter reads only
  those well-known field maps and applies additive overlays to the local vanilla `Body`/`Limb` after their
  native updates. No game or Unity type crosses Abstractions.
- **Projection scope**: body fields are `MaxEncumbrance`, `TotalEncumbrance`, `Immunity`, `JumpSpeed`,
  `AveragePain`, plus `HeartRateOffset`, `RespiratoryRateOffset` and `BloodPressureOffset`; limb fields
  are `BleedAmount`, `SkinHealth`, `MuscleHealth` and `InfectionAmount`. The circulation offsets are
  applied through a dedicated `Body.HandleCirculation` prefix/postfix seam: the previous offset is
  removed before the native formula and the current offset is reapplied after it, so those continuously
  recomputed values stay at native base plus mod offset instead of being erased every frame. The
  vanilla moodle row is fed by `ModStatusMoodleProjection` through `MoodleManager.AddAllMoodles`
  prefix/postfix patches, not an additive body overlay. Limb-scoped statuses can opt into one row per
  affected limb with `ModStatusDefinition.ShowPerLimbMoodles`, route limbs to distinct moodle
  descriptors with `LimbMoodles`, and use the moodle-level `LimbDisplayNameFormat` /
  `LimbDescriptionFormat` templates for limb-aware tooltip text.
- **Local moodle resolver**: `IModMoodleRuntime` lets a mod register one resolver per runtime status id.
  The resolver receives a plain `ModStatusMoodleRequest` (status/player/limb identity plus the mod's own
  value) and returns a static moodle id. The GameAdapter's local moodle-row projection calls it for
  each active body/limb presence and falls back to the static status/moodle routing when the resolver is
  absent or returns null. This is the CUO-safe replacement for CUCoreLib's `RegisterBody` /
  `RegisterLimb` callbacks: no `Body`/`Limb`/game delegate crosses Abstractions, and it is local-only
  presentation with no wire message.
- **Boundary**: `None` statuses are the mod's own value and are never interpreted by the GameAdapter —
  only body/limb projection statuses reach the vanilla layer, and the store change event is internal. No
  new `NetMsg` and no protocol bump: the typed frames ride the existing `NetMsg.ModMessage` channel, and
  no generic JObject snapshot is introduced.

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

- **Additive by construction**: the catalog consults a registered stage only after its four built-in
  ranks (exact canonical id, id prefix, bare path prefix, display-name prefix) and ranks the stages
  behind them in registration order, so a stage can only add candidates — it never displaces what the
  framework already completes. `ResourceLocationCatalog.MaxSuggestions` (20) stays the catalog's own
  cap, and an accepted suggestion is always the canonical id.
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

## Handshake consistency

The guest's declared mod list rides the handshake (`HandshakeMsg.Mods`). The host validates before the
member is created:

| Host has | Guest has | Verdict |
|---|---|---|
| `RequiresAllPlayers` / `Synchronized` / `Authoritative` | missing, SemVer-precedence-unequal, or permission-unequal | **reject** |
| any mode | same id but a different `NetworkMode` while either side is state-bearing | **reject** |
| `HostOnly` | missing | pass (host-side logic) |
| `ClientOnly` / `Cosmetic` | missing or a different version | pass (local surfaces) |
| — | claims `RequiresAllPlayers` / `Synchronized` / `Authoritative` the host lacks | **reject** |
| — | malformed list (empty or duplicated id, invalid mode/permissions, unparseable state-bearing version) | **reject** |
| discovery not yet run | anything | **"pending" refusal** — the guest's 1 s retry re-runs the check |
| any mode | same mod id and version, but a **different content set** | **report** — the member is admitted and the host records the difference, naming the mod and both [content fingerprints](glossary.md); never a refusal (the comparison cannot be complete enough to gate entry) |
| any mode | same mod id, a **different declared native binding** (a declaration against none included) | **allow / warn / reject** by the host's `NativeBindingParity` rule: allow is silent, warn (the default) admits the member and records the mismatch, require rejects — naming the mod and both declarations |

**Content parity** is reported, never judged, and that is a ruling rather than a gap. Each `ModInfoMsg` carries
the [content fingerprint](glossary.md) of the content its mod registered — the mod id, the content id, the
content kind and the schema version of every entry, hashed as one canonical text — and the host compares it
with its own, **per mod id**, for a mod both sides list; a difference is recorded with the mod, both
fingerprints and the mode, and the member is admitted. Equal id and version does not imply an equal
fingerprint: a declaration may compute its members, so two copies of one mod version can register different
content — an entry whose id depends on the machine, or a set that follows local configuration — and before
this comparison nothing noticed. Two things it deliberately does **not** cover, both of which a mod author has
to know. A computed member's own VALUE is never hashed (it is not stable enough to hash, and hashing it would
report differences that are not differences), so a definition whose values differ under an equal address set
is admitted silently, and the change has to declare itself: the mod version, or the entry's schema version, is
the only place it can be stated. And the comparison is taken AT THE HANDSHAKE, so content a mod registers
later (a `TryRegister` from `Update`) is recorded by the next save and compared with nobody. The absent value
is "this mod registered no content" on both sides, never an unknown one — so two content-less copies match,
content on one side only is a difference like any other, and a peer too old to report fingerprints reads as
"none" (pre-release every client in a session comes from this tree).

**Native-binding parity** is judged apart from those rows because it is a declared fact, not a network
contract. Each `ModInfoMsg` carries the mod's `NativeBinding`; the host compares it with its own
declaration **per mod id**, and only for a mod both sides list — a mod only one side lists has no
counterpart to compare, and the rows above already decide who may lack what. A blank declaration is
"none" on both sides (the same normalization discovery applies), so a blank and an absent declaration
are the same answer, while a declaration against none is a difference. The rule is the host's
`HostRules` → `NativeBindingParity` entry (`allow` / `warn` / `require`, default `warn`), editable on
the Online UI's admin page and through the console's `/gamerule native_binding_parity <value>` command. Warn is the default because the
declaration is new: a host that refused by default would lock out every session whose host updated
first, and an undeclared binding is invisible anyway. The comparison is exact after trimming (ordinal,
case-sensitive): two spellings that differ only in surrounding whitespace match, two casings do not —
a third-party author must spell the binding identically to pass a `require` host.

What parity proves: for a mod both sides list, the two sides' declarations agree, so a host that
requires it knows every admitted member either declared the same binding or was refused. What it does
**not** prove: an undeclared binding is undetectable (CUO takes no anti-cheat stance,
[The modification policy](modification-policy.md)), so a mod that binds the game without declaring it
passes every check; and an equal declaration does not prove equal behaviour — the same name may cover
different patches. A host that chooses `allow` carries the risk knowingly, and a `warn` mismatch leaves
the log line as its record.

Versions are strict SemVer, and for state-bearing modes the comparison is **precedence equality**
(build metadata ignored). Compatibility ranges are not inferred; the surface they would have to be
checked against is the stability levels in [The modification policy](modification-policy.md) and the reviewed
public surface in `docs/contracts/abstractions-api-baseline.txt`, enforced by `ApiSurfaceGateTests`.

**The identity block and its refusal.** Beside the mod list, every handshake declares the game build
(`Application.version`), the CUO build (`<version>+<commit>`) and the save/kernel schema this client
reads. Equality is the rule on all three, as it is on the wire protocol: a different game build changes
the native calls behind the same bytes, a different CUO build changes the message handling, and a
different save schema changes the archive layout. A mismatch is refused with the dimension named — the
host's log and the guest's own status line both say which value differed and both values — and the
member's session ends instead of retrying forever. A client-only mod difference never refuses; only the
identity dimensions and the state-bearing mod rules above do. Capability negotiation is not part of this
block yet: the future member is additive (an unknown capability is ignored by a peer that does not know
it), and its degradation rules belong to the adapter capability catalog's stages 2-3.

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
