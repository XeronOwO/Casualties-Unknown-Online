# src/ — code lives here, the knowledge lives under docs/

- Adding or changing a mod surface: [`../docs/en/start/your-first-mod.md`](../docs/en/start/your-first-mod.md)
  and [`../docs/en/how-to/README.md`](../docs/en/how-to/README.md) (Chinese block: `../docs/zh/`, same paths).
- Changing the runtime, protocol or saves: [`../docs/en/internals/`](../docs/en/internals/README.md)
  explains why it works this way; the records behind it are
  [`../docs/architecture/current.md`](../docs/architecture/current.md) and
  [`../docs/decisions/active.md`](../docs/decisions/active.md).
- Red lines: only `GameAdapter` references the game assemblies; a wire change follows decision 241 (before the
  first official release `ProtocolVersion.Current` is the frozen baseline and does NOT move — the change is
  recorded by its commit, its ticket and the sync-coverage matrix; from that release on, each behavioural wire
  change bumps it in the same change); business logic references `Abstractions` only.
- Build, gates and commit rules: [`../AGENTS.md`](../AGENTS.md).

## Review new or changed settings and actions

- Check the stock game assembly and the patch separately before assigning
  ownership. Record which controls, defaults and effects already exist and
  what CUO adds. A ticket or a change to a default does not transfer ownership.
  Leave native options, their defaults, menus and storage with the game.
- Trace each mod preference and hosting default to its BepInEx `.cfg` entry and
  back to its consumers. Never import game options as mod preferences. Test
  that changing or resetting either set leaves the other set alone.
- Keep test setup in the acceptance launcher. A plugin binds the ConfigFile
  BepInEx gives it. A CUO mod can register settings directly. Neither path
  should read launcher variables, select test directories or manage backups.
- Read the visible label and value or button text on its own. Can a player tell what
  will change? Replace jargon or an unclear name before adding help.
- Consider who is affected, prerequisites, timing and how long the change lasts.
  If any of these would surprise the player, explain the relevant detail on hover
  at each decision point. Skip hints that only repeat the control.
- Check the [interaction guidelines](../docs/design/surfaces/online-window.md#what-the-player-sees-and-hears)
  in both languages and for each affected role.

## Diagnostic logging

Assume the only report available is from a player using the default Information
level. From that log a maintainer should be able to narrow a failure to a peer
role, run or layer, operation and outcome. Record meaningful transitions,
reasons and recovery, with safe correlation IDs where useful. Do not log
secrets or depend on a second reproduction with verbose logging.

Debug adds decisions and relevant state. Trace can add timing, ordering and
sampled details for a targeted playtest. Check the level before building costly
details. For high-frequency successes, prefer changes and periodic counts over
per-frame or per-packet lines. Check both peers' normal and peak bytes per
second, CPU, allocations and frame impact, including at Trace. Do not use a
global write cap or demote real failures to meet a volume target. Repeated
failures are evidence: fix the producer and retain actionable diagnostics.
