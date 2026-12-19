# Repository tools

- Build and deploy the active working tree with `dotnet build
  CasualtiesUnknownOnline.slnx` and `deploy.ps1 -GameDir <game-dir>`, including
  when it has uncommitted or untracked changes. Verify the installed files with
  `verify-deploy.ps1`. The deploy script checks its target, running game
  processes and loaded DLLs before writing; dirty builds carry a `-dirty`
  revision marker.
- Use the [acceptance runbook](../docs/acceptance/workflow.md) for
  `tools/acceptance/host`, its preflight and launch commands, the suite, and the
  in-process driver and recipes. Keep game state changes within the declared
  fixture and use the clients' own actions where available.
- For visual inspection of a background game window, use `capture-window.ps1`
  with a process ID or name and an explicit output path. It captures the selected
  HWND with `PrintWindow(PW_RENDERFULLCONTENT)` and per-monitor-v2 DPI awareness;
  it does not capture the desktop or activate the target. Check the title,
  reported DPI/bounds, and image contents before treating a frame as evidence.
  In the tested background Unity window, a successful `PostMessage` mouse call
  did not advance input; use a proven game-input path when interaction, rather
  than capture, is needed.
- Use the [game update runbook](../docs/development/game-update-runbook.md)
  to snapshot the game assemblies and review patch-contract changes.
- Use `knowledge.ps1 -Query "<topic>"` to find related design, decisions and
  evidence. Keep machine values in ignored configuration.
- Use `tools/clean.ps1` to list old acceptance sets. `-Run <names> -Apply`
  moves the selected completed, uncited runs to a sibling archive directory.
- `tools/package-release.ps1 -BepInExDir <game-dir> -OutputDir <dir>` builds
  both game-root ZIPs. Select `-Edition Standard|Pinyin` for one version or
  `-Layout Plugins` to omit the loader and app ID. Never overwrite a tested ZIP.
