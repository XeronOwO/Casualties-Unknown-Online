# Session responsiveness

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Additional profiler findings

## Design

Keep connection attempts responsive and investigate remaining frame stalls.

Joining a direct room leaves the menu usable. Show the pending state in
the Join button, which cancels that attempt. Changing the destination,
switching transport, closing the window or starting another activity
must not leave a connection that can take over later. Returning from a
failed attempt keeps the address editable and allows an immediate retry.
Only the game thread may announce a joined room.

An open window or command console must keep input off the game beneath
it, including title buttons created while the window is already open.
Closing it must restore only controls available to the current role.
Health graphs should keep drawing through extreme signals without
changing the patient's state or silencing any exception.

See [`docs/design/cross-cutting/observability.md`](../../design/cross-cutting/observability.md).

## Run sheet

Build `3791e917d` exposed three distinct signals outside the paired liquid fill stall.

- [x] Reproduce four roughly five-second waits on direct joins to an unavailable host. Most samples were in the connection wait on the main thread. Check cancellation, timeout, retry and joining a reachable room without freezing menu input.
- [x] Measure the repeated scene-wide button search in the online input guard while a modal is open. The host dropped from roughly 143 to 55 FPS. The search accounted for 56 of 438 samples. Compare against the same scene without the modal and separate other simulation costs. Preserve input isolation.
- [x] Investigate three later guest gaps of 2.05 to 2.51 seconds without managed stacks. Check why profiling lost coverage and correlate world updates with frame times. Nearby item and terrain activity alone cannot establish a cause.

### Optional log cleanup

- [x] Review the final line break in Unity exception records. All 75 host and 19 guest Unity errors had one extra blank line after the stack. The other 11 guest errors had none. Keep every record, frame and internal line break intact and avoid adding a second terminator when the payload already supplies one.

### Additional January 1 measurements

- [x] A loader-only warning placed an 81.1 ms crafting refresh with one
  input character and 121 comparisons between search initialization and
  a 103.8 ms frame gap. Compare first and subsequent searches, with
  and without the optional search mod. Separate catalog initialization,
  matching and native recipe rendering before assigning the cost.
- [x] Compare all five host slow-frame profiles with their local
  baselines. Besides the modal capture, include world entry, normal
  simulation and console activity. Check sample coverage before drawing
  conclusions from short recordings.

- [x] Profile a two-player `/oploots @a` after surgical preparation in the
  `craft-commands` case. On the IP acceptance build with Casualties Craft
  SHA-256 prefix `279F5D3044DB`, the host stalled 2,046 ms while processing
  741 messages. CharacterData took 975 ms in total. The guest stalled
  1,128 ms with 1,033 messages, including 904 ms in KernelEnvelope.
  Only one stack sample fell inside the host capture. Measure traffic,
  dispatch work and GC separately. Check other bulk equipment grants.
- [x] After repeated joins to internal depth 2 during the fan check,
  the guest logged six consecutive index errors in native
  `ECGVisualizer.Update` over 92 ms. This followed loss of consciousness,
  healing and another rejoin. The failure stopped on its own. Check
  restored body values and the graph's pixel bounds before attributing
  the fault. Reproduce with the host still in the world and verify that
  the trace continues without exceptions. Adapter A8C9B2859DA6.
- [x] Keep manual and automatic profiles usable across native scene changes
  without walking managed threads during teardown or generation. Verify
  resource samples during the gap and stack samples after reentry.

## Profile inventory

The five frame-rate triggers on the host had the following local context.
Counts below use the main-thread samples with a managed stack. The last
column counts attempts, including those outside managed code.

| UTC | Trigger / typical FPS | Main stacks | Frame observations | Attempts |
| --- | --- | ---: | --- | ---: |
| 04:09:08 | 70 / 145 | 268 | 200 included canvas rendering | 320 |
| 04:24:20 | 55 / 143 | 438 | 56 included the background button scan, 36 included limb movement | 593 |
| 04:35:17 | 43 / 200 | 84 | 40 included canvas rendering, five included the button scan | 122 |
| 05:13:54 | 33 / 159 | 49 | 21 included canvas rendering, four included the button scan | 81 |
| 05:40:08 | 77 / 180 | 39 | Eight included drawing the console, five included the scan | 61 |

The first four guest freezes had a peak heartbeat age of 4.98 to
5.01 seconds. The connect wait was on 236 of 238 main stacks. The
last three guest freezes had five, two and eleven explicit empty main
stack markers. Sampling happened and the main thread was consuming
roughly one core. The traces cannot name a native function.

## Verification · 2027-01-02

The January 1 guest log also shows five consecutive gaps of 1.62 to
2.54 seconds. Each covered 25 fixed steps spanning 1.48 to 2.51 seconds.
Network dispatch accounted for 7.8 to 48.2 ms per gap. Nearby changes to
liquids and items give no attribution within those steps. If this recurs,
correlate the fixed-step intervals with a native CPU trace. The available
managed profiles do not establish which native work ran.

On two isolated IP clients, a silent handshake returned control in
40 to 67 ms. Cancel worked after 124 ms. Leaving a second attempt
pending produced the expected failure after 5.11 seconds. Both clients
joined on retry. A worker now owns dialing and negotiation. Changing
the destination or leaving the join screen discards that socket.
Only the game thread can accept the current attempt.

The full scene scan cost 2.21 ms per pass in a running world. The input
guard now captures once on open and checks newly created native buttons
at input time. A late title button was blocked under the modal and
enabled on close. The guest's tutorial restriction remained in force.
The host profiles above also include rendering and simulation costs.
Removing the scan does not establish an equivalent frame rate gain.

An isolated ECG draw reproduced the native index exception with values
outside the texture range. The waveform itself reached 1.000233 before
random variation. Values of 1.09, -1.10 and 0.15 now draw on rows 31, 0
and 18 of a 32-pixel graph without an exception. The signal and patient
state were unchanged. The host stayed in the world. This reproduces
the failing draw path independently of the earlier sequence of rejoins.
The file logger now adds a terminator only when the record lacks one.
Regression tests retain internal blank lines and all stack frames.

### Crafting and equipment

The full-mod IP pair used Release build `0.1.0+83eadcc44afe85cfc4c16ed97129f004f44f18be-dirty`.
With Adapter `8033EB37EF16`, Runtime `72BC4EFA74F5` and Pinyin Core
`C16FC0C579EF` both clients verified 68 files and installed 404 patch
targets. Run `craft-commands` on a fresh pair for the same inventory.

- With 277 visible English recipes, switching between `j` and `jj` took
  113 to 144 ms even with pinyin disabled. The native availability sort
  checked every recipe before filtering. Filtering names first reduced
  the same edits to 4.5 to 21.7 ms across eight trials with the extension
  toggled both ways. Clearing the field still took 139 to 146 ms.
- The first isolated reading-table load took 120.3 ms. On the next build
  `craft-search-cost` found 26,585 entries already loaded before the first
  search. Looking up the count took 0.15 ms and matching English names
  took 0.56 ms. On the guest, switch the native locale to Chinese and use
  `pinyin-crafting-refresh`. The independent matcher predicted 72 matches
  for `j` and three literal matches. The panel returned exactly those
  counts with the extension on and off. Extending to `jj` returned two.
  Reused buttons selected the corresponding recipe. Restore the locale.
- The original grant reproduced 1.89 seconds for 740 messages and six
  collections on the host, 1.24 seconds for 1,034 messages and four
  collections on the guest. A fresh 60-round belt now registers in one
  commit instead of 61. Two paired grants verified 20 new containers and
  354 direct children, matching IDs, custody and local objects on both
  sides, with no refused container edit. The first run had 330 messages
  on each side. Host dispatch took 668 ms with one collection and guest
  dispatch took 830 ms with two. A second run left an 862 ms host gap
  and an 810 ms guest gap. These operations still cause a visible hitch.

### Recording across scene transitions

An additional manual profile during a fresh run exposed a process crash.
The guest's Unity crash stack reached `Thread.Mono_GetStackTraces` from
`PlayProfiler.Record` during world generation. Earlier complete packets
remained readable. Finish any running walk before a load, retain counters
and mark the gap, then resume stack collection in the same file after a
stable menu or world frame. Apply this to manual and automatic recordings.

With Adapter `7F0BD8C480EE` and Runtime `88C7C8C56530`, manual recording
from the title through generation retained 311 host and 300 guest heartbeat
readings during the pause. No stack packet fell in either pause. Both
traces resumed normally. The grant stacks included repeated scene-wide
searches from `StandingItemMaterializer.Ensure` for newly carried objects.
Lookup now shares candidates within one synchronous batch. It rechecks
identity and excludes display proxies. The snapshot plan indexes each
payload once. The 60-round test counted 61 snapshot walks before and
one afterwards.

With Adapter `A39D0920D171` and the same Runtime, both sides passed
`craft-commands` from the menu and again after leaving a live world.
To repeat the latter, start manual recording on each client before
`--fresh --serial-setup`, then stop and save on both. The two transitions
retained 223 host and 228 guest resource readings with no stack packets
while paused. Both resumed after each transition and saved a readable
trace. No non-Steam errors or refused container edits appeared. The check covers the observed generation crash path. A native failure
under different runtime conditions remains possible.

| Grant after preparation | Gap in ms | Messages | Dispatch in ms | Collections |
| --- | ---: | ---: | ---: | ---: |
| Host | 470.9 | 330 | 281.0 | 1 |
| Guest | 483.6 | 293 | 320.8 | 2 |
| Host with manual profiling | 438.2 | 330 | 278.4 | 2 |
| Guest with manual profiling | 435.6 | 292 | 301.9 | 2 |

The host still constructs a full loadout and both clients still process
hundreds of events in a frame. Timings describe this scene and loadout.
The profiles do not show a general frame-time guarantee. The same
assembly path covers command dispatch, local console handlers and mod
messages. Casualties Craft is the only bundled mod that fills containers
through native item loads. Existing transfers, edited gear and rejected
IDs retain their individual checks.

### Final checks

The final adapter classifies a completed move before considering any
batching. Only fresh placements can be deferred. On the same working
revision, both clients verified Adapter `0A6411893FA3`, Runtime
`F5802671CEDE` and Acceptance `F6FD81B84E73`. The 68-file install
passed `craft-commands` and `remote-container-transfer`. Each side
transferred into the other player's empty, nearly full and full
container. Both saw the same accepted contents and no refused
loadout edits. Grant gaps measured 433 ms on the host and 607 ms
on the guest, with 330 and 340 messages respectively.

Deploy the Casualties Craft edition for the comparison without the
pinyin assemblies. Both sides verified 61 files and passed the same
grant. The guest saw 277 recipes, then eight, zero, eight and zero
as the query alternated between `j` and `jj`. Edits took 15.2, 4.4,
8.3 and 4.5 ms respectively. The selected recipe matched the clicked
row each time. Clearing the filter took 127.4 ms. In the same world
the host's `frame-clock` measured 23.9 FPS with the online window
closed, 21.4 open and 24.2 closed again. Each interval covered at
least three seconds at normal game speed. These short local samples
include rendering and ongoing simulation.

The solution built without warnings. All 9,100 functional and 1,010
normative tests passed, and the solution format check was clean.
