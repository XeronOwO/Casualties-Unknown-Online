# Body ownership and recovery

- Status: Done
- Priority: Critical
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 1a | visual + machine | Alternate walk, jump, crouch and idle in both directions. Compare each local skeleton, input and remote pose, including with a remote panel open. |
| 1b | machine | Only one subject showers in a life support pod. Compare both bodies' contamination and disinfection, then swap subject. |
| 1c | machine + feel | Compare solo and paired water resistance, current stamina and its meter, X ragdoll in glowing algae and attack period while severely exhausted. Audit other body readers and writers crossing the same boundary. |
| 10 | visual + machine | Bleed to death and heal. Check wounds, limb decals, emitters and continuing particles on self and observer; a fresh wound must still work. |
| 11 | machine | Ride, move, dismount and change collision mode on each side without synthetic fall damage. Keep normal falls harmful. |
| 11b | visual + machine | Observe the rider and carrier in both views while idle, walking, turning and jumping. Preserve natural animation and keep the rider supported. Test automatic, safe release on carrier ragdoll, death and disconnect and check control recovery. |
| 13 | visual | Hold plant fibre and a second item; compare hand anchor, offset and rotation on both views while turning. |

## Verification

**1b, code-path correction and two-client acceptance (2026-12-22):** The
native `LifepodShower.Update` cleans and disinfects
`PlayerCamera.main.body` for three seconds after activation; replaying
`LifepodController.ActivateShower` on every peer would therefore treat each
observer's local body. The shared replay action disables the replayed shower
component before native activation, preserving the activation latch, sound and
particles while preventing the observer's treatment loop. The root fix is in
`e475b97b5`; the replay ordering and duplicate suppression have focused
regression tests.

The `shower-body-ownership` two-client acceptance case passed in both
directions on build `0.1.0+0eda3789e8841524f4b0602831fbaf33730c5678`. In each
fresh run, both local bodies were seeded to dirtyness 80 with no active
disinfection, then only one peer called the native shower button. When the
member triggered it, the member's body fell to dirtyness 75.74 and all 15 limbs
received 120 seconds of disinfection; the host's observer body stayed at
80.0004, with zero treated limbs, and its replayed shower was disabled. After a
fresh run, the host-triggered result was symmetric: host dirtyness 76.84 and
15/15 limbs disinfected; member observer stayed at 80.0003 with zero treated
limbs and its replayed shower disabled. The case passed in both directions
with zero warning or error logs in its window. This closes report 1b's
state-ownership check but does not verify shower sound/particle quality or the
other body rows.

The focused replay policy tests pass (8/8). The full solution build passed
with zero warnings or errors; the complete test suites passed (898 normative,
7,967 runtime), and whole-solution format verification passed. The live paired
acceptance above is the separate evidence for the native body behavior.

**1a jump-path reconciliation (2026-12-24):** The same-build run e passed the
host and member directions after the added failure summary was deployed to the
acceptance host. The host jump reached `y=-506.219` with velocity `14.508`
while its clone was at `y=-506.667`; the member direction reached
`y=-504.455` with velocity `4.522` while its clone was at `y=-505.830`.
The receiver's local body stayed at its original position and the open remote
panel did not prevent the owner/clone checks. Run d on the same game and mod
artifact failed all three host jump attempts after observing valid local
launches; run e then passed without a gameplay change. The two runs establish
an intermittent remote-pose timing or acceptance-window residual, not a
reproducible native input or jump-speed defect. The later images and owner input checks below cover the individual poses.

**Report 10 death/recovery acceptance (2026-12-24):** `console-heal` passed
on build `0.1.0+c652c3b5d035326393eb5816398255cae8fdb64b`. The fresh owned pair
reached the member's native death screen after the existing bleeding fixture;
the host `/heal @a` response used the dead-player path and the member revived
in place. The case read all 15 restored limbs. After one second, both the
member's own body and the host's member clone were alive with zero bleed, fur
blood, overlay, active particles and emission rate, while both views retained
15 air and 15 water emitters. A subsequent native limb injury restored local
skin loss and bleed and reached the host clone (42.396 bleed); the member's
frame again showed the game's red injury presentation. The case logged no
warning or error; the whole run had three warnings outside the case and no
errors. The suite took 50.8 seconds including shared setup, with both owned
clients closed by the runner. The raw report and 127 frames are under
`../../.acceptance/direct-body-20261224-c/`.

### Early liquid checks, December 21–24

The first paired `body-fluid-forces` compared identical initial velocity on both owners.
Water (1) gave (4.575, 0.600), glowing algae (2) gave (4, 2). After saturation the host
fell. Comparing that state with an upright dry walk was invalid. On `c652c3b5d`
(`.acceptance/direct-body-20261224-h`), a native unarmed swing took 0.200 s at stamina 100
and 0.345 s at stamina 10. Both clients read algae but both had set the cells themselves.
The later owner-only exposure and same-character comparison below supersede that setup.

Local `LiquidAffect.FixedUpdate` still acts on each body and its dynamic limbs. Only the remote
render clone skips it. Native `WaterPusher` works on the local trigger. The host owns the grid.
Mod liquid contacts also require the local camera body. `CharacterHealthMsg.Stamina` is read
for remote vitals, `LegSpeedMult` drives visible debility, and `MeleeRecovery` scales the online
cooldown below 35 stamina and writes the result to `PlayerCamera.lastAttackCool`. The 16
focused liquid, pose and recovery checks passed.

### Release and normal landings

In `.acceptance/direct-20261221-carryfix-current` the verified no-clip rider kept the
then-current (+0.35, +0.90) attachment across release and regained simulation after disabling
flight. The older launch with the wrong plugin is excluded. The explicit carrier-root write
on release is gone. `CarriedBodyReleaseTests` covers this boundary.
On December 21 each carrier in turn was reduced to consciousness 0 with brain health 1.
Both relations cleared and the rider returned to their own physics. On `c652c3b5d`,
`direct-body-20261224-carry-b` also passed native mounting, movement and ordinary release in
both directions without warnings or errors.

`BodyPatches` skips native ground contact only while the rider has an active driver.
`CarriedBodySimulationTests` and the zero-id driver check cover the hand-back. Release
clears the inherited velocity. Subsequent independent falls still reach the game's
`Body.HandleGroundedState` impact path. This is a code and regression check. No deliberate
fatal live fall is claimed.

**Report 13 code-path audit (2026-12-24):** The ordinary carried-item path has
one shared clone alignment helper. `CloneInventoryRenderer` calls
`RemoteItemSlot.Align` for both an existing and a newly materialized clone
item. The helper zeros the item local position, preserves the native hand-slot
scale compensation and applies `ItemInfo.slotRotation`; it also keeps the
backflip adjustment limited to the native non-hand slots. Directional hand
items have a separate `HeldItemDirectionPatch` that only overrides flashlight,
emergencylight and rangefinder clones after the first synced aim. The focused
held-direction and remote-presentation tests pass 19/19.

**Verification decision, December 24.** Use the paired movement, healing and riding cases to
sample the owner and the observer at the same action. Render a second camera into a temporary
texture around the live rig, including the actual scene, while recording camera, limb and item
transforms in that render frame. Preserve the gameplay camera. These close-ups complement the
ordinary window captures. Judge hand position and orientation across a turn, rider support through
idle, movement, turning and jumping, and blood removal and fresh injury. Read real body and
relation state separately for carrier death and disconnect. Compare local water response with
and without a peer and inspect the in-game stamina meter. Prior machine results remain valid
unless a change affects them. Six carry and liquid branches gained braces and passed format.

### Paired close-ups and controls, December 24

The first four rows used the verified Standard acceptance build `dc35931ec`, with an isolated desktop host
and boxed guest. Results are under `.acceptance/body-delivery-20261224-1352z`. Each client rendered a
temporary separate camera in the live scene and wrote a PNG and rig coordinates in the same frame,
under its own `saves.config/<role>/body-details`. Ordinary window frames remain under `frames`.
The frame counter belongs to one client. A pair of images records the same task phase, with independent
simulation, delivery and display times. No stock camera changes or system input were needed.

| Case and directory | Machine and visual evidence | Host and member warnings/errors |
| --- | --- | --- |
| 1a, `pose-heal-local` | `body-pose-ownership` passed in 15.4 s. Both directions alternated walk, crouch, idle and jump under bound input with the observer panel open. The 16 details show separate owner and observer poses with distinct upright, crouched and airborne silhouettes. The jump and walking frames need not show identical limb phases. | 0/0 and 1/0 |
| 10, `heal-carry` | `console-heal` passed in 22.2 s. Native last stand previously rolled the patient's brain health back to 80.433. The revised fixture starts with that single chance spent, then the native blood-loss path reaches death. The owner sees the death effect. Both post-revival images are clear, without persistent decals or bleeding. All 15 limbs, air and water emitters and the clean follow-up sample passed. A subsequent wound produced a new red flash on the patient and visible blood on the observer. | 0/0 and 0/0 |
| 11b, `held-carry` | Native movement, turns and jumps worked for each carrier. Each normal dismount cleared both relations and drivers. A mounted host recovered movement through actual input after the member carrier died and separately after the member left the session. The rejoined player was detached. The 62.1 s case includes restoration. | 2/0 and 1/0 |
| 13, `held-carry` | The 6.8 s hand test read `foliage` and `paincream` in slots 0 and 1, both at zero local offset and 0° and 315° respectively, with scale compensation on both bodies. At the left turn the observer was still facing right. The local anchor readings alone cannot close the visual row. | 0/0 and 0/0 |

In the earlier `pose-heal` run the evaluator truncated the embedded images. Later captures write locally.
In `heal-carry` the mounted clone was active under the carrier, so the outermost object's name missed it.
The four affected scene checks now identify a remote player by its own driver. After moving to the
shared floor, `carry-mount` saw an actual visibility refusal. The case now confirms sight on both ends
before requesting a ride. These failed setups do not count as body results. Each pair exited.

### Crouching and turning decision

At the low ceiling, the carrier's crouch was 1 and its observed clone's was 0. The game's body pass
forces crouching under an obstruction, while the next camera input can clear the boolean before the
sender samples it. Include the native visual amount at its halfway point in the shared flag, keep
immediate key input, and exclude climbing. Use the same rule for the local carrier anchor.
The initial flag-only implementation failed three of six pose samples. Before recording a turn,
wait for the observer's facing and crouch amount to agree. Retain normal fall damage, owner input,
the original physics and the existing message format. Verify the affected hand and riding views.

### Posture check and ride revision, December 24

The acceptance build `33771a559-dirty` included the effective crouch change. In `posture` the fixed
layer-end position placed both bodies under a low ceiling. Both views now had a crouch amount of 1.
The actor could not walk right past x = 0.0845. An 11-unit flat-ground condition subsequently excluded
the actual entry pod in `ground`. The fixture now remembers the native starting pose for each body and
uses observed movement, facing, grounding and the other client's crouch to decide when to capture.

In `native-start`, the hand check passed in 7.5 s, riding in 59.3 s and separate body input in 22.7 s.
Host/member warning and error counts were 0/0 and 0/0, 3/0 and 1/0, and 0/0 and 0/0 respectively.
Both processes exited. In `hands-right` and `hands-left`, plant fibre and the cream turned with the
correct hands, including the hand drawn behind the body. Both clients measured zero anchor error,
0° and 315° local angles and a horizontal scale sign changing together from positive to negative.

The two carrier directions passed movement, turn, jump, death and disconnection checks. However, the
`*-carrier-idle` and turn images show the heads and torsos almost superimposed. The 0.35 horizontal
and 0.9 vertical separation put both heads inside one silhouette. In a normal pose the head and feet
span about 4.5 units between their pivots. Move the rider's hips behind the upper torso and lower the
ride over a crouched carrier. Mirror the same attachment for both directions and both render paths.
Use the original compact attachment when the expanded one intersects terrain. Keep movement and
animation native, retain the mounted root on release and check actual movement after detaching.

### Current and exposure decision, December 24

A game continued in solo can already have moved water when hosting starts. The host called
`IncrMove` but decided which pushes to send from another counter starting at zero. Keep the game's
counter across the transition and send the exact movement that created each pusher. The four
new regression cases failed with the extra counter. All 52 fluid and field checks then passed.
Compare the same body's impulses on both sides of starting a session, observe the member receiving
host-only algae before pressing X, and check the native meter with current enabled. Remove
the fixed waits for melee recovery and liquid updates. The earlier double fill could mask lost cells.

### Release and meter decision, December 24

`rider-liquid` used artifact `0.1.0+33771a5596bd4bdbcc72e4eb091d7730ea03a664-dirty`.
The installed adapter began with SHA-256 `47C603A89EFDCD76` and runtime `FF1318876E1F5398`.
The same body's native impulses agreed across solo Continue and opening the game to the member
(47.4 s, 3/0 and 2/0 warnings/errors). Both carry directions, death and disconnect passed
(67.5 s, 2/0 and 1/0). The two views show separate heads and torsos at the wider idle offset
(-1.25, 1.45) and the mirrored (1.25, 1.45) after turning. Near the pod ceiling each uses the
available space at its own displayed carrier position. Contact and position can differ between
unsynchronised frames. The compact pose is still crowded. Keep the local attachment for release.

In the same pair, the member saw cell 0 change to 2 before X, and both players went from standing
to ragdoll in host-supplied algae. The host and member bars showed 0.90 and 0.81 while the bodies
read 0.90 and 0.81 respectively. A second exposure after X timed out. A physics query returned zero
nearby triggers even during measured bar drain, and the member was still down. Use the standing
bar's actual response to a current during the original exposure. Only WaterPusher drains that bar.
Do not require another waterfall after a player has already fallen.

A voluntary X fall leaves the carrier conscious. The previous automatic release only checked
health. Use the game's standing flag on the carrier's own client. Jumping keeps it set. Continue
to use only known health on the observer. Check both riders' collision switches across release
and active movement after a conscious carrier falls. These are separate from the prior forced
unconscious, fatal and disconnected cases.

### Final verification, December 24

`fall-and-current` ran on game 27388784 with the same dirty revision recorded above. The
54-file verification matched the final adapter (SHA-256 prefix `A6DA0C65D80B979C`).
Both clients exited after the 99.3 s suite. Use the recorded phase names in `report/timeline.txt`
with the side-by-side images and native `frames` captures.

| Report | Result |
| --- | --- |
| 11 and 11b | `direct-body-carry` passed in 60.1 s (2/0 host and 1/0 member warnings/errors). Both riders survived switching on flight, dismounting and restoring normal physics. During the reverse ride, switching off flight left the root unsimulated until dismount. Pressing X released the guest while the host was alive, conscious at 100, and no longer standing. Carrier death and disconnection also cleared both bindings and the rider walked again. |
| 1c | `direct-body-liquid` passed in 8.7 s (0/0 per client). The same owner in solo and after admitting a member, and each owner in the pair, matched the native water and algae impulses. Full and exhausted cooldowns were 0.200 and 0.345 s. Both stood in host-supplied type 2 before X. The host's moving bar read 0.73 at 0.74 reserve and the member's read 0.99 at 0.99. Both then went limp in the liquid and stayed alive. In the final two immersed samples the host rose from y 461.54 to 461.63 and the guest moved from 461.30 to 461.29. |

The window captures show glowing liquid obscuring the bodies. The effective fill, alpha, cell
and standing samples establish the corresponding state changes. This is a short exposure with
native currents. It covers the reported loss of resistance and immediate fall. It cannot measure
a person's subjective swimming feel, prove identical motion over long streams or establish
legibility from the green silhouette alone. The earlier forced-water and failed second exposure
remain excluded. No additional drag or artificial protection from independent falls was added.

Reports 1a–1c, 10, 11, 11b and 13 have the above bounded coverage. The separate visual comparison
of the ordinary pose, fresh injury, hand slots and both mounted views is recorded with each run.
