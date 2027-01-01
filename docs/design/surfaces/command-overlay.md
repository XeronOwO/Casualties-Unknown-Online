# Command overlay: the console as a surface

The command and chat overlay as a player meets it — its entry, its parts and its behaviour.

## What the player does

Presses the open key, sees the overlay at the bottom left, types, reads candidates, submits, browses history, and
closes it. The world stays visible behind it.

## What it is

CUO's own overlay on the game's canvas: a translucent, bottom-anchored panel with a history area, one input line with its
own cursor, a candidate list, and a hint line. It is not the game's native console.

## Parts and states

| Part | What it shows |
|---|---|
| history | the session's command and chat lines, the full list while the panel is open, never faded |
| co-op log | the last 100 committed interactions involving this player, never broadcast as chat |
| input line | the line being typed, with its own cursor and selection, a prompt in front of it |
| candidates | the commands or arguments matching what is typed, live as the player types |
| hint | the current argument's expectation, where the command family has one |

- When closed, at most five recent notices fit into 180 logical pixels. Text and background hold for eight
  seconds then fade over five. The Online window, player menu, native tasks such as
  crafting and treatment, and native text or key capture hide this strip. Its clock keeps running.
  Returning to play shows only unexpired lines. Open chat to read missed messages in history.
  Opening chat dismisses the player menu and Online window. History-only
  details never displace a notice.
- When open, the output buffer holds 200 messages, not 200 wrapped rows. The wheel over the transcript or
  Page Up/Down moves through measured rows. A new message keeps the reader's place where possible, even
  when the oldest message drops out. The down arrow shows the unread count and returns to the live edge.
- Chat and the co-op log retain independent scroll positions and unread counts. Switching tabs leaves the
  draft intact. Submitting returns to chat. `/clear` clears both views. The log is session-only, never a
  closed notice. `ConsoleActivityLog.Record` observes host commits or guest applications. It distinguishes
  transfers from returns without inferring the initiator, and records treatment, wear, drinking, topical
  use and blood draws. It excludes self actions, spawns, requests, item-only settlements and checkpoint
  reconstruction. It remembers the last 100 contributing batches by epoch and revision, including across
  `/clear`. See `ConsoleActivityLogTests` and `ConsoleScrollbackTests`. Visual verification is pending.
- A separate 64-entry input history supports ordinary recall and command-only recall. Only selected built-in
  commands survive restart in `BepInEx/config/CasualtiesUnknownOnline.command-history.txt`. Ordinary chat,
  mod commands and history queries are not saved. Entries are text, never executed on load.
- A shared command result uses the success color for its issuer. Other players see the same
  localized result in muted text, prefixed by the issuer's display name. This applies to the
  history and its transient notices. The target gets no second notification.
- Private lines have a direction and a peer label. `/msg`, `/tell` and `/w` show the recipient above the
  message as it is written. Private text never enters input recall, even on a failed send.
- while open, the overlay captures the keys it needs (Escape, Enter, Tab, history keys) so the game does not act on them.
- the overlay accepts no pointer input outside its own panel, and its controls are reachable while the world is played.

## Rules

- Two openers: `/` opens the overlay as a command line, Return opens it as plain chat with an empty field.
- Enter submits once and closes, including after a command refusal. Empty Enter closes without sending.
  A message rejected before sending stays editable.
- Return and keypad Enter have one owner per frame. Update and IMGUI can run in either order.
  A submit, open or close consumes that press even when the editor resets during the callback.
- Recent messages and the open prompt sit above the native health and crafting buttons. The adapter
  measures the active controls in screen pixels, and the overlay converts that height into its own
  logical units. With no controls visible, the bottom margin is the only inset.
- The IME candidate anchor follows the visible caret at the bottom edge of the input line. Both
  IMGUI and the IME measure screen pixels from the upper left after the overlay applies its scale.
- Update and OnGUI share the IME composition state. On the frame when composition ends, committed
  characters enter the draft and the confirmation or cancellation key stays with the IME. The same
  rule keeps the active text field in a mod window focused during confirmation.
- Selection, hit testing and deletion follow text-element boundaries, including surrogate pairs and combining
  marks. Ctrl+Left/Right moves by word; Shift extends the selection. A pasted line break becomes a space.
  Closing or ending the session clears the editor and restores the previous IME mode.
- The opener is refused while the GAME's own text field holds focus: the accepted defect is that "after the game's own
  console has been opened and closed, the event system still names its input as the selected object, so `IsATextFieldFocused`
  stayed true and the Enter/Slash opener was refused" — the guard follows the event system's own selected object.
- **A chat line has one cap, and the host applies the same one.** `Runtime/Session/Chat/ChatPolicy.cs` is "the only
  validation surface shared by the sender-side UI path and the host's receive/relay path", with `MaxLength = 200` "a UI
  friendly cap for one line of text", and "the host uses the same rule so a guest cannot flood an oversized line into the other
  peers". At 180 UTF-16 code units the hint counts the whole trimmed message, including text after the caret
  but excluding the private command and recipient. Over 200, the draft stays editable with a warning.
- Tab accepts the current candidate and Shift+Tab cycles backwards. Arrow keys preview, and the next Tab
  accepts the preview. Hover and wheel movement highlight the row under the pointer and preview its suffix
  without editing the draft. A stationary pointer leaves keyboard selection alone. A click accepts the row
  directly. The selected row's overflowing label or description wraps above the list. The input reserves
  up to 128 logical pixels for the suffix on long lines. Structured prefixes can request a fresh list with
  `ResetCycle`. Completion reads only up to the caret and preserves subsequent arguments and fields.
- Preview selectors with the arrow keys. Accepting a base with Tab, Shift+Tab or a click closes that list.
  Typing or accepting a complete base exposes only the optional opening bracket. Editing back to `@`
  restores the base choices. Arrow navigation never inserts another row into the choices being traversed.
- Keep the syntax visible during argument entry, including after a number or a final value. It sits above
  any suggestions and wraps independently of the selected row. Private recipients, chat length and errors
  retain their own feedback.
- `/give` takes an attached state, `/summon item` a separate one, optionally after a position. `/data` reads
  actual paths and list indices, and suggests operations according to the target value's shape. The list shows
  the current path step, including any untyped parent names needed to distinguish removal targets. Selecting
  it inserts the full path. A quoted component keeps its single or double quotes and any completed
  escape sequences. A bare prefix can match a dotted name, including a parent of a removable list
  element. Editing a step preserves its descendants. SNBT keys, quoted values, commas and closing
  delimiters use the schema for the current position. Field descriptions are localized separately
  from the inserted key. Numeric completion follows the saved field's range:
  finite single-precision values, nonnegative condition and liquid amounts, and 32-bit integer literals.
  A `/data` path error names the position and correction. A quoted SNBT string keeps its quotes when bound.
- **The standard this console is held to is Minecraft's command system, not "a line that runs".** Five properties decide whether it is mature, and each is
  judged from a frame: (1) **the list is the authority** — the set drawn above the field is the set Tab, the mouse and ↑/↓ walk, recomputed per keystroke,
  and a truncated list says so; (2) **the keys follow the list** — ↑/↓ move the highlight and preview it while the list is open, and reach the history only
  while it is closed; (3) **a resolved argument continues the grammar** — after an item id the state block is opened and then completed key by key, never
  pasted as a whole template; (4) **ids are namespaced** (`namespace:path`, the default namespace omissible on input and never on output) and the verbs that
  take an id resolve both forms; (5) **a row identifies what it offers** — canonical id, the reader's-language name, and what kind it is.
  **A TREE, not a flat verb list (user direction 2026-10-30).** A command is a definition with literals and arguments at any depth, so `/give <selector>
  <id>` and a mod's own `/mod sub <arg>` are the same shape; aliases are declared by the command and completion offers both forms; a mod may supply its own
  argument parser/completer for one parameter while the framework keeps the tokenisation, the list, the keys, the permission gate and the answer shape; a
  `HostRelayed` command runs on the host behind its own declared permission AND the host's rules, and needs the mod on both sides. The LIST is an input
  surface: rows are clickable to complete and hoverable to preview, and a refused token is explained in place with what was expected. The five gaps measured
  on 2026-10-30 are recorded in `../backlog/done/completion-list-keys-and-ids-disagree.md`; this rule is what a fix is judged against, not a wish list.
- **The line is a small editor over one immutable registry, and its output is bounded.**
  `CommandConsoleService` registers commands "once at construction from `ConsoleCommandAttribute`-marked methods into an
  immutable command registry", parses "a slash-prefixed line, gated by a role permission, executed on this side, and answered
  into a bounded output buffer", and forwards "non-command lines … to the existing text-chat domain so the same input surface
  doubles as the reworked chat UI". Host-relayed commands are described below.
- Escape closes the overlay and must not reach the game's pause handling: the defect it was fixed from is "pressing ESC while the console is open still triggered the game's" own pause path, and the accepted reading is that all three expected behaviours pass on the deployed artifact.
- Completion covers the command tree, registered resource IDs, selector filters, and command-owned catalogs such as reusable native structure IDs. Resource searches prefer exact IDs and prefixes before fragments in the path or display name. An explicit namespace limits the search. The offered token stays canonical (`done/command-id-name-completion.md`). Selector filters are completed bracket-aware (`done/command-tree-resource-location-selector.md`).
- A selector row shows the token beside a localized explanation. `CommandSelectorSuggestions` reads the
  same player rows as execution. Choosing `name=` offers the local player and remote bodies. Use `id=` for a player ID.
  A duplicate name inserts an ID instead; a unique numeric name stays a quoted name. Tab on a quoted name or sort value offers
  `]` and, while unused keys remain, `,`. See `CommandConsoleCompletionTests` and `CommandSelectorSuggestionsTests`.
- `/data` targets and operations have localized descriptions. List insertions distinguish placing an
  element before an existing entry from appending it. Path completion takes keys and indices from the
  actual document and shows the same field hints as SNBT entry when the schema describes them.
  `/summon` identifies the pointer, player and random layer positions separately.
- A notice shown while the overlay is closed fades; while it is open, the history does not.
- The open panel and closed notices use the same resolution scale: `CommandConsoleOverlay.Draw` fits a 1280 × 720
  logical viewport inside the current render size. Text, hit targets and layout scale together. The input renderer
  converts the displayed caret back to screen coordinates for the operating system's input method.

## Answers and their kinds

An answer carries its KIND, so a refusal never renders as a success. The accepted record states the defect and the fix: every non-empty handler return used to be added as ConsoleLineKind.Success, and the overlay mapped Success to the positive colour — a refusal therefore read as a success. The landed shape is a typed answer (ConsoleAnswer in the abstractions) with two tests pinning the kind, so a refusal is drawn as a refusal.

## Refusals

None of its own: it collects the line and renders the answer it is given. An answer that refused is a line in the
history.

## Who judges

The overlay itself decides only what to show. A command's outcome is judged where that command's own rules say.

**One definition contract.** A mod registers `ICommandDefinition` through `IModConsoleCommands`. A parameter
can use an `IArgumentCompleter` with earlier arguments or a framework `CommandArgumentKind`. `ConsoleCommandAuthority`
filters the suggestions and help using declared permission and the command gate. The dispatcher checks declared
permissions, and handlers retain the final decision. A mod's additional runtime checks cannot be known ahead of time.

**One command has one description and usage per language.** `CommandDescriptions` reads the canonical registered name, even for aliases. Completion, usage hints, `/help` and missing-argument refusals use the same catalogue entries. Translate placeholders such as `<displayName>` and connective wording, but keep tokens the player types (`cursor`, `slot`, selectors, field names and resource IDs) intact. Registration text is the fallback, not a second UI lookup table. See [localization](../cross-cutting/localization.md) for mod keys.

## What travels

Chat and host-relayed requests travel through their respective channels. Local edits, recall and history queries never travel.

## What the player sees and hears

`Plugin/CommandConsoleOverlay.cs` sets a 680-pixel logical width, a 14-pixel margin and a 32-pixel input row.
Above it are up to seven 24-pixel candidate rows and a contextual hint, then up to 270 pixels of transcript. Candidate
descriptions share a column edge. A faint suffix previews a matching continuation at the end of the line.
For [content IDs](../mechanics/console.md), the row keeps the full path whenever it fits.
If the address overflows, `CommandSuggestion.LabelWithin` shortens the namespace first,
then the middle of a very long path. The active row shows the full address above the list.
Tab inserts the unabridged token. When editing state, the list shows just the next fragment
and the input scrolls to the caret. See `ItemCompletionFlowTests`.

## What it replaced

A second removal confirms the same decision: the duplicated command console PAGE was taken out of the Online UI window, with the acceptance reading that there is no Console tab and the console's own open/suggest/submit path is the one players use.

The console was first landed as "a local command/chat console inside the Online UI" with "a registered command chain (help, players, rtt, whoami, kick, ban, unban) with role-based" access. That shape is SUPERSEDED: decision 228 states the window has no console page, and the accepted interactive design (next section) keeps the `/` overlay as the only command and chat surface. A reader who finds the older ticket must follow decision 228, not the older page.

## Records

`Runtime/Session/Commands/ConsoleScrollback.cs` (`Measure`), `ConsoleHistory.cs` (`CanSave`) and
`ConsoleCompletionEdit.cs` (`FragmentEnd`) define the local policies. See `ConsoleScrollbackTests`,
`ConsoleHistoryTests`, `ConsoleUnicodeInputTests`, `ConsoleCompletionEditTests`, `ItemStateCompletionTests` and
`CommandConsoleItemDataLocalizationTests`. Decision 228 (the `/` overlay is the only command and chat surface). Accepted:
`../../backlog/done/in-game-command-console-interactive.md` (entry keys, live candidates, no-fade history, Escape
interception), `done/command-console-esc-not-intercepted.md`, `done/console-command-replies-bilingual.md`.

## The hint line during editing

Suggestions offer input at the caret. The hint gives the full syntax for a recognized command and remains visible
while the player types its arguments. Specific errors and private chat feedback take priority.

| The line | The hint | Why |
| --- | --- | --- |
| `/` alone | none | the console just opened; nothing is wrong yet |
| a verb typed whole, nothing after it (`/kick`) | its usage | the player named the verb and may not know what it takes |
| a verb still being typed (`/ki`) | none | the candidate list already offers `/kick` |
| a complete value (`/give @s bandage 2`) | the same usage as before entering the count | the player can check the last argument before submitting |
| an unknown verb (`/nonsense`) | no command named … | the list has nothing to offer, so silence would be the only answer |
| a word outside a closed vocabulary (`/data unknown`) | no match plus usage | free-form values and unlisted resource ids are not errors just because they lack a suggestion |

A hint is a catalogue KEY and its arguments (`CommandHint`), never a finished sentence: the client that draws it renders it in the
reader's language, the same rule the console answers follow. The overlay's hint vocabulary lives in `CommandSuggestionHintText`,
so the drawing surface stays a surface and its size stays within the aggregate line gate.

### Non-local commands: declared, gated, answered (2026-10-31)

A definition that declares `HostRelayed` is never run by the member who typed it. The member's console sends the line to the host, the host resolves it in its OWN registry,
refuses a `HostOnly` definition to a member, and runs the definition with the member as the requester; the answer comes back as catalogue parts, so the member reads it in the
member's language. A host that has not built its console refuses the line with a keyed answer rather than dropping it. The member's completion still asks the definition
locally, which is right because the definition is installed on both sides (the handshake already refuses a session whose mod versions disagree).

The command paths declared in `ICommandDefinition.Syntax` drive argument matching, hints and suggestions.
Literal branches, typed values, choices and the final message text use the same paths for host validation.
The host matches the mod, command and optional alias. The guest accepts a matching result only from the
current host. A ten-second timeout ends the wait without repeating an action the host may already have taken.

## Gaps

- [Pinyin and pointer checks](../../backlog/done/private-chat.md#windows-input-and-scale) cover the
  Windows input method and the scaled hit area. The [scale readings](../../evidence/acceptance/native-start-and-console-scale-20261212.md)
  cover the resolutions recorded there. Mixed-DPI monitor changes during composition remain unmeasured.
