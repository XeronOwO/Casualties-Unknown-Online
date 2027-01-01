# references/

This directory holds local game and Steam libraries, not the .NET targeting pack.
Use the .NET 11 SDK. The SDK supplies the `netstandard2.1` references for
the game projects; standalone tests and tools run on .NET 10.

Game assemblies are copyrighted. Keep them out of git and the player ZIP. Production
projects use relative `HintPath`s for these references; the contract tests copy the
modules they need into their own output so they can load the game types off-line.

## How to populate

From the **repository root**, set `$game` to your game install and `$steam` to a
trusted folder containing the matching `Steamworks.NET.dll` and x64 `steam_api64.dll`
pair, for example an unpacked multi-file CUO distribution. The managed wrapper is
needed to build; the native library is needed to deploy and package.

```powershell
$game = "C:\path\to\game"
$steam = "C:\path\to\steam-libraries"
$managed = "$game\CasualtiesUnknown_Data\Managed"
$gameDlls = @(
    'Unity.RenderPipelines.Core.Runtime.dll', 'Unity.RenderPipelines.Universal.Runtime.dll',
    'Newtonsoft.Json.dll', 'Assembly-CSharp.dll', 'UnityEngine.dll', 'Unity.TextMeshPro.dll', 'UnityEngine.UI.dll',
    'UnityEngine.AnimationModule.dll', 'UnityEngine.AudioModule.dll', 'UnityEngine.CoreModule.dll',
    'UnityEngine.ImageConversionModule.dll',
    'UnityEngine.GridModule.dll', 'UnityEngine.IMGUIModule.dll', 'UnityEngine.InputLegacyModule.dll',
    'UnityEngine.ParticleSystemModule.dll', 'UnityEngine.Physics2DModule.dll',
    'UnityEngine.SharedInternalsModule.dll', 'UnityEngine.SubsystemsModule.dll',
    'UnityEngine.TextCoreFontEngineModule.dll', 'UnityEngine.TextRenderingModule.dll',
    'UnityEngine.TilemapModule.dll', 'UnityEngine.UIModule.dll',
    'UnityEngine.UnityWebRequestModule.dll', 'UnityEngine.UnityWebRequestAudioModule.dll'
)
foreach ($dll in $gameDlls) {
    Copy-Item -LiteralPath (Join-Path $managed $dll) -Destination .\references -ErrorAction Stop
}
Copy-Item -LiteralPath "$steam\Steamworks.NET.dll", "$steam\steam_api64.dll" -Destination .\references -ErrorAction Stop
```

Copy only the modules the projects reference, all from the same game build.
`UnityEngine.GridModule.dll` supplies the base type for `Tilemap` in the world
generation contract tests. The reflection tests need
`UnityEngine.TextCoreFontEngineModule.dll` to read native font method signatures.
Do not copy the whole Managed directory.

## What does not belong here

- `netstandard.dll`: the SDK supplies the compile-time API, the game's Mono supplies the runtime.
- `0Harmony.dll`: NuGet restores HarmonyX `2.9.0` for compilation and tests. In-game,
  only BepInEx 5 supplies it from `BepInEx/core`. Never deploy a second copy.

Skin Sync compiles against the game’s Newtonsoft.Json and render pipeline assemblies. Only the test host uses the signed NuGet package.

See [Build, test and deploy](../docs/en/contributing/build-and-test.md) for the commands.

## After a game update

The full update-day flow — snapshot the previous build, snapshot the new build,
classify the differences, then contract tests and offline replay — is
[the game update runbook](../docs/development/game-update-runbook.md). In brief:

1. Re-copy the updated DLLs (the list above) into `references/`.
2. Snapshot the previous and the new build and diff them
   (`tools/CasualtiesUnknownOnline.ContractTool`): the classified report names
   every broken hook, every field/enum move, and the targets that are unchanged
   but still need a semantic look.
3. Run `dotnet test` — the Phase-3 **patch-contract tests** reflect these
   assemblies and assert every Harmony hook's target (type/method/argument
   types/patch parameter names) still resolves. Broken contracts are named one
   by one — that list is exactly the adapter work a game update requires
   (rename/retarget each broken hook, or drop it deliberately and delete its
   contract).
4. The runtime repeats the same check at launch (`PatchInventory.VerifyMissing`)
   — a game update that slipped past the tests fails loud at startup instead of
   silently running unpatched (a silently missing hook is how sync bugs hide).
5. If the update added/removed Unity modules the adapter references, add/remove
   the matching `<Reference>`/`<None>` entries in the GameAdapter and Tests
   csproj files.
