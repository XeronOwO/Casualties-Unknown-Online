# Spawned characters

- Status: Review
- Priority: High
- Playtest: 2026-12-26 / Issue 10

## Design

[Remote body presentation](../../design/surfaces/remote-body-presentation.md) in `docs/design/surfaces/remote-body-presentation.md`.

## Expected outcome

A `spawncharacter` result appears near death and the host hears a critical heartbeat. A later member cannot see it. Establish what the created character is for and how it should be controlled, interacted with and addressed through selectors.

## Player expectations

A command that brings another character into a shared world needs a clear
purpose. Nobody should hear a personal health warning from a body they do
not control. A person joining later should encounter the same characters
as everyone already there. If a character remains in play, make its
controller, available interactions, targeting and lifetime clear. A player
looking for a teammate should not mistake an inert duplicate for one.

## Run sheet

- [x] Trace initial health, audio ownership, control, interactions, target selection and late join visibility. Compare the supported entity creation path.
- [ ] Resolve the command’s utility explicitly. Verify every retained behavior, synchronization and cleanup. Removing a symptom alone leaves the decision open.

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

## Decision needed

Keep this issue open until the intended role is settled. Retiring the
multiplayer entry leaves normal character selection intact. Keeping a
practice subject or a controllable character requires different ownership,
interaction and targeting rules. Once the role is chosen, verify creation
or retirement, control, audio, interactions, selectors, rejoin and cleanup
on both peers. The two reproductions above describe the defect.
