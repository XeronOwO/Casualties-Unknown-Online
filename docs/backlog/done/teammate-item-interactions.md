- Status: Done
- Priority: High

# Use the right item on the right player without interrupting a drag

## Player tasks

A rescuer can start with a dressing in either backpack, inspect the patient's wounds
while holding it, pick a limb and complete the ordinary treatment. The dressing stays
with its owner until used. Both players see the cost and the result exactly once.
Putting an item away, using it, wearing it and treating a wound must remain distinct
choices. Keep ordinary pickup, self-care, empty-hand interactions and precise slot
placement available.

Review every player interaction for other gaps between a meaningful action, the
available gesture and what the game actually applies. Fix the gaps across equivalent
entry points. Preserve real restrictions such as reach, room rules, tool suitability
and body state. [Personal consent](../future/1.0-cross-player-item-use-has-no-consent.md)
remains deferred.

## Initial findings and design, 2026-12-30

At `fe0fc5d04`, [drag hover](../../../src/CasualtiesUnknownOnline.GameAdapter/CrossPlayerDragUse.cs)
opens a backpack for a local item and excludes remote inventory items. The ordinary
player menu expects a fresh press. Opening the wound chart closes the pack.
[Limb dispatch](../../../src/CasualtiesUnknownOnline.GameAdapter/RemoteMedicalOperationHandler.cs)
rejects the displayed item, and treatment sessions charge the operator. Removing
that first check alone cannot make the task work.

The independent player wheel owns the choice of action. Putting a medical shortcut
inside the backpack would force treatment through unrelated inventory access.
The backpack owns item placement and the wound chart owns limb selection.
Sliding to either panel preserves the drag. The wheel only chooses a player and
a panel. A shortcut to use the held item would duplicate the backpack centre and
could turn an attempt to choose a panel into consuming or equipping an item.
A release anywhere on the wheel cancels the choice. Keep the selected name visible
and let players distinguish overlapping bodies. Cancelling or losing a target
leaves the item untouched. A closed backpack under room rules must not block
treatment from the rescuer's own supplies.

Passing over a teammate, including a slow traverse, may light their outline but
must never open a panel. Rest on the same body to reveal the wheel with a neutral
centre. Move deliberately and settle over a panel to open it. Moving out dismisses
the wheel without releasing the item. Show the selected player's name and outline.
List the names under the pointer at opening, distinguish identical names and allow
a switch while still holding the item. Ignore later crossings and cancel if the
chosen player leaves. Test the exposed and shared parts of overlapping bodies.

The first prototype used rectangular actions around a dim disk. It read as a
button row and the visible disk gave no guidance about where to move. Draw each
action as a segment of one ring. Use the same arc limits and radii for the shape,
the highlight and the hit test. Show a neutral hole over the body, a clear seam
toward the name list outside the ring and a short fill along the selected rim
while waiting. Check the whole shape and its response away from label centres
at game scale. Keep the left and right halves fixed across item types, players and
access changes. A disabled destination keeps its place and explains why. It cannot
start a hold timer or take over the drag. Check both the neutral area and each
destination before and after a room rule change.

When several bodies overlap, show a scroll hint with the names. A wheel tick
selects the adjacent name in the visible order, wrapping at the ends. Keep the
pointer and the list still, clear any pending panel choice and do not silently
select the previous name again. A deliberate slide to a different row also works.
Suppress duplicate overhead names for these players. Use the native item
tooltip as a reference. Keep the backdrop light enough to follow motion behind
the menu, names and ring. Preserve white foreground detail. The old menu stacked
opaque framed buttons over a solid panel. Use one translucent backing, tighter
rows and a persistent selection mark. Keep the complete row clickable. Compare
on dark terrain and against a bright shaft, including long and duplicate names.
Resolve duplicate names against the roster. The menu previously put the number
before the name while the wheel put it at the clipped end and considered only
overlapping bodies. Show the same short ID first wherever players choose or
identify teammates, including the opened panel. Leave unique names unnumbered.
The open selector owns the pointer. Neither an item tooltip nor a local inventory
trigger beneath it may take over the interaction.

Track the operator, the item's current holder and the recipient separately. Resolve
the selected instance from authoritative inventory, including container contents.
Recheck reach, access, availability and the chosen limb before committing. When the
holder is also the patient, preserve both changes in the same character state.
The operator keeps control of the procedure. A display copy never becomes a world item.

## Run sheet

- [x] Trace the native actions and all multiplayer paths for inventory, equipment,
      bodily use, medical procedures and other player interactions. Record each gap
      or intentional restriction and cover the underlying failure with tests.
- [x] Make panel selection and the destination reachable during the original drag,
      including overlapping targets, blocked access, cancellation and lost focus.
- [x] Resolve item ownership through admission, use, partial progress, cancellation,
      depletion, release and replication. Exercise stale items and concurrent access.
- [x] Verify both roles, comparable actions and unaffected native routes. Drive the
      gesture from the item to its destination and check consumption and effects on
      both clients. Update the affected design pages and record results here.

## Implementation and verification

The shared interaction path now keeps the held instance separate from its operator,
holder and recipient. A target wheel appears only after a deliberate rest over a
teammate while an item is held. Its fixed backpack and medical halves remain in place
when a destination is unavailable. The wheel changes only the destination panel, so
ordinary backpack actions remain in the backpack and limb actions remain in the
medical chart. Name rows use one roster-wide short-number convention, suppress
duplicate overhead labels and support scrolling through overlapping players without
releasing the item. Leaving the target, cancelling, losing focus or selecting the
neutral centre leaves custody unchanged.

The native and remote paths now carry the item instance and its holder through
injection, topical treatment, drinks, food, equipment, limb tools, shrapnel,
prosthetics, CPR and ordinary placement. The host rechecks reach, access, target,
limb, stock and current item state before committing. A display copy cannot become a
new world item. The personal consent design remains deferred in
[the future ticket](../future/1.0-cross-player-item-use-has-no-consent.md).

On 2026-12-30, the installed development artifact identified itself as
`0.1.0+fe0fc5d049e4ae6b6c2c2263d0a203cbe2bc8d41-dirty` and matched 65 deployed
files. The solution tests passed with 951 normative-gate cases and 8,803 functional
cases. `dotnet format --verify-no-changes` and the acceptance-suite build completed
with no errors or warnings.

The first four-case live run passed `two-member-spectator` and `retail-food`. Its two
remaining failures were in the acceptance harness: the rule helper read the guest
before the host had applied the new room rule, and a timing-sensitive partial-wrap
assertion treated a valid interrupted wrap as a full dose. The harness now waits for
both rule views and checks the preserved partial state directly. A clean follow-up
run passed `teammate-wrap` and `direct-gestures`. Together these runs pass all four
affected cases, including blocked access, cancellation, overlapping duplicate names,
scroll selection, panel switching and an unaffected native food route. No acceptance
client remained running, and each managed BepInEx configuration was restored and
verified.

The remaining limits are intentional. Personal permission prompts, riding, PvP and
commands are separate work. The live checks use the managed development clients and
do not claim public-network latency or subjective visual taste beyond the captured
interaction states.

### Visual follow-up, 2026-12-30

The first translucent player-menu pass cleared the native row graphic completely,
which left the right-click actions without a visible boundary. Each player-menu
button now keeps a low-alpha fill and receives four thin white edge lines. Hover
and press use slightly stronger fills, while the hit area, row height and menu
placement remain unchanged. The focused `remote-backpack-nested` live case passed
after deployment, and the UI surface pin suite covers the outline contract.
