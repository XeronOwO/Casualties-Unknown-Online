# Online player and teammate actions have unclear ownership

- Status: Done
- Priority: High
- Category: Online UI / information architecture
- Source: Owner feedback, 2026-12-27

## Player outcome

Players should be able to find the roster, manage session membership when they are the host, and interact with a teammate from a context that fits the task. Each task should have a clear home, and the same roster or action should not be repeated across screens without a concrete user benefit.

## Scope

Review the complete related path across the Players page, the current Management surface, the ban list, the F6 interaction panel, the in-world teammate context menu, and any shared controls or settings that expose those tasks.

Retire the F6 panel, binding, preference and associated routes. Right-clicking overlapping
players already offers the names of the players under the pointer. That choice stays in
the menu. It gives no reason to keep a separate panel or a second hotkey.

Give member actions, bans, and read-only player information clear and non-duplicated ownership. Preserve host-only authorization, access to every necessary operation, and useful teammate interactions with a player in view. Do not assume that all actions belong on the Players page or move controls merely to reuse an existing surface.

## Player journeys

In a session, open Players to see who is present. A host who wants to change someone's access
can act on that person in the same place, see the result and reverse it. A banned person has
already left, so their entry must remain reachable without an online target. A guest browsing
the same roster sees no host actions. Changes to how the whole game works belong with the rules.

In play, right-click a visible teammate to open their backpack or use another physical action.
A name or direction marker helps locate a teammate. It must not let someone interact with a
player outside the view. Normal pickups retain priority. A stale click must never target someone
else. Backing out returns control without passing the same click into the world.

When eligible to watch, use dedicated spectator controls to start, change targets, enter or
leave permitted free flight and stop. This also works when the intended subject is outside the
camera view. Players must not need a teammate menu, a sleep panel or the roster to watch.

## Run sheet

- [x] Consolidate roster, grants and bans and remove F6, its preference and its binding.
- [x] Keep physical actions on the visible player and remove marker targeting and hidden candidates.
- [x] Separate spectator controls from teammate interactions and sleep. Preserve access and host policy.
- [x] Check both roles, overlapping bodies, off-screen projections, inputs and observation transitions.

## Design correction, 2026-12-28

The first review treated each operation found in the old panel as an independent player need.
It introduced marker targeting, kept an extra set of observation actions and then verified that
those paths worked. That tested the implementation choice and missed the duplicate entry points.
The earlier closure is withdrawn. Establish the task first. Check every remaining route against
the action's natural context and test that irrelevant routes are absent. A working shortcut
alone does not justify a second interaction surface. The F6 panel has no distinct job and
stays retired. Avoid introducing a new picker in its place. Use the spectator HUD in all
eligible states, including sleep, unconsciousness and death. Its controls should sit clear
of sleep and wake actions and remain usable when the selected subject leaves.

The [earlier roster decision](../done/player-page-information-only.md) reserves physical actions
for the world. A proposed expandable interaction row would have recreated that problem. Keep
Players for identities, connection state, the guest's own announced grant and host-only access
management, including existing bans. The rules page describes the session.

Keep the menu on the visible player. Preserve item pickup priority, sight checks and host
validation. Bind actions to the named member and dismiss them on departure. Riding, sleep and
observation each have their own HUD. Keep the name buttons inside the right-click menu. Retire the separate picker and its binding.

The current design reference is [docs/design/surfaces/member-menu.md](../../design/surfaces/member-menu.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

### Interaction boundaries

Removing the shortcut does not remove the choice between two people physically under
the pointer. Selecting the closest body by default keeps a single click sufficient.
When bodies coincide exactly, a tie break alone would make one teammate unreachable.
Offer just those overlapping bodies in the same menu, never a list of off-screen players.
Keep the existing entry from the [death screen](../done/dead-player-spectating.md)
and personal ending. Suppress the duplicate Watch action while that screen owns entry.
After entry only the independent spectator HUD changes targets. Check these tasks
against their own requirements before removing related controls.

## Acceptance

1. Inventory each related entry point and map the distinct tasks, user roles, and relevant session states before changing the UI.
2. Record the chosen task flow and why each remaining surface is needed. The decision must compare the F6 panel with the context menu and full window using the actual player tasks.
3. A player can find the roster without confusing it with host controls. A host can manage members and bans through one clearly owned path with no repeated roster or duplicate action path lacking a distinct purpose.
4. A player can still complete each retained teammate interaction through its natural context, with unavailable or off-screen bodies excluded. Spectator controls work without a world target.
5. Exercise entry, use, exit, and return for each changed surface in representative live UI contexts. Verify host-only operations remain unavailable to other members.
6. Remove any retired hotkey, setting, localization, documentation and registration routes, and add regressions for the selected ownership boundaries.

## Implementation and checks, 2026-12-28

The context menu now takes candidates from the visible part of the current pose and checks
line of sight. It repeats those checks before dispatch. Names in that menu only refer to
bodies under the original click. A member outside the view can still be followed from the
spectator HUD when the host allows it. Previous and Next disappear without a second target.
The sleep HUD handles sleep and waking. The native receipt still offers entry after death.
The initial ownership regressions failed against marker targeting and shared observation
controls. The focused tests now pass, including cycling both ways past missing targets.
The full build, 8,439 functional tests, 948 normative checks and format verification passed.

### First client checks

The verified installation of `0.1.0+a9108184aa85505c05c7d23e2ac493d2a1594e4c` matched
all 58 files. Three direct IP clients ran at 1280 by 770. In `merc-lifecycle`, the guest
followed the host from the personal ending and the standalone Return button restored
the paper with its Watch entry. Both Continue and reconnect restored observation, allowed
leaving it and let the guest watch again. The host retained the normal route.
The host logged eight warnings and no errors. The two guests logged seven and three
warnings, respectively, and each logged two offline Steam errors. Warnings included
test content, disconnects and a stale stream after leaving. No UI exception was logged.

Three other checks remain open. A click at the name hit the body behind it at the tested
zoom. Keep the name above the full pose while retaining the head as the horizontal anchor.
The guest ended a synthetic zero-energy nap but did not regain consciousness in the test
window. Exercise the native nap entry and measure sleep and consciousness separately.
The second guest accepted the invitation and the host settings but had not entered the
world before timeout. No overlap or target-switch result was obtained in that attempt.

### Nameplate and switching checks

Deployment of `0.1.0+850bcbe80cfade376f720f32e09e3a7a3283a18e` matched all 58 files.
On a direct IP pair the guest clicked the name above the visible pose. The menu stayed
closed. The same handler opened it on the body, closed it when the camera panned away
and ignored the off-screen arrow. After a normal nap the guest ended sleep via Wake up,
then left the camera on recovering consciousness. The reading was 31.879, above the
native threshold of 30. No command grant was necessary. The guest entered observation
while unconscious and lost it on recovery. The death check found the paper still
waiting for the native tear gesture and the visible menu caption still read Return to
menu. Backpacks also need checking when an item covers the aimed body.

A separate fresh run of `two-member-spectator` used three clients with the same build,
each reporting 377 installed patch targets. The second guest joined in 23.5 seconds.
Place that guest on the first guest, right-click the shared area on the host and choose
the other name. Both names were available. The selected player changed and the backpack
action followed the new selection. During sleep the host followed the first guest, used
Next, Previous and Next to alternate targets, then lost the camera when the second guest
left. Watch teammate followed the remaining guest. Return remained and both cycling
buttons disappeared. Host and guest warnings numbered two, four and four, covering
example content, item custody and unavailable Steam. Only the guests reported errors,
two each on Steam startup. The earlier third-client timeout did not recur. Its cause
is unresolved. These runs use in-process gestures and do not establish physical mouse,
controller or Steam transport behavior.

### Receipt and backpack checks

Both direct IP clients loaded `0.1.0+1e197cee9bab3fde4b553c82146c05e97d4e9a5c` after
verification of 58 files and reported 377 installed targets. Three scenarios passed.

- In `spectator-rules`, tear off the paper using the exposed edge, then click the localized
  Watch action on the paper. The guest followed the host without exiting the session and
  returned on revival. The receipt search now stays within the paper and protects the
  localized action from a native caption refresh. The guest could leave observation
  without waking, wake while following, watch while unconscious, move in free view
  without borrowed effects and return to following when free view was revoked. The host
  could watch, override ordinary restrictions with the explicit mode, release that
  override and stop automatically on target loss.
- In `remote-backpack-nested`, right-click a visible teammate and open the backpack
  from each side. Open the inner bag and return to the outer bag at normal zoom and near
  the top edge. Both clients retained the contents. The guest could browse in read-only
  mode. Denial closed the current view and removed the backpack action from the next menu.
  The setup closes competing tasks and uses a clear torso point if an item covers the
  head. The earlier missed click does not establish that an item caused the miss.
- `merc-lifecycle` passed again with the narrower receipt scope, including the held
  paper, Return, Continue and reconnect.

Screens at 1280 by 770 confirmed the readable Watch label, separate sleep and observation
areas, top-edge container access and closed inventory after denial. The Chinese Return
button wrapped with space left on the canvas. Use measured control widths to keep the
actions in one row when they fit. The host logged eight warnings, the guest seven.
They covered test content, custody, disconnects, a stale stream and offline Steam. Only the
guest logged errors, both from Steam initialization.

A later run on `0.1.0+49c77b8c45f4812f2b6556de1c95204601a0dcc3` put the center of the
shared area on a world pickup. The host had line of sight, with no other UI blocking it.
The item took precedence and no context menu appeared. Check priority at that point first,
then use an uncovered point still within both bodies to exercise selection.

### Overlap layout correction

On `0.1.0+656d0752d366b3fe8657f0a51e9e2dacfa7515bb` the three-client switching case
passed. Previous, Next and Return shared one baseline. The screenshot showed two long
duplicate names extending beyond the menu despite successful selection. A click reaching
an action cannot establish that its layout is usable. Give the entire column the width
of its longest caption up to the screen limit. Use the selected name as the heading
when bodies overlap. Put a distinguishing ID suffix before identical names and keep
their full text available on hover. Verify the button edges as well as the resulting
target on the next run.

### Final three-client check

Deployment matched all 58 files for `0.1.0+934af2b27a54a1613050b9174f532cb171925967`.
All three clients reported that build and 377 patch targets. The repeat of
`two-member-spectator` passed. At 1280 by 770 the host saw both names with distinct
short IDs and five physical actions below them. The rendered button bounds stayed
inside the menu. Choosing the second name changed the target and the backpack action.
Previous, Next and Return shared a vertical center at 71.3 pixels above the bottom
of the screen. The sleep controls remained at the top. Both directions, departure
and the one-target state passed. The host had two sample warnings and no errors.
Both guests had four warnings covering samples, custody and offline Steam, and two
Steam startup errors each. This was direct IP. The final focused run passed all 754
tests and 948 normative checks. The solution built cleanly and format verification
passed. The menu geometry check covers the observed canvas and pointer input, not
every possible UI scale or controller.

## Final scope check

Players owns information and host membership actions. Settings have no second member
list or ban list. Host grants, revocation, removing a ban after departure and guest
restrictions remain covered by the earlier independent checks. F6 has no panel, binding,
preference or replacement shortcut. Right-click a body for physical actions, including
backpack access. When two players coincide, select a different name in the same menu
only if needed. Labels, edge arrows and the roster do not select interaction targets.
No alternate physical menu is needed for an off-screen teammate. Item priority, sight
and the authority of the existing individual actions remain in force.

Sleeping, riding and spectating have separate controls. Normal observation requires
eligibility and an available subject. The paper remains the entry when present. The
dedicated bar changes subjects and handles free flight and return. The explicit game
mode keeps its priority. Live coverage includes both roles and three clients. The
physical gesture used the real input handler in process. Medical care, carrying, pushing
and recruiting use the existing action gates and dispatch paths. Their individual
effects were not replayed as part of the menu change.

## Previous implementation evidence

The initial five roster and authority regressions failed against the old surfaces. After integration,
702 focused UI and input checks passed. The full solution built with zero warnings and errors.
All 8,428 functional tests and 948 normative checks passed, as did full format verification. Removal
of the separate panel retires its automatic target selection and panel-specific layout tests. The
remaining checks cover roster order, identity, authority, visibility, input capture and the world
marker's member identity. The two-client checks below exposed a remaining label issue.

### Two-client acceptance, 2026-12-28

Both direct IP clients loaded `0.1.0+23175c94af5caa09c1fce0843bcda3ec566b4fa4` with all 376
patch targets. On two 1280 by 770 windows, open Players in the lobby and again in play.
The Chinese guest saw their own status change from ungranted to granted and back. The host
saw kick, ban and separate current and automatic grants in Chinese and English, with no
clipped permission captions. Neither Admin view had a second roster. Only the host could
unban after the guest left. Rejoining worked after removal of the ban.

The direct client left the presence table on a ban. The host then showed a generated ID
twice in place of the name. Keep a display label with the host's ban until unban. This
label is local, never determines identity and must not be sent to guests.

In a fresh Paradise world, send a right-click to the displayed label using `teammate-menu`.
Both menus named the correct player and offered medical care, backpack, riding in either
direction and push. Picking backpack focused the guest's actual inventory and dismissed
the host menu. Clicking outside on the guest dismissed it. Separate the players behind
terrain and click the edge arrow. The guest saw the host's name and no physical actions.
Move the bodies back together, pan the guest camera away and click the arrow again. All
five actions returned and the guest opened the host's backpack. Returning to a nearby
teammate menu and disconnecting its target left five buttons until the host detected the
disconnect about ten seconds later. The menu then closed with zero controls on that client.

The host logged five warnings and no errors. The guest logged five warnings and two Steam
initialization errors. Warnings covered sample content, the controlled ban, disconnection,
custody and offline Steam. No menu exception occurred. The checks used the in-process handler
at rendered marker coordinates. They do not establish controller behavior, physical pointer
delivery or Steam transport. Permission tests cover other actions beyond the sampled gestures.

### Ban label follow-up, 2026-12-28

Both direct IP clients loaded `0.1.0+fd30f4c14ed7468e4cb1afe0e4b4c224c9476b93` with all
376 targets after deployment verification of 58 files. Ban a guest from Players in the lobby.
The guest disconnected and the host saw the guest's display name followed by one identifier
and the unban action. Unbanning removed the entry and the guest successfully rejoined.
The host logged two warnings and no errors. The guest logged three warnings and two offline
Steam errors. The remaining warnings were sample content and the expected ban on each side.
Restart persistence and label removal on disk were covered by automated tests. All 711 focused
tests and 948 normative checks passed, along with the build and format verification of changed files.

### Superseded scope check

Players owns the roster and host membership actions, including bans after departure. Management
retains session settings. The in-world menu handles nearby and off-screen teammate interactions
with the same eligibility checks. Spectating, sleeping and riding still have their own HUD controls.
The extra F6 entry point, its binding and its preference have been removed. No gameplay action
requires opening the roster. The visibility and access checks above cover both roles.
