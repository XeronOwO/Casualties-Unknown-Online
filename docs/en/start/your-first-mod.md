# Your first mod

[Documentation](../README.md) > [Start](README.md) > Your first mod

---

**After this page** you can follow a CUO [mod](../reference/glossary.md) from discovery to its first console command.

**Beginner.** Open `src/CasualtiesUnknownOnline.ModExample/` in your [development checkout](set-up-dev-environment.md).

## Two roles in one assembly

**The shell** in `Plugin.cs` lets BepInEx load the assembly. It derives from `BaseUnityPlugin`, carries
`[BepInPlugin(...)]`, and stays **empty**:

```csharp
[BepInPlugin("CasualtiesUnknownOnline.ModExample", "CUO Mod Example", "0.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
}
```

BepInEx creates the shell. CUO creates a separate instance of each mod class in its first update, after every plugin's `Awake`. Combining both roles in one class would give you two instances with independent state.

**The mod class** implements `ICuoMod` and carries `[CuoMod(...)]`. Start with [ExampleMod.cs](../../../src/CasualtiesUnknownOnline.ModExample/ExampleMod.cs). The same assembly also contains a second, independently registered mod in `ExampleMachineMod.cs`.

## The declaration

```csharp
[CuoMod("cuo.example", "CUO Example", "0.1.0", NetworkMode = NetworkMode.Synchronized,
	Permissions = ModPermission.SendNetworkMessage | ModPermission.RegisterCommand | ModPermission.ExecuteHostAction
		| ModPermission.RegisterContent | ModPermission.AuthorEffects | ModPermission.RegisterLocalCommand)]
public sealed class ExampleMod : ICuoMod
```

- the **id** (`cuo.example`) is what other mods depend on and what the host sees;
- **`NetworkMode.Synchronized`** means both sides must run the same version: a member that does not
  have the mod is refused at the join [handshake](../reference/glossary.md) instead of failing later;
- **`Permissions`** declares what the mod may do. `RegisterLocalCommand` allows slash commands. `RegisterCommand` allows code to register host commands. Neither grants the other.

## What the framework hands you

CUO calls `Bind(IModContext context)` once. These lines from `ExampleMod.Bind` register a programmatic command, load translations and register the slash commands:

```csharp
context.Commands.Register(new ModCommand("echo", c => $"echo:{string.Join(" ", c.Arguments)}"));
SampleCatalogues.Register(context);
ExampleConsoleCommands.Register(context);
```

| Piece | What it is for |
|---|---|
| `context.Logger` | your lines land in the same logs as CUO's |
| `context.Content` | register content the framework then treats as part of the world |
| `context.Network` and `context.Packets` | send and receive mod messages and declared packets |
| `context.Commands` | host commands called from code with `TryExecute`, such as `echo` and `whoami` |
| `context.ConsoleCommands` | slash commands such as `/exampledress` (local) and `/examplehost` (host-relayed) |
| `context.Localisation` | register catalogues and format text in the player's language |
| `context.Ui` | the sample shows the current room under **Online → Mods** |
| `context.Session` | read inside each callback to capture the current room |
| events | `PlayerJoined`, `PlayerLeft`, `SessionEnded` |

## The lifecycle

```
discovery frame:  Bind → Initialize → Start → Update
every frame:      Update
leaving:          Stop → Dispose
```

`Bind` runs in CUO's first update, so it also sees plugins loaded after CUO. `Update` runs once per frame. See [The life of a mod](../internals/mod-loading-lifecycle.md).

## Watch it work

1. Build and deploy your build — [Set up a development checkout](set-up-dev-environment.md).
2. Start the game: the log carries `[Example] bound (session active: …, host: …)`.
3. In the CUO console, enter `/exampledress red` followed by a space. Choose `small` or `large` with Tab and submit. The reply should contain the colour and size.
4. With the sample on both sides, run `/examplehost hello` as a guest. Check that the host logs the request and the guest sees their own ID and `hello` in the reply.

## Traps

- **Never touch CUO or the game from the shell.** Its `Awake` may run before or after CUO's, and the
  mod class is the only object that holds state.
- **Reference `CUO.Abstractions` for logic and `BepInEx.Core` for the shell** — never the game
  assemblies, never `CUO.Runtime`.
- **Declare before you use.** A permission missing from the attribute is refused when you use it.

## Related reading

- [Set up a development checkout](set-up-dev-environment.md) — build and deploy what you just read
- [Install and play](install-and-play.md) — run it as a player
- [Glossary](../reference/glossary.md) — mod, patch, adapter, handshake
- [Write a console command](../how-to/write-console-commands.md)
- [Declare permissions and host commands](../how-to/declare-permissions-and-commands.md)

---

[Documentation](../README.md) > [Start](README.md) > Your first mod
