# Casualties Craft commands

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 10, 11

## Design

Expose readable command names and consistent player arguments.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Player outcome

Players can discover a short command by its purpose, select an operation
and read which arguments are required. A player target offers people and
selectors. A location offers coordinates. The usage hint stays visible as
the player types. Help and completion must agree with what Enter will do.

A host or authorized member can apply the same operation to everyone
selected and tell who was affected, including mixed successes and failures.
Each query returns the requested value for each selected player. A local
default refers to the person who entered the command. Preserve permission
checks and reject ambiguous names without guessing.

## Run sheet

- [x] Register all eight short names alongside built-in commands without aliases. Keep namespaced content IDs, localized descriptions, usage and both permission checks.
- [x] Use named players and selectors consistently across blue blood, surgery, progression and equipment. Report queries separately. Reserve coordinates for explicit placement.
- [x] Check the result on each recipient, including a recent teleport, a blocked table site and occupied equipment slots.

## Decision

The original shared argument supplied the cursor for an omitted world
position, selected a nearby patient and rejected any selector with more
than one match. Player commands now use the command framework's selector
argument. Resolve an omitted player as the issuer. The separate
`at <position>` form places equipment or a table without equipping
anyone. Keep the pod lookup independent of either argument.

Host-relayed cheat commands can await an individual player's confirmation.
The host retains the success message. A receipt has to match the mod,
player and current layer. A failed action and an unanswered action have
different private results. The bilingual command guide describes the
experimental methods and the reference lists them alongside selectors.

A recent teleport exposed a second issue. The old host position put the
guest's kit 5.3 units outside pickup range and two tables on top of one
another. The host now asks the selected patient for their live position
before placing a table. A response can only consume that one pending
request. Patients at the same site in one command share a table. Each
owner receives equipment at their own current body. Existing pickup
checks and slot occupancy still apply.

## Evidence

Run `console-completion` and `craft-commands` with the add-on installed in a
fresh two-player IP session. The Release Acceptance builds were based
on `acb35108daa78003a24e009d226aa290d5e7024e-dirty`. Both isolated
clients matched the 61-file deployment and verified 388 patches. The
final live pair shared SHA-256 prefixes `918F32D195DA` for the plugin,
`3A4BDCAB9621` for Runtime, `F81A0E644E09` for Abstractions and
`279F5D3044DB` for Casualties Craft.

- The overlay case passed on the preceding placement build. The hint
  stayed visible after the amount. Entering the selector prefix after
  the amount showed five candidates starting with the all-player
  selector. The usage asked for a player.
- On the final pair the English host found all eight short names.
  An authorized Chinese guest set their own volume to 275 ml. The
  host remained at zero. An additional 350 ml for both yielded 349.9
  and 624.7 ml after natural decay. The guest saw two named rows
  and removal returned both volumes to zero.
- Both learned the surgery recipes and reached levels 18, 21 and 25.
  Immediately after teleporting, both clients saw tables at x 0 and
  4.09. Both patients had three charged devices, 5,001 ml and level
  21 intelligence. Both kept their kits through the next grant and
  received a material pouch and level 25. Six new gravity bags had
  identical identities across peers. Occupied slots left them on the
  ground. The observed hitch is tracked in the
  [responsiveness ticket](../todo/session-responsiveness.md).
- Explicit placement produced a third table at (10, 500) on both
  clients. Repeating preparation at the occupied sites reported two
  distinct failures and left the count unchanged. The starting-layer
  lookup correctly reported the missing pod.

The original three red tests covered registration, selection and blood
operations. The 212 focused tests, 9,007 functional tests, 1,010
normative tests, Release build and solution format check passed.
The only subsequent production edit after live verification shortened
a qualified type name. This run used direct IP without Steam relay.
