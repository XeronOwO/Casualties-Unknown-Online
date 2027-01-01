# Write a console command

[Documentation](../README.md) > [How-to](README.md) > Write a console command

---

**After this page** your [mod](../reference/glossary.md) can register a slash command whose completion and argument checks agree, then answer in the player's language.

**Intermediate.** Start with [Your first mod](../start/your-first-mod.md). Use `CasualtiesUnknownOnline.Abstractions` and put the registrations in `Bind(IModContext context)`. The examples below are adapted from [ExampleConsoleCommands.cs](../../../src/CasualtiesUnknownOnline.ModExample/ExampleConsoleCommands.cs) with the handlers inlined. Use the sample as it stands or adapt the names and catalogue prefix for your own mod. Do not register a command twice.

## Choose where the command runs

Declare `ModPermission.RegisterLocalCommand` on `[CuoMod]` for **both** scopes of `context.ConsoleCommands`. The scope chooses where the handler runs; the permission chooses who can request it.

| `scope` | Where the handler runs |
|---|---|
| `CommandScope.Local` (default) | In the game of the player who typed the command. Use it for local settings or diagnostics. |
| `CommandScope.HostRelayed` | On the [host](../reference/glossary.md). Register the definition on both sides. Use `NetworkMode.Synchronized` to require the mod at join time. |

`permission` defaults to `CommandPermission.Anyone`. `HostOnly` refuses guests and requires the mod to declare `ModPermission.ExecuteHostAction` as well. `Cheat` checks the host's cheat setting and, for guests, the host's list of allowed players. See [Permissions and what they protect](../internals/permissions-and-security.md).

## Declare the accepted arguments

Each `CommandSyntax` is one sequence **after** the command name. Here the colour determines which sizes the player can complete and submit:

```csharp
context.ConsoleCommands.Register(new ConsoleCommandDefinition(
    "exampledress", "Choose a colour and size", ctx =>
    {
        var colour = ctx.Arguments[0].ToLowerInvariant();
        var size = ctx.Arguments[1].ToLowerInvariant();
        return ConsoleAnswer.Ok($"dressed the example in {colour} ({size})",
            "cuo.example.dress.ok", colour, size);
    },
    syntax:
    [
        new(CommandArgument.Literal("red"), CommandArgument.Choice("size", "small", "large")),
        new(CommandArgument.Literal("green"), CommandArgument.Literal("medium")),
        new(CommandArgument.Literal("blue"), CommandArgument.Choice("size", "tiny", "huge")),
    ],
    usage: "/exampledress <colour> <size>"));
```

Completion merges the matching branches in declaration order and removes duplicate candidates. Submission uses the first complete match. No match means a usage error before the handler runs. Put specific branches before an unrestricted one.

| Declaration | What the handler gets |
|---|---|
| `Literal("red")` or `Choice("size", "small", "large")` | Only the listed values. Matching ignores case; `Arguments` includes the literal and preserves the player's spelling. |
| `Value("name")` | One argument. For example, `"two words"` becomes `two words` without the surrounding quotes. |
| `Value("who", CommandArgumentKind.Selector)` | A player target. Like `PlayerOrSteamId`, it keeps quotes so a name cannot become a selector or an ID. |
| `Value("where", CommandArgumentKind.WorldPosition)` | The caller's client expands `cursor`, `player` or `random` to a single `x,y` token before relay. A missing final optional position defaults to the cursor. Validate coordinates and permissions on the host. |
| `RemainingText("text")` | One final argument from its first token to the end of the line, including quotes, internal spaces and trailing spaces. |
| `Literal("all").Optional()` | The argument only if supplied. Only trailing arguments can be optional. |

Omitting `syntax` accepts **no arguments**. Include `new CommandSyntax()` among the alternatives to allow a bare command as well as longer forms. `usage` is display text, not a parser. The command name and aliases do not appear in `ctx.Arguments`.

## Suggest values without restricting them

The sample's `/exampleweight` (alias `/eweight`) suggests `0.5` and `1` but also accepts `0.75`. Its argument is:

```csharp
var weight = CommandArgument.Value("weight", CommandArgumentKind.Number,
    new FixedChoiceCompleter("0.5", "1"));
```

Use `syntax: [new CommandSyntax(weight)]`. The handler must still parse and range-check the number. Without a custom completer, `Kind` selects a framework source such as `Selector` or `ResourceLocation`. A custom completer replaces that source even if it returns no candidates. `hintKey` on `Value` supplies a default hint for custom candidates that lack their own.

For a structured value, return the **whole replacement token**. `ICompletionContext.Arguments` contains the preceding arguments; `Partial` is the current prefix. Set `ResetCycle` on intermediate steps and `verbatim: true` when the token needs no automatic quoting:

```csharp
var state = CommandArgument.Value("state", completer: new DelegateCompleter(ctx => ctx.Partial switch
{
    "" => [new CommandCompletion("{", verbatim: true) { ResetCycle = true }],
    "{" => [new CommandCompletion("{Mode:", verbatim: true) { ResetCycle = true }],
    "{Mode:" => [new CommandCompletion("{Mode:calm}"), new CommandCompletion("{Mode:rough}")],
    _ => [],
}));
```

With `syntax: [new CommandSyntax(state)]`, Tab advances through `{` and `{Mode:` before cycling between the two final values. The handler still needs to validate the structure.

## Resolve a player selector

Declare `CommandArgument.Value("target", CommandArgumentKind.Selector)` for completion. To resolve the first argument in the handler, declare `ModPermission.ReadGameState` and call `var ids = ctx.ResolvePlayers(ctx.Arguments[0]);`. This reads the player bodies present when the command began. For a `HostRelayed` command the host uses the requesting player's position. `@s` selects that player and `@p[distance=1..]` selects the nearest player at least one unit away.

Type `@a` to see the optional `[` in the suggestion list. Enter keeps the bare selector. Choose the bracket to see the filters. After cycling to a selector with Tab, use the arrow keys and Tab or click the bracket.

Use `kind=exp`, `kind=milky` or `kind=dune` to match the character each player controls. For example, `@p[kind=milky,distance=1..]` finds the nearest Milky at least one unit away. A missing character record matches none of the three. You can combine `kind` with `type=player` and other filters. Each key may appear once.

Pass the argument to `ResolvePlayers` without stripping quotes. A unique name works directly or in a filter such as `@a[name="Blue Moon"]`. Quote names with spaces. While `@a` selects everyone, `"@a"` means the player named `@a`. Likewise `"1001"` is a name, while `1001` and `@a[id=1001]` identify a player by ID. For duplicate names, use the IDs shown by completion. Keep player and item arguments separate, as in `/give @s casualties_unknown:bandage`.

An absent requester, missing permission, invalid selector or no match yields an empty list. Check the count before acting. Keep the result of a random selection for the entire operation. Each call draws again. Selecting a player grants no permission to change their state.

Use `ctx.PlayerName(id)` to label each result. It returns `null` for a player outside the selection snapshot or without `ReadGameState`. For an optional player argument, resolve `@s` when omitted. Reserve `WorldPosition` for actual placement. A separate `at <position>` branch keeps coordinates out of the player list.

For a `HostRelayed` cheat that changes a remote player's body, the host can return `ctx.AwaitPlayer(id, success, send)`. The callback receives a receipt ID. Include it in a host-only mod instruction and return whether the send succeeded. Validate the scene on receipt and apply each instruction once. The recipient calls `context.ConsoleCommands.ConfirmPlayerResult(receiptId, applied)` after applying or refusing it. Handle a local target directly.

The immediate answer for a queued action is silent. Keep each selected player's receipt separate. Only the expected player and mod can complete it in the same layer. A refusal, departure or timeout goes to the requester. Other players see confirmed successes. These three methods are experimental.

## Answer a guest in their language

Register the catalogues on both sides. The sample embeds [English](../../../src/CasualtiesUnknownOnline.ModExample/Localization/en.json) and [Chinese](../../../src/CasualtiesUnknownOnline.ModExample/Localization/zh.json) JSON and reads them in [SampleCatalogues.cs](../../../src/CasualtiesUnknownOnline.ModExample/SampleCatalogues.cs). Here is the same host reply with inline catalogues for mod ID `cuo.example`:

```csharp
context.Localisation.RegisterCatalog("en", """{ "cuo.example.hostecho.answer": "the host answered {0}: {1}" }""");
context.Localisation.RegisterCatalog("zh", """{ "cuo.example.hostecho.answer": "主机回答 {0}：{1}" }""");

context.ConsoleCommands.Register(new ConsoleCommandDefinition(
    "examplehost", "Ask the host to echo a line", ctx =>
    {
        var text = ctx.Arguments[0];
        return ConsoleAnswer.Ok($"host echo for {ctx.RequesterSteamId}: {text}",
            "cuo.example.hostecho.answer", ctx.RequesterSteamId.ToString(), text);
    },
    scope: CommandScope.HostRelayed,
    syntax: [new(CommandArgument.RemainingText("text"))],
    usage: "/examplehost <text>"));
```

The guest sends the bound arguments, at most 16, each at most 256 UTF-16 code units. The host checks the mod ID, registered command name and any alias against one `HostRelayed` definition. It then checks the requester's permission and the argument syntax without splitting the text again. A command registered through `context.Commands` cannot handle a slash command, even if both names match.

Use `ctx.RequesterSteamId` for the player who asked and `ctx.LocalSteamId` for the machine running the handler. For a guest request these identify the guest and the host respectively. For a local invocation they are the same. `ctx.Name` is the registered name. `ctx.Alias` preserves the spelling the player typed, or is `null` when they used the registered name.

The guest renders the reply in its own language. `ConsoleAnswer.Refused(text, key, args)` uses the same fallback text and catalogue mechanism for errors. The console allows 32 outstanding requests. If no reply arrives within 10 seconds, it reports a timeout and ignores late replies. The host may already have run the command. Check the outcome before repeating an action that changes state.

Return the outcome in `ConsoleAnswer.Ok`. Name the target when it matters and leave the speaker to CUO. The issuer sees `Healed Lee.` Other players see `Sam: Healed Lee.` in a quieter color for shared commands. CUO shares successful `HostRelayed` cheat commands with other players in the world. Keep private data out of these results. Prefer translation keys so each reader sees the result in their own language. A refusal goes to the issuer. A silent result adds no line.

## Troubleshooting

- Check the return value of `Register`. Missing permissions, duplicate names or aliases, and invalid syntax return `false` and log the reason. A `Choice` needs distinct, nonblank values, ignoring case.
- `RegisterCatalog` rejects an entire malformed table or one containing a key outside `<modId>.`. Use `<modId>.cmd.<name>.desc` and `<modId>.cmd.<name>.usage` for help, with the canonical name, not the alias. `descriptionKey` overrides the description key. Missing translations fall back independently to `description` and `usage`. Keep literal command words unchanged.

## Check that it worked

1. In the sample, enter `/exampledress red` and a space. Tab should offer only `small` and `large`. Submit `/exampledress red medium` and check for a usage error.
2. Run `/help eweight` and `/eweight 0.75` to check alias lookup and an unlisted weight.
3. From a guest, submit `/examplehost hello   "abc"`. Check that the reply names the guest, preserves the three spaces and quotes, and uses the guest's language.

## Related reading

- [Your first mod](../start/your-first-mod.md)
- [Declare permissions and host commands](declare-permissions-and-commands.md)
- [Mod API reference](../reference/mod-api.md)
- [Command syntax tests](../../../tests/CasualtiesUnknownOnline.Tests/Mods/ModCommandSyntaxTests.cs)

---

[Documentation](../README.md) > [How-to](README.md) > Write a console command
