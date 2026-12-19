# Mod state, data and status

[Documentation](../README.md) > [Reference](README.md) > Mod state, data and status

---

Look up how your mod stores state and defines the ownership and lifetime of runtime data.

## Mod state

```csharp
context.State.TrySet("loadout", ModValue.Map(                // host-only + WriteGameState
    ("weapon", ModValue.Text("rifle")),
    ("mags", ModValue.Integer(3))));
context.State.TryGet("loadout", out var loadout);
context.State.TrySetSchemaVersion(2);
```

- **Scope**: `IModState` is scoped to the mod id — a mod can only read and write its own entry. A value
  is a `ModValue` (see [Values](mod-api-network.md#values)), so the framework can encode, bound and log it while the mod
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
- **World boundary**: this table is shared across worlds. Use `context.WorldState` for values owned by
  the active CUO world; do not use either store to mirror facts CUO already owns.
- **Metadata**: the file carries the mod id, the mod version (last writer) and the mod-declared schema
  version. `SchemaVersion` defaults to 1; the framework stores it verbatim and does not migrate.
- **Missing-mod policy**: an entry for a mod that is not currently loaded is preserved untouched, so
  the data is still there if the mod returns.
- **Safety rails**: key ≤128 characters, ≤1024 keys per mod, a value's encoding ≤64 KiB plus the model's
  own structural budgets. Errors are refused with a log naming the path inside the model, never silently
  truncated.

## World-scoped Mod data

`context.WorldState` stores a Mod's values with the active CUO world instead of in the cross-world
configuration table. It is experimental. `TryGet`, `TrySet`, `TryRemove`, `TryClear` and schema writes
require the host role, an active CUO world and `ModPermission.WriteGameState`; `CanWrite` reports that
condition. A guest does not receive the host's table. Values are captured by the next successful world
archive cut, not written to disk immediately, and are not automatically sent to guests.

```csharp
if (context.WorldState.CanWrite)
{
    context.WorldState.TrySetSchemaVersion(1);
    context.WorldState.TrySet("ritual", ModValue.Text("complete"));
    context.WorldState.TryGet("ritual", out var ritual);
}

// Declare ReadGameState if this id is resolved through GameState.
if (context.WorldState.CanWrite
    && context.GameState.CanRead
    && context.GameState.TryGetItem(itemInstanceId, out var item))
{
    context.WorldState.Items.TrySet(item.InstanceId, "quality", ModValue.Integer(3));
}
```

Use `IModState` for settings and progress that should follow the Mod across worlds; use
`IModWorldState` for values that belong only to the selected world. `WorldState.Items` attaches values
to an existing CUO item instance id (`IModItemState.InstanceId`), not to an arbitrary native object or
world entity. To resolve the id through [`IModGameState.TryGetItem`](../how-to/read-game-state.md), also
declare `ReadGameState`; item-data operations require the host permission and reject unknown or
terminal items.
Entries for items omitted from a successful archive cut are not retained. CUO does not create a
general entity identity or component lifecycle through this API.

The world and item values share a limit of 1024 values per Mod, in addition to the existing key and
`ModValue` encoding limits. `Keys` and `Count` enumerate world-level values only. The Mod owns the
schema and migration; CUO stores the schema version but does not migrate values. For live multiplayer
sharing, use the existing typed network or host-command surfaces explicitly.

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

## Related reading

- [The mod API contract](mod-api.md)
- [The modification policy](modification-policy.md)
- [Glossary](glossary.md)
- [Save mod data across sessions](../how-to/save-mod-data-across-sessions.md)
- [Mod networking and session compatibility](mod-api-network.md)

---

[Documentation](../README.md) > [Reference](README.md) > Mod state, data and status
