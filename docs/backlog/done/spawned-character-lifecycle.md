# Spawned characters

- Status: Done
- Priority: High
- Playtest: 2026-12-26 / Issue 10

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md` and
[remote bodies](../../design/surfaces/remote-body-presentation.md).

## Expected outcome

Remove `spawncharacter` from multiplayer. Keep the original single-player
command and normal character selection intact. The command produced
unowned bodies, inconsistent views after joining and health warnings
for the wrong character.

## Player expectations

Before hosting or joining, a local player can still use the original
game console. Creating a room puts even a lone host under multiplayer
rules. From that point neither host nor guest should see or execute
this command. Starting a normal run should still create a playable
character. Joining later should add just that player. Leaving the
session should restore the original console.

A command that brings another character into a shared world needs a clear
purpose. Nobody should hear a personal health warning from a body they do
not control. A person joining later should encounter the same characters
as everyone already there. If a character remains in play, make its
controller, available interactions, targeting and lifetime clear. A player
looking for a teammate should not mistake an inert duplicate for one.

## Run sheet

- [x] Trace initial health, audio ownership, control, interactions, target selection and late join visibility. Compare the supported entity creation path.
- [x] Resolve the command’s purpose. Retire it in multiplayer.
- [x] Check discovery, help, completion and execution on both peers, including relayed commands and a later join. Verify the original solo entry remains usable.

## Investigation on 2026-12-26 UTC

Reproduced the split world and misplaced audio in two fresh direct IP
sessions. Both peers ran
`0.1.0+537bd58e5347fe2c3db8fc0f0a7ef1fc97e630c6-dirty` with 372 verified
patches. Each started with one camera body, one remote proxy and no
other bodies. Identify the player by `PlayerCamera.main.body` and the
proxy by `RemoteBodyDriver` on a parent.

1. On the host, run `/spawncharacter <kind> player` for 0, 1 and 2.
   Both peers gained three extra bodies in total. All had blood pressure
   120, oxygen 100 and brain health 100 at creation. Rejoin the guest.
   After 30 seconds the host still had all three, none critical. The guest
   had zero. Both still had a player and one proxy. Setup took 28.5 s
   and the diagnostic took 34.0 s. There were no errors. Three host
   warnings covered disconnect handling and item custody on rejoin.
   One guest warning concerned the example consumable.
2. In the second session create kind 0 once and start `sound-log` on
   both clients with `match=heartthump`. Set blood oxygen to 35 on the
   host's extra body alone. Only that body entered critical condition.
   Both players and the guest's copy stayed at 100 oxygen. The host
   played `heartthump-heavy` within 0.33 s. The guest recorded no beat.
   Setup took 28.8 s and the diagnostic took 4.2 s with no warnings or
   errors. This isolates the audio path. The cause of deterioration in
   the reported world remains unknown.

`PlayerCamera.Awake` binds a selected body to player controls. The
native console only instantiates and positions a prefab. Its circulation
loop can play a personal warning whenever that body is critical. Each
recipient runs that loop independently. A one-time layer instruction
assigns no player identity, interaction owner or persistent world ID.
Player selectors require members in the world. The entity creation path
requires a reloadable building entity. Neither represents these bodies.

## Decision

Retire multiplayer creation of these unowned characters. Ordinary player
bodies, selection, spectator targets and supported world entities retain
their existing behaviour. A failed multiplayer invocation must leave both
peers with their original bodies, no new critical sounds and no players
or targets to reconcile when another member joins.

## Implementation

The room boundary is `SessionActive`. Keep the native table intact for
offline play. In a room both the native editor and the CUO console omit
the entry. The native editor routes direct input, binds, aliases and
repeated commands through the same check. Remove the command handler,
position parsing, argument suggestions and translated help. The host
can no longer dispatch a layer action for it and recipients reject the
former instruction even with valid arguments and the current world
generation. No change to the game's own character factory or to the
item and entity catalogs is needed.

Five regression checks exposed the old routes. After the change the
solution built without warnings and 2,058 focused tests and 948 gates
passed. The scoped formatter reported a workspace warning and exited
successfully.

## Live result on 2026-12-26 UTC

Run `retired-command` on a fresh isolated direct IP pair. Wait until
the host sees the guest's selected subject before checking the roster.
An initial setup read the roster before arrival and stopped before
running the commands. Both clients loaded
`0.1.0+761270ca42e9dfc74dc97f543315e5d2074450e0-dirty` with 375 verified
patches. Adapter and runtime SHA-256 prefixes were `B6952E6DDB27` and
`79DC095CF7A6`. Shared setup took 3.2 s. The passing case took 94.1 s
including its 20.0 s setup.

- The host and a guest with cheat permission received unknown-command
  feedback for direct entry, help, mixed-case native input and native
  repeat. Neither saw a candidate, Tab result or argument description.
  The adjacent `spawncategory` command still completed. The same check
  covered the retired dune mode. Tests covered configured aliases,
  unprivileged callers and the old host instruction.
- Each side had two bodies after the commands and again after rejoining
  the same run. The host played Dune and saw Milky. The guest played
  Milky and saw Dune. The rejoin required no new confirmation. No extra
  body existed to produce a heartbeat. This check counted bodies and did
  not measure audio. A host alone in the room still received a refusal.
- The former guest then started a world with CUO loaded and no session.
  Native lookup returned one row, Tab and the argument description.
  Executing `SpawnCharacter 2 player` increased the body count from
  one to two. This confirms that solo creation still works.
- No errors occurred. The host logged four warnings for the two departures
  and one for an example item. The guest logged three example item warnings.
