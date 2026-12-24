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
[world commands](../todo/world-commands.md).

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

Still open: complete native verb/alias inventory, granted-member and offline
cases, broader target/replication coverage, and the remaining rows in the
acceptance table. Report 10 now has a focused implementation and test result,
but its live visual acceptance is still pending. Report 11 and the other command
rows remain open. The ticket remains In progress.

2026-12-23, focused source/test batch:

- `HostRuleChangeService` now includes the actor Steam ID in successful
  `rules.answer.now` answers for both host-local and authorized-member writes.
- `ConsolePlayerName.Bind` resolves that identity at the reading client, so the
  host and member can render their own language and current duplicate-name
  disambiguation. The plain-text fallback also names the actor.
- English and Chinese catalogues now state the actor. `CommandConsoleMemberGameRuleTests`
  passed 28/28, covering host and member paths, both languages, and the wire
  answer arguments. The naming review and migration are recorded in the
  checkpoint below.
- The naming batch's focused command tests passed 81/81, the solution build
  passed with 0 warnings and 0 errors, and the selected normative repository,
  source-shape and localization gates passed 161/161. A full runtime-suite
  rerun reached 7,993/7,996, with the three failures confined to the existing
  `OnlineUiWindowSurfacePinTests` pins still pointing at `OnlineUiHost.cs` after
  the previous UI coordinator split. That unrelated baseline issue is recorded
  for the UI follow-up and does not change this command batch's focused result.

2026-12-23, targeted travel selectors:

- `/noclip` now supports requester defaults, explicit nickname/selectors,
  state setting and group toggles. `/unchipped` supports requester defaults
  and explicit target-plus-state forms. Both keep the pre-existing local
  syntax, selector completion, duplicate/no-match refusals, host cheat gate
  and generation-stamped recipient routing. A quoted `on` or `off` nickname
  remains a literal selector.
- The shared syntax binder now prefers a quoted selector branch when a token
  can also be read as a closed choice. For `/unchipped "off"` without the
  required target state, the command refuses instead of silently changing the
  requester's state.
- Command and selector tests passed 452/452. The solution build passed with
  0 warnings and 0 errors. Focused localization gates passed 30/30. Both
  language catalogs parsed, `git diff --check` passed, and `dotnet format` on
  the changed C# files passed.
- The complete normative-gate suite is currently 901/906. Its five failures
  are existing alignment hashes for configuration/Mod API pages, a missing
  design reference in `online-ui-view-classes-exceed-line-budget.md`, stale
  snake_case source excerpts in sync-coverage evidence, a Plugin source census
  of 46 versus 47 files, and the backlog README size baseline of 575 versus
  576 lines. The full-solution formatter also reports existing formatting in
  `OnlineUiSurfaceCoordinator.cs` and an unused using in `OnlineUiHost.cs`.
- Multiplayer/live visual acceptance of the new routes is still pending.
  The actual recipient actions are covered in the paired session tests, but
  this source batch does not close report 4/4a or the ticket. The native
  command inventory and remaining acceptance rows stay open.

2026-12-23, native wrapper dispatch checkpoint:

- The build `27388784` decompile shows that native `bind`, `repeat`,
  `addcustomcommand` and `removecustomcommand` are local console wrappers.
  `repeat`, bindings and configured custom commands expand through
  `RunCommandString`, which calls `TryExecuteCommand` for each expanded line.
- The Game Adapter now leaves those four exact built-in wrappers on the native
  path. A custom alias is eligible only when the native command is marked
  custom and its name is present in `ConsoleScript.settings.customCommands`.
  CUO command names and aliases take precedence, including commands hidden by
  the caller's permissions. Every expanded line still reaches the same
  Harmony interception and CUO command service. Other native delegates remain
  intercepted and refused unless CUO owns a matching command route.
- The acceptance recipe's exact allowlist now includes read-only `bind list`
  and `repeat 1 0 help_tp` to exercise the wrapper and nested route. These are
  prepared scenarios, not live acceptance evidence. Configured custom-alias
  coverage and granted-member/offline cases remain pending.
- Focused native-console tests passed 14/14, and patch-port shape tests passed
  43/43. A live run has not been performed for this checkpoint. The complete
  original native command/alias inventory and the remaining acceptance-table
  rows are still open.
- The solution build passed with 0 warnings and 0 errors; formatting checks
  passed for the changed C# files, and `git diff --check` passed. The selected
  documentation-tree gate still reports the four pre-existing paired-page
  hash mismatches in English/Chinese configuration and Mod API network docs.

2026-12-23, native command inventory and local utility dispatch:

- `docs/design/mechanics/console.md` now records all 48 fixed runtime command
  names from game build `27388784`, with declaration lines and each
  command's original local effect and `CheckForCheats` / `CheckForWorld`
  calls. `setachievement` is editor-only. `Command` has no static alias
  field; configured custom aliases come from native console settings. The
  `addliquid` name is assigned to a local variable before registration, unlike
  the other literal-name constructors. The ignored local decompile is
  identified by build and SHA-256 in the design record instead of being linked
  as a repository file.
- The inventory distinguishes the 17 native local wrappers/utilities that may
  execute locally during a CUO session. `clear` remains on the shared CUO
  route and clears both output buffers without clearing native command recall.
  Every other native name is dispatched to CUO, where a matching CUO command
  applies its own permission and authority rules, and an unmatched name is
  refused before the native delegate. `CheckForCheats` is only an achievements
  side effect and is not a CUO multiplayer permission check.
- The native delegate allowlist and tests now cover the local utility set as
  well as the existing wrappers. They also assert refusal for state-changing
  or unclassified native names, CUO-owned aliases and a configured native
  alias that collides with the member-hidden host-only `/kick` command.
- The inventory review found that native `spawncategory` parses and reports a
  position while placing items around the cursor. The design page records this
  source behavior. This native command remains blocked online and no gameplay
  behavior was changed for it.
- Verification for this batch: `NativeConsoleInputTests` passed 36/36 and
  `PatchBridgePortShapeGateTests` passed 43/43; the solution build passed with
  0 warnings and 0 errors; changed-file formatting and `git diff --check`
  passed. The native inventory comparison matched all 48 names and found no
  links to the ignored decompile. The design page is 212 lines. Three selected
  design-section / document-size checks passed; the remaining size check
  reports the pre-existing `docs/backlog/README.md` baseline of 575 versus 576
  lines. No live run was performed. Configured-alias live coverage,
  granted-member and offline cases, and the other acceptance rows remain open.

2026-12-23, report 9 acceptance safety checkpoint:

- The first live-acceptance preflight exposed that native `addcustomcommand`
  and `bind add` call `ConsoleScript.WriteConsoleSettings`, while the
  acceptance launch channel only suppressed the game's general settings save.
  The acceptance-only Harmony setup now suppresses that native console write
  too. A normative gate pins the method and verifies the patch follows the
  `-cuo-acceptance` launch guard. This guard is required before testing
  temporary aliases or binds.
- Report 9 now has four concrete cases with evidence and setup reuse in the
  plan above. No game client has been started for this batch. After the guard
  commits, re-run patch contracts, build and deploy that exact commit, verify
  artifact identity, then perform the shared online pair and separate offline
  case. All live verdicts remain pending.
- The `native-console-route` recipe now has a bounded command allowlist,
  per-call CUO/native log deltas and an in-process SHA-256 of the active native
  console settings file. It can add only the two named test aliases, select an
  unused F13–F24 key for `help_tp`, and remove only those exact test aliases
  and the exact temporary bind value. Existing names or occupied keys cause a
  refusal before mutation. A manual bind close before key staging is required
  because the game's `HandleBinds` returns while its console is open.
- The focused acceptance recipe and persistence gates passed 8/8. This checks
  recipe syntax/argument shape and the acceptance-only save guard, not live
  behavior. The acceptance plan is ready for the deployed run; all live rows
  remain pending.

2026-12-23, native bind acceptance harness correction:

- The first reading of 9c incorrectly treated `lineDelta` from a `line=read`
  probe as the change since key staging. That field only compares the state
  before and after the read call itself, so the initial “no response” verdict
  was unsupported and is withdrawn.
- The corrected comparison on the rebuilt acceptance channel was 4 CUO lines
  before staging F24 and 5 after it. `KeyDownAnswers` also rose from 1 to 2,
  and the new line was the expected member permission refusal. `repeat 1 0
  help_tp` had already produced exactly one answer. 9c passes.
- The temporary alias and bind were removed in memory; the member still
  reported no native console settings file before or after.
- The game's build-27388784 decompile shows `ConsoleScript.HandleBinds` reads
  the bound key through `Input.GetKeyDown` and calls `RunCommandString`. The
  acceptance `CueInputPatch` already intercepted the console-toggle read but
  omitted this separate binding read. This explains the missing test input;
  it is an acceptance-driver gap, not evidence of a production dispatch bug.
- The acceptance-only patch now includes `ConsoleScript.HandleBinds`, and a
  normative gate pins both native console key-reading paths. The full solution
  build passed with 0 warnings and 0 errors; focused acceptance gates passed
  9/9, `NativeConsoleInputTests` passed 36/36, formatting checks passed, and
  `git diff --check` passed. The rebuilt runtime report confirmed
  `ConsoleScript.HandleBinds: patched, 1 call(s) replaced`; the F24 route passed
  on that build. The original observation error is recorded here to prevent
  the per-read delta from being reused as a cross-action assertion.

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
  9d-route-readings.json, and the two frames/9a-*-final.png captures. Report 9
  is complete. Reports 4, 4a, 6, 7, 10 and 11 remain open, so this ticket stays
  In progress.

2026-12-23, report 4 source and acceptance checkpoint:

- The command and adapter source already route `/tp` player/coordinate forms,
  `/noclip` collision state, `/unchipped` chip state, and `/skiplayer` through
  the shared host-authorized travel instructions. Existing travel-command
  tests cover body-relative coordinates, player destinations, group routes,
  invalid targets, member grant refusal, local collision/chip actions and the
  layer request. No gameplay route change was needed for this checkpoint.
- Reviewing the completion surface found that `/tp` had target-slot completion
  but no focused regression test. The new test pins player/selector completion
  and both languages' complete usage string. This caught a real help omission:
  English and Chinese `/tp` usage left out the self-to-coordinates form. The
  localized strings and the no-localizer fallback now list all four supported
  forms.
- `TravelCommandsTests` plus `CommandConsoleCompletionTests` passed 39/39. The
  solution build passed with 0 warnings and 0 errors. Formatting verification
  for the changed C# files and `git diff --check` passed.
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
  `report4-command-surfaces.json`, and `report4-layer-route.json`. Report 4 is
  complete. Reports 4a, 6, 7, 10 and 11 remain open.
- Run setup deviation: the `launch` command omitted `--save-root
  "$run/saves"`, contrary to the local acceptance instruction. After both
  clients exited, a scan of the game's `LocalLow` CUO data directories found no
  `.sv` files or files modified after launch, so no native save mutation was
  observed. There was no pre-launch file snapshot, so this is a post-run check
  rather than a before/after proof. Every subsequent launch must pass a
  task-owned save root.

2026-12-23, report 4a selector completion source/test checkpoint:

- The existing selector and give implementation already preserves quoted
  targets, resolves duplicate names by ID, supports decimal and hexadecimal
  IDs, and keeps `/give`'s target and item arguments in separate positions.
  Existing tests cover quoted `@a` as one literal player, escaped quotes and
  backslashes, ambiguity refusal, and self-give on host and member. No runtime
  change was needed in this source review.
- Completion regression coverage now exercises a unique spaced nickname in one
  Tab action and a full quoted name selector in every registered selector slot:
  `/give`, `/data get`, `/heal`, `/kill`, `/spectate`, both `/tp` player slots,
  `/noclip`, and `/unchipped`. Each completed selector resolves only to the
  intended guest. The empty `/give ` position is pinned to player names, IDs
  and selectors, with item/resource suggestions excluded until a target exists.
- Selector suggestion/resolution, completion, give delivery and travel-command
  tests passed 115/115. The solution build passed with 0 warnings and 0 errors.
  Formatting verification and `git diff --check` passed. Report 4a remains open
  for deployed two-client machine and visual acceptance.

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
- Report 4a is complete. Reports 6, 7, 10 and 11 remain open. The acceptance pair
  remains active for report 6 so the compatible console checks can reuse this
  world.

2026-12-23, report 6 Enter-submit checkpoint:

- Reused the report 4a host/member pair and its task-owned save root on deployed
  build `0.1.0+fe2ec8bb571716b8b127a842e68b727027cb5ade`. Staged `/whoami` and
  `/nonsense` in the host's visible command overlay, then sent one synthetic
  IMGUI `KeyDown/Return` through the live `CommandConsoleOverlay.HandleKey`
  path. The success case added one answer and closed the overlay. The refusal
  case added one `console.command.unknown` error line and also closed it.
- On the next driver read, `consoleOpen=false` and the Game Adapter's
  `modalInputBlocked=false`. The refusal remained the last item in the console
  output buffer and appeared as a red closed-state notice in the captured game
  frame. The visible pre-submit frame shows the command and its live hint. The
  run files are `.acceptance/direct-commands-20261223-report4a-fe2ec8bb5/`
  (`report6-enter-before.png`, `report6-enter-after.png`,
  `report6-refusal-before.png`, `report6-refusal-after-close.png`, and the
  corresponding `report6-*.json` readings).
- `ConsoleInputSessionTests` now pins the refused-command close and retained
  output line, including after reopening. `ConsoleImeStateTests` already pins
  one Return claim per frame. The focused pair passed 56/56, the C# 7 acceptance
  driver gate passed 1/1, formatting verification exited successfully with a
  workspace-load warning, and `git diff --check` passed.
- Evidence scope: the acceptance driver injects an IMGUI Return event into the
  live overlay handler without activating the game window. This verifies the
  handler's single submission, close, output and next-frame modal-release
  behavior. It does not claim an OS-level physical-key route through the
  foreground window. “History” here is the console output transcript and its
  closed-state notice; command-recall policy was not changed.
- Report 6 is complete at the overlay-handler and output-history layer. Reports
  7, 10 and 11 remain open.

2026-12-23, report 7 catalogue, viewport and execution checkpoint:

- Reused the report 4a two-client IP-direct run, its task-owned save root and
  deployed build `0.1.0+fe2ec8bb571716b8b127a842e68b727027cb5ade`. The host's
  live `/give @s ` completion returned 302 entries, from `cu:12gauge` through
  `cu:wrench`. The rendered list showed seven rows in the 1280 × 770 game
  window. `ConsoleCompletionMenuTests` passed 5/5.
- The menu model was set to row 20 through its `Point` path and returned
  `total=302`, `first=20`, `visible=7`, `active=20`, `activeText=cu:autopump`.
  The captured frame shows that middle slice and its localized item labels.
  A temporary acceptance recipe used for that single reading was removed after
  use. The regular virtual-wheel seam and a non-activating `WM_MOUSEWHEEL`
  message did not change the frame. The host window had no foreground HWND, and
  the virtual seam patches `Input.mouseScrollDelta` while this overlay consumes
  IMGUI `Event.current`. The scroll-offset model and its rendered result are
  verified. A real foreground wheel gesture remains outside this run's evidence.
- `console-arrow up` called the session's `MoveSelection(-1)` path from a fresh
  full `/give @s ` list and returned `/give @s cu:wrench`; the captured frame
  showed the last row highlighted with the seven-row window at the end. One Tab
  accepted that preview. The arrow action calls the same session method used by
  the UpArrow handler, but this acceptance did not synthesize an OS or IMGUI
  arrow event. Enter did use a synthetic IMGUI Return through the live overlay
  handler and closed it after one execution.
- The first self-give attempt correctly refused because the host was dead, and
  its inventory did not change. The same final candidate was then given from
  the host to the live guest using the verified quoted display name
  `Report4a Member`. The command answered with `give.answer.slot` and instance
  `1125281431553`. The guest was alive before that command. At the follow-up
  inventory read both test bodies had died; a world-item read found that exact
  wrench instance near the guest body, consistent with the item having been
  dropped after the body died. The run directory retains the full result,
  selection, acceptance, command-answer and world-item readings, plus
  `report7-scroll-menu-page.png` and `report7-keyboard-last-final.png`.
- No production change was indicated by these checks. Report 7 is complete for
  full-list preservation, seven-row viewport state, keyboard selection/Tab
  acceptance and execution. The foreground wheel and physical arrow-event
  paths remain explicitly unclaimed. Reports 10 and 11 remain open.

2026-12-23, report 10 actor-attribution acceptance checkpoint:

- Reused the report 4a IP-direct pair and task-owned save root on deployed
  build `0.1.0+fe2ec8bb571716b8b127a842e68b727027cb5ade`. The actor-attribution
  commit `57f1767e8` is an ancestor of that deployed build. Both clients began
  with `allowVoluntaryWake=false`.
- The host submitted `/gamerule allowVoluntaryWake true` through the CUO
  overlay and its live IMGUI Return handler. The command returned
  `rules.answer.now` with the localized line naming `Host`; both clients then
  read the shared value as `true`. `report10-host-write-closed.png` shows the
  rule, value and actor in the closed-console notice.
- The first member write was refused because the member was not on the cheat
  roster. The host granted `Report4a Member` with `/op`, the member wrote the
  rule back to `false`, and both clients read `false`. The member's visible
  console history shows both the initial refusal and the successful line
  naming `Report4a Member` in `report10-guest-open-history.png`. The remote
  answer arrived after the member's immediate `console-enter` reading, so the
  follow-up `console-read` is the machine evidence for that asynchronous
  answer. The host revoked the temporary grant with `/deop`; both consoles were
  closed and reported `modalInputBlocked=false` afterward.
- `CommandConsoleMemberGameRuleTests` passed 28/28. The live actor attribution
  requirement is complete for host and authorized-member writes, with both
  rule values restored to their initial state and the temporary roster grant
  removed. Report 11 remains open.

2026-12-23, report 11 gamerule naming acceptance checkpoint:

- The canonical-name decision and the compatibility contract are already in
  `HostRuleCensus`: every rule name follows the game's camelCase spelling,
  each old snake_case name remains an exact input alias where it differs, and
  only canonical names are returned for completion and unknown-name help.
  `HostRuleCompletion`, `HostRuleCommands`, and the English and Chinese
  `reference/configuration.md` pages agree. Both language pages explain the
  alias compatibility and show the canonical gamerule names.
- Focused `HostRuleCensusTests`, `HostRuleValueTextTests`,
  `CommandConsoleCompletionTests` and `CommandConsoleMemberGameRuleTests`
  passed 132/132. The deployed build
  `0.1.0+fe2ec8bb571716b8b127a842e68b727027cb5ade` includes the naming commit
  `0220c55e8`.
- Live `/gamerule allow` completion offered five camelCase names and no
  snake_case aliases; `report11-canonical-completion.png` shows the visible
  list. Typing the old `/gamerule allow_voluntary_wake` spelling offered no
  completion row but remained executable. Its query returned the canonical
  name `allowVoluntaryWake` and the unchanged `false` value. An unknown-name
  query listed all 19 canonical names without aliases, captured in
  `report11-unknown-name-help.png`.
- Report 11 is complete. The following checks supersede the narrower
  completion claims for reports 7 and 9 above.

## Remaining checks, December 24

The player types `/give @s ` while still in the world. Keep the seven-row
list above the draft so the rest of the world remains visible. Scrolling
over the list should move the preview without editing text or scrolling
the transcript. Tab should accept that visible row. After editing the
draft back to the empty item slot, Up should reach the final item again,
Down should wrap to the first, and closing should release the prompt.
The existing execution and drop readings remain valid. The acceptance rows are
planned as follows:

| Row | Class | Player action and expected result | Evidence |
| --- | --- | --- | --- |
| 7a | machine | Scroll within the seven-row item list to its last page without changing the draft or transcript position. | Live client reading from the production pointer handler and the menu state. |
| 7b | machine | Tab accepts the pointed item. On a fresh draft, Up selects the last item and Down wraps to the first. | Live client readings from the production key handler. |
| 7c | visual | Inspect the last page above the draft and confirm game space remains visible around the overlay. | Captured 1280 × 770 host window after Tab acceptance and after Down wraps. |
| 9e | machine | After a temporary member grant, repeat the same temporary `help_tp` alias used for the prior unprivileged refusal. It must produce one successful CUO answer matching `/help tp`. | Member console/history deltas, matching answer, and rule, roster, alias and config cleanup readings. |

Exercise the same pointer and key handlers called by `OnGUI` with synthetic
Unity events. Use the last rendered suggestion rectangle for the pointer
coordinate. This checks the production handlers without taking desktop focus
and does not claim a foreground OS wheel gesture. The first attempt in
`.acceptance/commands-input-20261224-a` waited for an event queued to a
background window and timed out. That was an ineffective test injection and
does not establish a product failure.

The earlier report 9a–9d run passed, including an unprivileged native repeat
refusal. It did not exercise that same permission-gated repeat after the member
was granted access. The report 9 completion label is superseded for that
missing success path. Keep row 9e open until it passes and confirms cleanup.

For report 9 the previous accepted native repeat was only tested while the
member was unprivileged. Reuse the pair from the menu check, grant access only
if needed, then run the same temporary `help_tp` alias through native `repeat`
and compare its answer with slash help. Preserve the initial host rule and any
pre-existing grant, alias and console settings.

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
  passed for the changed C# files and `git diff --check` passed. Whole-solution
  formatting still reports unrelated findings in
  `OnlineUiSurfaceCoordinator.cs` and `OnlineUiHost.cs`.
- Reports 4, 4a, 6, 7, 9, 10 and 11 now meet their recorded acceptance scope.
  Report 7's remaining limit is explicit: this run exercised the production
  Unity event handlers, not foreground OS input. Report 9 is complete after
  the granted native repeat success path passed.
- **Formatting follow-up (2026-12-24):** the historical whole-solution
  findings in `OnlineUiSurfaceCoordinator.cs` and `OnlineUiHost.cs` were
  rechecked after the `.editorconfig` layout-preservation correction. The
  unused import in `OnlineUiSurfaceCoordinator.cs` was removed, while
  intentional layout is preserved. The full `dotnet format
  CasualtiesUnknownOnline.slnx --verify-no-changes --no-restore` check now
  passes. This updates the earlier historical note above, which described the
  formatter findings as still open.
