# Chip surgery

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Case 47

## Design

A patient lying on the table can inspect wounds with the usual medical
binding and open the backpack without ending treatment. Opening and
closing either panel leaves the patient on the table and the operation
in progress. Nearby players see the same pose on every visit.

While treatment is in progress the patient cannot start riding a teammate
or be taken off the table by a carry request. This must also hold for a
menu opened earlier and for actions received over the network. Normal
interaction resumes on completion, cancellation or interruption. An
unrelated player keeps their normal controls.

See [`docs/design/mechanics/medical-view.md`](../../design/mechanics/medical-view.md).

## Run sheet

- [x] Allow the patient to open the medical panel with its binding and use the backpack during chip surgery. Prevent mounting another player from bypassing the operation, including stale menu actions and remote requests.

- [x] Repeat the operation. Both peers should see the patient lying on the table throughout, including the second attempt. Check cancellation, completion, interruption and restored controls.

## Implementation and evidence

The patient used to lose the medical toggle to a blanket patch and the
inventory binding to the native movement lock. The native medical action
now runs normally. A scoped binding check handles inventory while the
movement lock stays on. The host reserves the patient before publishing
the table state. Both ends exclude the patient from carrying and riding.
Observers sample the same lying animations as the patient on each visit,
then restore normal animation when the table releases the patient.

- Before the fix, a stale request committed a carry for either choice of
  patient in the paired regression. The corrected tests cover a stale menu,
  a request during an existing carry, denied permission, re-entry and a
  delayed disposal of the previous handle. All 269 focused tests passed.
- Run Acceptance case `chip-operation` with the Casualties Craft edition
  on a fresh direct-IP pair. The Release build based on `138aebf51` with
  this change matched all 61 deployed files on each sandbox. SHA-256
  prefixes were `C0E5C29EE58B` for Craft, `658F246790AA` for the plugin,
  `4DA4723082FC` for the adapter and `5239500967C0` for the runtime.
- The guest and then the host used the table twice. Each first visit
  ended through the table leave request. Both views left the lying pose
  and released the reservation before the second visit. On both second
  visits the head offset was (1.785, −0.043) on each peer, with the body
  and arm clips held at the patient position. Attempts from both sides
  left the players unpaired. Each patient opened and closed the medical
  view and backpack with the current bindings while movement stayed locked.
- The guest interrupted the second visit. The host finished the operation
  alive with one removed chip. Both clients exited the pose and restored
  movement and animations. The final case passed in 65.5 s. The fixture
  invokes the normal building use callback and stages the leave request.
  It does not exercise aiming at the table or a physical keyboard.

The Release solution built without warnings. All 9,024 functional tests,
1,010 normative gates and the solution format check passed.
