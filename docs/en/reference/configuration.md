# Configuration keys

[Documentation](../README.md) > [Reference](README.md) > Configuration keys

---

**After this page** you can find the CUO settings file, know every key, its default and its legal
range, and tell which switches are [host rules](glossary.md) and which values are compiled-in policy.
The save keys are explained in [How a world is saved](../internals/save-archive.md); the log keys are
in [Logs](logs.md).

## Where the settings live

| What | Where |
|---|---|
| The settings file | `BepInEx/config/CasualtiesUnknownOnline.cfg` — BepInEx names it after the plugin GUID, `CasualtiesUnknownOnline` |
| Standalone plugins, including pinyin search | Each plugin has its own BepInEx file, such as `BepInEx/config/CasualtiesUnknownOnline.PinyinSearch.cfg`. |
| [CUO mod settings](mod-api-services.md#mod-configuration) | `BepInEx/config/CasualtiesUnknownOnline.Mods/mod.<id>.cfg` by default. A mod with a standalone plugin can share that plugin's file. |
| Cross-world Mod state (`IModState`) | `BepInEx/config/CasualtiesUnknownOnline.mod-state.bin` |
| The host's ban list | `BepInEx/config/CasualtiesUnknownOnline.host-bans.bin` |
| [Rule templates](glossary.md) | `BepInEx/config/CasualtiesUnknownOnline.Profiles/<name>.cfg` |

- The plugin binds every entry at startup and saves the file, so a section added by an update (for
  example `[UI]`) appears in an existing install instead of staying invisible.
- The defaults, ranges and allowed values below are exact; the wording is this page's paraphrase of the
  description BepInEx writes next to the key in the generated file. The declarations themselves are in
  `src/CasualtiesUnknownOnline.Plugin/PluginDependencyRegistrar.cs` and `src/CasualtiesUnknownOnline.Plugin/PluginHost.cs`.
- **[Hot reload](glossary.md)**: the runtime reads an options monitor at each decision, so editing the
  file takes effect without restarting the game. The online panel's Rules page and the console's
  `/gamerule` command write the same entries.
- BepInEx's annotations clamp a file value BEFORE CUO reads it, and the clamping is exact: an
  `AcceptableValueRange` replaces an out-of-range number with the bound, and an `AcceptableValueList`
  replaces any text it does not accept — a typo, or a different capitalisation, because matching is
  ordinal — with the list's FIRST entry. The two three-way host rules therefore declare a fallback and
  the plugin puts it first (`deny` for `RemoteBackpackAccess`, `warn` for `NativeBindingParity`), so an
  unrecognised value lands there and never on the open `allow`; for `NativeBindingParity` that fallback
  is the documented default, not the strictest level, so a miscased `require` becomes `warn` rather than
  refusing. The declaration is `HostRuleCensus.ConservativeValue` and the order is
  `HostRuleValueText.ChoicesForClamp`; the save options clamp again on their own, a second line of
  defence for a caller that builds them directly rather than what makes a file value safe.
- A **rule template** saves the host's multiplayer rules. In an active session, open
  **Rules → Rule templates**, enter a name of up to 32 characters and select **Save current rules**.
  Choose **Review** to compare a saved set with the current session. **Apply rules** updates the
  host's saved settings and sends the new rules to members. **Replace** updates a template from
  the current session. Deleting a template leaves live rules alone.
- Templates include the session-wide permission for cheat commands. Individual grants, bans,
  personal preferences and connection settings stay separate. An incomplete or invalid template
  leaves current rules unchanged. Replace it with a valid set on the Rules page.

## `[Sync]`

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `StateStreamHz` | 20 | 1–60 | Local send ceiling in Hz for real-time updates to each peer. Higher values can increase traffic. |

## `[Logging]`

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `MinimumLevel` | `Information` | `Information`, `Trace`, `Debug`, `Warning`, `Error`, `Critical`, `None` | The minimum CUO level written to BepInEx and `latest.log`. Default `Information` should help scope a problem with concise context and outcomes; `Debug` and `Trace` add per-event test detail. Expected hot-path repetition is summarized, but meaningful warnings and errors are not demoted or silenced just to reduce volume. |

## `[Respawn]`

Host-authoritative revive and respawn rules; they are read at decision time. Four of them —
`KeepInventory`, `ReviveFromTrader`, `ReviveOnNextLevel` and `Permadeath` — travel as host rules (see
`[HostRules]` below) because a member's Rules page shows that surface; `KeepSkills` stays a host-local
entry (it is not a host rule and is not announced).

| Key | Default | What it does |
|---|---|---|
| `Permadeath` | `false` | True = death is terminal: no trader revive and no next-level auto-respawn. |
| `ReviveFromTrader` | `true` | True = a living player can revive a dead teammate at a friendly trader. |
| `ReviveOnNextLevel` | `true` | True = dead players are auto-respawned when the host finishes the next world layer. |
| `KeepInventory` | `true` | True = auto-respawn keeps the character's carried and worn items. |
| `KeepSkills` | `true` | True = auto-respawn keeps skills and experience; false resets them. |

## `[HostRules]`

The host-rule surface that is not already owned by `[Respawn]`. Read at decision time. The console's
`/gamerule <rule name> [<value>]` reads or sets one host rule by name — the camelCase
name shown by completion (such as `remoteBackpackAccess` or `saveInventory`). An unknown name lists all rules and
omitting the value queries it. It is a cheat verb: the host uses it directly, and a member the host granted
(the cheat switch plus the `/op` roster) changes the HOST's entry through a host round trip — the member's
own config is never written, because the announced set would override it. The four `[Respawn]` rules that
travel as host rules are addressed the same way: `saveInventory`, `reviveFromTrader`, `reviveOnNextLevel`
and `permadeath`.

**The values reach the members.** A member's client acts on them — the member list's take
affordance, its own console's item-data write, the encumbrance its body gains while it carries
someone, and the read-only Rules summary — so the host announces the whole set (absolute, one field
per rule the census marks member-known) to a member the moment its handshake completes, again with
the world-entry group and the 60 s in-session repair group, and on every change while the session
runs. The rules stay the host's: a member refuses locally only what the announced set forbids, and
the host checks the same thing behind it, so a stale, lost or forged belief is never the reason
something is allowed. A member that received no announcement reads its own entries and skips the
local check — the behaviour of a build without the announcement, never a guess at the host's.
The `Host-only` prefix below says the rule is the host's to set and enforce, NOT that its value
stays on the host: those are exactly the rows a member's client reads.

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `AllowLateJoin` | `true` | | True = a brand-new player may join the host's already-running world. |
| `RemoteBackpackAccess` | `allow` | `allow`, `unconscious_or_dead`, `deny` | Host-only: who may open and operate another player's backpack. `allow` = any visible player (the cooperative rule the mod has always had). `unconscious_or_dead` = a conscious owner's backpack opens VIEW-ONLY — its items are visible, every operation (take, move, drop, use, give) is refused, and the game's own red slot state marks it — while an unconscious or dead owner can be operated on. `deny` = nobody; the view does not open and every intent is refused. Enforced on the host, read by a member's client for the member card's backpack and take buttons, and every refusal names it. |
| `AllowMemberCheatVerbs` | `false` | `true`, `false` | Host setting for member cheat commands. Members also need a session grant for travel, terrain edits, `/give`, `/summon`, `/heal`, `/gamerule` and writes with `/data`. The host can use these commands independently of both checks. |
| `WidenRunSettings` | `true` | | Host-only: widen the native custom run-settings sliders in co-op so the run can be tuned for the actual lobby size. Values still ride the existing world-start params. |
| `PiggybackWeightMultiplier` | `0.8` | 0.0–3.0 | Host-only: the fraction of a carried rider's full encumbrance added to the carrier while a carry relation is active. `0` disables the movement penalty. Read by the carrying player's own client, so a member carrying someone uses the host's value. |
| `NativeBindingParity` | `warn` | `allow`, `warn`, `require` | For a mod installed on both sides, compare its declared [native bindings](glossary.md) when a player joins. The Rules page asks what to do if a mod lists different game functions. `allow` lets the player join. `warn` also writes a warning to the host’s log. `require` blocks the join and identifies the mod and both declarations. |
| `RadiationLineStopsAboveTheFloor` | `true` | `true`, `false` | Host-only: the radiation line stops a margin above the layer floor instead of descending past it, so the bottom of a layer stays livable and a group can share supplies and rest. `false` = the game's own uncapped descent. |
| `LayerCompleteLivingShare` | `1.0` | `0.0`–`1.0` | Host-only: the share of LIVING players that must have finished the current layer before the host's end-of-layer panel shows its two choices. `1.0` = every living player. The host's own body's state does not matter: a host below the threshold sees no panel even after finishing, and the panel appears even when the host's body is dead. |
| `ManualWorldSpeedPermission` | `disabled` | `disabled`, `host_only`, `anyone` | Host-only: who may manually change the shared world speed using the lower-right speed control or `/gamerule manualWorldSpeedPermission`. `disabled` refuses every manual change, `host_only` allows only the host, and `anyone` allows all members. Automatic sleep acceleration and restoration are unaffected. |
| `SleepAcceleration` | `unconscious` | `unconscious`, `sleeping`, `never` | Automatic world speed for living players. The native game speeds up during both sleep and knockouts, so the default allows any mix of the two. `sleeping` requires everyone to be asleep. `never` disables automatic acceleration. An awake player always prevents it. Changes apply immediately. |
| `EnergyRecoveryRate` | `1.0` | `0.1`–`10.0` | The host sets one live multiplier for all players. It scales energy recovery while asleep or unconscious. During sleep it also scales the extra recovery from low mood up to neutral. Normal mood changes, awake energy drain, physical stamina, sleep quality and world speed stay unchanged. Use `/gamerule energyRecoveryRate` to change it. |
| `AllowVoluntaryWake` | `false` | `true`, `false` | The host can let players end an ordinary nap early from the sleep panel. The compact count stays available while anyone sleeps. Open or collapse the roster at any time. When waking is disabled or a drug or other effect forces sleep, the panel explains why the player cannot wake early. Also controlled by `/gamerule allowVoluntaryWake`. |
| `PvpEnabled` | `false` | `true`, `false` | Allow direct attacks on other players, including CasualtiesCraft arrows. Use `/gamerule pvpEnabled` to check the rule. Turning it off cancels unresolved hits. Self-injury and environmental hazards stay independent. |
| `ShareBlueprintUnlocks` | `true` | `true`, `false` | Share new blueprint recipes with everyone in this run, including later arrivals. When off, only the reader learns them. Switching the rule leaves earlier unlocks unchanged. Intelligence and first-craft rewards stay personal. Use `/gamerule shareBlueprintUnlocks` during play. |
| `AllowSleepWhileRiding` | `false` | `true`, `false` | Let riders start a nap on a teammate’s back. Medication can still cause sleep with this option off. A separate rule controls waking early. Use `/gamerule allowSleepWhileRiding` to change it during play. |
| `AllowSpectating` | `true` | `true`, `false` | Let players watch a teammate while dead, unconscious, asleep or out of play after a personal ending. Turning it off ends ordinary observation immediately. The cheat command `/gamemode spectator` takes priority. |
| `AllowSpectatorFreeCamera` | `false` | `true`, `false` | Let observers switch to a free camera and explore using the arrow keys. Turning it off brings ordinary observers back to their teammate. Explicit spectator mode retains free camera access. |
| `SpectatorMirrorEffects` | `true` | `true`, `false` | Show the followed teammate’s screen effects and play their critical sounds for everyone watching. Free camera always suppresses both. |

The host grants or revokes session access under **Players**, or with `/op` and `/deop`.
Members can read the announced grant on their own row. The host can edit the roster while the switch is off.
Members cannot run these commands until the host enables it.

**Auto-grant cheats** remembers the member on this host across games. It grants cheats on the next
verified join, when a new game starts or when the host loads a save with the member already present.
It has no effect on who can join. Use **Grant cheats now** for immediate access. Turning off automatic
grants leaves the current grant in place. To remove both, also choose **Revoke cheats now**.

Continue can restore Steam session grants from a world save. Direct grants last for the current direct session.
Opening a Steam world over a direct connection discards archived grants. Character recovery across transports
does not transfer permissions.

### Checking a position and editing a layer

In a session, tap **F3** during play to show or hide the layer, your position and
the pointer position. Each row pairs precise X Y coordinates with the cell in
brackets. Hold **F3** and press **C** to copy a runnable self-teleport command.
This keeps the display in its current state. Pressing C alone keeps its usual
binding. If a game binding or a CUO shortcut uses F3, that binding takes priority.
Close text entry before using these shortcuts.

Travel and edits require the host's permission described above. Use `/tp` or
`/teleport` with a player, `cursor` or an X Y pair. Prefix the destination with
a player or selector to move someone else. `cursor` uses the sender's pointer
at submission. Quote `"cursor"` to address a player with that name.

One unit is one block. The cell at the world origin covers positions from 0
up to but excluding 1 on each axis. A position of −0.2 falls in cell −1.
Teleporting to an integer axis lands in the center of its cell. Use a decimal
for an exact position. `~` keeps the coordinate and `~1` adds one unit to each
target's own coordinate. Edits measure offsets from the sender.

| Task | Terrain | Decorative background | Arguments in order |
| --- | --- | --- | --- |
| Replace one tile | `/setblock` | `/setblockbg` | Cell, tile |
| Fill a rectangle | `/fill` | `/fillbg` | Two corners, tile |
| Copy a rectangle | `/clone` | `/clonebg` | Two source corners, destination's lower-left cell |

Type `/fillbg` and a space. Point at the first corner and press Tab to insert
both coordinates. Type another space, point at the opposite corner and press
Tab again. Add a space, choose a tile such as `casualties_unknown:glass` and submit.
The tile list includes registered mod tiles. Both corners count, in either
order. Keep the entire rectangle within this layer and at most 4,096 cells.

Copying reads the source before writing, so rectangles can overlap. Only tiles
move through this command. Buildings, items and occupants stay in place.
Background tiles have no collision. Replace them with `casualties_unknown:air` to reveal the
original scenery. Foreground and background changes survive rejoining and
continuing a saved game independently.

## `[Save]`

World-archive policy. The host owns it, and the runtime reads it at each decision.

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `AutosaveEnabled` | `true` | | Host-only: write an interval autosave while a world is being played. Off leaves the player's `/save`, the layer-end cut and the menu-return cut in place. |
| `AutosaveIntervalMinutes` | 10 | 1–1440 | Host-only: minutes between two interval autosaves (the `auto-*.cuoz` archives). The interval restarts on every committed cut, whatever triggered it. |
| `BackupRetentionCount` | 10 | 1–1000 | Host-only: how many backup archives one world keeps. The oldest are pruned after each committed cut; the newest archive is never pruned. |

## `[UI]`

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `Language` | `en` | `en`, `zh` | CUO interface language. The localization service normalizes anything starting with `zh` to Chinese and everything else to English. |
| `TrustedModSites` | *(empty)* | Comma-separated hosts with ports | Local approvals for external links on **Settings → Mods**. Clear the entry to forget these sites. |
| `PlayerColor` | *(empty)* | *(empty)*, `#RRGGBB`, `#RRGGBBAA` | Player marker colour. Empty = an automatic, stable per-SteamId palette colour; otherwise the colour itself, in the game's own hex idiom (`#RRGGBB`, or `#RRGGBBAA` for a translucent marker). This local preference travels in the handshake and roster messages. Rule templates leave it alone. |

## `[IpDirect]`

The non-Steam connection path. Ports are validated by BepInEx's range.

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `ListenPort` | 7777 | 1–65535 | TCP port the IP-direct host listens on. |
| `JoinAddress` | `127.0.0.1` | | IP address or hostname of an IP-direct host to join. |
| `JoinPort` | 7777 | 1–65535 | TCP port of an IP-direct host to join. |
| `DisplayName` | *(empty)* | | Custom in-game display name for IP-direct sessions; empty means `player-<id>`. Steam sessions keep the Steam persona name. |

## `[Diagnostics]`

Domain timing and stall recording are independent local options. Only automatic stall recording is enabled by default.
In Online → Preferences → Performance recording you can also start a manual recording.
It ends when you stop it or leave the game. See [reading a profile](logs.md#record-a-stall).

| Key | Default | Allowed | What it does |
|---|---|---|---|
| `AutoProfile` | `true` | | Record freezes and sustained frame rate drops. Save each incident separately. |
| `ProfileThresholdMs` | 2000 | 100–10000 | Time without a game update before automatic recording starts, in milliseconds. The first frame and world generation use 10 seconds. |
| `ProfileMinimumFps` | 24 | 0–240 | Record sustained rates below this FPS. An active game cap limits the threshold to 80% of the cap. Zero disables this test. |
| `ProfileDropPercent` | 50 | 0–99 | Record a sustained percentage drop from the recent median FPS. Zero disables this test. |
| `LatencyInstrumentation` | `false` | | True = collect and log per-domain CUO update-pump timing. |
| `LatencyLogIntervalSeconds` | 1.0 | 0.1–60.0 | Seconds between aggregated hot-path latency log lines. |
| `SlowFrameThresholdMs` | 25.0 | 0.0–1000.0 | A whole frame whose total GameAdapter update time reaches this many milliseconds counts as a slow/frame-drop sample. |

## `[Input]`

| Key | Default | What it does |
|---|---|---|
| `PushToTalk` | `V` | Hold to speak to session members. Change or reset this and the spectator key in the game's **Settings → Input** tab. |

The default microphone opens on a fresh press. Release the key, switch away from
the game, type in a text field or leave the session to stop. After an interruption
or a device error, release and press again. CUO does not save or log audio.

Speech is centred in the main menu. In the world, listen for direction, distance
and reflections. Walls and liquid around either player's head muffle the sound.
On **Players**, adjust **Voice volume** under a member's name. Zero mutes that
person for you. These levels last until you leave the session.

## `[Session]`

| Key | Default | What it does |
|---|---|---|
| `SpectatorFreeFlyKey` | `F7` | Hotkey that toggles the spectator camera's free flight while watching a member. Any `UnityEngine.KeyCode` name is accepted. |
| `SkipIntroCover` | `false` | Whether an ordinary launch into the main menu skips the game's content-warning/intro cover. A launch through Steam's join-a-friend action shows the cover regardless of this setting. |

## Recipe colors

In **Settings → Gameplay**, turn on **Recipe list color contrast** (`clearerrecipes`)
to color recipe frames and names. This built-in option is off by default. The game saves your choice.
Bright green means all ingredients are in your inventory or within reach. Dark red means
something is missing. Turn it off for white and gray. CUO refreshes the visible rows as you
browse, even when another player takes a nearby item. The intelligence indicator still shows the separate risk of a failed craft.

## What is not a configuration key

These values look tunable and are not: they are policy constants in code, and changing one is a code
change (and for the payload cap, a protocol-adjacent decision).

| Constant | Value | Source |
|---|---|---|
| `ModChannel.MaxPayloadBytes` | 64 KiB | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModChannel.cs` |
| `ModRateLimitPolicy` mod-message rate | 20/s sustained, burst 40 | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModRateLimitPolicy.cs` |
| `ModCommandPolicy` | name ≤64, ≤16 arguments, each ≤256 characters, total ≤4 KiB, output ≤32 KiB, error ≤4 KiB, request timeout 10 s, ≤32 pending requests | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/ModCommandPolicy.cs` |
| `ModStatePolicy` / `ModDataPolicy` | key ≤128 characters, ≤1024 entries, value ≤64 KiB | `src/CasualtiesUnknownOnline.Runtime/Session/Mods/` |
| `ContentId` path length | ≤95 characters | `src/CasualtiesUnknownOnline.Abstractions/ContentId.cs` |
| `WorldLease.StaleAfter` | 30 minutes | `src/CasualtiesUnknownOnline.Runtime/Persistence/WorldLease.cs` |

## Related reading

- [Logs](logs.md) — the `[Logging]` and `[Diagnostics]` keys in practice
- [The mod API contract](mod-api.md) — the policy constants above as a mod author meets them
- [How a world is saved](../internals/save-archive.md) — cuts, backups and what the save keys control
- [Build, test and deploy the plugin](../contributing/build-and-test.md) — deploying the plugin that reads this file
- [Glossary](glossary.md) — host rules, hot reload, rule template, native binding

---

[Documentation](../README.md) > [Reference](README.md) > Configuration keys
