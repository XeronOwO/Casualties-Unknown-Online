# One command channel

- Status: Done
- Priority: High
- Source: 2026-12-20 two-player IP-direct playtest, reported by the guest. Numbers match the report.

## Reproduction and acceptance

Use an isolated pair and the same build for compatible rows. These are expected results, not observations.

| Report | Evidence | Check |
| --- | --- | --- |
| 4 | machine | Check native verbs and reusable selector conventions. Cover tp (player and coordinates), collision and chip state as distinct operations, and a synchronized layer jump; include feedback, usage, completion and refusals. |
| 4a | machine + visual | Every player selector slot accepts a unique nickname in one completion as well as a full selector. Quote spaces and escape quotes and backslashes. Match names and IDs, distinguish duplicate names, refuse ambiguous input, and never expand a quoted name into a group. Require an explicit target for give: offer only players and selectors first, then items. Use `/give @s bandage` for self. |
| 6 | visual + machine | Submit once with Enter. Close the overlay, release control and preserve history and feedback, including a refused command. |
| 7 | visual + machine | Browse the full give catalogue beyond digits and A, navigate to the last match by keyboard and scroll, then execute. Limit the viewport, not the result set. |
| 9 | machine + visual | Slash opens CUO. Backquote opens the native console with a localized hint to use slash, not a replacement window. Preserve native editing, history, binds and repeat. Dispatch native commands through CUO with the same permission check and feedback as slash. Cover unprivileged and granted members, host and offline controls. |
| 10 | visual + multiplayer | A successful shared-rule change identifies who performed it, alongside the rule and value in force, so players can attribute the change. |
| 11 | command surface + docs | Review gamerule spelling against the game's camelCase convention. If camelCase becomes canonical, retain a deliberate compatibility path for existing snake_case commands and update help, completion and both language docs. |

## Follow-up from December 20

The current session patch intercepts opening as well as execution. Routing a
command is not a reason to suppress the native window. Check the native
entry, bindings and repeats separately, including quoted names and aliases.
Track coordinate completion and the wider command set in
[world commands](../done/world-commands.md).

Inventory every native command and alias, not just the ones that already
have CUO names. For each record the permission (ordinary, cheat or host),
the affected player or shared state, the executing peer, validation and
replication. Preserve local-only effects where appropriate. No native
delegate may bypass the same policy via history, a bind or repetition.

The native console remains the native view. CUO command replies are mirrored
into it only while it is open; command dispatch, permission checks and the
CUO command buffer remain shared with slash commands. Keep native history and
input clearing on the native path.

## Follow-up from December 23

The sleep acceptance capture showed `/gamerule allow_voluntary_wake` success
messages that state the resulting value without naming the actor. Add actor
attribution to the player-facing confirmation for both host and authorized
member writes. The host log already records the actor, but that does not help
players reading the console output.

Before this batch, the public rule names were snake_case, including
`allow_voluntary_wake` and `energy_recovery_rate`. That differed from the
game's camelCase gamerule convention. The full rule set and compatibility
impact were reviewed in this batch. The naming decision is recorded in the
checkpoint below. The response path now carries the actor identity for
successful writes.

## Report 9 focused acceptance plan

| Case | Setup and action | Pass evidence | Class |
| --- | --- | --- | --- |
| 9a | One host and one sandbox member in the same fresh IP-direct world. Open the native console and run `help tp`, `?`, `list`, `bind list`, then `clear` and `help tp` on both peers. | Both surfaces remain the game's console and show the localized slash hint. CUO-owned names and aliases produce CUO answers mirrored in native history, with input cleared. Native `bind list` stays local; `/clear` clears both output buffers while preserving recall. Capture one frame per client after a CUO answer. | machine + visual |
| 9b | On the member, add a temporary custom alias named `kick` whose action is `help`, then run `kick no-such-player`. | The alias cannot shadow the CUO host-only `kick`; the request receives the CUO permission refusal before any target action. Native console settings digest is identical before and after the temporary alias. | machine |
| 9c | On the member, add a temporary `help_tp` custom alias whose action is `help_tp`. Run `repeat 1 0 help_tp`. Select an unused F-key, bind it to `help_tp`, close the native console, stage that key through acceptance `VirtualInput`, observe the CUO result, release it, and remove only the test alias/bind. | Repeat and the native bind each produce exactly one CUO `/help tp` answer. Temporary settings are absent after cleanup, and the console settings digest is unchanged. | machine |
| 9d | Launch a separate owned host with no online session and run native `help` and `bind list`. | Native help and bind output use the native log, CUO's line count does not change, and no online-session routing is claimed. | machine |

The live pair is shared across 9a–9c; 9d uses a separate single-client process.
All temporary native aliases and bindings are created on the sandbox member and
removed in memory before its owned process exits. The acceptance startup hook
must suppress `ConsoleScript.WriteConsoleSettings` so the test cannot write the
player's native `console.json`. No command in this plan changes player or shared
world state. Run the patch-contract checks, build and deploy the exact commit
before driving clients. A visual pass uses a captured native window from each
peer, not an evaluator claim that the console is merely active.

Naming review checkpoint, 2026-12-23:

- The command-facing spelling is owned by `HostRuleCensus.Row.Name`. Completion,
  the unknown-rule list, value completion and player-facing rule answers all
  derive from that field. Config entries, the replicated `HostRuleId` enum and
  the wire request do not carry the text spelling.
- The selected contract is camelCase canonical names, with one explicit
  snake_case alias wherever the old spelling differs. Completion and help expose
  canonical names only. Both spellings are accepted as input, while query and
  write answers use the canonical name. This preserves existing scripts while
  making the Minecraft-shaped spelling the visible contract.

Give player-directed commands a selector slot, completion and help even
when the original only addressed the single local player. An omitted
target normally means the **requester**, never the relaying host. Keep
an explicit target where omission creates an ambiguous grammar, for
example `/give @s bandage`. Check omitted, explicit self, another player,
duplicate names, no match, groups where supported, and denied calls on
both peers. Verify the actual affected subject, not only the reply text.

Targeted travel-command checkpoint, 2026-12-23:

- `/noclip` retains its existing requester-only toggle and `on|off` forms.
  It adds `/noclip <target> [on|off]`; a target without a state toggles each
  selected client's own no-clip state. `/unchipped` retains its required
  requester-only state form and adds `/unchipped <target> <on|off|true|false>`.
  Both target slots come first and use the shared selector completer. An
  omitted target is the requester. A quoted nickname is literal, including a
  nickname that spells `on` or `off`.
- Both commands resolve against the commander's in-world player set, retain
  duplicate-name and no-match refusals, and send each remote operation through
  the existing host-authorized, generation-stamped travel instruction. Groups
  are applied once per selected client. Cheat permission checks stay at the
  existing command boundary. `/gamemode` remains local presentation state and
  is outside this travel-command extension.
- Acceptance covers legacy local forms, omitted-target behavior, explicit
  self, another player, duplicate and missing names, group selection, quoted
  `on`/`off` names, completion, host/member grant refusal and the actual
  recipient-side action. Focused command tests and a solution build precede
  any live visual or multiplayer acceptance claim.

## Verification

2026-12-21, build `0.1.0+314ca980de2a4dca73469a81b662f85cefbcd7de-dirty`:

- Root cause confirmed in the running build: native command history and input
  clearing worked, but CUO replies were only appended to the CUO command buffer
  and were invisible in the still-open native console.
- Full solution tests passed: 898 normative gates and 7,948 runtime tests.
- Debug/Pinyin/Acceptance deployment hashes matched in both isolated IP-direct
  clients. Both reported the Game Adapter patch self-check as installed.
- Host executed read-only `help tp` through the native console: history count
  increased, input cleared, and `/tp` help appeared in the CUO buffer and the
  native log. A complete 1280x770 Win32 `PrintWindow` capture showed the reply
  in the native console without bringing the game window forward.
- Guest executed `/noclip` while the host cheat switch was off: the command was
  refused, noclip stayed false, and the refusal appeared in both logs and in a
  complete guest-window capture.

### Native route and permissions

The [native inventory](../../design/mechanics/console.md) lists 48 fixed names
on build `27388784`. Only the 17 allowlisted wrappers and utilities may run
locally during a session. CUO checks permissions for other names, including
aliases, before any native delegate can run. An unknown name is refused.
`clear` clears both buffers and keeps recall. The game’s `CheckForCheats`
disables achievements and alerts the player. CUO decides multiplayer access.

The acceptance launch guard suppresses writes to the player's native console
settings. Test aliases and bindings live only in memory. The bound-key check
compares the count before staging the event with the count after dispatch.

2026-12-23, live report 9a–9c:

- One fresh host/member IP-direct pair and one shared run used verified build
  0.1.0+f146938e9684cf5707429de8c9b56f459a084f89. The launcher verified all
  54 deployed files against the desktop build. The member's first-entry
  content warning and character selection delayed the start gate, then both
  clients reported the same run in world with the member handshaken.
- 9a passed on both peers. help tp, ? and list returned CUO answers to native
  history with input cleared; bind list stayed native-local; clear cleared
  both output buffers and retained history. Reopening the native console
  restored its localized slash hint. Captured host and member frames show the
  game console and the expected help/refusal. The guest preference page was
  visibly switched to English for this pair.
- 9b passed on the member. The temporary kick alias was added, but
  kick no-such-player returned console.command.host_only; the alias was
  removed, and the console settings digest remained missing throughout.
- 9c passed on the same pair. repeat 1 0 help_tp produced one
  cheat.refused.not_on_roster answer. The bound F24 produced one additional
  CUO line, measured by the line-count change from 4 to 5 after staging; the
  staged-key answer counter changed from 1 to 2. The per-read lineDelta was
  zero because no output changed during the subsequent read call itself. Both
  temporary entries were removed, and the digest stayed missing.
- 9d passed on a separate host-only launch of the same build. The host remained
  at role None with no world or online session before and after native help and
  bind list. Both commands added one native history entry and one native log
  entry, cleared input, and left the CUO line count unchanged at its existing
  ready line.
- Local readings are under .acceptance/direct-commands-20261223-f146938e9/ and
  .acceptance/direct-commands-20261223-9d-f146938e9/: 9a-route-readings.json,
  9b-route-readings.json, 9c-repeat-readings.json, 9c-input-diagnostic.json,
  9d-route-readings.json, and the two frames/9a-*-final.png captures.

### December 23, travel and selector evidence

- Live report 4 passed on one fresh IP-direct host/member pair with deployed
  build `0.1.0+325c95903c709189797ad7441a30d0710ad41101`, run id 2, and verified
  host/member handshakes. The host's `/tp` usage names all four forms. Host
  completion offers the five selectors plus both peer names; the ungranted
  member sees no cheat-command completion. The member's `/tp @s ~2 ~` was
  refused as `cheat.refused.not_on_roster`, and its position was unchanged.
- The host teleported itself to the member's Steam ID, then moved the member
  back to its own position. A subsequent `/tp @s ~2 ~` moved only the host by
  the requested relative X offset and retained Y within physics settling
  tolerance. On `/noclip @a on`, both clients read no-clip true and their local
  rigidbodies were not simulated; `/noclip @a off` restored no-clip false and
  local simulation. `/unchipped @a on|off` changed both clients' actual local
  chipless flag true then false; the run setting stayed false. All temporary
  state was restored before layer advance.
- Native `ConsoleScript.ExecuteCommand("skiplayer")` returned `travel.layer`,
  cleared input and added one history and one CUO output line. Both peers
  settled at biome depth 1 with `generating=false`, `regenerating=false`, and
  `worldExists=true`; both session views returned in-world after the transition.
  Unit tests remain the evidence for duplicate/missing names and malformed
  coordinate branches.
- Evidence is in `.acceptance/direct-commands-20261223-report4-325c95903/`:
  `report4-teleport.json`, `report4-state-actions.json`,
  `report4-command-surfaces.json`, and `report4-layer-route.json`.
- Run setup deviation: the `launch` command omitted `--save-root
  "$run/saves"`, contrary to the local acceptance instruction. After both
  clients exited, a scan of the game's `LocalLow` CUO data directories found no
  `.sv` files or files modified after launch, so no native save mutation was
  observed. There was no pre-launch file snapshot, so this is a post-run check
  rather than a before/after proof. Every subsequent launch must pass a
  task-owned save root.

2026-12-23, report 4a two-client acceptance checkpoint:

- The acceptance preflight found all 11 listed dependencies. The first deploy
  check found a stale installed `RecursiveCrafting.Core` file; `deploy.ps1
  -Acceptance` rebuilt the active CUO tree, and `verify-deploy.ps1` then passed
  for all 54 files at build
  `0.1.0+fe2ec8bb571716b8b127a842e68b727027cb5ade`. Both clients logged all 366
  Game Adapter patches installed and verified. The launch passed a task-owned
  save root under `.acceptance/direct-commands-20261223-report4a-fe2ec8bb5/saves`.
- One host and one sandbox guest reached IP-direct run 2 and both reported
  `inWorld=true` and `sessionInWorld=true`; host peer 1 handshook guest
  `14632114220986569840`. The initial manual join used port 7777 while the host
  had selected 19595. Logs identified the mismatch and the guest joined on
  19595. It also required dismissing its first-run content notice and confirming
  the native character picker before it completed world entry. The start gate
  forced after 30 seconds while that screen was still open; the subsequent
  state reads confirmed both clients settled in the same run.
- On the host's visible command overlay, `/give ` offered exactly five selectors
  and the two connected player names. `/give Rep` had one match, and one Tab
  inserted `"Report4a Member"`. The full-selector input
  `/give @a[name=Rep` inserted the quoted nickname, and a second Tab closed
  the filter.
  `/give @s band` offered the item IDs `cu:bandage` and `cu:bandolier` only
  after the explicit target. Screenshots and action readings are retained in
  the run directory, including `host-give-targets-live.png`,
  `host-give-name-live.png`, `host-give-selector-live.png`, and
  `host-give-item-live.png`.
- Live `/give @s bandage` answered for Host. `body-items` read one emergency
  light before the command and a bandage in slot 0 afterward, with two items
  total. The 115 focused tests additionally cover every selector argument slot,
  decimal and hexadecimal IDs, duplicate-name ID disambiguation and refusal,
  quoted names containing spaces, quotes and backslashes, a quoted `@a` as one
  literal player, and self-give on host and member.
- Startup log totals were host 4 warnings/0 errors and guest 4 warnings/2
  errors. The guest errors were Steam initialization failures expected for the
  offline IP-direct sandbox. Both logs also contain the ModExample
  `example.tonic` and `example.placebo` capability warnings. Host warnings
  include the task-local world index rebuild and the 30-second start-gate
  release described above. The guest log has one `ItemCustody`
  `ObjectWithoutRow` warning before the self-give measurement; this was not part
  of the command's host-local inventory path and remains a separate unclassified
  observation.

### December 23, reports 6, 7, 10 and 11

The following observations share the isolated report 4a pair and its saved
frames and JSON readings under `.acceptance/direct-commands-20261223-report4a-fe2ec8bb5/`.

- **6.** A synthetic Return through the live IMGUI handler submitted `/whoami`
  once. The same path for `/nonsense` produced one refusal. Both released modal
  input and closed the prompt. The refusal remained in history and appeared
  in red in `report6-refusal-after-close.png`. The matching JSON files and
  `report6-enter-before.png` and `report6-enter-after.png` cover the open and
  closed states. Reopening preserved the line in the input-session tests.
- **7.** The menu reached the last item by keyboard and a row beyond the
  first viewport by pointer selection. A self-give to a dead host was refused.
  Giving the selected wrench to the living guest succeeded. After the guest
  died the world held that same instance, `1125281431553`, by the body.
  See `report7-scroll-menu-page.png` and `report7-keyboard-last-final.png`.
  The December 24 checks below cover the wheel and key event handlers.
- **10.** The host set `allowVoluntaryWake` to true. The closed-console
  notice named Host. The member's first write was refused, then succeeded
  after a temporary grant. The asynchronous reply named Report4a Member,
  both peers read false and the grant was revoked. See
  `report10-host-write-closed.png` and `report10-guest-open-history.png`.
- **11.** `/gamerule allow` offered five camelCase names. The legacy
  `allow_voluntary_wake` alias remained executable and returned
  `allowVoluntaryWake` with value false. An unknown name listed all 19
  canonical names. See `report11-canonical-completion.png` and
  `report11-unknown-name-help.png`. The naming and completion tests passed
  132 cases. The two configuration references describe the same aliases.

### December 24, input coverage

A queued OS event never reached the background window in
`.acceptance/commands-input-20261224-a`. The following run uses the last
rendered rectangle and the handlers that OnGUI calls. Its scope covers
those handlers. Foreground OS events remain unverified.

## 2026-12-24, report 7 and granted report 9 checks

- A fresh IP-direct host/member pair on game build `27388784` ran
  `console-completion` against `0.1.0+952f479b8cd2997026629651536c761dd836c9d0`.
  The launcher verified 58 guest files against the desktop build, both clients
  reported 366 Game Adapter patches installed and verified, and both owned
  clients were closed after the run. The case passed in 9.7 seconds and the
  shared run took 38.5 seconds.
- Case-window logs were host 0 warnings and 0 errors, member 0 warnings and
  0 errors. Outside the case window there was 1 host warning and 2 member
  warnings, with 0 errors on either client.
- Report 7a read 302 `/give @s ` candidates and a seven-row viewport. The
  pointer handler consumed each synthetic one-row Unity wheel event and moved
  the view from `first=0` to `first=295`, `active=301`, `item=cu:wrench`.
  The draft stayed `/give @s ` and the transcript offset stayed unchanged.
- Report 7b used synthetic KeyDown events through the overlay's production
  `HandleKey` handler. Tab accepted `/give @s cu:wrench`. On a fresh draft, Up
  selected `cu:wrench` and Down wrapped to `cu:12gauge`. The captured
  `host-041.png` shows the final seven candidates, highlighted wrench and
  accepted draft. `host-042.png` shows the first page and first candidate after
  Down. Both are under
  `.acceptance/commands-input-20261224-c/frames/`. The game remains visible
  around the translucent console, while the overlay covers part of the left
  side. This verifies the production handlers without a foreground OS wheel
  gesture or physical key input.
- Report 9e temporarily enabled member cheat verbs and granted the member only
  when the initial state required it. The member's native `help tp` matched
  slash help. After adding the owned `help_tp` alias, native `repeat 1 0
  help_tp` produced exactly one additional CUO line, one native history entry
  and one native log entry. Its answer key and text matched `/help tp`, and
  native input cleared. The alias count returned to its initial value, the
  console settings digest stayed `missing`, the temporary roster grant was
  revoked and the host rule was restored. The rest of the pre-existing 9a–9d
  evidence remains valid.
- The focused completion, native-console and driver tests passed 57/57. The
  acceptance recipe and synchronization evidence gates passed 9/9. The
  solution build passed with 0 warnings and 0 errors. Formatting verification
  passed for the changed C# files and `git diff --check` passed. The initial
  solution check flagged `OnlineUiSurfaceCoordinator.cs` and `OnlineUiHost.cs`.
- Reports 4, 4a, 6, 7, 9, 10 and 11 now meet their recorded acceptance scope.
  Report 7's remaining limit is explicit: this run exercised the production
  Unity event handlers, not foreground OS input. Report 9 is complete after
  the granted native repeat success path passed.
- On 2026-12-24 the unused import was removed, control-flow braces were
  enforced and automatic conversion of multiline bodies was disabled.
  The formatter regression sample and whole-solution check both passed.
