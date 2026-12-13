# Declare permissions and host commands

[Documentation](../README.md) > [How-to](README.md) > Declare permissions and host commands

---

**After this page** your [mod](../reference/glossary.md) can request the permissions it needs and call a command on the host from code.

**Intermediate.** Start with [Your first mod](../start/your-first-mod.md). To give players a slash command with help and completion, see [Write a console command](write-console-commands.md).

## Choose the command API

| Call site | Register through | Required permission | Where it runs |
|---|---|---|---|
| Mod code calling `TryExecute` | `context.Commands` | `RegisterCommand` | Always on the host |
| A player typing a slash command | `context.ConsoleCommands` | `RegisterLocalCommand` | Locally by default, or on the host with `CommandScope.HostRelayed` |

These registrations are independent. A `ModCommand` named `echo` does not create `/echo`. `isHostAction: true` requires the mod to declare `ExecuteHostAction`; it does **not** restrict the caller to the host. Guests can request that action. Check `RequesterSteamId` in the handler before changing shared state. For a slash command only the host may invoke, use `CommandPermission.HostOnly`.

## Declare permissions

Set `Permissions` on `[CuoMod]` using `|` to combine flags. The default is `ModPermission.None`. The flags in [ModPermission.cs](../../../src/CasualtiesUnknownOnline.Abstractions/ModPermission.cs) cover these operations:

| Flag | What it allows |
|---|---|
| `RegisterCommand` | Register programmatic host commands |
| `RegisterLocalCommand` | Register slash commands in either scope |
| `ExecuteHostAction` | Additional requirement for `isHostAction: true` or `CommandPermission.HostOnly` |
| `SendNetworkMessage` | Send and receive mod messages and declared packets |
| `ReadGameState` | Read the game-state projection |
| `WriteGameState` | Write persistent mod state on the host |
| `RegisterContent` | Register content definitions |
| `AuthorEffects` | Register actions or effects for the mod's own items and liquids |
| `SpawnEntity` | Spawn entities and items or place tiles, structures and liquids |
| `AccessNativeApi` | Use the native operation registry |

Declare `NetworkMode` explicitly. `ClientOnly` and `Cosmetic` allow `RegisterLocalCommand` but reject `RegisterCommand`, `ExecuteHostAction`, `RegisterContent`, `WriteGameState` and `SpawnEntity` at discovery. See [Permissions and what they protect](../internals/permissions-and-security.md).

## Register and call a host command

The synchronized sample declares `RegisterCommand | ExecuteHostAction` among its permissions. In `Bind`, [ExampleConsoleCommands.cs](../../../src/CasualtiesUnknownOnline.ModExample/ExampleConsoleCommands.cs) registers this command on each side:

```csharp
context.Commands.Register(new ModCommand("whoami", c => $"requester:{c.RequesterSteamId}", isHostAction: true));
```

Call it from your mod once the session is active, for example in a button callback. Use `CasualtiesUnknownOnline.Abstractions` and `Microsoft.Extensions.Logging`:

```csharp
var accepted = context.Commands.TryExecute("whoami", [], result =>
    context.Logger.LogInformation("[Whoami] ok={Ok} output={Output} error={Error}",
        result.Success, result.Output, result.Error));
if (!accepted)
{
    context.Logger.LogWarning("The whoami request was not accepted.");
}
```

`Register` returns `false` and logs a reason for a missing permission, invalid name or duplicate registration. `TryExecute` returning `false` means **no callback**: check the name, arguments, session and pending request count. `true` means the request was accepted, not that the handler succeeded. Read `result.Success` in the callback.

## Handle limits and failures

- The host invokes its own callback before `TryExecute` returns. For guests, a directed reply settles the request by ID. The host checks the sender's handshake, the mod and command, permissions and request limits; the handler validates the arguments' meaning.
- Names are at most 64 UTF-16 code units. Supply at most 16 arguments of at most 256 units each. The host allows 4 requests per second per guest with a burst of 8. A mod can have at most 32 pending requests on a guest.
- Do not block the game thread waiting for a reply. A lost or dropped request fails on the 10-second deadline, checked each frame. Ending the session also fails outstanding requests. These callbacks apply to `context.Commands.TryExecute`, not the slash-command API.
- A handler returns a string or `null` for no output. A thrown exception produces a failed result. Output and error text are capped at 32,768 and 4,096 UTF-16 code units respectively.

## Check that it worked

Invoke the example once on the host and once on a guest. In each callback, check for `Success == true` and `requester:` followed by the caller's own ID. Both calls run on the host. The guest case is covered by `GuestHostAction_ExecutesOnHost_WithGuestAsRequester` in [ModCommandTests.cs](../../../tests/CasualtiesUnknownOnline.Tests/Mods/ModCommandTests.cs).

## Related reading

- [Write a console command](write-console-commands.md)
- [Send a message to the other players](send-a-network-message.md)
- [Your first mod](../start/your-first-mod.md)
- [Mod API reference](../reference/mod-api.md)

---

[Documentation](../README.md) > [How-to](README.md) > Declare permissions and host commands
