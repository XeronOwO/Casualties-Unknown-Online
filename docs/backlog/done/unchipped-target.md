# Chip command targets

- Status: Done
- Priority: Medium
- Playtest: 2026-12-26 / Issue 9

## Design

[Console](../../design/mechanics/console.md) in `docs/design/mechanics/console.md`.

## Expected outcome

Use `unchipped <true|false> [target]`. True removes the chip and false restores it. With no target, affect only the invoking player. Keep the value and selector in separate positions.

## Player flow

When a player wants to remove their own chip, typing `unchipped true` and
pressing Enter should finish the job. Other players keep their current state.
To restore it, use `false`. To change someone else or everyone, choose an
explicit target after the value. Show the two meanings while choosing the
value and offer player targets only in the next position. A typo, extra
argument or missing value must leave all players unchanged. Report who
acted and what the selected players actually received.

## Grammar and authority

The previous command already defaulted to the requester, but accepted
a switch or a player in the same position. Remove the switch words and
the target-first branch. Keep the optional target after the Boolean.
Quotes around a target identify a literal player name even if the name
is also a Boolean. The first slot offers two localized explanations.
The second offers the usual names and selectors.

The host checks the caller's grant and resolves the selector relative to
the issuer. The selected clients call `WorldGeneration.SetUnchipped`,
which also updates the depth meter and wound controls. The reply names
the issuer and says which change was requested. Sending a remote
instruction does not confirm execution. The live check reads both clients.

## Run sheet

- [x] Align parsing, help, completion and success or refusal messages. Reject ambiguous forms without applying changes.
- [x] Test host and member defaults, explicit other and group selectors, effects and state on both sides.

## Verification on 2026-12-26 UTC

The `chip-command` direct IP case passed in 5.9 s after 31.6 s of setup.
Both clients ran `0.1.0+537bd58e5347fe2c3db8fc0f0a7ef1fc97e630c6-dirty`
with 372 verified patches. Installed SHA-256 prefixes were `ADB5E7EADD3E`
for the adapter, `4E7450C9484B` for the runtime and `C1E5BDEC96CD` for
the plugin. No in-case warnings or errors were logged on either client.
The first attempt stopped at an input fixture that did not accept the
native restore command. The rerun used the same product build.

- Begin a fresh world with both chips present. The ungranted member could
  not change the group. After a grant, both console menus offered only
  `true` and `false`, with distinct Chinese explanations for removal,
  restoration and the default target.
- The guest's `/unchipped true` disabled only the guest's depth meter and
  seven wound controls. Entering `unchipped false` through the native
  console restored all eight. The same self-removal on the host left
  the guest unchanged. The readings measure active controls directly.
- From this split state, `on`, `@a false` and `false @a true` each produced
  usage help and no changes. An explicit guest target removed the guest's
  chip. The guest's `/unchipped false @a` restored both chips and all
  controls. All five successful responses named the issuer.

Ten tests reproduced the old grammar and completion failures before the
change. The solution built without warnings, 643 focused tests passed
and all 948 normative checks passed. The tests include a player named
`false`, quoted names, invalid inputs, a missing target match and revoked
access. Scoped formatting passed with a workspace load warning.
