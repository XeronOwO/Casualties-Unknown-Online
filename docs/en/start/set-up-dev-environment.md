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
| `CasualtiesUnknownOnline.Abstractions` | the mod surface — the only assembly a mod references |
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

Always pass `-GameDir` explicitly. The script deploys only the build output DLLs plus the Steam
dependency and never touches BepInEx's own DLLs. It checks the selected install's running process and
loaded DLLs; activity in another install does not block it. Sandboxie shadow roots require the explicit
`-Sandboxed` flag for both deployment and verification. This local-development mode preserves and
reports extra DLLs without treating them as this build; it is not formal acceptance evidence.

## Related reading

- [Your first mod](your-first-mod.md) — read a working mod end to end
- [Install and play](install-and-play.md) — what a player does with the same folder
- [Glossary](../reference/glossary.md) — runtime, adapter, kernel

---

[Documentation](../README.md) > [Start](README.md) > Set up a development checkout
