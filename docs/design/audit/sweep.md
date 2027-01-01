# Code sweep: every production file, block by block

The design corpus was audited against tickets (`README.md`) and then against the code (`code.md`), page by page. This file
is the other axis of that second audit: the CODE is walked block by block, so nothing is missed by only reading the pages.

A **block** is one directory of production code (a project root, or a subdirectory; `Runtime/Session` and
`GameState/Domains` are split one level deeper because they are the largest areas). Every
`src/**/*.cs` file outside an `obj/` directory belongs to exactly one block, and `CodeSweepCoverageGateTests` fails when a
file matches no block, when a block's declared count is wrong, or when a status is not one of the three below — so this table
cannot drift away from the tree.

| Status | Meaning |
|---|---|
| `unread` | not walked yet |
| `read` | the block was walked and its findings are in `code.md` (each row names the block) |
| `swept` | walked, and every behaviour it holds is stated on a corpus page or filed as a ticket |

## The blocks

| Block | Files | Status |
|---|---|---|
| `CasualtiesCraft` | 49 | read |
| `SkinSync` | 68 | read |
| `CasualtiesUnknownOnline.Abstractions` | 183 | read |
| `CasualtiesUnknownOnline.Application` | 1 | read |
| `CasualtiesUnknownOnline.Application/Kernel` | 33 | read |
| `CasualtiesUnknownOnline.BulkTransfer.Core` | 7 | read |
| `CasualtiesUnknownOnline.BulkTransfer.Core/Audio` | 1 | read |
| `CasualtiesUnknownOnline.GameAdapter` | 112 | read |
| `CasualtiesUnknownOnline.GameAdapter/Capabilities` | 7 | read |
| `CasualtiesUnknownOnline.GameAdapter/Character` | 115 | read |
| `CasualtiesUnknownOnline.GameAdapter/Content` | 41 | read |
| `CasualtiesUnknownOnline.GameAdapter/Items` | 81 | read |
| `CasualtiesUnknownOnline.GameAdapter/ModEffects` | 7 | read |
| `CasualtiesUnknownOnline.GameAdapter/ModStatus` | 3 | read |
| `CasualtiesUnknownOnline.GameAdapter/OnlineUi` | 45 | read |
| `CasualtiesUnknownOnline.GameAdapter/Patches` | 214 | read |
| `CasualtiesUnknownOnline.GameAdapter/Run` | 44 | read |
| `CasualtiesUnknownOnline.GameAdapter/Tutorial` | 3 | read |
| `CasualtiesUnknownOnline.GameAdapter/World` | 105 | read |
| `CasualtiesUnknownOnline.GameAdapter/WorldGen` | 26 | read |
| `CasualtiesUnknownOnline.GameState` | 20 | read |
| `CasualtiesUnknownOnline.GameState/Domains/Entities` | 21 | read |
| `CasualtiesUnknownOnline.GameState/Domains/Fluids` | 8 | read |
| `CasualtiesUnknownOnline.GameState/Domains/Items` | 38 | read |
| `CasualtiesUnknownOnline.GameState/Domains/Players` | 27 | read |
| `CasualtiesUnknownOnline.GameState/Domains/World` | 21 | read |
| `CasualtiesUnknownOnline.GameState/Domains/WorldEntities` | 23 | read |
| `CasualtiesUnknownOnline.GameState/Kernel` | 6 | read |
| `CasualtiesUnknownOnline.GameState/Projections` | 2 | read |
| `CasualtiesUnknownOnline.Acceptance` | 31 | read |
| `CasualtiesUnknownOnline.ModExample` | 5 | read |
| `CasualtiesUnknownOnline.Music` | 5 | read |
| `CasualtiesUnknownOnline.Music.Core` | 12 | read |
| `CasualtiesUnknownOnline.PinyinSearch` | 1 | read |
| `CasualtiesUnknownOnline.PinyinSearch.Core` | 5 | read |
| `CasualtiesUnknownOnline.PinyinSearch.Core/Search` | 6 | read |
| `CasualtiesUnknownOnline.PinyinSearch/Patches` | 2 | read |
| `CasualtiesUnknownOnline.Plugin` | 52 | read |
| `CasualtiesUnknownOnline.Protocol/Codecs` | 1 | read |
| `CasualtiesUnknownOnline.Protocol/Versioning` | 1 | read |
| `CasualtiesUnknownOnline.Protocol/Wire` | 59 | read |
| `CasualtiesUnknownOnline.RecursiveCrafting` | 10 | read |
| `CasualtiesUnknownOnline.RecursiveCrafting.Core` | 1 | read |
| `CasualtiesUnknownOnline.RecursiveCrafting.Core/Crafting` | 8 | read |
| `CasualtiesUnknownOnline.Runtime` | 3 | read |
| `CasualtiesUnknownOnline.Runtime/Composition` | 12 | read |
| `CasualtiesUnknownOnline.Runtime/Configuration` | 19 | read |
| `CasualtiesUnknownOnline.Runtime/Data` | 20 | read |
| `CasualtiesUnknownOnline.Runtime/Diagnostics` | 15 | read |
| `CasualtiesUnknownOnline.Runtime/GameAdapter` | 83 | read |
| `CasualtiesUnknownOnline.Runtime/Localization` | 4 | read |
| `CasualtiesUnknownOnline.Runtime/Logging` | 3 | read |
| `CasualtiesUnknownOnline.Runtime/Networking` | 20 | read |
| `CasualtiesUnknownOnline.Runtime/OnlineUi` | 58 | read |
| `CasualtiesUnknownOnline.Runtime/Patching` | 3 | read |
| `CasualtiesUnknownOnline.Runtime/Persistence` | 72 | read |
| `CasualtiesUnknownOnline.Runtime/Protocol` | 12 | read |
| `CasualtiesUnknownOnline.Runtime/Protocol/Messages` | 180 | read |
| `CasualtiesUnknownOnline.Runtime/Session` | 61 | read |
| `CasualtiesUnknownOnline.Runtime/Session/AdaptiveSync` | 14 | read |
| `CasualtiesUnknownOnline.Runtime/Session/CharacterData` | 46 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Chat` | 4 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Commands` | 100 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Content` | 9 | read |
| `CasualtiesUnknownOnline.Runtime/Session/EntitySync` | 41 | read |
| `CasualtiesUnknownOnline.Runtime/Session/HandlerContexts` | 24 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Handlers` | 128 | read |
| `CasualtiesUnknownOnline.Runtime/Session/HostRules` | 21 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Items` | 72 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Mods` | 103 | read |
| `CasualtiesUnknownOnline.Runtime/Session/NetworkTraffic` | 7 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Permissions` | 5 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Persistence` | 47 | read |
| `CasualtiesUnknownOnline.Runtime/Session/PlayerInteraction` | 158 | read |
| `CasualtiesUnknownOnline.Runtime/Session/ProjectionHealth` | 4 | read |
| `CasualtiesUnknownOnline.Runtime/Session/Tutorial` | 2 | read |
| `CasualtiesUnknownOnline.Runtime/Session/World` | 144 | read |
| `CasualtiesUnknownOnline.Runtime/Steam` | 5 | read |
| `CasualtiesUnknownOnline.Runtime/Time` | 2 | read |
| `CasualtiesUnknownOnline.Runtime/World` | 1 | read |

## How a block is walked

1. List the block's files and read the ones that declare behaviour (types with doc comments, seams, policies, codecs).
2. For each behaviour: does a corpus page state it? If not, add it to the page (code → page). If a page states something
   the code does not do, record the verdict in `code.md` (`page-wrong`, `code-drift` or `needs-decision`).
3. Record the block's findings as `code.md` rows naming the block, and set the block's status here.

The table counts current production files. The findings in `code.md` reflect the last review of each block. A second pass (every block
`swept`: each behaviour it holds traced to a page or a ticket) is the next stage, and the native audit (`native.md`) runs
beside it once the user opens that scope.


