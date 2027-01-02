# Permissions and commands: who may do what

The console's command family, the host rules behind it, and who is allowed to use each.

## What the player does

Types a command into the console. Some commands are available to every player, some only to the host, some only to a
member the host has granted cheat verbs. A player expects a refusal to say which rule refused it.

## The command family

| Family | Purpose |
|---|---|
| `/seed` | show this world's [replay code](../game/worldgen-and-layers.md) locally for any player |
| `/heal`, `/reset` | restore a player's body (health, condition) |
| `/give <player> <item>` | create one item in a player's inventory, with its own state |
| `/data` | inspect an item or edit its state with `modify`, `merge` or `remove` |
| `/summon item`, `/summon entity` | create one loose item with optional state or one world entity |
| `/spawn <id>` | create one or more items or world entities at the requested point |
| `/gamerule` | read or change a host rule |
| `/spectate` | follow a member's body after death or an individual ending |
| `/tp`, `/teleport` | move the requester or selected players to one player or an X Y position |
| `/noclip`, `/clip` | toggle or set collision-free flight for the requester or selected players |
| `/unchipped` | set the chip state for the requester or selected players, independently of flight |
| `/skiplayer`, `/skilayer` | advance the group or travel to a specified layer |

A target defaults to the requester when the syntax allows omission. Selectors can address one player
or a group; a destination player must resolve to exactly one identity. `/give` takes a target even
for self (`@s`) to keep player and item candidates distinct. Quoting a target makes it a literal name.
`/noclip` keeps its local toggle and `on|off` forms, and accepts `/noclip <selector> [on|off]`.
With no state, each selected player toggles their own collision-free flight. `/unchipped <true|false> [target]`
takes the value first. True removes the chip and false restores it. With no target, only the
issuer changes. An explicit name or selector may address other players or a group.
The host checks the caller's grant before accepting a travel command. The targeted player applies
body changes locally, only in the indicated generation. A layer change uses the shared descent path.

**A ban is three acts in one, and the third outlives the session.** `Runtime/Session/HostBanService.cs` "sends the dedicated
`NetMsg.Banned` to the target, removes it through the existing session control member-removal surface, and persists the
SteamID so the host rejects the player's later handshakes" — and it is "a session-control-plane behavior with its own state
(the persisted list), not session state", which is why it is a separate collaborator rather than a field on the session.

Selectors name players: `@a` every player including the executor, `@s` the executor, `@p` the nearest player, `@r` one at
random, `@e` the player-entity alias; each takes bracket filters (`type`, `name` or `id`, `distance`, `limit`, `sort`). A
selector that matches several players where one is required refuses and names the count.

`CommandSelectorResolver` filters eligible players before selection, then applies sorting and the limit. An unknown
filter key fails parsing. `/heal @a` includes the executor. `@p` can select the executor at distance zero, while
`@p[distance=1..]` selects the nearest player at least one unit away.

Mod commands use `ICommandInvocation.ResolvePlayers` with `ModPermission.ReadGameState`. In a `HostRelayed`
command the requesting member remains the executor for `@s` and the origin for distance checks. An absent
requester, missing permission, invalid selector or empty match returns no IDs.

**One data language.** An item's own state is written as SNBT text, and the two commands that speak it are `/data` and
`/give` — the ticket's own summary is that "the language and the two commands that speak it" landed together, judged on the
deployed artifact. A per-property keyword form is not a second dialect of the same thing. A list may hold elements of
different kinds (`Runtime/Data/SnbtList.cs`, "Minecraft 1.21.5 does the same"), and the schema a completion walks is the item
state's own root compound (`GameAdapter/ItemStateSchema.cs`), so "which keys are legal here" is answered from the shape rather
than a hand-written list.

Both creation commands accept a literal `x,y` or one of three native anchors. `Runtime/GameAdapter/WorldSummonAnchor.cs` names them: the world
point under the POINTER (`Camera.main.ScreenToWorldPoint(Input.mousePosition)`), the local body's own position
(`PlayerCamera.main.body.transform.position`), or a uniform point in the layer rectangle (`±halfWidth`, `±halfHeight`).

## Host rules

- A host rule is decided by the host and reaches every member that reads it; the member's own check is an interception
  of the gesture it would send, not a second verdict.
- **A cheat verb is refused on the caller's own side first, by name, and the gate has three standings.**
  `CheatVerbGate` is "the CLIENT-side ('front end') check of the cheat family: the acting game instance refuses a cheat verb
  locally, by name, before anything is applied or sent … a closed permission costs no round trip, and the operator reads the
  reason where they typed the verb", and it decides in a fixed order: no active session ("the host's own permission IS the
  online switch, and a member's grant is a grant for a session"), then the host's own standing, then the member's grant.
- Member cheats are off by default. The host can grant or revoke them from the Admin member list
  or with `/op` and `/deop`. The member sees the current grant and any restriction from the host switch.
  A separate, host-only setting automatically grants cheats on future verified joins and world loads.
  It does not control admission. See [save and restore rules](saves-and-recovery.md).
- A write verb is checked on BOTH sides: the member's roster says whether it may run it, and the host checks the same rule
  when the request arrives.
- **A mod's command is shape-checked by the framework and semantically checked by the host's copy of the mod.**
  `Runtime/Session/Mods/ModCommandPolicy.cs`: "the framework validates these BEFORE a command handler runs: the host's copy of
  the mod is still the semantic validator of its parameters, but the wire/protocol shape (name length, argument count/length/
  total, result size) is framework policy and is refused or clamped here" — with concrete rails (`MaxNameLength = 64`,
  `MaxArgumentCount = 16`, `MaxArgumentLength = 256`, `MaxModIdLength = 128`).
- **Two questions are asked at the seam, and they are different things.** `src/CasualtiesUnknownOnline.Application/Kernel/IMemberCommandRules.cs`
  puts the distinction as the design's own words: the per-kind authority declaration ("a property of the WIRE KIND: … the
  same answer in every session of this build") and a host ruling ("a property of the SESSION: the host's configuration and its
  roster decide whether an otherwise member-authorable verb is open, so the same report is refused on one host and admitted on
  another"), and "every member is read per submission, never cached". A rule that reads like a wire property but changes with
  the host's mood is a session ruling, and vice versa.
- **Rules replicate at admission and are enforced by both sides.** The accepted reading of the family's table covers "the
  announcement at admission …; the same verb forced past the local check and refused by the host; the session-end drop and the
  member's own rules when it hosts its own lobby; and the recruit affordance following the" rule. A member that hosts its own
  lobby follows its own rules, and a rule's effect on a control (an affordance) follows the rule.
- Remote backpack access is a rule: it can forbid all remote inventory manipulation, in which case both the view and the
  gestures are refused by name.
- **The access rule has one reading, and an unknown state fails CLOSED.** `Runtime/Session/HostRules/RemoteBackpackAccessPolicy.cs`
  is "the one reading of `RemoteBackpackAccess`: what the rule allows for ONE other player, given that player's authoritative
  state. The host enforces it at its two seams (the native-intent request handler and the custody-transfer core), and a client
  reads the same answers to decide whether a view opens, is view-only, or is refused at all — so the two sides cannot disagree
  about what the announced rule means". "Unconscious or dead" is the landed take rule (`!Conscious || !Alive`), and "an owner
  whose health is not known yet fails CLOSED for the middle value: a client that cannot establish the owner is down must not be
  the reason the host permits a rummage".
- **A member needs BOTH the cheat switch and the roster.** `Runtime/Session/Permissions/SessionMemberCommandRules.cs`: the two
  questions are "the cheat SWITCH a host configures (`IHostRules.AllowMemberCheatVerbs`) and the cheat ROSTER a host edits with
  `/op`/`/deop` (`CheatPermissions`)", and "a member needs both, which is the user's 2026-10-18 ruling".
- **Joining a RUNNING world is the only join the host may refuse.** `HostRulesPolicy.cs` gates "whether a brand-new member may
  handshake while the host is already in a world", and "reconnects and pre-world/menu/generating joins are always allowed; this
  only gates the 'join a running co-op world' case".
- **The body-action families are host rules too.** `AllowPush` refuses the push/shove gesture on the operator's own client
  with a named line (`refusal.push_disabled_by_rule`) and refuses the same request again on the host when one arrives against
  a stale announcement — a member's client is never the gate (decision 263's shape). `AllowAlwaysCarry` lifts the game's
  carried-side state rule (a conscious-alive body may be carried), while the CARRIER's own alive/conscious state stays pinned
  by the kernel invariant (`GameState/Domains/Players/PlayerDomainModule.cs` `AssertCarryFields` refuses a relation whose
  carrier is not alive/conscious): an unrunnable relation is not a permission the interaction layer may grant, so the switch
  stops at that boundary. Both are announced with the rest of the set. A piggyback stack limit is **not a rule**: the
  carry table is one carrier to one carried body, so there is no N+1st body for a limit to refuse, and the user decided on
  2026-11-18 to drop the switch rather than ship one that cannot act (a stacking model would be a new feature with its own
  ticket if it is ever wanted).
- `HostRuleCensus.Rows` defines the rules available to the admin page, templates and `/gamerule`.
  `HostRuleSet.FromOptions` combines `HostRulesOptions` and `RespawnOptions`. Each entry has a gameplay
  or admission check. A feature without one stays out of the list and the announcement.
- Reading a rule is open to every player; changing one is the host's, and it is one verb shaped like Minecraft's
  `/gamerule`: the user's 2026-10-23 ruling asked for it and "the live syntax was fetched and cross-checked before this
  design was written".
- `/gamerule` later JOINED the op family: changing a rule became a permission'd action rather than a host-only one, so the
  same grant that opens the other cheat verbs opens this one.
- **A rule value fails closed.** A misspelt or unknown value never widens a rule: the accepted record states the trap — "a
  typo in a rule's config value silently widens it", because the configuration library clamps an unknown string to the FIRST
  acceptable value — and its reading is that "the capitalised spellings and the typo case read `deny`/`warn`". The rule's own
  text forms and its typed value are one definition.

## Refusals

A refusal is TYPED before it is worded: `src/CasualtiesUnknownOnline.GameState/RejectionReason.cs` names the reason —
`NotAuthorized`, `WrongRevision`, `WrongEpoch`, `BlockAlreadyBroken`, `InvariantViolation`, `Conflict` and `HostRuleDenied`
among them — and the sender is answered by name. `HostRuleDenied` carries its own rule: "the refusal is the host's policy
rather than the report's shape", answered because "a console write has already changed the sender's local object and the
sender settles that change back on receipt".

| Condition | The player reads |
|---|---|
| the command exists but this player may not run it | a line naming the missing permission |
| a selector matched several players where one is required | a line naming the count and asking for one |
| a selector matched nobody | a line naming the selector |
| the host rule forbids remote inventory manipulation | a line naming the rule |
| the command's argument does not parse | the argument's own diagnostic |

Every line is rendered by the client that reads it, in that client's language.

## Who judges

The host validates a command that acts on the session and answers it; the console itself decides only whether the line
can be assembled. A permission refusal is decided by the host, never by the asking client alone.

## What travels

The command, its arguments, the answer (a key plus its values) and, for a member, the permission its roster carries.

## What the player sees and hears

The answer appears in the console history as one line; a refusal names the rule or the argument that stopped it.

## Records

Decisions 228 (the console is the only command surface), 263 (host rules), 264 (`/data`'s data language), 269
(`/gamerule`'s shape), and root rule 17 (Minecraft's current template). Accepted:
[Interactive console](../../backlog/done/in-game-command-console-interactive.md),
[backpack policy](../../backlog/done/remote-backpack-access-policy.md) and
[selector scope](../../backlog/done/selectors-exclude-the-executor.md).

## Gaps

- The complete per-verb permission table (which verb needs which grant) is not recorded here yet; the roster and the
  command implementations hold it.
