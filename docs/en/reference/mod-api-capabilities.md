# Mod API capability map

[Documentation](../README.md) > [Reference](README.md) > Mod API capability map

---

Use this map to choose a CUO contract before reaching for game internals. It separates shipped surfaces from gaps; a gap is not a promise that the capability already works.

## Capability map

| Author task and lifecycle point | CUO surface today | Ownership and limits | Remaining foundation |
| --- | --- | --- | --- |
| Declare items, liquids, recipes, tiles, structures, buildings, moodles and statuses before the content binder runs. | `IModContent` and typed definition interfaces; the content catalog validates ids and registration. | A definition belongs to its declaring Mod. Runtime creation and authoritative world changes still use their corresponding framework operations. | Embedded asset loading and a general settings store are not framework contracts. Mod-local files remain Mod-owned. |
| Run custom item actions or attach behavior to authored buildings. | `IModItemActions`, effect APIs and `IModBuildingRuntime` prefab/instance hooks. The Game Adapter binds registered behavior types. | A Mod owns its behavior implementation. CUO does not pass Unity/game objects through Abstractions. | There is no general entity-component lifecycle contract for arbitrary items and world entities. Creation, update, removal and scene teardown need one shared owner before CUO can promise them. |
| Keep values between sessions, or keep data on a particular world object/item. | `IModState` persists a typed per-Mod table across worlds. Experimental `IModWorldState` and `IModWorldItemData` store world values and values keyed by an existing CUO item instance id in the host's world archive. `IModData` and `IModStatusRuntime` remain process-local. | World and item data require the host, an active CUO world and `WriteGameState`; live sharing still needs explicit transport. | There is no general persistent identity or behavior lifecycle for arbitrary native entities. Item values use only CUO's existing item identity and are not a component-binding API. |
| Ask the host to make a gameplay decision and report the committed result. | `IModCommands` for host-handled requests; `IModPackets` for declared, typed messages with sender, direction and delivery rules. | Host owns shared world judgment. The guest requests; the host validates and applies. Framework payload and rate limits apply. | Each command still owns its meaning and validation. CUO does not infer gameplay rules from a Mod payload. |
| Read game facts or request reusable native operations. | `IModGameState` and curated `IModNativeApi` operations; spawn/placement services expose bounded typed operations. | Read models are snapshots. Native operations are explicit and permission-gated; arbitrary native objects are not exposed. | Add a native operation only when it has a reusable contract, authority rule, validation and failure behavior. Do not replace one Mod's patch with an unrestricted patch API. |
| Translate player-facing text and settings. | `IModLocalisation` resolves a Mod's own language catalogue. | Text is Mod-owned and selected for the local player's language. | There is no common player-settings UI/storage contract. A Mod may own its own settings until repeated needs justify a framework surface. |

CUO already supplies the host-authoritative command, typed packet, content, item-action, building-hook, status and curated native-operation surfaces described above. `IModWorldState` adds host-owned values to the active world's archive cut, while `IModWorldItemData` keys values by CUO's existing item instance id. Keep these distinct from `IModState`, which survives independently of a particular world. None of these stores automatically replicates values to guests.

## Stationary building interactions

A Mod with `WriteGameState` can call `context.BuildingRuntime.TryReserveOccupant(steamId)` on the host before starting a stationary interaction. A null result means the player is unavailable. The host refuses a reservation for either participant in a carry. A reservation prevents that player from carrying or riding another player.

Replicate the occupied player with the building state and acquire a local handle on each peer so the menus reflect that state. Dispose the handle when the player leaves the building, when the interaction ends or when the building disappears. Keep handles out of saves and packets. This API is experimental.

## Current persistence boundary

World and item values use bounded `ModValue` entries and the Mod's positive schema version. The host captures them with the regular world archive cut; each row is restored independently so a malformed Mod value cannot discard the kernel checkpoint or another row. Values become available through the Mod context after the world is selected. Writes are included in the next successful cut, not saved immediately. World and item values share a 1024-value-per-Mod limit; world `Keys` and `Count` exclude item values.

The item API relies on an existing CUO item instance id; unknown and terminal items cannot be read or written, and items omitted from a successful archive cut do not retain their attached values. This is not a general entity identity or deferred native-binding contract. Persistence still does not replace behavior lifecycle: creation, update, removal and scene/session teardown for arbitrary entities need a separate owner, while native bindings remain in the Game Adapter. Save paths, archive bytes and Unity objects are not exposed to Mods.

## Verification coverage

- Abstractions tests cover the public world-state contract and host permission boundary.
- Runtime tests cover world scoping, item identity, value limits, archive capture/restore, and malformed or duplicate row isolation.
- No arbitrary entity identity or native component lifecycle is claimed by these tests or APIs.
- The bilingual guides and examples describe only contracts present in the current source.

## Related reading

- [The mod API contract](mod-api.md)
- [Mod state, data and status](mod-api-data.md)
- [Mod-authored gameplay behavior](mod-api-behavior.md)
- [Save mod data across sessions](../how-to/save-mod-data-across-sessions.md)
- [How the world archive works](../internals/save-archive.md)

---

[Documentation](../README.md) > [Reference](README.md) > Mod API capability map
