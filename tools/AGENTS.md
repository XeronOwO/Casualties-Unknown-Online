# Repository tools

- Build and deploy the active working tree with `dotnet build
  CasualtiesUnknownOnline.slnx` and `deploy.ps1 -GameDir <game-dir>`, including
  when it has uncommitted or untracked changes. Verify the installed files with
  `verify-deploy.ps1`. The deploy script checks the selected install's
  game process and loaded DLLs before writing; unrelated installs do not block it.
  Pass `-Sandboxed` to target an explicit Sandboxie shadow root, and use the
  same switch when verifying it. This targets loose builds only. With games running,
  deployment checks the selected box through Sandboxie rather than trusting its
  executable path. Development, acceptance and player ZIPs share one flat
  `BepInEx/plugins/CasualtiesUnknownOnline/` directory. Select modules through
  `bundled-mods.json`; do not deploy a second copy into a sibling directory.
  For an add-on, pass `-Edition Pinyin` or `-Edition CasualtiesCraft` to both
  deploy and verify. Use `-Edition All` for both add-ons. Both commands
  default to Debug; use `-Configuration Release` on both to test Release.
  The normal launcher syncs that directory before boxed startup.
  Dirty builds carry a `-dirty` revision marker. For live input use `-Acceptance`.
- When a desktop game is in use, a boxed launch at the same virtual path
  can still see its plugins and preloaders. For offline IP checks use
  `acceptance/stage-box-game.ps1 --help` to prepare a fresh game per box
  from a complete boxed install. Deploy and verify each copy with
  `-Sandboxed`. Pass the boxed host copy as both `--game-dir` and
  `--host-root`, plus `--host-box`, `--host-url`, `--guest-root`,
  `--guest-box` and `--guest-url`. Verify both roots, boxes and endpoints
  in the launch receipt and the plugins actually loaded before driving.
  Account for both copies when cleaning up the run.
- Use the [acceptance runbook](../docs/acceptance/workflow.md) for
  `tools/acceptance/host`, its preflight and launch commands, the suite, and the
  in-process driver and recipes. Keep game state changes within the declared
  fixture and use the clients' own actions where available.
- For visual inspection of a background game window, use `capture-window.ps1`
  with a process ID or name and an explicit output path. It captures the selected
  HWND with `PrintWindow(PW_RENDERFULLCONTENT)` and per-monitor-v2 DPI awareness;
  it does not capture the desktop or activate the target. Check the title,
  reported DPI/bounds, and image contents before treating a frame as evidence.
  Acceptance keyboard rows use the in-process `VirtualInput` recipe; they do not
  require foreground activation. For development, launch with `--only host --out-dir <run>
  --save-root <run>/saves --pids <run>/pids.json` in a fresh directory. Use
  `acceptance/drive-client.ps1 -RunDir <run> -Role host -Action pid` to check
  ownership. Use `-Action pointer -X <x> -Y <y>` for a virtual click (origin at
  bottom left), `-Action recipe -Recipe cuo-ui-scroll -Values x=100,y=100,delta=0`
  to measure the current view, or `-Action quit` to request an orderly exit.
  The helper refuses reused clients and stale receipts. Verify exit before redeploying.
- Use the [game update runbook](../docs/development/game-update-runbook.md)
  to snapshot the game assemblies and review patch-contract changes.
- Use `knowledge.ps1 -Query "<topic>"` to find related design, decisions and
  evidence. Keep machine values in ignored configuration.
- Use `./tools/clean.ps1 -Inventory` to find output across the workspace.
  Inspect exact paths, references, ownership, current use and bin capacity.
  Preview `-Run <names> -Apply -WhatIf` before recycling named completed
  runs. Review all other output individually, including partial runs, loose
  files and replaced packages. Preserve current deliveries, backups and
  unresolved evidence. Follow the [cleanup rules](../AGENTS.md#workflow).
- For disposable PowerShell 7 tool output, dot-source `scratch.ps1` and use
  `Invoke-CuoScratch 'purpose' { param($dir) ... }`. It creates a unique
  directory and cleans it on success or failure. Never use a pre-existing
  directory as scratch. Keep any evidence that needs review outside it.
- `tools/package-release.ps1 -BepInExDir <game-dir> -OutputDir <dir>` builds
  one base ZIP and separate Pinyin Search and CasualtiesCraft add-ons.
  Select `-Edition Standard|Pinyin|CasualtiesCraft` for one archive or
  `-Layout Plugins` to omit the loader and app ID from the base. Add-ons
  include only their files and unique instructions. Ship matching portable PDBs
  for every CUO assembly in Debug and Release, including bundled mods. Keep
  symbols inside the single-file build. After a build, check the file lists
  and matching symbol IDs with `./tools/test-plugin-files.ps1 -Configuration Release`.
  Add `-BepInExDir <game-dir>` to test both add-on orders, updates and
  damaged or missing add-on files in temporary installations.
  Run `./tools/mono-smoke/Run.ps1
  -GameDir <game-dir> -Configuration Release` (also with `-Packed`) to check
  exception locations on the game's Mono. Never overwrite a tested ZIP.
