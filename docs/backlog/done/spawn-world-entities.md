# Spawning world entities

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Issue 7

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

An authorized player should be able to discover and spawn world entities, including traps, through both `spawn` and `summon`. Offer one combined list for the native command. Give the CUO command separate item and entity groups.

## Observations on `97b841330`

The host tried the literal ID `spike`. The entity factory received it and could not load a prefab. The native resource is `spikestabber`. A prefix should discover the correct ID before submission.

## Command flow

An operator can start typing the name of a trap or bandage immediately after
`spawn` and use Tab from the same list. A player who already knows a name
can type it directly. Both kinds use `<id> [position] [condition] [count]`.
The condition only changes items. A building still takes its count in the
native slot. Keep the familiar near-body pickup behavior for items.

For `summon`, offer `item` and `entity` first, then only names in the chosen
group. Guessing wrong must never give an unwanted item. Summoning places
one object and only the item form accepts a state document. Both commands
search IDs and localized names and insert full addresses. The issuer resolves
the cursor or player position before host authorization and creation.

The first draft applied the CUO grouping to both commands because they
share a creation service. That changed what a returning player could type
and discover. The original console and the extension have separate input
contracts. Check each against its own entry point before sharing any grammar.

Native `ConsoleScript.RegisterSpawnEntities` discovers objects with an Item
or BuildingEntity component. The old suggestions omitted built-in buildings.
The item path also captured every qualified ID passed to `spawn`. For
grounded buildings the native command records the cell below the requested
position. Without that assignment `BuildingEntity.CheckSeating` checks the
wrong cell and can destroy a trap when it becomes visible. Validate the
placement before creation and reproduce the anchor on replay.

## Ambiguous names

Resolve both kinds before changing the world or anyone's inventory. If an
input matches both an item and a world entity, refuse `spawn` and show
`/summon item <id>` and `/summon entity <id>` with the actual name. A
namespace can disambiguate different owners. An identical canonical ID in
both catalogs still needs the group. The selected kind must survive dispatch,
template lookup and replay. Keep both groups searchable even when their
names coincide. A complete multi-tile site is covered by the separate
[structure placement ticket](../in-progress/place-world-structures.md).

## Loose items and entity identity

A dropped item has a world position and an instance ID. An operator can
summon a bandage with `{Condition:0.5f}`, inspect it with `/data get cursor`
and change the same field with `/data modify id <id> Condition set 0.25f`.
Picking it up or dropping it changes the location of the same item. Containers
keep their children by reference to that ID.

Keep `item <definition>` as the direct way to create this entity. A generic
`casualties_unknown:item` wrapper would require a second way to specify a
definition and complete its state. Registering it as a building would also
give one object two replay identities. The existing item document already
covers creation, inspection and edits. A common entity selector over several
families could project that identity without adding a second creation record.

## Run sheet

- [x] Inventory supported entity families and their normal creation rules. Include help, suggestions, permissions and invalid IDs.
- [x] Check host and member creation, actual behavior, replication and late arrival. Preserve the normal item path.

## Verification on 2026-12-26 UTC

Passed the direct IP `spawn-entities` case in 42.2 seconds. Both clients
loaded `0.1.0+1f99c959490191f6b7dc76c900d23bcb246eaeb2-dirty` with 372
verified patches. Installed SHA-256 prefixes were `F14E2C0B3B0C` for the
adapter and `0BCE4728CEF6` for the runtime. A later edit to the Chinese
missing-ID prompt was checked by the catalogue and command tests.

- Start a fresh world. Before granting command access, the guest received
  a permission refusal. A spike trap without support was also refused.
  Both peers found 118 native entities. Of 130 roots with a BuildingEntity,
  12 did not qualify as independent, addressable entity prefabs. The
  catalog requires the same root on reload and excludes item roots.
  Using the resource name separately from its translation key restored
  eight variants absent in the first run, including `sidestabberflip`.
- Build a wooden floor. The host used `spawn` for a spike trap and the
  authorized guest used `summon entity` for a bear trap. Both clients
  found one of each, seated on the floor with distinct matching creation
  keys. The guest disconnected and rejoined with the same keys and seats.
  Invoking the host's native spike action then marked it spent on both
  clients. This exercises the trap action directly, without a footstep.
- The host summoned a loose bandage through `summon item`. The guest
  read `Condition` at 0.5, then 0.25 after the host edited it with `data`.
  The same ID retained 0.25 on rejoin. Track the ID after release because
  a loose object can leave its initial position.
- The solution built without warnings. All 589 focused checks and
  948 normative checks passed. Scoped format verification passed with a
  workspace load warning.
  `NativeGameplayTests` and `ItemCompletionFlowTests` cover identical
  item and entity addresses, both registration orders, refusal before
  mutation and explicit selection. This collision used test catalogs.
  The live pair used native entities.

There were six host warnings during the case, two for rejected placement,
two for disconnect and two for carried-item reconciliation on rejoin. The
guest logged one sample item warning. Neither side logged an in-case error.
Guest Steam initialization failed before the direct IP session.
