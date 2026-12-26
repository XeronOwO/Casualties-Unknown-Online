# Loading screen roster

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 9

## Design

[Session lifecycle](../../design/model/session-lifecycle.md) in `docs/design/model/session-lifecycle.md`.

## Expected outcome

Adapt the loading display to the players participating in the transition. Inspect native and multiplayer loading paths for fixed player counts and stale slots.

## Presentation

The opening scene shows one pod. Seat the group inside it and let
the game move the whole group with the pod. In later scenes place
the seated characters along the ground in the light of that layer.
Use each known character's artwork, with a shaded silhouette for
an outstanding choice. Keep the background, progress text and
input alone. The host knows who has been invited before the guest
has a body for each teammate. Send that group with entry and
descent and replace it on departures. A lobby member who stayed
behind has no seat until invited again.

## Run sheet

When entering a world or going down a layer, a player should see
the group that is actually going in with them. The host counts too.
A late arrival should be included once, departing players should
disappear and nobody should see an extra slot carried over from a
previous run. A lone player should retain the familiar loading view.
Keep the original progress and prompts legible. No click or extra wait
should be needed. Large groups should still fit the available screen.

- [x] Compare one, two and larger groups, including a joining or departing player during a transition.
- [x] Check both views for readable placement and correct counts without disrupting loading or input.

## Findings and checks, 2026-12-26 UTC

On the previous build the host and guest each saw one body during
generation. All six character images measure 320 by 180. The seated
figure occupies only the lower left of each image. `LoadingPartyLayout`
places the feet in that space and turns the seats on the right inward.
`LoadingPartyView` uses the native character transform so the jitter,
layer light and foreground stay in sync. It disables hit testing on
each added image and restores the original image when loading ends.

`LoadingParty` follows the host's invitations, handshake confirmation,
descent group and exits. Reliable message 177 only affects presentation.
`LoadingPartyTests` exercises party changes during entry, temporary
menu reports, re-entry and a disconnected player. The failed-send
test caught an extra roster send after a failed invitation. Send the
roster to the new viewer only after the invitation or handshake succeeds.
The first three-client trial exposed a separate issue on mid-run join.
All three screens showed the group on descent, but the late arrival
saw only one figure during entry. Both handshake timings reproduced
that failure before the fix and passed afterwards.

Run `two-member-loading-party` in a fresh, owned direct session with
frames. Check the first two screens, the incoming third player's pod,
all three views after advancing a layer and the next descent after
both guests leave. Verify the native image returns on each release.
The test uses the original progress text and counts distinct visible
seats independently of the network roster.

### Result

Passed with `0.1.0+a98b4fdcdec8e53ade3360b2252cdcd0fcf0dbae-dirty`.
All three processes verified 375 patch targets. Deployment matched
58 files. The plugin, adapter and runtime SHA-256 prefixes were
`72FDD354F193`, `52009D077212` and `35540BAC22BD`. The case took
60.4 seconds after shared setup and 0.7 seconds of case setup.

- The first guest saw two seats in the moving pod. The host had the
  same arrangement partially covered by the open session window.
  The late arrival saw three distinct positions inside the moving pod.
- On layer two, all three views showed three separate figures with
  the layer lighting, a visible progress line and no input targets.
  Ordinary chat could temporarily cross their feet. Both guests left.
  The next host descent showed the native image alone with zero added
  seats. The probe checked hand-back on each observed descent.
- No errors during the case. Each process logged 256 sprite tiling
  warnings during generation. The host also logged the two disconnects
  and the late guest logged one example item warning.
- The solution passed 8,350 functional tests and 948 gates. Larger
  groups up to 64 were checked by layout tests. Live play covered
  up to three people.
