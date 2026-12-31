# World save latency

- Status: Done
- Priority: High

## Design

[Saves and recovery](../../design/cross-cutting/saves-and-recovery.md) in `docs/design/cross-cutting/saves-and-recovery.md`.
See [write transactions](../../architecture/save-archive-format.md#5-write-transactions).

## Expected outcome

When the host saves a busy world, both players should be able to resume play promptly. The save must still capture a single revision. A failed write must leave the previous world available. A successful write must leave a separate, recoverable backup. A full restart must bring back the same items and allow the guest to use them.

## Evidence and scope

On two fresh hosts running the dense movement case, the first command save occupied 333 and 392 ms. Encoding took 146 and 195 ms. Writing took 155 and 163 ms. Both builds used the same production code at `62f81b410`. These samples identify work on the host during a save. The separate [guest movement investigation](../review/restored-world-hitches.md) remains open.

The writer traverses a temporary JSON document for each file and builds the same ZIP twice. Keep the synchronous cut, backup-first order, independent files, disk flushes, checksums and recovery path. Measure the same payload before and after, and check the first save on the game runtime separately.

## Run sheet

- [x] Exercise damaged stage files, independent archives and the JSON contract.
- [x] Reduce redundant work in the encoder and archive transaction.
- [x] Compare timings, restart both clients and verify shared item state.
- [x] Check recovery, the affected suites and the solution gates.

## Writer checks on 2026-12-31

The encoder writes indented UTF-8 directly and appends one LF. Staging and the ZIP use the same serialized manifest. A pre-restore archive still encodes its own provenance. The writer flushes after finishing the ZIP, streams each entry through SHA-256 and captures a digest of the whole verified file. The host writes and flushes a separate live candidate and compares that file with the digest before the swap.

Both variants of `LostOrAlteredStagedManifest` originally reported success because the writer rebuilt the manifest from memory. The final archive could still be sound, but the stage check missed the damage. Both now stop before publication. `SaveArchiveWriterVerificationTests` also cover a modified backup between verification and copy, overwriting either archive independently, and the exact JSON encoding including escaping, optional fields and floating point values.

For a controlled comparison, take the 12 JSON payloads of a dense movement cut (650,366 uncompressed bytes here). Parse them once into JSON elements. Measure serializing the elements and calling `WriteWorldSnapshot` on the unchanged payloads separately. Use a fresh test world, different cut times, three warm-ups and the median of 15 successive calls. Measure elapsed time and bytes allocated on the calling thread. On .NET 10 Debug the results were:

| Work | Previous time | Revised time | Previous bytes | Revised bytes |
|---|---:|---:|---:|---:|
| Encode JSON elements | 14.317 ms | 2.915 ms | 4,378,888 | 1,301,392 |
| Write transaction | 73.789 ms | 30.218 ms | 4,169,024 | 361,232 |

These are warm measurements with identical input. They exclude Unity, native fact capture and the first use of the typed game serializers.

## Two-client check on 2026-12-31

Direct IP, game 27388784, Debug Acceptance `0.1.0+b4508b1dd-dirty`, Runtime SHA-256 prefix `0C05C22E61F6EF4B`. Deployment matched 65 files. Both clients verified 381 patch targets on each launch. The isolated guest reported its expected Steam initialization failure before the cases.

Run `dense-movement` with `--owned --fresh --cold-continue`. The first attempt stopped before the save when only 52 of 57 host items had reached the guest. The previous readiness threshold was 50. The case now waits for all seeded kinds on the host and the exact host IDs and definitions on the guest. After Continue the host must have every saved item before the guest comparison. The original timeout still applies. A partial batch, a wrong definition and an unbound item are covered by `DenseMovementTests`.

The complete run passed. The first command save took 294 ms (checkpoint 2, facts 20, encode 145, write 114). The two 44,475-byte archives had identical hashes. After both processes restarted the same two players recovered all 57 items. In both runs the guest picked up a bandage, the host confirmed guest ownership and both saw the same ID released. The first save still occupied a perceptible frame (335 ms). Three fresh worlds do not establish a general speedup on other machines.

| Run | Wall / setup / case (s) | Host / guest warnings | Host / guest errors |
|---|---|---|---|
| Fresh | 57.2 / 2.8 / 53.7 | 1 / 2 | 0 / 0 |
| Continued | 73.1 / 3.3 / 69.1 | 2 / 1 | 0 / 0 |

The [movement investigation](../review/restored-world-hitches.md) records the long frames that occurred after the save.

## Recovery and multiplayer regression

The same installed build passed the nine core cases plus `save-write-interrupted` and `save-continue-reentry` in one fresh direct-IP session (317.1 s including 30.8 s shared setup). Starting supplies, crafting, bandaging, item transfer, Continue, block changes in both directions, block reconciliation, death and late join passed. The first command save took 294 ms. The following ten command and menu saves took 88–114 ms.

The interruption case changed a member item's color twice, set aside the exit backup and truncated the live file to zero bytes. The host reported the damaged file and recovery from the second command backup. The member recovered color 7 from the second save rather than 5 from the first. Across two further entries the host retained its marked bandage, the guest retained one copy of its marked item with the archived ID and the host recorded it under the correct owner. All 107 source geysers matched after reentry.

In-case warnings totaled 14 on the host and 12 on the guest, with five more outside the cases. They included disconnects during reentry and temporary differences between item objects and their records. Both reentries went from four unmatched guest objects to zero. The two expected host errors were the damaged file and backup recovery. There were no other case errors. The launcher closed its instances and verified both configuration restores.

The solution built without warnings or errors and 8,810 functional tests passed. The documentation size and source census checks caught an oversized section and a missing file count. Both were corrected and the focused checks and solution formatting passed.

## First save on a fresh host

The initial implementation prepared JSON type information once on the first new world or successful Continue. At this stage the worker used only read-only serializer options and type definitions. The host never waits for a preparation task or hands it a live character or world. Saves still capture one revision, encode it synchronously, flush and verify both archives, and publish the backup first. If preparation fails, normal serialization still runs on demand.

The contract tests use a fresh resolver to check the nested row types. A second test holds up manifest resolution while another caller encodes items with the same settings and checks the bytes against a normally initialized encoder.

On 2026-12-31 the same direct IP `dense-movement --cold-continue` setup gave these first command saves. Each row is a new world in fresh processes. The controls came from the two [terrain comparisons](../review/restored-world-hitches.md) with the previous save code.

| Host | Facts (ms) | Encode (ms) | Write (ms) | Save (ms) | Frame containing the save (ms) |
|---|---:|---:|---:|---:|---:|
| Control A | 20 | 128 | 108 | 269 | 294.1 |
| Control B | 26 | 153 | 97 | 290 | 325.7 |
| Prepared contracts | 19 | 71 | 111 | 215 | 250.1 |

The change reduced observed first-use encoding time. World contents varied between runs. The save still occupied a visible frame, and the write time did not improve. This is separate from movement while exploring a restored world.

The revised host and guest ran game 27388784 with the 65 files of Debug Acceptance All `0.1.0+c294c1197-dirty`. SHA-256 prefixes were `5C7BDFB17ABC814D` for Runtime, `D08858F5149F48D3` for GameAdapter, `D494F6F9FB8ADCAC` for the plugin and `B8E56B9ECF58D28C` for Acceptance. Both clients verified 382 patch targets on both launches. The fresh and continued cases took 62.3 and 71.9 s. The two 45,185-byte archives had identical hashes. Both clients found all 57 original items after restart. Both saw the same bandage picked up and released on each run. Neither movement sample contained an interval of 100 ms or more. In-case host/guest warnings were 1/2 and 2/1, with no errors. Both processes exited after each leg and the launcher verified both configuration restores.

A separate fresh launch of the same build ran `save-write-interrupted` and `save-continue-reentry` in 149.6 s including setup. The first command save took 207 ms (65 ms encode, 94 ms write). The next five saves took 78–90 ms. With the live file truncated and the menu backup set aside, Continue recovered the second command save's item color. Both later entries retained the marked items and matched all 107 source geysers. The two host errors were the deliberate damage and backup recovery. In-case warnings were 3/1 and 7/4, with no other errors. Both clients exited and their configurations were restored. These runs used isolated saves and IP transport.

## First use of the archive codecs

After contract preparation, the first command still took 207–215 ms on
two fresh hosts. Later commands in the same process took 78–90 ms.
Measure how much of the remaining difference comes from initializing
the character JSON and ZIP code paths on the first save. Use an empty
character and an in-memory manifest during world startup. The worker
must never take a real snapshot, access a world directory, write a save,
or delay an immediate command. Compare on a fresh process and recheck
restart and recovery. A timing improvement cannot replace those checks.

### Isolating first-use costs

The first experiment ran only character serialization and a manifest-only
ZIP round trip after preparing type information. A fresh owned IP pair
on game 27388784 ran `dense-movement --cold-continue`. The build was Debug
Acceptance All `0.1.0+22f53a0e2-dirty`. The 65 deployed files matched.
SHA-256 prefixes were `AF2C3078367B0771` for Runtime, `182953BD05AA7E47`
for GameAdapter, `0E3C0721B988C7C9` for the plugin and `EBE5C79DFDC6C4E7`
for Acceptance.

This left most first-use encoding work on the host. Encoding took 69 ms,
writing 88 ms, and the command 197 ms in a 237.4 ms frame. Both independent
archives were 43,267 bytes with identical hashes. Both clients recovered
all 57 marked items after process restart. Pickup and release retained the
same ID on both clients in each leg. In-case warnings were 1/2 then 2/1,
with zero errors. No measured movement interval reached 100 ms.

The revised worker also passes an empty checkpoint through the actual
snapshot encoder. It supplies only an empty character and run baseline
and empty collections. This exercises the generic writers used by a
mid-run cut, including the optional state and permission lists. The
compressed manifest is read back and verified in memory. No repository,
live world, player identity or disk destination enters preparation.
A failure logs a warning and leaves the synchronous save path available.
`SaveContractPreparationTests` checks the manifest and compares character
bytes before and after preparation with absent, blank and escaped names.

### Full encoder preparation on December 31

The final build used the same game version, channel, edition and revision.
All 65 files matched. The SHA-256 prefixes changed to `053C60F687749695`
for Runtime, `34B710DA60F12F20` for GameAdapter, `D717DA1B8D127C39` for the
plugin and `C1DFC37185B31B9B` for Acceptance.

Compare the first command after launching a fresh host and guest in each
case. Read the host's cut timing and the frame gap immediately following
that cut. The controls used only JSON type preparation.

| Scenario and preparation | Facts (ms) | Encode (ms) | Write (ms) | Save (ms) | Frame (ms) |
|---|---:|---:|---:|---:|---:|
| Recovery, contracts | 34 | 65 | 94 | 207 | 252.6 |
| Recovery, full encoder | 23 | 46 | 93 | 178 | 210.5 |
| Dense movement, contracts | 19 | 71 | 111 | 215 | 250.1 |
| Dense movement, full encoder | 23 | 52 | 98 | 188 | 226.5 |

The two pairs each showed 19 ms less encoding time. Worlds varied.
The size of the writing improvement differed between runs. A save still
occupied a noticeable frame. This does not resolve stalls during ordinary
movement or establish a portable timing budget.

Run `save-write-interrupted,save-continue-reentry` with a fresh owned IP
pair. Both passed in 147.6 s. The five subsequent saves took 79–101 ms.
With the live file truncated and the latest menu backup set aside, the host
recovered the second command save. Both reentries preserved the marked
items and all 90 source geysers. The host's two errors reported the
unreadable file and recovery from the intended backup. There were no other
errors. In-case warnings were 3/2 then 8/4.

On the same build, `dense-movement --cold-continue` passed in 62.7 s and
73.9 s of case time. Both processes verified 382 patch targets on each
launch. The 47,223-byte live and backup files had identical hashes. The
same pair recovered all 57 items and independently observed the same ID
through pickup and release on both legs. In-case warnings were 1/2 then
2/1. Neither leg recorded an error or a movement interval of at least
100 ms. Both tests used isolated saves and verified configuration
restoration after shutdown. Check the host cut timing and frame gap
separately from the movement samples.
