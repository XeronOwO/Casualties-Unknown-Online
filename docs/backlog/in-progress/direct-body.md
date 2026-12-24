# Body ownership and recovery

- Status: In progress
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

**1a partial** On 2026-12-20, a sandbox host/guest pair ran build
`0.1.0+5cb30649005a7fcc44ec8c8cd80fe04c4e35cf51-dirty`; both clients logged
all 360 Game Adapter patch targets verified. Using the game-input acceptance
probe, host-only right movement changed the host's local `moveDirX` to `1`
and moved its body from x `5.836` to `6.085`. The guest saw the host clone at
the matching x with physics disabled; its own body stayed at x `-22.947`.
Guest-only crouch changed its local `crouching` to `true` and `moveDirY` to
`-1`; the host saw only the guest clone crouch, with physics disabled, while
the host's local body remained uncrouched. Full-window captures are
`../../.acceptance/direct-20261220-q/host-body-ownership-verified.png` and
`../../.acceptance/direct-20261220-q/guest-body-ownership-verified.png`.
This verifies only the sampled movement/crouch ownership path, not jump,
animation quality, or the other body reports. The remaining checks above are
still pending; this development probe is not a release acceptance run.

**1a bidirectional acceptance iteration (2026-12-22):** On build
`0.1.0+0eda3789e8841524f4b0602831fbaf33730c5678`, run f passed the original
`body-pose-ownership` case in a fresh IP-direct pair (15.9 seconds, 110 WinAPI
frames). Both clients alternated as owner while the other client's Online UI
was open. Walk and crouch affected only the owner and its unsimulated remote
clone; the viewer's local body stayed separate. Jump produced positive owner
velocity in both directions, and each remote clone followed. The run had zero
warning/error logs in the case window (whole run: host 1 warning/0 errors;
member 2 warnings/0 errors); the receiver-panel and gameplay views were
inspected. This did not reproduce mutual pose control and did not justify a
production sync change.

The case was then strengthened to assert animator parameters and two
consecutive settled-idle samples. Run g passed the walk/crouch/idle checks and
host jump, but timed out on all three staged member jump attempts. Its final
member state was grounded, standing, movement-enabled, with cooldown below
zero and near-zero jump velocity; this is not yet evidence of a production
sync defect. The current fixture now records input Down-answer counts/trails
and owner state after a timed-out attempt so the next run can distinguish an
unconsumed key edge from a game-side jump gate. Run h exposed an earlier fixture
assumption: the member spawned at `x=8.085`, where the staged right bind was read
(`moveX=1`) but produced no displacement; its owner and clone remained aligned.
The case had hard-coded rightward travel to leave the pod. Run i verified the
adaptive follow-up move for the host, but that move chose left from the host's
post-walk coordinate and crossed back through the pod. The fixture now chooses
direction once from the owner's starting coordinate and requires more than
three units of measured movement plus clone following before crouch and jump.
Run j passed that walk, then exposed a separate sampling race: it observed the
crouching flags before the owner and clone animation values crossed the
threshold, so a one-shot check failed at `bodyAnim=10.27`. The crouch wait now
includes both poses, animation thresholds and the viewer-local body. Run k
passed that check but failed to jump from the pod-side spawn. The identical
staged jump passed for the member on the settled shared floor in `layer-panel`
acceptance. Run l stopped earlier because the preferred right walk hit a
barrier at x `2.085` after staging a rightward movement vector. The movement
fixture now tries the opposite side after a bounded failed attempt. Run m
reached crouch release, but the idle predicate rejected matching owner/clone
values near 144. `CrouchAmount` is scaled by 10,000 in the display projection,
so that reading is about 1.4% rather than a continuing crouch. The idle
threshold is now 5% of that scale. The jump fixture uses the verified floor
staging and a separate post-stage input read, then waits for native velocity
and the remote clone under one monotonic deadline.

**1a revised bidirectional acceptance (2026-12-22):** Run n passed the revised
case on build `0.1.0+6612f5bcfd87696cfbf9bf2ab5f6e3eb35153b6a` in a fresh
two-client IP-direct pair. The receiver's CUO window stayed open during the
owner checks. In each direction, the first walk hit the pod boundary and the
opposite direction moved the owner at least three units; the remote body
followed and the receiver's own body stayed put. Crouch and release changed
the owner's local pose and unsimulated clone, while the viewer's local pose
remained separate. Both jump checks then used the shared grounded-floor
fixture and a staged `Space` edge followed by a separate input-state read.
The host's first edge produced upward motion (`jumpVelocity=3.588`, body
`y=-503.829` from the staged floor at `y=-509.385`) and its clone followed to
`y=-505.196`. The member's first edge was read but did not move the body; its
second edge produced `jumpVelocity=9.469` and the clone followed within 0.38
units. The case passed in 20.3 seconds with zero warning/error logs in its
window. The 53-second run logged three warnings outside the case and no errors.
This verifies the sampled ownership and jump path with the panel open. It does
not establish subjective animation quality, reproduce the
reported mutual pose control, or verify the remaining body reports. The
receiver frames show the whole game window, but the bodies are too small for a
reliable visual cadence judgment. Subjective walking cadence and the other
body reports remain open.

**1a follow-up run a (2026-12-24):** On build
`0.1.0+2dc21b5dc2940b7e046d5df2c5181afcd51fabb1`, the owned IP-direct pair
passed the host's walk, crouch and two-sample idle checks with the member's
CUO player window open. The host jump failed on all three staged Space edges.
The native input trail recorded `Space=1` and the answered-down count advanced,
but the host stayed grounded at `y=-509.385` with zero jump velocity and the
remote clone did not rise. The case therefore failed in-run after 42.1 seconds
including 27.5 seconds of shared setup. The 500 ms frame recorder captured 102
frames. The inspected member frame shows the centered player window covering
the avatar's screen area, so these frames cannot establish visible remote-pose
quality while that panel is open. This contradicts run n's prior jump pass and
does not isolate a production defect from a fixture or environment condition.
Keep 1a open. Compare the existing native jump path and run evidence before
changing gameplay code or repeating the pair.

**1a bounded jump-path diagnosis (2026-12-24):** The native `Body.Jump()`
requires the grounded/climb/grace/water gate and applies `actualJumpSpeed`,
which is reduced by `liquidSlipTime`. The current failed-run reading records
the grounded state and input answer but not the effective jump speed or whether
`wantsJumpInput` was consumed. Add those values plus frame, vertical velocity,
and the existing jump gates to the already-used `native-input-state` recipe.
Run d on the deployed `c652c3b5d` build confirmed all three host Space edges
were consumed by the native jump path: each post-stage reading had
`wantsJumpInput=false`, `grounded=false`, `jumpCooldown=0.25`, and positive
`jumpVelocity=actualJumpSpeed=25.895` with `liquidSlipTime=0`. By the terminal
sample about 2.2 seconds later, the owner was grounded again at the original
Y and the receiver clone was also at that Y. This rules out a missed input or
zero-speed launch, but did not distinguish a short local trajectory from a
remote-pose sampling gap. The focused follow-up run recorded peak owner/clone
Y and the count of airborne samples inside the existing pair poll. Keep
gameplay code unchanged because the paired result is intermittent rather than
a reproducible native defect.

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
reproducible native input or jump-speed defect. Keep 1a open for a later
representative visual cadence review, but do not change gameplay code or spend
another blind run on this result. Walk, crouch, idle and the machine-level jump
ownership path have current passing evidence.

**Report 10, controlled injury/heal probe (2026-12-21):** The boxed IP-direct
pair ran `0.1.0+6dad0ff25ea3477bfead6bcc8c68008aca748d00-dirty`. On the guest,
the game's native `Limb.ImpactDamage` produced a right-forearm wound (skin 67,
bleed about 9); as the wound accumulated, the local body reported fur blood
above the drip threshold and a full-window capture showed the red injury
vignette and injury indicators. The host's clone also showed nonzero bleed and
blood overlay. An earlier pre-heal sample on the guest had one active blood
particle at 5/s; later reads varied with the live bleed state, so the detailed
particle-visual check remains open. With the host's `allow_member_cheat_verbs`
rule enabled and announced to the guest, guest `/heal @s` was accepted. Two seconds later,
the guest's local body and the host's rendered clone both reported zero bleed,
fur blood, blood overlay, particles and emitter rate; all 15 air and 15 water
emitters remained present. The host's saved guest limb record showed skin 100
and bleed 0. The after-capture no longer showed the red injury vignette or
injury indicators. Captures: `../../.acceptance/direct-20261220-journey3/guest-before-heal-final.png`
and `../../.acceptance/direct-20261220-journey3/guest-after-heal-final.png`.
The first immediate member attempt occurred before the new host rule reached
the guest and was refused; after the announcement, the same command succeeded.
This is a development probe, not clean-build acceptance. It used a controlled
native wound rather than waiting for bleeding death; the death/revival branch
and visible limb-level decal/particle close-up remain pending. After the first
reset, another native wound again produced skin loss and nonzero bleeding, so
healing did not leave the wound path disabled.

**Report 10 follow-up plan (2026-12-24):** Add one registered acceptance case
that uses the existing `bleeding-patient` fixture on the member and leaves
death, presentation and recovery to the game. Wait for the member's native
death state, issue the host's accepted `/heal @a`, and verify all member limbs
plus the member body and host clone after particles settle. Keep the 15 air and
15 water emitters present, require no remaining bleed/overlay/particles, then
seed one fresh native wound and verify it appears locally and on the clone.
Capture both clients during the same isolated owned-pair run. Clean up the
test wound before leaving the case. This covers the missing death branch while
retaining the existing controlled-wound evidence.

**Report 10 visual follow-up plan (2026-12-24):** The first death/revival run
settled the machine-state checks, but its ordinary-distance frames leave a
limb-level visual close-up unresolved. Reuse the current registered case and
temporarily set each owned client camera to a closer orthographic size before
the native death fixture. Capture the death, post-heal and fresh-wound states
on both views, then restore both original camera sizes and heal the test wound
before the owned clients close. This is acceptance-only framing and does not
change player camera behavior.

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

The acceptance-only `Camera.main.orthographicSize` calls read the original
value as 24 and requested 3 on both clients. By the restore call, each camera
had returned to 24, so setting the property did not persist in the rendered
view. The captured frames still do not expose a reliable limb-level close-up,
so the earlier visual limitation remains open. This closes the death/revival
and cleared-effect state branch, not the full visual portion of report 10.

**1c partial, native liquid response (2026-12-21):** The same boxed pair ran
`body-fluid-forces` on both local bodies. With the same injected one-step
velocity, native water (`liquid=1`) returned `(4.575, 0.600)` and glowing
algae (`liquid=2`) returned `(4, 2)` on both clients. A separate host-local
water-source probe recorded the native `playerLiquidRagdollBar`/HUD meter
rising from about `0.45` at `0.98 s` to `1.00` at `3.95 s`; the body became
non-standing under the saturated push and the host's own `/heal` revived it.
The probe therefore confirms the push meter and its native response in this
setup, but it did not leave the character in a stable swimming state. A dry
rightward walk moved about `5.17` units in one second; the attempted water
comparison happened after the character had fallen and is invalid. This does
not establish whether multiplayer swimming resistance differs from solo.

**Glowing-algae X probe (2026-12-21, partial):** In the same isolated host,
the local body cell read `liquid=2` (glowing algae) before the native `X`
ragdoll bind was pressed. The body stopped standing and briefly shifted from
about `(26.92, 371.88)` to `(25.45, 371.69)`, then rose to about `y=378.98`
over the following seconds as the source cell cleared. This did not reproduce
a sustained fall through algae, but the local fill was transient and the
full-window capture is too dark to judge the body pose. Repeat in a visible,
stable native algae pool before closing this row.

**1c ownership-path audit and focused tests (2026-12-24):** The native
`LiquidAffect.FixedUpdate` path remains enabled on each client's own body and
limbs; `HostVitalsSuppressionPatches` skips it only for a `RemoteBodyDriver`
render clone. Host-owned fluid-cell simulation and the guest's replayed water
pushers are separate from local body drag. Mod-liquid touch also returns unless
the target is `PlayerCamera.main.body`. `CharacterHealthMsg.Stamina` feeds the
remote vitals snapshot, and the existing owner `LegSpeedMult` snapshot drives
the clone's movement-debility pose. The exhausted physical-swing path is
explicitly online-only in `BodyAttackPatch`: `MeleeRecovery` scales the native
cooldown below 35 stamina and writes the resulting value to
`PlayerCamera.lastAttackCool`. Focused liquid,
melee-recovery, pose and snapshot tests passed 16/16. This establishes the
source boundaries and pure recovery rule, but not the player's solo-versus-pair
water resistance, either visible meter, a stable-algae `X` fall, or the live
severe-exhaustion attack period. No production code changed from this audit.

**1c bounded live slice (2026-12-24):** Add one registered
`direct-body-liquid` acceptance case that reuses the existing
`body-fluid-forces`, `fluid-exposure`, `body-ownership` and `melee-fatigue`
recipes. The case compares host/member native water and algae impulses, reads
the two local algae exposure windows after a staged ragdoll, and compares a
full-stamina and severe-exhaustion native unarmed cooldown. It intentionally
records the exposure and body state even when the visible liquid meter or
sustained pool cannot be established, so the missing feel evidence remains
explicit instead of being hidden behind a passing setup check.

The focused run passed on the deployed `c652c3b5d` build in
`.acceptance/direct-body-20261224-h`. Host and member returned identical body
liquid impulses, water `(4.575, 0.600)` and algae `(4, 2)`. A native unarmed
swing reported cooldown `0.200` at stamina 100 and `0.345` at stamina 10.
Both clients read algae cells through the staged `X` ragdoll window and the
local bodies stayed alive with the expected emitter sets. This closes the
machine-level paired liquid and severe-exhaustion cooldown slice. The run still
does not prove a player's solo-versus-pair swimming feel, a sustained algae
fall, or a visual meter judgment. Those remain explicit residuals rather than
production defects.

The acceptance-suite project builds with 0 warnings and 0 errors, and the
focused acceptance selection, backlog run-sheet and persistence gates pass
40/40. The full normative suite reports 903/909, with six existing failures
outside this ticket in design-page citations, game-source line citations,
paired documentation hashes, document-size accounting, plugin code-sweep
coverage and fully qualified name rules. This batch adds acceptance and test
code only, so those repository-wide failures remain queued for their owning
work items.

**Report 11, noclip rider release (2026-12-21):** In the isolated pair, the
guest noclip rider initially followed the host at the expected back offset,
then snapped to the host's root on release. The cause was an explicit root
position write in the release branch. Removed that write and added
`CarriedBodyReleaseTests.RiderReleaseKeepsItsLastBackOffsetInsteadOfSnappingToCarrierRoot`.
The focused release suite passes 7/7.

The first post-change launch is not evidence: the acceptance launcher copied
the older active desktop plugin over a separately deployed sandbox DLL. The
current Debug/Pinyin/Acceptance build was then deployed to the active CUO tree,
verified against 58 files, copied into both official sandbox roots by the
launcher, and independently verified in both. On that loaded build, the host
was the local no-clip rider and the guest the carrier (the guest's `/noclip`
was refused while the host's member-cheat switch was closed). After the guest
moved right about 4.1 units, the rider was at `(4.435, 481.516)` and the
carrier at `(4.085, 480.616)`. Releasing the rider kept that `(+0.35, +0.90)`
offset, left its rigidbodies unsimulated as required by no-clip, and neither
body died. With no-clip then disabled, `body-ownership` read the released
rider's local rigidbody as simulated; the two bodies remained separated by
`0.35` horizontally and both stayed alive. Full-window captures are
`../../.acceptance/direct-20261221-carryfix-current/host-after-release.png`,
`../../.acceptance/direct-20261221-carryfix-current/guest-after-release.png`,
`../../.acceptance/direct-20261221-carryfix-current/host-release-normal-physics.png`,
and `../../.acceptance/direct-20261221-carryfix-current/guest-release-normal-physics.png`.
This is a live development probe, not a clean acceptance run. It verifies the
released position and physics hand-back for the sampled standing rider; it
does not reproduce the reported death, test a ragdolled rider, or cover every
carrier-ragdoll/disconnect boundary.

**Report 11b follow-up (2026-12-21):** Added a host-authoritative automatic
release request when the carrier is dead or unconscious. The local carrier
path uses its own body state; the rider path uses the carrier's replicated
health snapshot and deliberately waits when that snapshot is missing. A
one-shot guard prevents per-frame request spam, while the ordinary carry-stop
mutation remains the single relation-clearing path.

The isolated IP-direct pair exercised both directions through the real carry
request path. First the host carried the guest, then the host was forced to
`consciousness=0, brainHealth=1`: within the next probe the host's
`localCarries` and the guest's `localCarriedBy` were both `0`; the guest's
ragdoll/normal physics took over. The reverse direction (guest carrying host)
was then forced through the same state and both relations again cleared, with
the host returning to normal standing physics. Focused release tests pass
13/13. Natural animation and carrier death (brainHealth=0) remain separate
follow-up evidence; the current live proof covers the unconscious/ragdoll
boundary in both directions.

**Report 11b ordinary piggyback slice (2026-12-24):** The registered
`direct-body-carry` case passed on the deployed `c652c3b5d` build in
`.acceptance/direct-body-20261224-carry-b`. A fresh owned pair exercised both
directions through the native `carry-start` path. In the host-carrier direction
the host moved from `x=0.000` to `x=2.766`; its remote rider clone stayed
`isCarriedRider=true`, `pinnedToLocalCarrier=true` and `mountedToLocalCarrier=true`
with `pinCount=216`. The reverse member-carrier direction moved the member
carrier from `x=1.957` to `x=3.892` with the same rider marks and mount. Both
participants remained alive and conscious in the movement reads, and each
direction cleared `localCarries` and `localCarriedBy` after the native release.
The case window had zero warnings and zero errors on both clients. Captured
frames include the native riding-stop label, but the characters are too small
for a reliable cadence or limb-placement judgment. This closes the machine
slice for ordinary two-direction piggyback movement and release. Natural
animation quality, carrier death, disconnect release and the visual close-up
remain open.

**Report 13 code-path audit (2026-12-24):** The ordinary carried-item path has
one shared clone alignment helper. `CloneInventoryRenderer` calls
`RemoteItemSlot.Align` for both an existing and a newly materialized clone
item. The helper zeros the item local position, preserves the native hand-slot
scale compensation and applies `ItemInfo.slotRotation`; it also keeps the
backflip adjustment limited to the native non-hand slots. Directional hand
items have a separate `HeldItemDirectionPatch` that only overrides flashlight,
emergencylight and rangefinder clones after the first synced aim. The focused
held-direction and remote-presentation tests pass 19/19. This bounds the
machine/code path for a plant-fibre-like ordinary hand item, but it does not
replace the requested two-view screenshot judgment of anchor, offset and
rotation while turning. That visual row remains open.

**Current evidence blocker and recovery condition (2026-12-24):** The remaining
visual halves of reports 1a, 10, 11b and 13 share one acceptance limitation.
The existing per-call camera zoom probe reads the native orthographic size as
24 again on the next observation, and the current recorder has no same-frame
limb or held-item transform channel. The resulting full-window frames can
confirm a panel, label or overall body presence, but cannot support a reliable
cadence, limb-decal, hand-anchor or rotation judgment. No production change is
justified by that evidence. Recovery requires one acceptance-only capture path
that samples camera state plus the relevant limb/item transforms in the same
frame and emits representative owner and observer frames, followed by only the
affected visual scenarios. Until that path exists, these visual halves remain
open and the machine slices above remain the deciding evidence.

**Formatting follow-up (2026-12-24):** The earlier whole-solution format
findings in `DirectBodyCarryCase.cs` and `DirectBodyLiquidCase.cs` are resolved
by the repository's `.editorconfig` layout-preservation rules. The formatter
does not expand their intentional one-line guards or reshape object
initializers, and `dotnet format CasualtiesUnknownOnline.slnx
--verify-no-changes --no-restore` now passes. No behavior or acceptance result
changed in these files.
