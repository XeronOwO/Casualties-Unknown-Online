# Casualties Unknown: Online (CUO)

**English** | [Chinese](README.zh.md)

A multiplayer mod framework for [*Casualties: Unknown*](https://store.steampowered.com/app/4576490), built on [BepInEx](https://github.com/BepInEx/BepInEx). The adapter targets the 1.0 release; the earlier demo build is no longer a compatibility target.

The base game ships without multiplayer. CUO adds Steam-based **Host + Guests** co-op (LAN / friends) by injecting a new multiplayer runtime and reorganizing the local-only game state into a **host-authoritative simulation with guest input/state sync** — in the spirit of Minecraft Forge, but starting with a solid multiplayer core rather than a full mod ecosystem.

## Status

**Playable co-op candidate for game version 1.0.2.** IP-direct tests cover joining, inventory, crafting, medical treatment, layer transitions, endings and save/continue. Two Steam accounts also installed the candidate ZIP and joined the same world. The [release adaptation audit](docs/development/release-baseline-audit.md) records what was verified and what remains open. See the [documentation map](docs/README.md), [active architecture](docs/architecture/README.md) and [Mod API contract](docs/en/reference/mod-api.md).

## Architecture in Brief

```
Mods → Mod Framework API → Multiplayer Runtime → Game Adapter → BepInEx / Unity / Steam
```

- **Stable CUO Runtime**: network protocol, host/guest state machine, mod loading, serialization, tick/snapshot, logging, version negotiation.
- **Replaceable Game Adapter**: the only layer that knows the game's private types; one adapter per game build, with startup capability detection and safe degradation when a game update breaks compatibility.
- **Accept-first sync arbitration**: the host trusts each guest's reports first (adopt and relay, never blocking the player's action) and corrects only on obvious conflicts such as races. One bound is in place: a limb report that no game rate could produce (a dismembered limb returning, a large health jump in one event) is refused, the host's record stays, and the offending client is sent the host's limbs. Strict validation and anti-cheat remain low priority until the feature set is complete.

## Build

Use the .NET 11 SDK and .NET 10 Desktop Runtime on Windows. Populate [the local references](references/README.md) before the first build.

```bash
dotnet build CasualtiesUnknownOnline.slnx
```

Game projects target `netstandard2.1` and run under BepInEx 5 on the game's own Mono runtime. Only the standalone tests and tools run on .NET 10. Players do not need the SDK. Use `tools/deploy.ps1` to deploy the plugin and `tools/package-release.ps1` to build the player ZIP.

## Install (players)

1. Install BepInEx 5.4.23.4 (x64) into the game folder — `winhttp.dll`, `doorstop_config.ini` and the `BepInEx` folder sit next to `CasualtiesUnknown.exe`.
2. Copy the `CasualtiesUnknownOnline` folder from the release zip into `<game>\BepInEx\plugins\`.
3. Keep `steam_appid.txt` (containing `4576490`) next to `CasualtiesUnknown.exe` — the game needs it to initialise Steam.
4. Start the game; the CUO button sits at the top right of the main menu.

Two players meet either through a Steam lobby (one hosts, the other joins from the Online UI) or by IP: one hosts on a port and the other joins by address. The IP path skips Steam lobbies; the game itself still initialises Steam on each side.

## Documentation

- [`docs/README.md`](docs/README.md) — semantic documentation map and reading path
- [`AGENTS.md`](AGENTS.md) — project conventions and development workflow
- [`docs/architecture/README.md`](docs/architecture/README.md) — active architecture and completed evolution history
- [`docs/architecture/current.md`](docs/architecture/current.md) — current typed deterministic kernel design
- [`docs/architecture/domains.md`](docs/architecture/domains.md) — domain ownership and projections
- [`docs/architecture/protocol.md`](docs/architecture/protocol.md) — four-envelope protocol and data flow
- [`docs/en/contributing/build-and-test.md`](docs/en/contributing/build-and-test.md) — build, test and deploy the plugin
- [`docs/evidence/verification.md`](docs/evidence/verification.md) — evidence chain, gates, replay/simulation
- [`docs/decisions/active.md`](docs/decisions/active.md) — landed binding decisions
- [`docs/decisions/index.md`](docs/decisions/index.md) — numeric decision index
- [`docs/en/reference/mod-api.md`](docs/en/reference/mod-api.md) — the Mod API contract
- [`docs/backlog/README.md`](docs/backlog/README.md) — open bugs, work, decisions, future

## Acknowledgements

- [KrokMP](https://github.com/Krokosha666/cas-unk-krokosha-multiplayer-coop) — an earlier multiplayer attempt for this title. Its approach provided valuable inspiration and helped shape CUO's overall direction.
- [CUCoreLib](https://github.com/jimmyking9999999/CUCoreLib) — an open-source library for this game, used as a helpful reference for game-specific integration details.
- [BepInEx](https://github.com/BepInEx/BepInEx) — the modding framework CUO builds on.

## License

See [LICENSE](LICENSE). BepInEx and its dependencies are under their own licenses — verify before distributing.

## Disclaimer

*Casualties: Unknown* is a third-party game with no official mod support. CUO is an unofficial community project; compatibility with future game updates is not guaranteed and is maintained through the Game Adapter layer.
