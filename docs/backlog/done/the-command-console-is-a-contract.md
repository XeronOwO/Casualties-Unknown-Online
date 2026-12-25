# The command console is a contract, not a set of attribute-marked methods

- Status: Done — row 13 read on batch `20261107-r` (`0.1.0+8a440599`): the same key renders in each client's own language,
  and a host-decided refusal arrives at the member in the member's language. Every row now carries its reading.
- Priority: High — this is the mod-facing surface, and the localisation contract rides on it: a refusal must be a key at its
  origin, which is the only way a player reads a Chinese shell and a Chinese reason. Its shape is hard to change once
  third-party mods depend on it.
- Category: Console / mod contract / architecture

## Design

`docs/design/surfaces/command-overlay.md` owns the console's player-facing surface and
`docs/design/cross-cutting/localization.md` owns the rule that a sentence a player reads is a key plus arguments. A mod
command's answer has to satisfy both, which is why the answer shape is part of this ticket rather than an afterthought.

## What it replaced

The console used to be a flat table of attribute-marked methods: a built-in command declared a flat argument-kind list with
no completion context; a mod command registered through `IModConsoleCommands.Register(ModConsoleCommand)` was local-only and
could not offer a custom completion; completion came from a fixed switch over `CommandArgumentKind`, so a mod could not add a
kind or make argument N depend on N-1; and a mod's answer travelled as text, which the receiver's catalogue had no entry
for. The contract now carries the answer as a key plus arguments at its origin, so every reader renders it in its own
language, and a refusal that a host decides arrives in the member's language.

## Where it lives

`src/CasualtiesUnknownOnline.Runtime/.../CommandConsoleService.cs` and the registry/completion services beside it, the
`Abstractions` mod surface, and `docs/design/surfaces/command-overlay.md` +
`docs/design/cross-cutting/localization.md`. The row tables this ticket used to carry are in
its git history (`git log --follow -p`).

## Verification by build

- **2026-11-07, build `8a4405990`**. Trigger a host refusal and read the member's console. The same key and substitution produced equivalent Chinese and English messages on the two clients.
