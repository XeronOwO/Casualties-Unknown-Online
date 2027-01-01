# Wear a custom skin in a shared room

- Status: In progress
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
- [ ] Check live appearance, transitions, particles and mixed rooms on isolated clients.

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

## Live verification dependency

Use an available, isolated acceptance setup with a clean revision and a
redistributable fixture. Record the exact installed build on each client.
Do not deploy into an occupied install. This remains in review until the
following checks are observed.

1. On a host and guest, open the tab in both languages, rescan a nested library,
   preview a look with wings, accessories and tail motion, then apply it.
   The other player should first see the applied look, never the draft.
2. Face both directions, change equipment, open the medical view, change layer
   and switch characters. Verify stock restoration and the local-only switches.
3. Repeat apply and restore with a zero-rate zone, a positive-rate zone and
   an ordinary skin. Observe idle, landing and injury on both peers. Confirm
   that no continuous impact powder appears or accumulates after cloning.
4. Join late and reconnect, then use two participating guests with a host
   without the add-on. Check both directions, departure and re-entry. Compare
   plugin, configuration and temporary file inventories after leaving. No
   received images, manifests, preview data or remote preferences should remain.
