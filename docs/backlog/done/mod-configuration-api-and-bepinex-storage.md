# Mod configuration needs one extensible BepInEx-backed contract

- Status: Done
- Priority: High
- Category: Mod API / configuration / host rules
- Source: Owner feedback, 2026-12-27

## Goal

Give Mod authors a consistent way to persist local configuration in BepInEx `.cfg` files and declare host-owned multiplayer rules without confusing the two. The API should provide useful building blocks while allowing each Mod to add controls that fit its own settings.

## Usage and verification plan

A player changes a local preference, restarts and finds the same value, even
when joining someone else's session. A host changes a rule and connected
members see its effect. A late arrival receives the same rule. Leaving the
session restores the member's own hosting defaults. A mod author can register
a simple setting or supply a control suited to a more complex value. One bad
registration must leave other mods usable.

Players use the original Game option to pick recipe colors. A new profile
starts with the stock white and gray palette. Toggling the option changes
both the current rows and newly opened lists. Reloading honors the game save.
CUO refreshes the ingredient status without taking over that preference.

## Run sheet

- [x] Trace the current stores, public API, built-in settings and authority boundaries.
- [x] Implement registration, persistence, rule delivery and modular editors.
- [x] Exercise the built-in and custom paths, document both languages and verify the public contract.

## Storage inventory

- The CUO plugin binds client options, session defaults, diagnostics, transport,
  save preferences and host rules through its BepInEx plugin file. The game
  owns its recipe color setting. Each mod uses its own file. No mod code or
  API consumer needs to know how an automated client was launched.
- The standalone search plugin has its own BepInEx enable switch. Its CUO
  integration exposes that same entry. Rule templates use separate named
  `.cfg` files in the profiles directory and exclude personal preferences.
- Saves, character progress, mod simulation state, account links, bans, grants,
  logs and command history are records of activity or identity. They supply no
  mod configuration defaults.

## Checks so far

- The installed game assembly (`5F6C7BB747CD`) declares `clearerrecipes`
  in `Settings.DefaultSettings`. Its own `PlayerCamera.RefreshRecipeList`
  checks ingredients and colors both the frame and name. Verify that the
  patched method keeps the game's field read and the original menu entry.
- Restored the game's own option, disabled default and palette after a
  regression test caught the replacement of its field read. All 125 focused
  crafting, template and native contract checks passed after the correction.
- The template checks failed on the previous file format. BepInEx can now
  reopen every saved rule. Empty, extra, duplicate, changed, malformed and
  missing values cannot bypass preview or update the host. The focused
  configuration, patch and crafting run passed 121 tests. Both surfaces were also checked in the game.

### Local colors and rule templates

The installed acceptance build `0.1.0+c559732a67a7ee668e76f6d3d45903a82a21f59b`
matched all 58 deployed files. Both Direct IP processes verified 377 patch
targets. The extra client lacked a Steam connection. No Steam lobby was tested.

- The earlier `craft-frames` run showed that CUO overrode the game and
  hid its control. That check enforced the wrong ownership. It does not
  establish that the original game preference works.
- `rule-templates` passed. Both clients saw 22 active built-in rules. Riding,
  trader revival and the recovery multiplier changed together on both clients
  and returned to their original values. Checked the English and Chinese views.
  Repeat with the owned Direct IP suite and fresh disposable profiles.

### Native recipe contrast restored

The owned Direct IP `craft-frames` check passed on
`0.1.0+3013c7f115ca0ee3194af4d93b4778b3ca890894`. All 58 installed files
matched. Both clients verified 376 patch targets. The host had one native
Game entry, off in the defaults and on in the loaded profile. Without closing
the list the same row went from `800000` to `80FF80` on pickup and back to
`800000` after withdrawal. The available frame turned `FFFFFF` with contrast
off. Reload restored the saved value. All sampled rows matched, including
after reopening. The isolated configuration had no recipe color entry.

The case exercised the game's setting and its apply callback on the host
with a member connected. It did not click through the settings menu or
write the game's profile. The host recorded one example-recipe warning,
the member none, and neither recorded a case error. A temporary member item
count difference resolved before the case. Reproduce with the owned
`craft-frames` case on fresh Direct IP profiles.

## Automated clients

An automated client must follow the ordinary BepInEx code path. A mod that
also works in single player continues to bind the file supplied by BepInEx.
Configuration tests must protect the development install, restore prior
values on exit and never require mods to detect a test environment. Keep
identity, saves, evidence and test input out of settings files. Check a
normal exit, interrupted writes, a restart, and independent host and guest
settings. Preserve evidence when recovery cannot be verified.

## Mod registration and authority

A mod registers controls in its own scope. It may attach the BepInEx file
already owned by its standalone plugin before registering the first control.
A name, default and validator identify each setting. Labels and help resolve
when the view is drawn. Stable dropdown keys survive language changes.
Custom editors use the same layout and validated write path.

A member sees the mod's declared default until the host announces a rule.
The member cannot edit it or overwrite a future hosting preference. Each
complete announcement replaces the session values, including after a rule
disappears. Local preferences never travel. Registration, validation and
drawing failures are isolated to the originating mod or control.

## Implemented contract and verification, 2026-12-28

Each mod now owns a BepInEx file. A standalone plugin can use its existing
file and entries through the optional typed bridge. The pinyin plugin uses
one entry for crafting, console completion and the local editor. Local mods
need only the configuration API. Test setup belongs to the acceptance host.

- Exercise `ModConfigurationTests`, `ConfigurationProfileStoreTests`,
  `PinyinSearchModConsoleTests` and `HostRuleReplicationTests`. All four
  standard controls and a custom editor received input and persisted changes.
  Reopening restored them. The test peers received the host's existing rule
  on join and its later change without a built-in rule change. Guest edits
  failed, personal settings stayed local and leaving restored the guest's
  own defaults. Invalid values rejected the entire update. Missing optional
  mods, broken editors, stale previews and changed templates were exercised.
- The public API and wire snapshots, sync matrix and four English and Chinese
  page pairs now cover the contract. The full build had no warnings or errors.
  All 8,468 functional tests and 949 gates passed. Formatting passed.
- Run the owned Direct IP suite with the Pinyin edition. The installed build
  `0.1.0+813721dfbfe6b6f4bed93532b4a495dd67bcae76` matched 62 files.
  Both clients verified 376 patch targets. The sandbox had no Steam connection.
  The first join attempt failed. A sandbox with no local identity could read
  the desktop identity. A regression fixture reproduced the collision.
  The launcher now prepares a distinct test identity for each role.
  The client-backup and transport checks passed all 12 tests.
- `settings-page` passed. The host checkbox, standalone entry and its own
  file changed together from off to on to off. The member kept its enabled
  preference. Neither side had a second file for that setting. The host
  released the movement binding while the settings window was open.
- `mod-join-rule` and `rule-templates` passed in English and Chinese.
  The member saw all three host policies but could not change them. The host
  saved, reviewed, applied, replaced and deleted a template. Three changes
  reached both peers together. All three cases had zero in-case warnings
  and errors on both peers.

- `contextual-help` and `host-crash-restart` passed on the same installed
  build. The first restart attempt had expected a retired inline hint.
  The separate hover case verified 24 targets in two languages with both
  peers and no warnings or errors. The restart case checked the current
  grant and the saved grant separately. After a forced host exit the
  replacement loaded the saved world and the same member rejoined with
  automatic access. The host switch still blocked execution. The restart
  case recorded two host warnings and four member warnings, no errors.
  The logs included example content, stale state and transient item counts.
- Before launch, record file names, hashes and modification times in both
  BepInEx configuration directories. On the failed join, the early stop
  and the successful restart run, all 25 original files matched after exit.
  Both clients removed their temporary identity and backup. Detached
  recovery, locked live clients, damaged backups and incomplete writes
  were tested with disposable files. The launcher owns this lifecycle.

## Scope check

The API, per-mod files, local controls, host rules, templates, documentation
and registration failures are covered. The stock game owns recipe contrast.
No mod configuration path reads game options or depends on launch settings.
The native catalog remains a separate UI deliverable. The live search
control was exercised in the existing Mods page. The follow-up settings
case also opened the game's own menu while the plugin switch was on.
Resetting native defaults switched recipe contrast off. Reapplying the
original game settings left the mod switch enabled on screen and on disk.
The host then turned it back off. No case errors or warnings occurred.
The acceptance channel suppressed the native profile write.

## Design

The current design reference is [docs/design/game/ui-and-settings.md](../../design/game/ui-and-settings.md).

- Use BepInEx `.cfg` files exclusively for CUO and mod configuration. Compare the unpatched game with each extension before classifying an option. Leave native preferences under the game's control, including their menus and defaults.
- Treat local values as player configuration and multiplayer values as host-owned rules. Rules persist through the host's BepInEx configuration and their active session values are announced to members. A client's similarly named local value must not override a host rule.
- Keep registration and presentation modular. Do not require Mods to adopt one complete predefined settings screen or one fixed set of interactions.
- Provide the controls currently needed by repository Mods, including a toggle, dropdown, slider and text input. Define extension points so a Mod author can add a custom control or editor without changing the framework's built-in control set.
- Register labels, descriptions, bounds, defaults and option values through typed contracts so validation and user-facing explanation travel with each setting.
- Update API documentation, examples, API baselines and tests to describe the final current contract.

## Acceptance

1. Every CUO and mod preference and hosting default has exactly one store, a BepInEx `.cfg` file. No mod preference reads, writes, imports or falls back to the game's options. With conflicting values, opening, resetting and reapplying game options must leave the mod value and its visible effect unchanged.
2. Tests prove local configuration persists on one installation and is not replicated as a session rule.
3. Tests prove host rules persist on the host and reach members through the existing session-authoritative path, with members unable to replace the host's value through their local configuration.
4. Each built-in control validates and renders its registered value correctly. A test Mod can register an additional custom control through the public extension seam without changing core built-in control code.
5. Settings remain usable when a Mod is missing, disabled or supplies an invalid value, with a clear and bounded failure path.
6. Documentation and examples make the distinction between local configuration and host rules explicit and match the shipped API baseline.
