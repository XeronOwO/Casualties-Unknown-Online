# Encounter audio

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Cases 39, 41, 49

## Design

A hit beside a listener should sound local and fade with distance. A
distant teammate should hear neither a close hit nor a repeated echo.
Joining a fight should give a new listener the music that fits the
current encounter. Check the initiator, a nearby teammate, someone
out of range, and a listener who leaves and comes back. A finished
fight must not restart on entry. During the laboratory escape both
players should hear each change at the point the native story makes
it, even if they arrive in the area at different times.

See [`docs/design/mechanics/enemy-combat.md`](../../design/mechanics/enemy-combat.md).

## Run sheet

- [x] **39** — Check long-range melee impacts when a distant host hits an elder creature. Compare near and far listeners and other attacks for spatial falloff.

- [x] **41** — Trace the crystal creature fight from a guest initiating combat through another participant arriving. Audit all encounter music triggers, listener eligibility, transitions and stops across peers.

- [x] **49** — Establish the native scientist music trigger at attack, death or entry to the ventilation area. A cue was heard only near the vents. Verify correct timing on both clients without imposing a guessed trigger.

## Findings

- The retail attack plays a personal two-dimensional confirmation in
  addition to a spatial swing and a separate impact. The previous capture
  called the confirmation a swing. A failing classification test and a
  two-client attack confirmed it reached someone 160 units away at full
  volume. The elder's physical hit and the swing both had spatial blend 1.
- The guest skips crystal AI, including the local threat refresh. At 13.61
  units the guest's timer had expired and its track was stopped. At 4.15
  units the host selected theme 18, but with 166 active sources for 64
  real voices Unity virtualized even that full-volume track. Raising its
  mixing priority alone brought it back into the mix.
- The native scientist hit enters `BeginEscapeSequence` and starts two
  looping layers immediately. The alarm and vent sequence are later.
  The original dual-client case passed in a quiet lab. Adding 70 silent
  test sources at priority 96 to the running lab forced both priority-128
  escape sources out of the 64-voice mix despite an active fade at 0.6975.
  This reproduces a possible loss, not the original session's exact mix.
  Both baselines ran retail 27388784 with Release acceptance plugin
  545E64A1AC06, adapter 4943D9BA4936 and runtime 8E47E0F2165A.

## Verification

The fixed two-client Release acceptance builds were based on d57f9fc65.
Both isolated Direct IP installs matched plugin 86A97E610B25, adapter
66A40E44C7AB and runtime B65056681411 (SHA-256 prefixes, 400 patches).

- **39.** Stage an elder, watch new one-shot sources and use the native
  melee attack. Repeat in both directions. At close range only the attacker
  received one confirmation. Both had one swing and one physical impact.
  At 48 units the remote swing gain was 0.50 and the impact at 44 units
  was 0.62. At 160 units neither remote source was created, whichever
  player swung. Health still fell by 29 per hit. A nearby exertion was
  spatial for the teammate and stayed personal on the acting side.
  Thrown swings share that distance policy. Gunfire, recoil, turret cues
  and blasts retain their own handling.
- **41.** `enemy-opening` checked both active theme-18 voices on the
  bound crystal before the next scene. With a fixed crystal, the guest
  at 11.7 units reached volume 1 while the host at 331 units faded to 0.
  Joining at 5.6 units restored the host cue. Both faded out on leaving,
  resumed on return and stopped after destruction. At 3,690 health only
  the nearby elder listener switched to theme 15. The other picked it up
  on approach. Splitting the party between an open drone and a crystal
  produced 19 and 18 independently. All four ascent layers on each peer
  entered the mix with 77 and 78 active sources respectively.
- The trigger audit covered pursuit, bite, local hits, elder stages and
  defeat, crystals, laser drones, hostile traders, guard attacks and lab
  turret sight. Spider chase uses listener sight, bite uses local contact,
  and the trader's eight-unit attack, guards and lab turret still run the
  local native tests. The hallucination, tutorial, cutscene and critical
  body cues stay local. These paths were reviewed in source. The live
  observations above specify which were exercised.
- **49.** `last-layer-gate` followed a guest's hit on the researcher.
  At the first dark alarm both peers had the two native escape sources
  in the real mix at priority 32, one at 0.6975 and the other at 0. The
  surgery and vent sequence still advanced. Under the same 70-source
  load the host's active escape layer and the member's subsequent track
  both retained real voices. All runs muted final output. These checks
  establish mixer state and timing, not subjective listening quality.
- Release build, 494 focused tests, 1,010 normative checks and format
  passed. The functional assembly ran from a separate build directory
  because the previous test DLL and its reference copy could not be
  replaced. MSBuild warned about cleaning the old reference copy.

The subsequent full functional suite exposed a catalog omission that
the focused run missed. The three installed music hooks for track
initialization, ascent and escape now belong to the required session
capability. All patch ownership and contract coverage checks passed
in the 9,070-test run. This changed capability accounting only.
