# Wear a custom skin in a shared room

- Status: Done
- Priority: Medium

## Design

The [Online window](../../design/surfaces/online-window.md) described in
`docs/design/surfaces/online-window.md` hosts a dedicated
Skin Sync tab registered by the optional mod. A player can browse their local
library, preview a character without changing the world, adjust accessories and
tail motion, apply a look or restore the original. Keep controls in place, support
both languages and rebindable shortcuts. Separate local viewing choices from
what teammates see. Never require a second sharing action.

Other participants with the mod see the applied look automatically, even on
late join, reconnect, a rebuilt body or a change of character. A host without
the mod can forward bounded traffic between participating guests. Other players
keep native visuals. Preserve ordinary equipment, damage and impact behaviour.
Investigate sustained powder effects, including repeated applications, zero
emission and cloned bodies, without suppressing legitimate injury effects.

Only send bounded rendering data. Never write a received skin, its preview or
its metadata to disk. Drop outdated work and release remote resources as owners
leave or switch looks. This does not prevent a modified client from capturing
pixels. Keep local preferences in the mod's own configuration.

### Finding a look for the first time

A player can recognise a skin without knowing its folder name. Opening Skin Sync
shows labelled pictures together and identifies the current look. The empty
library explains where to put local skins and how to refresh it. Opening a
picture shows a larger private preview with a clear way to apply or return to
the same place in the gallery. Editing an accessory or tail is optional.
Going back from an editor keeps the draft. Returning to the gallery discards
unapplied edits. Other people see only an applied look. A broken skin must
not replace the current one or hide the other choices.

The first live check of `eb94589e7` exposed a zero-width image on both clients.
The renderer supplied 501 nontransparent pixels, but the layout gave it no
horizontal space. A name list also made visual comparison depend on repeated
selection and recall. Check the displayed images, navigation and resulting
appearance on each client as separate observations.

## Run sheet

- [x] Integrate the MIT rendering code, credit original authors and distinguish port contributions.
- [x] Add reusable Online tabs and previews, local library and customization.
- [x] Implement in-memory transfer, room membership checks, late join and cleanup.
- [x] Separate each bundled mod's binaries, symbols, assets and notices in every layout.
- [x] Verify the contracts, simulated peers, package contents and bilingual guidance.
- [x] Check live appearance, transitions, particles and mixed rooms on isolated clients.

## Evidence

The upstream v1.2.14 preview treats zero emission as off while its live emitter
substitutes five particles per second. The fur colour patch alone does not
trigger an impact. These observations do not establish a single cause.

## Implementation

The port adapts SkinSync v1.2.14 by Bytechey and huanxin886. The
[original MIT notice](../../../src/SkinSync/LICENSE) remains intact.
The bundled instructions credit both original projects separately from
the CUO modifications. No skins, upstream updater or Together integration
ship in the package.

Use [the local library](../../en/start/install-and-play.md) and
[Online tab API](../../en/how-to/add-a-ui-panel.md). F10 opens the page,
F8 rescans, and previous and next are available for binding. Preview changes
stay private until applied. Resetting the preview does not overwrite a saved
look. Self and peer visibility, wearables and blood effects are local choices.

The sender filters names and metadata before announcing an appearance revision.
The [cosmetic channel](../../en/reference/mod-api-network.md) checks handshake
capabilities and stamps the origin. A new roster entry triggers discovery.
Guests learn about each other at roster backfill. Recipients request missing
16 KiB chunks, check the assembled hash, and share decoded art between identical
looks while keeping each wearer's settings separate. A changed revision
invalidates old slices. A later announcement repairs a missed change or restore.
At most four transfers or decodes run at once. The sender serves at most ten
frames per second across the room. Base sprites are prepared in batches of
up to four per frame with a 2 ms yield check between uploads. The skin mod does
not create a remote library, key store, download folder or temporary files.

Native impacts retain their own trigger and original gradient. A zone with
zero emission stays off. Per character, at most 16 zones can be attached.
Each emitter is capped at 20 particles per second and 32 live particles.
Old attachments are disabled before deferred destruction.

## Offline checks

- The Release solution built without warnings or errors. Both suites passed
  (8,893 functional tests and 1,014 normative checks), and the solution format
  check reported no changes. The tested local build was `3791e917d-dirty`.
  The Skin Sync DLL had SHA-256
  `ca5391bd52cf7068f96360d8d2494561090c856ebe4efbecd0bee91936a45cd7`.
  The digest identifies the local test artifact.
- The focused tests cover the eight patch targets on the referenced
  assembly, tab lifetime, overflow navigation, metadata filtering, invalid bounds,
  loss, corruption, replacement, departure, late join and a host without the mod.
- `tools/test-plugin-files.ps1 -Configuration Release -BepInExDir <game-dir>`
  verified both the single complete archive and the default base plus three
  add-ons in isolated installs. Repeated updates preserved settings and detected
  a duplicate legacy copy, a corrupt assembly and a missing add-on.
- The boxed launcher copied and verified 68 managed files in a disposable
  directory, left local extras alone and refused an old duplicate DLL.
- Neither the simulated transport nor inspection of the game assembly demonstrates
  in-game appearance or identifies the reported particle source conclusively.

## Verification on isolated clients

Use the Acceptance build, separate boxed directories and IP direct with synthetic
art. Give each client a different nested library. Include an empty folder, long
names, more than two rows, and three torso variants with ordinary art, a silent
zone and a zone requesting 77 particles per second. Check the shown UI and
the live bodies separately. Compare the applied asset keys across peers, count
the attached renderers, inspect emission and compare the file inventories
before launch, during play and after the clients exit.

- The host and guest on `eb94589e7` confirmed empty-library discovery,
  rescanning and the zero-width defect. Moving and turning showed the expected
  colours and attachments on separate bodies. Both saw the same two applied
  looks. The medical copy used the custom torso.
- On `555e87d25` the host and guest each matched 61 deployed files and
  verified 382 adapter targets. Chinese and English galleries showed the
  distinct pictures. Clicking a long name opened the correct private image
  at 320 by 320 layout units. An unreadable choice offered a return path
  without an apply action. Returning from detail lost the previous scroll
  offset, and the Back control could move behind the title when reused.
- Both participants saw the same two sets of ten custom renderers. Opening
  another look left the old one visible on the other client. Applying the
  positive-rate look yielded one emitter at 20 per second with a limit of
  32 and 12 live particles sampled on both peers. Changing to ordinary art
  removed the emitter, wings and accessory on both. The zero-rate look had
  no active emitter. A native limb impact reduced skin health and caused
  bleeding. The test equipped boots, opened and closed the wound view and
  staged a short drop. No ongoing impact shower was observed. The prior
  report cannot be attributed conclusively to a specific upstream effect.
- Both peers kept their correct appearances when moving from depth 0 to 1.
  Each local original-art setting affected its own view. Restoring the host
  left only the guest appearance. After the host reapplied and the guest left,
  each retained only one local pack. Rejoining restored both correct looks in
  the new layer. The 281 host and 123 guest plugin and configuration files
  matched their pre-run inventories after shutdown.
- The layout correction on `7f2af937688757900c38ddb2d5d7a467094f8d99`
  passed 725 related tests and the affected format check. A 17-entry
  gallery measured 1,148 units against a 600-unit viewport. The normalized
  position was 0.56 before and after opening the large preview, visiting the
  accessory editor and returning to the gallery. Back stayed at the upper
  left. The empty page showed the library path and rescan action. Restoring
  the folder and rescanning produced the correct picture and wearing marker.
- In that build, the host matched 58 files with no skin add-on. Each guest
  matched 61 files including Skin Sync. All three verified 382 adapter
  targets. An Experiment joined a running room with a Milky guest. Each
  guest saw the other's applied skin and the stock host. The host retained
  stock art on all three bodies. A guest change, restore, reapply, departure
  and re-entry crossed the relay correctly. After departure each guest kept
  only its own pack. Neither guest's preferences contained the other's skin
  names. Only the expected offline Steam errors appeared.
- No received files appeared in the three sandbox temporary directories.
  The host and first guest returned to their original 278 and 263 plugin and
  configuration files. The fresh second guest added only the standard BepInEx
  and HotREPL UnityCommands configuration files to its original 111 files.
  The port only reads local artwork. In-memory reception does not prevent
  screenshots, memory capture or operating-system paging.

The gallery build passed 8,897 functional tests and 1,014 normative checks,
a clean Release solution build and the format check. The subsequent layout
fix was checked on the affected suites and three clients as described above.
The live checks used in-process input and setup calls, offline IP direct and
generated test art. They cover visible states and transitions. They do not
measure public-network performance, foreground key handling, the usability
of every third-party skin or the frequency of rare effects in long sessions.

## Outcome

Closed on 2027-01-01. Local visual selection, optional adjustments, automatic
sharing, restoration, mixed membership and separate packaging were checked
against the requested workflows. The attribution and asset-sharing limits
remain documented with the installation instructions.
