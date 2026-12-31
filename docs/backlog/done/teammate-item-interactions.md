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

### Overlapping teammates

When two teammates overlap, the player right-clicks them, selects the other numbered name and sees which player will receive the next action. Each visible choice should have one light boundary, with the background world still visible. The border must leave selection to the button. Dismissing the menu should allow dragging to either player without changing recipients on release. Check the whole menu after switching targets, including the name selector and the actions. Distinguish active choices from graphics or internal controls on the same object.

When the person dragging an item also stands under the pointer, passing over
a teammate should keep the item moving. Pausing should offer the same choice
of recipients and panels as it does when the player stands to one side. An
already open personal backpack, trade or other local panel keeps the gesture.
With no eligible teammate, dragging over one's own body still opens the
native inventory. Releasing in the neutral area must leave the item in place.

In the three-client reproduction the player first held a reachable dressing
with no panel open. At the shared point both teammate bounds contained the
pointer and the native body test also hit. The local ring opened before the
quarter-second hover could finish. Keep native drag feedback during this
interval and prevent only the automatic opening of the local ring.

The first fix stopped every native body hit during a teammate hover. The
two-client check exposed a second ambiguity. A teammate's outer bounds can
also cover the exact centre of the person holding the item. Pointing there
must still open the player's own inventory. When the native body test hits,
compare the local inventory anchor with the nearest visible teammate centre
under the pointer. Keep the local ring if its anchor is closer. Tied centres
still allow the teammate choice, and opening the inventory explicitly keeps
it local. This comparison applies only before a wheel opens. It cannot
change the selected recipient, switch an open panel or redirect a release.

### December 31 findings and checks

The old menu check expected transparent idle rows. It missed the newer
low-opacity buttons with white outlines. After selecting the other name,
one frame still had twelve active buttons. Five belonged to the previous
recipient and had zero size. This did not establish that a click had gone to
the wrong player. Disable retired controls, panels and row containers
immediately, then let Unity destroy them at frame end. Check the position
and size of all four visible edges on every active button. The edges must
ignore raycasts. Both names and all five actions passed after the change.

Use fresh owned IP sessions on game build 27388784. The intermediate Debug
Acceptance All build `0.1.0+6d73c147d-dirty` matched all 65 deployed files.
SHA-256 prefixes were `3BB394FF2056AE7D` for GameAdapter, `4E033D978E005418`
for Runtime, `8341F76F682FEC0B` for the plugin and `8A424A5D0E2E6713` for
Acceptance.

- In `two-member-spectator` the pointer hit a native body and both remote
  bounds. The hint and two numbered names appeared with opacity near 0.42.
  A scroll changed the selection, sliding back restored it, and neither
  action opened a panel. A neutral release left the dressing on the ground.
  Switching spectators and losing the current target also passed.
- In a separate pair, `settings-page`, `online-window-review`,
  `player-color-picker` and `rule-templates` passed with no in-case errors or
  warnings. They exercised native tab and keyboard focus, both languages
  across seven pages, reopening the colour picker, and template save,
  preview, cancellation and application. The self-drag failure on that
  build prompted the centre comparison above.

### Retest after resolving the overlap

The final Debug Acceptance All build on game 27388784 also identified
itself as `0.1.0+6d73c147d-dirty`. Its 65 installed files matched the build.
SHA-256 prefixes were `3D3B596E355967CC` for GameAdapter, `96E76D3CA92EBF98`
for Runtime, `0F15B60278ABE116` for the plugin and `E18A08E83C2A25A8` for
Acceptance.

Run `direct-gestures,two-member-spectator,rule-templates` with a fresh
owned IP session. All three passed in 168.7 s including setup. There were
no errors during the measured windows or between them.

- Dragging to the local centre hit the native body and one teammate's bounds.
  Only the local inventory opened. A brief pass over the teammate opened
  nothing. The backpack sector kept its place while disabled, then worked
  when re-enabled. The chosen slot received the item once, and a full
  inventory left the last item on the ground.
- Seven active menu buttons had seven complete outlines. Both names had
  prefixes and only one was selected. A scroll and a slide selected each
  teammate in turn. The native body was outside that shared point on this run.
  The spectator controls still switched targets and handled a departure.
- The guest could only read the rules. The host saved, reopened, previewed,
  applied, replaced and deleted a template across languages.

The final `two-member-spectator` fixture places both guests at the host
after picking up the dressing. It waits for a teammate's visible centre
inside both bounds and a native body hit. Only placement is simulated.
The held binding, cursor, wheel and release use in-process input. The case
passed in a standalone 100.2 s run on the same build. At selection and
after scrolling the pointer still hit both remote bounds and the native
body. Two named choices remained visible, no backpack or chart opened,
and cancellation left the item on the ground. All three clients reported
zero errors from the suite marks through teardown. The launcher verified
configuration restoration for each process. These are local IP checks.
