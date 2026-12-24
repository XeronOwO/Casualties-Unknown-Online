# Set up a development checkout

[Documentation](../README.md) > [Start](README.md) > Set up a development checkout

---

**After this page** the solution builds and the test suite runs on your machine. Use Windows with the
.NET 11 SDK and the .NET 10 Desktop Runtime for the standalone tests and tools. Game projects target
`netstandard2.1` for BepInEx 5 on the game's own Mono runtime. No .NET Framework targeting pack is needed.

## Get the code, build it, test it

```bash
git clone <the repository URL>
cd CasualtiesUnknownOnline
```

Populate [the local references](../../../references/README.md) from your game and the matching Steam
libraries. The SDK supplies the .NET Standard reference assemblies and NuGet restores HarmonyX.

```bash
dotnet build CasualtiesUnknownOnline.slnx
dotnet test CasualtiesUnknownOnline.slnx
```

`dotnet test` runs both test projects: the behavioural suite, and
`tests/CasualtiesUnknownOnline.NormativeGates.Tests`, which holds the repository's own rules — the
protocol number, the reviewed API surface, the documentation pairing, the instruction-budget check. A
change that touches only documentation skips them; a change to code or tests must pass them.

## What is in the solution

| Project | What it is |
|---|---|
| `CasualtiesUnknownOnline.Abstractions` | the public CUO API used by mod logic |
| `CasualtiesUnknownOnline.Runtime` | the stable layer: protocol, session, mod loading, saves |
| `CasualtiesUnknownOnline.GameAdapter` | the only layer that knows the game's private types |
| `CasualtiesUnknownOnline.Plugin` | the BepInEx entry point that boots CUO |
| `CasualtiesUnknownOnline.ModExample` | a working example mod — the next page reads it |
| `tests/…` | the behavioural suite, normative gates and standalone acceptance suite |
| `tools/…` | the contract tool and the Windows acceptance host |

## Put your build into your own game

```powershell
powershell -ExecutionPolicy Bypass -File tools/deploy.ps1 -GameDir "<game-dir>"
```

Use the same explicit game path for deployment and verification. Run
`./tools/verify-deploy.ps1 -GameDir "<game-dir>"` before testing. It checks the selected
DLLs and their debug symbols against the build and reports the plugin version.

The default development install includes ModExample. The script updates CUO's plugin files
and removes stale files it manages. It leaves BepInEx's own DLLs alone. In an installation
named `Casualties Unknown`, it also writes the Steam app ID to `steam_appid.txt` if needed.
Close the game in that installation first. An instance in a different installation can keep running.

For a Sandboxie shadow directory, pass `-Sandboxed` to both commands. This local development
mode preserves and lists extra DLLs. Only files from the selected build count towards verification.
The sandbox check only verifies the local development deployment.

## Related reading

- [Your first mod](your-first-mod.md) — read a working mod end to end
- [Install and play](install-and-play.md) — what a player does with the same folder
- [Glossary](../reference/glossary.md) — runtime, adapter, kernel

---

[Documentation](../README.md) > [Start](README.md) > Set up a development checkout
