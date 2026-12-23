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
entry and is dispatched by CUO. If a wrapper name or custom alias is already owned by a CUO command or alias, CUO keeps
priority so the native delegate cannot shadow its permission check. Other native command delegates do not run inside a
session unless they have a CUO command route.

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
- Filters support `type`, `name`, `id`, `distance`, `limit` and `sort`, each at most once. Choose either
  `name` (even for digits) or `id`. A quoted name can contain commas, brackets and escaped quotes.
  A distance is a finite nonnegative number or an inclusive range with at least one bound. A reversed
  range or a malformed filter selects nobody. `CommandSelectorFilterTests` covers these rules.
- `ICommandInvocation.ResolvePlayers` reads an invocation snapshot under `ReadGameState`. On a relayed
  command the requester is the origin and `@s` target. A requester without a body has no targets.
  `ModCommandSyntaxTests` covers local permission checks, relay, distances and departure.
- `/give @s cu:foliage` names the target before the item. Requiring the target avoids mixing player
  and item suggestions. Both `/give` and `/summon item` accept an item id. A bare id or display-name
  prefix can find a candidate, but Tab
  inserts its full `namespace:path`. `cu:` names the game's own entries. A mod's namespace names an item only
  while that mod's definition occupies the game table entry. SNBT completion uses the same check as execution.
- Player-directed verbs default to the command requester when their grammar allows an omitted target. `/heal` is
  shorthand for `/heal @s`; `/give` keeps an explicit target because its first argument must distinguish player from item.
- If a mod registers an existing vanilla id, the vanilla item keeps both its bare id and its `cu:` address.
  If two mods claim the same non-vanilla item key, neither address is offered and typing the bare id cannot
  select a winner by load order. These rules do not apply to non-item prefabs in `/summon`.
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

“命令回显要用人能看懂的语言，不要用数字、SteamID 这种看不懂的东西”。 `ConsolePlayerName` resolves player
fields on the reading client from the local persona or the session roster. History keeps the name at delivery,
even after a rename or departure. Missing names use a localized role or unknown-player label. Peer IDs remain
valid for routing, exact target selection and diagnostics. Amounts, slots and item identifiers are not player fields.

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
`Runtime/Session/Handlers/PrivateChatHandler.cs` (`packets.Send(author, NetMsg.PrivateChat, msg);`)
and `PrivateChatTests` cover relay, refusals and isolation from bystanders. `ChatSubmissionTests` covers
transport failure, partial delivery and the boundary between a failed draft and input history.
`Runtime/Session/Commands/ConsoleInputSession.cs` (`SubmitOrClose`, `WalkHistory`) and `ConsoleHistory.cs`
(`CanSave`) govern input. `ConsoleInputSessionTests`, `ConsoleHistoryTests` and `ItemCompletionFlowTests` cover
empty Enter, command recall, and completion through to parsing. Accepted:
`../../backlog/done/in-game-command-console-interactive.md` (batch `20261018-t`), which fixes the surface's look, its
live suggestions, its no-fade history and the Escape interception.

## Gaps

- The [Windows input checks](../../backlog/done/private-chat.md#windows-input-and-scale) cover Pinyin,
  empty Return, keypad Enter and a click on the description. Other input methods remain unmeasured.
- The wrapper route has focused source and test coverage. Live verification of `bind`, `repeat`, configured custom
  aliases, granted members and offline controls remains open in
  [the active command ticket](../../backlog/in-progress/direct-commands.md).
