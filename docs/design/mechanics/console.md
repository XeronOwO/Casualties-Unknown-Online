# Console: the command and chat surface

The in-game command surface every player uses to run commands, answer the host and talk.

## What the player does

Open chat with Enter or a command with slash. Typing narrows the suggestions. Tab accepts one, Enter
submits once and closes, and Escape cancels. A blank line closes without sending. A rejected message
stays editable, while a refused command closes and leaves its feedback in history.

## What the game itself does

The slash surface is CUO's own overlay drawn on the game's canvas; the game's native console remains a separate surface.
In an online session, the native console keeps its own editor, history and bindings, but command execution is dispatched
through CUO so the same permissions and multiplayer behavior apply. The slash overlay owns its own input line, history
and completion, and captures the keys it needs (Escape, Enter, Tab, history keys) so the game's own handlers do not act
on them while it is open.

The native `bind`, `repeat`, `addcustomcommand` and `removecustomcommand` commands remain available as local console
wrappers during a session. A configured native custom command is treated as a wrapper only when its name appears in the
game's own custom-command settings. Each command string it expands returns through the intercepted native execution
entry and is dispatched by CUO. A custom alias cannot shadow any registered CUO command. Fixed native utilities
keep their native entry if a mod registers the same word for slash input. The game’s `music` utility stays local. The MP3 item plays for people nearby. Built-in CUO commands always retain priority.

The local console and presentation commands listed below also remain native because they only affect the local console,
settings, clipboard, file browser, audio or view. `/clear` clears both output buffers while keeping native input history.
CUO handles gameplay commands before a delegate can run. The host checks member grants, expands selectors
from the requester's body and addresses the owners of supported actions in the current generation.
Owner commands wait for confirmation. Shared layer effects follow the host's committed decision. Local progress deletion has no network route. The game's `CheckForCheats` only disables achievements and displays a warning, while
`CheckForWorld` only requires a loaded player body. Neither check is a multiplayer permission. The actual CUO role,
cheat and host checks come from the CUO command selected below.

## Native command inventory

The decompiled game build `27388784` registers 48 fixed runtime command names and an additional editor-only `setachievement`.
The game's `Command` type has no static alias field. User-defined aliases are separate entries in the native console
settings. The table records the full fixed command set. `C` means the original command calls `CheckForCheats`, which
warns and disables achievements. `W` means it calls `CheckForWorld`, which refuses without a loaded player body.

| Native command | Original local effect and checks | Online CUO path |
| --- | --- | --- |
| `help` (ConsoleScript.cs:519) | Lists the game's command registry. | CUO `/help` lists CUO commands for this caller. |
| `heal` (ConsoleScript.cs:529) | Heals the local body. `C`, `W`. | CUO `/heal` uses its cheat grant, selector and host/owner application path. |
| `coagulate` (ConsoleScript.cs:544) | Clears bleeding on the local body. `C`, `W`. | CUO cheat, default self. Stop bleeding on each selected body. |
| `kill` (ConsoleScript.cs:556) | Sets local brain health to zero. `C`, `W`. | CUO `/kill` uses its cheat grant, selector and host/owner application path. |
| `spawn` (ConsoleScript.cs:563) | Creates one item or building near the cursor or at a position. `C`, `W`. | Host creates counted items or entities at the requester’s point with the CUO summon path. |
| `spawncategory` (ConsoleScript.cs:619) | Creates each item in a loot category near the cursor and turns off gravity. It parses and reports the requested position, but does not use it for placement. `C`, `W`. | The host scatters the pool within three units of the requested point. Each object follows the same physics as a loose item from `summon item`, including after pickup, release, rejoin and Continue. |
| `tp` (ConsoleScript.cs:641) | Moves the local body and camera to a position. `C`, `W`. | CUO `/tp` checks the cheat grant and applies host-authorized player travel. |
| `skiplayer` (ConsoleScript.cs:657) | Advances or selects the local world layer. `C`, `W`. | CUO `/skiplayer` checks the cheat grant and advances the shared world through the host. |
| `log` (ConsoleScript.cs:680) | Writes text to native console history. | Native local utility. |
| `talk` (ConsoleScript.cs:689) | Makes the local body speak. `W`. | Anyone may speak as self. Speaking as another player requires cheat permission. |
| `alert` (ConsoleScript.cs:700) | Displays an alert on this client. `W`. | Native local utility. |
| `saveandquit` (ConsoleScript.cs:713) | Saves the native game and leaves to the main menu. `C`, `W`. | Host only. Use the shared run exit and the native final-layer guard. |
| `resetskills` (ConsoleScript.cs:726) | Resets local character skills and experience. `C`, `W`. | CUO cheat, default self. Reset skill progress on each selected body. |
| `timescale` (ConsoleScript.cs:739) | Changes this process's Unity time scale. `C`, `W`. | Host checks the cheat grant and manual speed rule for the requester. Use the shared clock at 1×, 5× or 20×. |
| `setconsoleheight` (ConsoleScript.cs:750) | Changes the local console height setting. | Native local utility. |
| `setconsolecolor` (ConsoleScript.cs:770) | Changes the local console color setting. | Native local utility. |
| `copylog` (ConsoleScript.cs:801) | Copies the local native console log to the clipboard. | Native local utility. |
| `clear` (ConsoleScript.cs:806) | Clears native output. | CUO `/clear` empties the CUO buffer and native output. Command recall remains. |
| `addxp` (ConsoleScript.cs:811) | Adds experience to a skill on the local character. `C`, `W`. | CUO cheat, default self. Grant experience on the selected owner. Also accepts `xp` and `experience`. |
| `applylayermodifier` (ConsoleScript.cs:845) | Applies a modifier to the local world. `C`, `W`. | Use `/applylayermodifier <index> [true|false]`. Omission enables the modifier. The host commits each change for the current layer. |
| `loglocale` (ConsoleScript.cs:857) | Reads a locale entry to the native log. | Native local utility. |
| `nukeplayerprefs` (ConsoleScript.cs:901) | Deletes one or all local PlayerPrefs. `C`. | Local cheat only. Require an explicit key or `*` and `--confirm` before calling the native action. Never relay deletion of local progress. |
| `openfolder` (ConsoleScript.cs:916) | Opens a local saves, locale or music folder. | Native local utility. |
| `setbodyfield` (ConsoleScript.cs:946) | Reflectively writes a field on the local body. `C`, `W`. | CUO cheat, default self. Set a public instance scalar field on the selected body. |
| `setlimbfield` (ConsoleScript.cs:968) | Reflectively writes a field on a local limb. `C`, `W`. | CUO cheat, default self. Set a public instance scalar field on the named limb of each selected body. |
| `amputate` (ConsoleScript.cs:998) | Dismembers a local limb. `C`, `W`. | CUO cheat, default self. Apply the native extremity and dismemberment checks on the owner. |
| `reattach` (ConsoleScript.cs:1022) | Reattaches a local limb. `C`, `W`. | CUO cheat, default self. Restore the selected limb on the owner. |
| `unchipped` (ConsoleScript.cs:1042) | Changes the local world's chip state. `C`, `W`. | `/unchipped <true|false> [target]` removes or restores the chip. The host authorizes the change. Only the issuer is affected unless a target is supplied. |
| `addcustomcommand` (ConsoleScript.cs:1054) | Adds a persisted local alias. `C`, `W`. | Native local wrapper. Each expanded command is dispatched by CUO. |
| `addliquid` (ConsoleScript.cs:1072, 1100) | Adds liquid to the item in the local main hand. `C`, `W`. | CUO cheat, default self. Use each selected player’s main-hand liquid container. |
| `locate` (ConsoleScript.cs:1105) | Searches local objects and teleports the local body. `C`, `W`. | CUO cheat, default self. Search the selected client’s objects and travel to the result. |
| `removecustomcommand` (ConsoleScript.cs:1135) | Removes a persisted local alias. | Native local wrapper. |
| `music` (ConsoleScript.cs:1157) | Controls local background music or opens its menu. `W`. | Native local utility. |
| `bind` (ConsoleScript.cs:1191) | Adds, lists or clears local keyboard command bindings. | Native local wrapper. Each bound command is dispatched by CUO. |
| `repeat` (ConsoleScript.cs:1251) | Runs a local command string repeatedly with a delay. | Native local wrapper. Each expanded command is dispatched by CUO. |
| `explode` (ConsoleScript.cs:1266) | Creates a local explosion at a position. `C`, `W`. | Host resolves the explosion at the issuer’s precise point with the optional damage settings. |
| `floodfill` (ConsoleScript.cs:1344) | Fills local world tiles with liquid. `C`, `W`. | Host starts the native liquid fill on the selected cell. |
| `spawncharacter` (ConsoleScript.cs:1360) | Spawns a character in the local world. `C`, `W`. | Unavailable online. The native command creates an unowned body without a player identity. Outside a session the game still handles it. Normal character selection is unchanged. |
| `echo` (ConsoleScript.cs:1374) | Toggles native console command output. | Native local utility. |
| `ui` (ConsoleScript.cs:1387) | Toggles this client's game interface. `W`. | Native local utility. |
| `freecam` (ConsoleScript.cs:1393) | Toggle free camera. While following, the same rule applies as for `/spectate freefly`. | CUO local. Independent use requires cheat permission. |
| `starterkit` (ConsoleScript.cs:1403) | Spawns a local kit and awards experience. `C`, `W`. | CUO cheat, default self. Use the native kit and layer XP on each selected owner. |
| `noclip` (ConsoleScript.cs:1444) | Toggles local collision-free movement. `C`, `W`. | CUO `/noclip` checks the cheat grant and uses host-authorized per-player travel. |
| `playsound` (ConsoleScript.cs:1453) | Plays a sound on this client. | Native local utility. |
| `fullbright` (ConsoleScript.cs:1462) | Toggles local debug lighting. `C`. | CUO cheat, default self. Toggle each selected client’s lighting. |
| `plushies` (ConsoleScript.cs:1468) | Spawns local plushies. `C`, `W`. | Host creates the collection in a line at the requester. |
| `dunemode` (ConsoleScript.cs:1479) | Enables a local mode until the game restarts. `C`. | Unavailable online. Both consoles omit this entry and reject it even through binds, aliases and repeat. Choosing the Dune character is independent. |
| `errorlogging` (ConsoleScript.cs:1490) | Toggles native console error logging. | Native local utility. |

`addliquid` is assigned to a local variable at `ConsoleScript.cs:1072` and
registered through that variable at `ConsoleScript.cs:1100`. `setachievement`
is present only in the Unity editor build at `ConsoleScript.cs:1495`. It is
not a runtime command.
The CUO aliases are `?` for `/help`, `list` for `/players`, `tell` and `w` for `/msg`, `teleport` for `/tp`, `clip` for
`/noclip`, `xp` and `experience` for `/addxp`, and `skilayer` for `/skiplayer`. Those are CUO aliases, not fixed native commands. A native custom alias runs
only when the game marks it custom and its name remains in the native settings list. Its expanded lines are checked by
the same CUO registry, so an alias cannot shadow a hidden host-only name or a cheat-gated command.

## Casualties Craft commands

With the add-on enabled, `blueblood`, `unlock_brainsurgery`, `brainsurgery_prepared`, `oploots`, `level_18`,
`level_21` and `level_25` take a player name, ID or selector. Omission selects the issuer. For example,
`/blueblood addvolume 100 @a` issues a separate change for each player and `/blueblood query @a` lists their
volumes. Use `setvolume` with a nonnegative amount or `remove` without an amount.

Use `/oploots at cursor` or `/brainsurgery_prepared at 10,20` for placement without changing a nearby player.
`/locate_lime_lifepod` takes no player argument. Only content addresses carry the namespace, as in
`casualties_craft:chipjammer`. The add-on uses the shared permission, selector and command receipt paths.
A confirmed remote result identifies its target. The host checks the patient's current position before placing
a table. Patients at the same site in one command share a table. Every owner receives their own equipment at
their current position. Occupied slots leave the new gear on the ground. A failed placement for one patient
does not prevent another patient from receiving equipment.

## Layer modifiers

Choose the native number from the named suggestions. For example, `/applylayermodifier 10 false` ends a solar flare.
The result appears in the console. The ordinary native alert below the centre of play describes a change in the world.
Repeated choices leave the effect intact and preserve the chip state each player had before the flare.

The host keeps the generation draw and records changes separately. Temperature, wet or dry placement and mood each
have one effective choice. Fog can coexist with rain. Gravity and ore generation use a shared random seed. For a flood,
the host records only newly wetted cells. Each peer keeps any solid block or different liquid already occupying them.
The resulting fluid continues to move. The host distributes creatures, barrels and medicine through runtime replication.
Disabling a modifier stops its ongoing effect. It does not recall existing objects, restore mined terrain, reverse a
mood change or roll back fluid flow. A player entering the layer receives the current choices without another spawn,
mood reward or notice. The next layer starts with its own draw.

## Command replies

A command handler describes the outcome and any targets. The issuer reads that result directly.
For a shared action the host sends the same result to other players in the world. Each observer
sees a quieter line with the issuer's name and their own language's chat separator. The console
captures the name at delivery. Keyed history can be read again in another language. A target
gets one copy even when they issued the command themselves.

The framework routes successful world and body commands, host rule changes and host-relayed
cheat commands from mods. Help, private chat, local tools, personal views, state inspections,
administration and errors retain their own audiences. A silent result adds no line. Native
utilities keep their local output and the native console mirrors the reader's rendered CUO result.

A successful send only starts an instruction. For an owner's heal, the host waits for a
matching, validated body report. A kill or refusal carries no replacement snapshot. Travel
and native actions use a receipt for the current run, layer and selected owners. All owners
must confirm before a group success. Partial execution names successful targets and reports
failures privately. A missing confirmation leaves the outcome uncertain. The host never
replays a command just to obtain a receipt.

The first native cheat can disable achievements. CUO displays that warning as a system notice
so applying an instruction on another player cannot open their editor or add a synthetic command to recall.

The native `/spawn <id> [position] [condition] [count]` has a single name slot.
Players type an item or entity name directly. Both kinds appear together
and complete to full IDs. The original condition slot still precedes count
for both kinds and only affects items. A shared creation service does not
change the native command's argument order or introduce a group prompt.
Resolve the address against both catalogs before applying the count or
automatic pickup. When both kinds match, refuse the command and show
`/summon item` and `/summon entity` with the address the player entered.
A namespace can distinguish two owners. If both kinds still share a full
address, each must remain discoverable in its own group and create the
chosen template even on replay.

The CUO command `/summon` offers `item` and `entity` groups. For a trap,
type `/spawn spike` or `/summon entity spike`, complete
`casualties_unknown:spikestabber` and point just above solid ground. A
grounded prefab checks the cell one unit below that point on the host.
Each replay binds the same cell for later terrain changes. Native buildings,
traps, animals and live mod templates use the resource name for replay.
Variants can share a localized label and still have distinct resource names.

`/summon entity <id> [position]` creates one entity. To create a loose item even
within reach, use `/summon item casualties_unknown:bandage player {Condition:0.5f}`.
Use the reported instance ID in `/data get id <id> Condition`. Inventory,
world and container locations share one persistent item payload.

The session accepts one to 128 copies per `spawn`. Items created within two units use the requester's
give path. A loose magazine starts with rounds proportional to its condition. `heal true` keeps severed
limbs detached. Quote a player named `true` or `false`. Native position words and skill names complete
alongside the appropriate target, limb, field and category choices. The player who types a position
resolves `cursor`, `player` or `random` before the host checks its bounds.

## Positions and edits

The player sees one coordinate system in suggestions, the F3 readout and all
travel and edit verbs. Negative positions floor toward the lower cell. World
zero is the lower-left corner of cell (0, 0). An integer axis means a cell
center, a decimal a precise point, and a tilde an offset from each subject.
The issuer expands unquoted `cursor` in a destination slot to two precise
numbers before relay. The host validates every destination before dispatch.
Tab commits both integer axes from one pointer sample and leaves committed
arguments alone. A typed name in quotes stays a name.

F3 toggles on release unless C requested a precise self-teleport command
during that press. Losing input ownership cancels the gesture. The display
has no pointer or text focus and can remain visible alongside an open console.
A conflicting native or CUO shortcut takes precedence. The host authorizes
`/setblock`, `/fill`, `/clone` and their `bg` variants using the existing cheat
grant. `keep` protects occupied cells. `outline` preserves the interior of a fill and `hollow` clears it.
`masked` skips air in a clone. The default is `replace` on both planes. See [the edit rules](world-interaction.md#command-edits).

## Reusable native structures

`/place structure <id> [position]` copies one named authored site. The issuing player's cursor is the default
position. A full world coordinate, `player`, or `random` can be supplied. Completion reads the same catalog the host
accepts. The host validates the whole foreground tilemap footprint, then writes the map as one peer update before
activating its direct `Item`, `BuildingEntity`, and `DOSPAWN` children. Their authored local offsets and rotations
are retained, and the existing item/entity state paths remain responsible for replication. Repeating a placement
over any occupied authored cell is refused. A successful placement is recorded with its layer so Continue can rebuild
the authored building children at the same positions and reapply their saved health, open state, and durable trap
state. World items continue through the item archive. Continue does not rerun one-shot `DOSPAWN` helpers, which could
otherwise create another copy of contents already recorded in the archive.

The catalog contains `biocontainer`, `brickloot`, `cratepod`, `crystalspawnplatform`, `lifepod`, `lifepodcollapsed`,
`longcorridor`, `medicalbuilding`, `minipod`, `restspot`, `steelbridge`, `steelthing`, `woodcross`, and
`woodhorizontal` in the `casualties_unknown` namespace. This operation uses the native resource's authored map and
direct children. It does not rerun surrounding random terrain or separately generated ambient loot, place a
background layer, or accept item-state SNBT as scene data.

## Rules and states

- The surface is bottom-anchored, translucent, and leaves the world visible behind its history.
- While it is open the full history is shown, with no fading; fading belongs to the transient notices that appear when
  the surface is closed.
- Consume the opening key once. IME composition owns its own keys.
- Tab accepts the selected row. Scroll or use the arrow keys to reach every candidate, even in a
  large catalogue. Only the visible window is bounded.
- A target can be a unique display name, a player ID or a selector. Quotes make a target literal:
  `"@a"` is a name, not the whole group. Preserve them through relay and on mod selector arguments.
  Duplicate names require an ID. Show enough detail in the suggestion to choose the right player.
- Arrow keys preview the available targets. Tab or a click commits the selected target.
  At the end of a complete selector, only `[` remains. Tab or a click opens the filters.
  Space continues to the next argument. Enter submits the current target unchanged.
- `kind=exp`, `kind=milky` and `kind=dune` select by the live body or its character snapshot before
  sorting or choosing the nearest player. Unknown subjects do not match a kind. `type=player` still
  describes the entity and works together with `kind`.
- Filters support `type`, `kind`, `name`, `id`, `distance`, `limit` and `sort`, each at most once. Choose either
  `name` (even for digits) or `id`. A quoted name can contain commas, brackets and escaped quotes.
  A distance is a finite nonnegative number or an inclusive range with at least one bound. A reversed
  range or a malformed filter selects nobody. `CommandSelectorFilterTests` covers these rules.
- `ICommandInvocation.ResolvePlayers` reads an invocation snapshot under `ReadGameState`. On a relayed
  command the requester is the origin and `@s` target. A requester without a body has no targets.
  `ModCommandSyntaxTests` covers local permission checks, relay, distances and departure.
- `/give @s casualties_unknown:foliage` names the target before the item. Requiring the target avoids mixing player
  and item suggestions. Both `/give` and `/summon item` accept an item id. A bare id or display-name
  fragment can find a candidate. Tab inserts its full `namespace:path`. `casualties_unknown:` names the game's own entries. A mod's namespace names an item only
  while that mod's definition occupies the game table entry. SNBT completion uses the same check as execution.
- `/give @a casualties_unknown:bandage{Condition:0.75f} 2` delivers two separate items to each match.
  The count defaults to one and uses the same 1–128 range as `/spawn`. A guest sends one request per
  distinct recipient. The host validates permission, count, state and recipient before creation.
  Each item uses the next compatible free slot, then a fitting carried or worn container, then the ground at
  the recipient. The host reads hand indices from the recipient's rig for tools restricted to hands.
  When the live inventory cannot accept a predicted placement, the recipient drops the same instance.
  Same-frame grants share a fresh inventory report. The host preserves outstanding grants across older
  reports only while custody and the destination still agree. A report containing an instance acknowledges
  it in its actual location. Each console reads item and container labels from its own game and mod catalogues.
- `/data get @a slot 0` reports each matching slot and names empty ones. Writes still address a single
  owned item. The host can query death counts with a selector. Watching a teammate and choosing a
  teleport destination each need one viewpoint or destination. Teleport subjects can be a group.
- Player-directed verbs default to the command requester when their grammar allows an omitted target. `/heal` is
  shorthand for `/heal @s`; `/give` keeps an explicit target because its first argument must distinguish player from item.
- If a mod registers an existing vanilla id, the vanilla item keeps both its bare id and its `casualties_unknown:` address.
  If two mods claim the same non-vanilla item key, neither address is offered and typing the bare id cannot
  select a winner by load order. Entity names follow the same ownership rule in the building catalog.
- The world palette and player filter share the reserved namespace. The block
  `glass` resolves to `casualties_unknown:glass`. Both `@a[type=player]` and
  `@a[type=casualties_unknown:player]` select players. A different prefix
  can identify only its owner's registered content.
- Escape closes the surface and must not reach the game's own pause handling.
- The line is a single line with its own cursor and selection; the cursor sits where the next character goes.
- Up and Down recall submitted lines when no list is active. Ctrl+Up and Ctrl+Down recall only commands.
  Moving beyond the newest entry restores the draft and caret. Consecutive duplicates count once.
- `/history` prints only commands, without triggering closed notices. `/history clear` clears input recall
  (including the local file); `/clear` clears both output tabs, not input recall. `/?` and `/list` are aliases of
  `/help` and `/players`. See [overlay](../surfaces/command-overlay.md) for display and storage limits.

- `/msg <player> <message>` (also `/tell` and `/w`) names a single connected peer by name, decimal ID or
  hexadecimal ID. Tab quotes names when required, including numeric names. If a name is ambiguous,
  completion displays both the name and ID and inserts the ID. The message preserves internal spaces
  and quote marks. It never enters input recall.
- A locally rejected chat line keeps the draft, caret and undo stack. A public line echoes after the
  transport accepts it, or locally for a solo host. Partial host delivery reports the failed count and
  clears the draft so pressing Enter cannot resend to everyone. There is no automatic retry.

## Refusals and answers

A command's answer is a line in the console, in the reading player's language. A command that refuses names why. Two
families of answer exist, and both are localized by the client that reads them: the answer the host decided (it travels
as a key plus its values) and the answer the console itself decided (the line never left the client).

Player-facing replies show names in place of Steam IDs. `ConsolePlayerName` resolves player
fields on the reading client from the local persona or the session roster. History keeps the name at delivery,
even after a rename or departure. Missing names use a localized role or unknown-player label. Peer IDs remain
valid for routing, exact target selection and diagnostics. Amounts, slots and item identifiers are not player fields.

Malformed item addresses return `item.answer.invalid_address` with the input and
`casualties_unknown:bandage` as a valid example. Unknown blocks return `edit.tile`.
An unknown namespace, a mod address with no matching injection or an ambiguous mod item key is refused with
`item.answer.refused_unknown_definition`, naming the original input. No item is created.

## Who judges

A command's own rules decide whether it runs; where the command acts on another player, the host validates it and answers.
The console surface itself is a client-side surface: it decides nothing about the world, it only collects the line and
shows the answer it is given.

## What travels

A command that acts on the session travels to the host and its answer travels back. A chat line travels to the other
players and is shown by each of them in their own surface. A private line uses a separate route. The host
reads the plaintext, verifies the author and recipient, and relays only to that recipient. The guest author
sees an echo on host acceptance, not a read receipt. A later host refusal never restores private text or
overwrites a newer draft. No private line falls back to public chat. Both routes
accept one nonempty line of at most 200 UTF-16 code units. Session end clears the transcript and draft.
The item command checks the address before passing the bare game-table key to item creation. Replicated items
and saves keep that same bare key; the namespace is not part of their stored identity.

## What the player sees and hears

The candidates appear above the input line as they type; the answer appears in the history with the surface still open; a
refusal is one line, never a silent no-op.

## Records

`../../architecture/surfaces.md` (console row), `../../decisions/active.md` 228 (the `/` overlay is the only command and
chat surface), 264 and 269 (the `/data` and `/gamerule` families follow Minecraft's template).
The [namespaced id contract](../../backlog/done/id-system-namespaced-ids.md) D6 states that the "bare id remains
the game-table key". Its case 18 allows both conflicting addresses to resolve in the registration catalog, not
to create both items. `Runtime/Session/Content/ModContentResourceLocationSource.cs` (`OwnsItemAddress`) and
`Runtime/Session/Commands/ItemDefinitionId.cs` (`TryResolve`) enforce that distinction for commands. See
`GameAdapterItemInjectionContractTests` and `CommandConsoleWorldSummonTests`.
The [content namespace decision](../../backlog/done/namespaced-content-identifiers.md)
supersedes that ticket's prefix. `Abstractions/ContentId.cs` defines
`BuiltInNamespace = "casualties_unknown"`. See `WorldBlockCatalog`,
`BuiltInResourceLocationSource` and `CommandSelectorResolverTests`.
`Runtime/Session/Handlers/PrivateChatHandler.cs` (`packets.Send(author, NetMsg.PrivateChat, msg);`)
and `PrivateChatTests` cover relay, refusals and isolation from bystanders. `ChatSubmissionTests` covers
transport failure, partial delivery and the boundary between a failed draft and input history.
`Runtime/Session/Commands/ConsoleInputSession.cs` (`SubmitOrClose`, `WalkHistory`) and `ConsoleHistory.cs`
(`CanSave`) govern input. `ConsoleInputSessionTests`, `ConsoleHistoryTests` and `ItemCompletionFlowTests` cover
empty Enter, command recall, and completion through to parsing. Accepted:
`../../backlog/done/in-game-command-console-interactive.md` (batch `20261018-t`), which fixes the surface's look, its
live suggestions, its no-fade history and the Escape interception.
The native inventory was derived from build `27388784`'s local decompile at
`reversing/build-27388784/Assembly-CSharp/ConsoleScript.cs:18` (SHA-256
`CD3BEFD25B1BB2C5BE80B1CCFC5066C8F1C10647EEBA4C9B9F3C16EFD3B4F5A4`) and
`reversing/build-27388784/Assembly-CSharp/Command.cs:7` (SHA-256
`64F0AE77EC1CFE0359747BE22663AB11875D815C66BB908781B2DB8EB57CB4BF`). Each table row records the declaration line.
`CheckForCheats` only disables achievements and alerts at `ConsoleScript.cs:1583–1590`; `CheckForWorld` only checks for a
loaded player body at `ConsoleScript.cs:1574–1580`. The active session routing and acceptance work are tracked in
[`direct-commands`](../../backlog/done/direct-commands.md).

## Gaps

- The [Windows input checks](../../backlog/done/private-chat.md#windows-input-and-scale) cover Pinyin,
  empty Return, keypad Enter and a click on the description. Other input methods remain unmeasured.
- The [command ticket](../../backlog/done/direct-commands.md) separates the live bind, repeat, custom
  alias, grant and offline checks from the full name inventory. Only a subset of gameplay effects ran live.
