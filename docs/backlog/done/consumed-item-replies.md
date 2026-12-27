# Final use of consumables

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Log review

## Design

[`docs/design/model/item-custody.md`](../../design/model/item-custody.md)

## Observations on `97b841330`

Last uses of two fruits and two pieces of meat received corrections after the local object disappeared. The host also rejected a duplicate destruction for one fruit. There is no proof of lost inventory.

## Player outcome

The player receives each bite once. A partly used portion remains
available to either player. The last bite removes that instance for
everyone. An older reply cannot refill it or reverse another bite.
Unknown items, other definitions and rejected operations retain
their normal checks.

On one fruit the guest reported a final use and then destruction
4 ms apart. The host wrote the new condition to its copy. Four
milliseconds later it reported native destruction, then rejected
the guest's destruction five milliseconds after that. The native
update destroys any item marked for removal at zero condition.
Only the acting side should send that removal.

## Run sheet

- [x] Follow final use through item correction and host destruction. Separate expected late replies from genuine missing objects and invalid changes.
- [x] Check the final bite and partial use on both sides under delay. Apply the effect and removal once without suppressing unrelated failures.

## Result

The actor lets native destruction send the removal. Publishing a
zero-condition use before that removal let other copies expire too.
Older replies cannot refill the same exhausted copy while native
removal or its host verdict is pending. An unrelated definition,
a refusal, a nonbreaking item and state-only changes retain their
checks. Another player's meal still uses its own outcome.

The solution built cleanly. All 1,635 focused tests passed, including
a 100 ms delay on the host reply to a guest. A second observer saw
one removal. The pending filter cleared on settlement and refusal.

Run `final-use` on a fresh owned direct pair. Both loaded
`0.1.0+09495af22-dirty` (plugin SHA-256 prefix `5DD473F0B2B8`,
adapter `629E74122BE1`, runtime `1079D9C460E2`, 375 verified patch
targets per process). With either player taking the first bite,
each saw one fruit at 0.4997–0.4999 condition. The other finished
it. Each bite added 3.5 hunger. Two guest bites in one frame added
7. Guest animal meat added 7.5 and host experiment meat added
12.5. Both peers recorded all five instances as terminal with zero
scene copies. Neither logged a warning or error during the case.
The live test drives native world-item use. Delay is simulated
in the transport test.
