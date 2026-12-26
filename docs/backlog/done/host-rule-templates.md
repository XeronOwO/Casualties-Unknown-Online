# Multiplayer rule templates

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Suggestion 1

## Design

[Online window](../../design/surfaces/online-window.md) in `docs/design/surfaces/online-window.md`.

## Expected outcome

The host should be able to reuse a set of multiplayer settings across sessions from Management. Personal preferences belong to the local player and should stay out of the template workflow.

## Host workflow

A host who has tuned a session in Management can name the current rules
and reuse them next time. Choosing a saved set should show what will
change before anyone in the session is affected. Applying it changes the
same settings the host can change by hand. Members receive the result
without having to import anything. After an edit the host can update that
set or keep a separate one. Canceling leaves the current session alone.

Personal choices such as language, bindings and player colour stay local.
A reusable set must not move grants, player identities or access lists
between sessions. A missing or invalid set should leave the current rules
intact and explain how to recover.

## Scope and choices

Management has 20 rules in the shared rule census, including revival,
inventory retention, sleep while riding and the general permission to
use cheat commands. The per-member grants and bans below the rules are
separate. Reuse the census and the same value parser and writer as manual
edits. A complete set must validate before any rule can change.

Put a single entry next to the rules heading. Open a dedicated list within
Management so more saved sets never push ordinary settings and member
controls down the page. Offer named saves, a comparison with current
values, an explicit update from live rules and deletion. Confirm replacing
or deleting a saved set. Closing the window, leaving Management or losing
the host role discards pending actions. Store only rule names and canonical
values. Leave older full-configuration files alone and do not offer them
for application.

## Run sheet

- [x] Cover the actual multiplayer options, including new rules. Verify saving, loading and changing a template with feedback for unavailable settings.
- [x] Check propagation and authority. Preserve independent local settings and personal data across application and restart.

## Verification

The former implementation captured every bound entry. Saving in English,
switching to Chinese and reapplying the saved set changed the language
back to English. The new file contains exactly the canonical names and
values of the rules exposed by the host's Management groups. The rule
editor writes changed values only. The announcer publishes the combined
result on its next update.

Automated checks reopen both the template store and a disk-backed client
configuration, observe a live option change, reopen the configuration
again and check independent language and rule values. This covers file
persistence without a process restart. A changed preview, bad value,
missing rule, duplicate entry, unrecognized rule, corrupt file or unknown
format produces no writes. A simulated save failure reverses prior edits.
Saving over a name requires replacement. The old full profile remains
untouched. The check also covers display name, logging, stream cadence
and an independent permission list.

On December 27 the `rule-templates` case ran on an isolated direct pair.
Both loaded `0.1.0+5bec2bb8fda981cc5fd3a413813bb45d5baffe62-dirty`,
verified 375 patches and passed the 58-file deployment comparison.
SHA-256 prefixes were `EBFC409E2BD6` for the plugin, `CFA494B82A95`
for the runtime and `834AB69C10FC` for Acceptance.

The host saved from Admin, canceled a deletion, changed three rules, and
opened the same comparison in English and Chinese. Both peers stayed at
riding sleep on, trader revival off and energy recovery 2.5 until Apply.
Both then read off, on and 1 respectively. The host kept Chinese and the
guest kept English. The guest could see the rules but had no template
entry. Updating a saved set from the modified rules gave an empty
comparison. Deleting it left those live rules intact. Preferences had no
template entry. Captures at 1280 by 770 showed all three before and
after values and the action labels. The native text field reported
overflow on its placeholder only. No case warnings or errors were logged.

Repeat on a fresh pair with disposable profiles. The setup supplies initial
rules via the console. The tested workflow drives the window controls and
reads the actual values on both peers.

The solution built cleanly. All 991 affected tests and 948 repository
checks passed. Scoped formatting passed after removing an unused import,
with a workspace load warning.
