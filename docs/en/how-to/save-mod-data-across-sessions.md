# Save mod data across sessions

[Documentation](../README.md) > [How-to](README.md) > Save mod data across sessions

---

**After this page** your mod keeps its own small amount of data — settings, unlocks, counters — in the
host's CUO config file (`BepInEx/config/`), shared across worlds, and reads it back on the next run.
It also explains how to save values with one world. Read
[Declare permissions and host commands](declare-permissions-and-commands.md) first: the write needs a
flag from it.

## One table, one owner

`context.State` is scoped to your mod id: you read and write your own entry and nobody else's. A value is
a `ModValue` — the framework's typed data model (see [the mod API reference](../reference/mod-api.md)) —
so you hand it a value and it stores that value's encoding. What your fields mean, how they version and
how they migrate are still yours.

This table is shared across worlds; it does not follow one world, item or entity into a save. Use it for
mod-owned settings, unlocks and counters, not as a duplicate of facts CUO already owns. To keep a value
with one world, use the separate `context.WorldState` surface below.

```csharp
if (context.State.CanWrite)
{
	context.State.TrySet("loadout", ModValue.Map(
		("weapon", ModValue.Text("rifle")),
		("mags", ModValue.Integer(3))));
	context.State.TrySetSchemaVersion(2);
}

if (context.State.TryGet("loadout", out var loadout))
{
	// loadout is your own value; switch on context.State.SchemaVersion if it changed
}
```

A value is immutable, so both directions are safe by construction: nothing you do to your own arrays
afterwards can change what is stored, and what you read back cannot be changed by anyone else.

## Only the host writes, and only with the flag

`TrySet`, `TrySetSchemaVersion`, `TryRemove` and `TryClear` require the host role **and**
`ModPermission.WriteGameState`; `CanWrite` is true only for that combination. A guest copy of a
synchronized mod sees `CanWrite == false` and cannot read the host's table either. When a guest needs
something written, it asks the host — `IModNetwork` or a host command, as in
[Send a message to the other players](send-a-network-message.md) — and the host's copy does the
write.

## When it reaches the disk

- The host writes a versioned file at `BepInEx/config/CasualtiesUnknownOnline.mod-state.bin`, one
  atomic temp-and-replace per successful call.
- **Every write persists the whole table.** Write when the value changed, not per frame.
- The in-memory table is process-scoped and is loaded once, before mod discovery and `Bind`, so
  reading in `Bind` already returns last session's data.
- A missing file means empty state. A corrupt or unknown-version file degrades to empty with a
  warning, and a single stored value the framework cannot read back is dropped by name with its
  reason — never a startup crash, and never a guessed migration.
- The file records the mod id, the mod version of the last writer and your declared schema version.
  `SchemaVersion` defaults to 1 until you set it.

## Entries outlive a missing mod

If your mod is not loaded on the next run, its entry is preserved untouched, so the data is still
there when the mod comes back. The same holds for a mod that was removed from the mod list for one
session.

## Limits

A key is at most 128 characters, a mod holds at most 1024 keys, and a value's encoding is at most
64 KiB — plus the data model's own budgets (nesting, entries per list or map, text size). A call
that breaks a limit returns `false` and logs the path inside the model; nothing is silently truncated.

## Keep data with one world

`context.WorldState` is experimental and belongs to the active CUO world. `TryGet` and every write
require the host, an active world and `ModPermission.WriteGameState`; guests cannot read the host's
values. The Mod's schema version applies to its world and item values, and the Mod owns any migration.

```csharp
if (context.WorldState.CanWrite)
{
    context.WorldState.TrySetSchemaVersion(1);
    context.WorldState.TrySet("ritual", ModValue.Text("complete"));
    context.WorldState.TryGet("ritual", out var ritual);
}

if (context.WorldState.CanWrite
    && context.GameState.CanRead
    && context.GameState.TryGetPlayer(playerSteamId, out var player)
    && player.Inventory is { } inventory)
{
    foreach (var entry in inventory.Items)
    {
        if (entry.InstanceId != 0
            && context.GameState.TryGetItem(entry.InstanceId, out var item))
        {
            context.WorldState.Items.TrySet(item.InstanceId, "quality", ModValue.Integer(3));
        }
    }
}
```

To obtain an item id from the game-state projection, declare `ReadGameState` and use
[`IModGameState.TryGetItem`](read-game-state.md). `IModWorldItemData` accepts only CUO's existing
`IModItemState.InstanceId`; it does not give arbitrary
world entities a persistent identity. Unknown or terminal items cannot be read or written. The next
successful archive cut captures world and item values together. A write is not immediately durable,
and an item omitted from that successful cut does not retain its attached values. Restore isolates bad
rows from the kernel checkpoint and other Mods' rows. The framework does not automatically synchronize
these values to guests; use typed network messages or host commands for live sharing.

World-level and item-level values share the 1024-value-per-Mod limit. `WorldState.Keys` and `Count`
report world-level values only. Key and encoded-value limits still apply.

## Traps

- **Read the return value.** A refused write is otherwise invisible: `TrySet` answers `bool`.
- **Choose the store by ownership.** `State` follows your Mod across worlds; `WorldState` belongs to
  the active world. Do not copy facts CUO already owns into either table.
- **Keep the schema version out of your value.** `TrySetSchemaVersion` is stored as metadata the
  framework carries for you; your own migration code reads `SchemaVersion` back on the next run.
- **A guest that writes a local file is wrong by construction.** The host's copy is the table; a guest
  coordinates with it instead of growing a second one.

## Check that it worked

On the host, write a key and set a schema version, quit the game completely, start it again and read
the key back: the value and the version are the ones you wrote. Replace the contents of the file with
garbage and start again — the log carries a warning and the table starts empty, and the game still
starts. For `WorldState`, set a value, save the world, continue it and read the value from the restored
world. On a guest, `CanWrite` is false and a write returns false with a log.

## Related reading

- [Send a message to the other players](send-a-network-message.md) — how a guest asks the host to write
- [Register content](register-content.md) — the other half of what a mod brings with it
- [Declare permissions and host commands](declare-permissions-and-commands.md) — `WriteGameState` and host commands
- [Your first mod](../start/your-first-mod.md) — the lifecycle the reads and writes live in
- [How a world is saved](../internals/save-archive.md) — the archive this table is stored in
- [Read game state](read-game-state.md) — find an existing item instance id

---

[Documentation](../README.md) > [How-to](README.md) > Save mod data across sessions
