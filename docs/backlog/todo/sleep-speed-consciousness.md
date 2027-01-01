# Sleep acceleration

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Case 27

## Design

Offer three host settings for time acceleration during sleep or unconsciousness. Derive the default from native play.

Use one dropdown in the room rules. Each option describes the condition
that speeds up the world for everyone.

- **Everyone asleep or unconscious** includes a mix of sleep and knockouts.
- **Everyone asleep** excludes knockouts without sleep.
- **Never** keeps time at normal speed even while everyone sleeps.

An awake participant prevents acceleration in all modes. A live change
applies to the whole room, including later arrivals. Separate the native
single-player evidence for the default from the multiplayer participation
rules. Check who counts when a player dies, spectates, joins or leaves.

See [`docs/design/mechanics/sleep.md`](../../design/mechanics/sleep.md).

## Run sheet

- [ ] Establish the default from native time progression during ordinary sleep and loss of consciousness without sleep. Record the build and decisive evidence. Use the observed distinction to explain the rule in both languages.
- [ ] Reproduce simultaneous knockouts from turret head hits. Only the first mode should speed up the world in this case. Verify all three modes. Cover mixed sleep and unconsciousness, all asleep, waking, recovery and an awake participant.
- [ ] Change the rule during a session. Check the effective time scale on both ends, including on join, disconnect, reconnect and after restoring the room settings.
