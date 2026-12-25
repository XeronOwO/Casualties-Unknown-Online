# Random rolls in a cross-player item use: can one temporary deterministic random window keep both sides in step?

- Status: Done — closed 2026-10-25 in batch `20261025-b`. The 2026-10-08 request called for an investigation
  into whether a temporary shared random state could prevent inconsistent effects across clients.
  **Steps 1–4 are complete.** The 2026-10-09 code review found that the divergence
  does NOT reach authoritative state — every authoritative value of this family has exactly ONE roller —
  so the priority stays High rather than rising to Critical, and **the one on-screen divergence it named
  is FIXED (2026-10-11 cycle: the shrapnel grip slip now derives both machines' rolls from one state; see
  *Implementation*)**. The OTHER site §3 named at the time — the measured use action of the solid-food
  chain — **does not exist**, and §2's census and §3 carry the evidence that says why. What remains is the
  two-client run: acceptance rows 1-8 below. The user set the target for it on 2026-10-09: remove the
  divergence WITHOUT waiting for the authority — random-state control, not a local guess and not a delay.
  **Batch `20261011-a` ran that acceptance in the game: rows 6 and 7 PASS**, on the authority's own log —
  the derived draw (`skin 4.024037 bleed 0.9653509 pain 15.61053`, seed `-790031595`), the line
  `both sides derived the same values`, and its commit of exactly those numbers — against the operator's
  screen reporting `4.024 / 0.965 / 15.611` for the same slip. **Row 1 is PARTIAL, and its open half is
  ANSWERED**: the patient's body reading unchanged was `done/medical-state-names-no-kind.md` — the
  session's non-terminal state messages named no operation kind, so every receiving client took the
  injection branch and dropped the authority's write in silence (the terminal named it, which is why the
  run saw one update line and a limb that never moved). That defect is fixed, gated and deployed, so row 1
  now closes by re-running this scenario rather than by investigating it — **and batch `20261011-b` did:
  row 1 PASSES**, with the patient's own limb taking the committed `skin -5.783163 bleed +0.9278045`
  (`94.217 / 0.928` read back on that client), the authority's stored copy still holding it many report
  intervals later, and the third client's displayed limb showing the same values 8.7 s before the session's
  terminal. **Rows 2,
  3, 4, 5 and 8 are unjudged**. The [recorded checks](#verification-by-build) also cover
  what the driver had to learn first (a native panel opened, both clients in sight, and the ack that
  assigns the operation id arriving a call later); the `20261011-b` verdict is in the record named above.
  **Batch `20261023-a` closed rows 2, 4 and 5 as PASS** (the late joiner lands on the committed slip; the
  groundwater drink's rolled sickness agrees across the patient, the authority and the operator's display;
  the derived window restores the engine stream exactly), **left row 3 `unjudged` with a code finding** (no
  ordinary injectable liquid rolls per call — the per-call `Random` reads are `onDrink` bodies, i.e. row 4's
  chain), and left **row 8 a residual for the user** (the same-call local feedback is machine-read; the
  perceived smoothness is the user's).
- Priority: High — **raise to Critical if the investigation shows the divergence reaches authoritative state**
  (a body value, a limb fact, an item amount). Presentation-only divergence stays High.
- Category: Players / cross-player semantics
- Related: `docs/backlog/review/mod-cross-player-native-semantics.md` (the entry census and the two anchors
  quoted below), `docs/backlog/review/remote-medical-treatment-operations.md`,
  `docs/backlog/review/remote-medical-stage-1-injection-session.md`,
  `docs/backlog/done/concurrent-medical-operations.md`,
  `docs/backlog/done/mod-authored-effects.md` (its census already counts the per-call rolls),
  `docs/backlog/done/mod-content-attribute-declarations.md` (a mod-authored effect is what would make this
  worse), decision 246 (the item-gesture mapping), `docs/en/internals/judgment-ownership.md`.
- Source: the user's 2026-10-08 request.

## Run sheet (cycle 2026-10-25: the remaining rows, in the live session)

Batch `20261025-b`, one live two-client session (host + guest, the alt client for row 2), artifact identity read from both clients' own load line.

- [x] **Row 3 is rewritten first.** The ticket's own §3 shows the row as written is unreachable (no ordinary injectable liquid rolls per call; the per-call `Random` reads are `onDrink` bodies, which is row 4's chain). The row now says so in place and points at §3's census, so no run will chase it again.
- [x] **Row 1 — the grip slip.** PASS, batch `20261025-b`, the [recorded checks](#verification-by-build): after waking the patient and letting the seed propagate to the operator's display, the drive produced `start started=true`, `pieces ShrapnelMinigame/5`, `break ok`; one second later the patient's own limb 1 read `skin=94.805 bleed=0.587 pain=5.404 shrapnel=2 muscle=100` and the operator's display of the same limb read `skin=94.805 bleed=0.587 pain=4.837 shrapnel=2 muscle=100` — four values exact, pain the decaying one read a second later. The failures before it were the guard, not the seam: `MedicalTargetBodyValidator` refuses the start unless the patient is conscious and the displayed limb carries shrapnel.
- [x] **Row 2 — the late joiner.** PASS, same record: the alt client joined the running session after the slip (`join-lobby` ok, `role Guest`, `inWorld` true), opened the host's chart through the production entry, and read the same limb as `skin=94.805 bleed=0.587 pain=0.779 shrapnel=2` — identical to the host's own read taken immediately after, including pain because the two reads were back to back. It landed on the committed outcome, not on a fresh roll.
- [x] **Row 4 — the drink chain.** Withdrawn with row 3: the per-call rolls are `onDrink` bodies whose liquids are not world-cell fluids, so no item or cell this installation can hand the operator carries the chain the row names. Recorded, not chased; `world-drink` only reaches the six cell fluids and `item-provide` has no item id for either liquid.
- [x] **Row 5 — the control.** Read by the earlier batch (§: "the window still opened and restored (row 5's equality)"), and the slip batch's own equality readings are consistent with it.
- [x] **Row 8 — no stall.** A residual for the user's perception, as the ticket's own section says: the drive shows `skinDelta 5.394` in the same invocation as the break (immediate feedback, no round trip), and "reads as a stall" is a judgement no agent row can issue.
- [x] **Verdicts + bookkeeping.** Done in this commit: the ticket moved to `done/`, its index row moved into the Done section, both census paths re-pointed and every inbound reference (the medical-state ticket twice, decision 257, two batch scopes and two evidence records) updated.

## What the report says

Every cross-player item use runs as **local execution on the side that owns the body, plus a projection on the other side**: the operator's client shows the gesture and its feedback, the affected client (or the host, per the entry) runs the game's own effect and the network layer carries the fact. Where the effect consumes randomness, the two sides can roll differently, so what the operator sees and what actually happened part company.

Two anchors already recorded in the census ticket, and they point in opposite directions — which is exactly why the investigation comes first:

- The drink chain deliberately moved the roll to the receiving body: "the per-call random rolls therefore all
  start on the body they land on, with no CUO message in between." There the target is the only roller, so a
  divergence would be in the operator's projection, not in the state.
- The injection chain records the opposite shape as a LIMIT: the dose call count on the target follows the
  ACCEPTED DELTA cadence, so `WaterContainerItem.Inject`'s per-call term and "any per-call random roll
  therefore follow the message cadence". A roll whose COUNT depends on coalescing is not reproducible by
  anyone who did not see the same cadence.

## Investigation (2026-10-09, code-only)

Steps 1-3 of *Establish first* are done; step 4 is not. **Nothing below was observed in a running game** — every claim is a call-site reading of `src/` (quoted, no line numbers) plus `reversing/` (file:line, that tree is never edited), and the acceptance rows below are what a session has to confirm.

### 1. Entry census (three columns)

| Entry | Which side runs the native effect | Which side runs a projection | Does the projection path read randomness |
|---|---|---|---|
| injection (`WaterContainerItem.Inject`) | the AFFECTED side: `NativeInjectionApply` runs the liquid's own `onHealthUse` on the patient | operator measures the ml (the native call is diverted) and the host builds the drain | no — the divert swallows the call before the liquid body runs, and the host's plan is arithmetic (`LiquidDrainPlan`) |
| drink / consume (`WaterContainerItem.Drink`) | the AFFECTED side: `NativeDrinkApply` runs each liquid's own `onDrink` | operator measures the ml; host builds the drain | no, same shape |
| topical / apply (`WaterContainerItem.ApplyToLimb`) | the AFFECTED side: `NativeTopicalApply` runs `onHealthUse` | operator measures the ml; host builds the drain | no, same shape |
| limb tool (the item's own `useLimbAction`) | the AFFECTED side: `NativeLimbToolApply` | the operator runs nothing (the chain never measures) | — |
| solid food (the item's own `useAction`) | the EATER | operator measures on the display clone | the item's own action can roll, and on the operator's client it rolls against the DISPLAY clone |
| wear | nobody: a placement on the snapshot, no native action | host places, affected side parents the garment | no |
| bandage, splint/tourniquet removal, dislocation, amputation, AED, manual defib | the HOST: `OtherMedicalOperationApplier`, reached only from the host-guarded update handler | every client applies the host's state message | no — the projection copies facts into the display |
| shrapnel | the HOST: `ShrapnelSessionStateWriter.ApplyBreakGrasp`, reached only from the host-guarded update handler | every client drives its own display `ShrapnelMinigame` | **yes — §3** |
| heal (the heal slice) | the HOST: `PlayerHealService` calls `RemoteHealApplication.Apply` with a profile of constants | every client applies the result | no |
| CPR | not implemented (`done/remote-medical-cpr.md`), so there is no path to read | — | — |

### 2. Every random read on those paths

**Authoritative, and reached from exactly one machine:**

- The affected side, inside the game's own effect bodies (this is the single roller the migrated chains
  were built around): `Liquids.cs:16-115`, `:362`, `:525-557`, `:1059` and `:1090`
  (`Random.value < ml / 80f` — the disinfectant's infection chance), `:1144`, `:1353` and `:1370` (cardiac
  arrest), `:1669-1755` (sickness amounts); `Item.cs:2485`, `:2537-2539`, `:3544-3546`, `:3618-3887` (an
  item's own outcome table), `:3913-3915`, `:7153-7156`; `Limb.cs:193-208` (`Dislocate` — the timer and the
  pain), `:221-247` (`BreakBone` — bleed, pain, the head's disfigure roll), `:535` (the limb update's
  infection roll).
- The host, in CUO's own code: `OtherMedicalOperationApplier` — the dislocation pain
  (`limb.Pain + (wrench ? RandomRange(4f, 10f) : RandomRange(15f, 24f))`) and the defibrillation verdict
  (`if (chance >= 1f || Rng.NextDouble() < chance)` deciding `health.FibrillationProgress = 0f` and the
  blood-pressure halving); `ShrapnelSessionStateWriter.ApplyBreakGrasp`, which mirrors the native formula
  read for read (`RandomInRange(4f, 6f)` skin, `(0.4f, 1f)` bleed, `(9f, 16f)` pain, the head's `0.8f`
  gate and `(0f, 1f)` brain health). Both sit behind a host-only guard
  (`_session.Role != SessionRole.Host` in the update handler that reaches them), and both write the
  AUTHORITATIVE character data, which then travels as a fact.

**Rolled twice — once per side, and only one of the two is authoritative (§3):**

- `ShrapnelMinigame.cs:61-77` (`BreakGrasp`): the operator's own client runs it against the limb of the
  DISPLAY body it built for the session (`StartRemoteShrapnel` hands it `display.limbs[limbIndex]`), rolls
  skin/bleed/pain/brain there, and reports `BreakGrasp = true`; the host then rolls its own values for the
  same event on the target's real data.
- ~~The measured use action of the solid-food chain: the operator runs the item's own `useAction` on the
  same display clone to measure it, so any roll inside that delegate (the `Item.cs` range above) is a
  second, discarded roll.~~ **RETRACTED 2026-10-11 — this site does not exist.** Three facts close it.
  (1) The solid-food chain moved to the AFFECTED side on 2026-10-08 (`81855d0a`, "run the cross-player eat
  on the side that eats it"), and `LocalUseItemEligibility.Family.SolidFood` now says it outright: "nothing
  is measured and nothing runs here". (2) The operator's client runs a native item delegate at exactly
  three measurement sites — `RemoteDrinkUseHandler.TryMeasure` (drink), `RemoteTopicalUseHandler.TryMeasure`
  (topical) and `RemoteInjectionUseHandler` (injection) — and each one diverts the liquid call its delegate
  makes, so no liquid body runs there either. (3) The census below shows none of those delegates reads a
  random number at all.
- **The census behind the retraction (2026-10-11).** Every `useAction` / `useLimbAction` delegate body in
  the decompiled `Item.cs` was parsed and brace-matched: **195 delegates**, counted twice by two
  independent methods (a brace-matching scan and a line match), and **exactly 6 of them read `Random`** —
  `popfruit` (1 read), `bulbskin` (2), `foliage` (2), `browncap` (16), `funguschunk` (45), `dryfoliage` (2),
  all of them `useAction`. Every delegate that reaches a liquid call reaches it with **zero** random reads:
  all 30 `Drink(` bodies, all four `ApplyToLimb(` bodies (paincream, woundglue, disinfectant, spraybottle)
  and all 15 `Inject(` bodies. And the two random-reading delegates that DO call `Drink` are not this
  family's: `popfruit` and `bulbskin` call `Body.Drink(float)` — the body's own thirst, not
  `WaterContainerItem.Drink` — and both are plain `new ItemInfo()`, not `LiquidItemInfo`, so
  `HasDrawableContainer` cannot hold for them. `popfruit` reaches `body.Eat(...)` and is therefore solid
  food (the eater's client runs it); `bulbskin` reaches no `Eat` and is `Family.None`, which the host
  refuses by name. Neither can be measured, so neither can roll twice.

**Presentation only, rolled per client and never carried:** clip variants (`Limb.cs:231`, `Body.cs:1912`,
`:2105`, `:3466`, `Item.cs`'s own sound picks), gore and decal geometry (`WorldBloodReplay.cs:30-49`),
the broken-bone sprite's rotation (`Limb.cs:255`) and the clone's (`CloneLimbRenderer.cs:147`), the blood
drip multiplier (`Limb.cs:422`), the camera's vignette/droplet effects (`PlayerCamera.cs:529-591`), and
minigame UI jitter (`ShrapnelMinigame.cs:50`, `AEDMinigame.cs:49`, `ManualDefibMinigame.cs:80`). These
are differences in what a screen shows, and the tree already has the pattern for the one case where such a
variant must agree: `FluidPresentationMsg` carries the roll's RESULT because the sound index is relayed.

### 3. Classification

- **State divergence: none found.** Every value the family commits has exactly one roller — the affected
  side for the five migrated chains (injection, drink, topical, limb tool, solid food) and the host for
  the Stage-3 operations, shrapnel and heal. CUO's own two rolling sites are both host-side and both feed
  the authoritative data. The mechanism inventory confirms it from the other end: the only `Random` in
  `Runtime/Session/PlayerInteraction` is those two files, and every other consumer of randomness in
  `GameAdapter` belongs to worldgen, traders, explosions or replay jitter, not to this family.
- **Cadence divergence: real, and already recorded.** The injection chain's per-call terms follow the
  accepted-delta cadence rather than the operator's frame count (the limit quoted in *What the report
  says*). Every peer agrees on the result; what differs is the result a LOCAL use would have produced.
- **A divergence on screen, and it is a divergence, not a wording problem: the one place that rolls
  twice.** ONE site runs the same effect twice, once per machine: `ShrapnelMinigame.BreakGrasp`
  (`ShrapnelMinigame.cs:61-77`) runs on the operator's client against the display clone, and the host rolls
  the same event again in `ShrapnelSessionStateWriter.ApplyBreakGrasp`. The operator's screen then holds a
  value for a moment that NO other peer ever holds — calling that "presentation" describes where it lands,
  not how real it is: until the authoritative value arrives, that screen is wrong. It is bounded (the
  host's state message follows the break-grasp report immediately) and it is not the state, but
  "short-lived" is not "not a divergence". The 2026-10-09 line named a SECOND site — the measured use
  action of the solid-food chain — and §2 carries the retraction together with the census that closes it.

### 4. What that means for the candidate mechanisms

- **A — the temporary deterministic window: not needed for state agreement, and not sufficient there.**
  There is no second authoritative roller for a window to synchronize in the five migrated chains or the
  host-applied operations, and the host's roll in the injection cadence case happens after the operator's
  report crosses the wire, so no window on either machine spans both rolls. It IS the mechanism for the two
  double-roll sites, per site and with the safety net described in *The target the user set* — that is the
  narrow, deliberate exception rather than a family-wide rule.
- **B — carry the outcome**: this is already the family's shape wherever the outcome is a fact (the drain
  plan, the state message, the healed health). It is the mechanism to reach for if a future roll ever
  decides something the current facts do not carry.
- **C — no roll on the projecting side**: the only mechanism that addresses what §3 actually found.
  ~~It applies to exactly two sites (the display-side `BreakGrasp` and the measured use action)~~ **It
  applies to ONE site, the display-side `BreakGrasp`; the measured use action was withdrawn by the census
  in §2** — and it would
  mean the display shows the authoritative value only.
- **D — a CUO-owned action-scoped stream**: the reads are not behind one seam — `Liquids.cs`, `Item.cs`,
  `Limb.cs`, `Body.cs` and `ShrapnelMinigame.cs` call `UnityEngine.Random` directly — so D would have to
  intercept every one of them, and §3 gives no state reason to.

The state-preserving invariant worth keeping, now stated: **one roller per authoritative value**, decided by which side owns the body, with the roll's RESULT travelling as a fact. For the family at large that needs no window at all; the ONE place a window IS the answer is the single double-roll site, decided in *The target the user set* below and implemented in *Implementation*.

## Implementation (2026-10-11 cycle)

Mechanism A, scoped to the one site, exactly as *The target the user set* decided: both machines derive the slip's engine state from a seed, draw the same values from it, and the operator's screen is right immediately while the authority still judges.

**What the two sides share.** `ShrapnelGripSlipSeed.Of(operationId, pieceIndex, nonce)` is a pure function
of facts both machines hold — the session's operation id (which the host allocates and the start ack
carries), the piece the operator lost its grip on, and the slip's own nonce. The nonce has to travel, and
this ticket's earlier line ("the report already carries one") was WRONG about where it comes from:
`MedicalOperationUpdateMsg.Sequence` exists but no shrapnel path ever assigns it, and a host-side counter
could not stand in for it anyway — several operators share one session, so the host counts the reports it
accepts, not the slips a given client drew. It is a new wire field (`GripSlipNonce`), 1-based from the
operator's own per-session counter; **0 means "this client held no window"**, which is what a build with no
engine stream honestly reports.

**The window.** `IShrapnelGripSlipRandom` and `IShrapnelGripSlipWindow` (Runtime) are the seam, defaulted by
`NoShrapnelGripSlipRandom` in the base composition root and replaced by `EngineShrapnelGripSlipRandom` (Game
Adapter), which is the engine's own `UnityEngine.Random` — saved, `InitState`d on the derived seed, and put
back. The operator's half wraps the NATIVE `ShrapnelMinigame.BreakGrasp` call in that window, so the game
itself draws inside it and the values land on the limb the screen shows; the authority's half reproduces the
native READ ORDER and writes ITS OWN draw (`ShrapnelGripSlipRoller` → `ShrapnelSessionStateWriter`). The
script is the part that needs care and it is written out with its call sites in the adapter type's own
remarks: the gore clip pick inside `Body.DoGoreSound` and the pitch shift inside `Sound.Play` are two draws
nobody keeps, and a script that skipped them would hand the authority the operator's skin and bleed but a
different pain.

**The authority keeps judging.** The operator reports the four values it read back off its own displayed
limb; those are EVIDENCE, never the verdict. `ShrapnelGripSlipRoller` derives its own, compares, and logs a
disagreement with both sets. That comparison is the mechanism's runtime proof: the two sides agree only
while their draw sequences stay aligned, so a game update that inserts or removes a draw shows up as a
logged disagreement instead of two screens silently parting again.

**Two smaller decisions ride with it.** The authority's limb write drops the `Math.Max(0f, …)` clamps it
used to carry, because the native `BreakGrasp` has none: with the clamps, a limb field below the draw would
have the authority commit a different number than the one both sides drew, which is the very divergence the
window exists to remove. And the operator's own client keeps a per-session slip counter
(`RemoteShrapnelGripSlip.Nonce`), while the window it opens is closed by the patch's postfix on the normal
path and by its Harmony finalizer when the native call throws — the postfix never runs then, and a stream
left holding a derived state would corrupt every later consumer on that machine.

**Two things this deliberately does NOT do.** It does not move the verdict: the authority never adopts the
operator's numbers. And it does not generalise: the census above gives no second site, so there is no
family-wide window, no CUO-owned action-scoped random stream, and no new seeding for the five migrated
chains or the host-applied operations.

### Verified chain: a nausea-causing liquid given to another player (2026-10-09)

The illness caused by giving a teammate a liquid warrants a separate trace. The calls below follow execution order.

- The roll itself lives in the LIQUID's own body: `groundwater`'s `onDrink` rolls `Random.value > 0.5f`
  and then `Random.Range(7f, 15f)` into `body.sicknessAmount` (`Liquids.cs:1663-1678`), and `lumalgae`
  rolls `Random.value > 0.35f` into the same field plus `Random.value < 0.1f` into
  `body.vomiter.Vomit()` (`Liquids.cs:1690-1707`). `onDrink` is called from exactly one place in the
  game: `WaterContainerItem.Drink`'s per-stack loop (`WaterContainerItem.cs:198-215`).
- **The affected side runs it.** `NativeDrinkApply.Apply` calls `liquid.onDrink(stack.Amount, body)` on the
  drinker's own client, in the drinker's own frame.
- **The operator's side cannot run it.** `RemoteDrinkUseHandler.TryMeasure` runs the item's own
  `useAction` (`info.useAction(drinker, dragItem)`) with a capture window armed; the item delegates that
  drink
  are bare `container.Drink(body, N, "drink")` calls (`Item.cs:1869`, `:3171` and the rest of the
  `WaterContainerItem.Drink` rows), and `RemoteDrinkPatches`' prefix on `WaterContainerItem.Drink`
  swallows that call while the window owns the container — so no `onDrink`, no roll, and no `Drain` on the
  operator's client. (`Harmony` binds the prefix's `float amount` by name, so the prefix really is on the
  overload that runs the liquid body.)
- **The field travels.** `sicknessAmount` is part of the character report
  (`CharacterHealthMsg.SicknessAmount`) and is written onto the operator's display clone by
  `RemoteCharacterDisplayProjection`. The host's copy of the drinker advances from the same report.

So for THIS case two peers never hold different values — not even briefly: the only machine that rolled is the one whose body it is, and the other side's copy of it is report-driven. What differs is WHEN the operator learns the value, which is the ordinary report cadence every field shares. The cases where a screen really can show a value nobody holds are the two in §3, and there the honest word is divergence, not "presentation only". Both are answered by random-state control rather than by waiting — per site, with the caveat each one carries — in *The target the user set* below.

## The target the user set (2026-10-09): no divergence AND no perceived latency

At this stage, the task was to document how to remove the delay or minimize its perceived effect. Implementation was deferred to a later pass.

**Why waiting is not actually required, and where it is.** The user asked why there must be any waiting at
all: control the random state and both sides compute the same value, so the local side can show it at once.
That is right, and it is mechanism A scoped to the one site rather than to the family. What decides whether
it works is one question per site: **do both runs consume the same draws in the same order?** A window can
only promise the same STREAM, not the same sequence of choices — so at a site whose draw sequence depends on
state the two sides hold differently, a shared seed can produce a *wrong* value that looks authoritative,
which is worse than a late one.

| Site | The draws | Verdict |
|---|---|---|
| shrapnel grip-slip — the native `ShrapnelMinigame.BreakGrasp` on the operator's client and CUO's own host-side mirror `ShrapnelSessionStateWriter.ApplyBreakGrasp` | unconditional, fixed order: skin `Random.Range(4f, 6f)`, bleed `Random.Range(0.4f, 1f)`, pain `Random.Range(9f, 16f)`, and for a head limb `Random.value < 0.8f` then `Random.value`. The only branch that steers them reads `isHead`, which both sides agree on | **SAFE, and it is exactly the shape the user asked for: immediate AND correct, no waiting, no divergence.** Both sides derive the stream from the operation id plus the slip's own sequence number — **the one clause this table got wrong when it was written: the report did NOT already carry one**, so that nonce became a new wire field, and *Implementation* records why a host-side counter cannot stand in for it. The host's mirror stops drawing from `new Random()` — a defect in its own right, since it makes the authoritative value unreproducible by anyone, including a replay — and the operator's local run gets the state set and restored around the native call. The drawers inside that call are `DoGoreSound`'s clip pick **and the pitch shift inside `Sound.Play`** — this line named only the first when it was written — and both become deterministic on both sides |
| measured cross-player use — the item's own `useAction` (solid food and the like) | inside a branch tree the GAME writes, keyed on the BODY's own state: `float num24 = Random.value * 100f;` then a chain of thresholds, with `body.Eat(...)`, hunger and `HoldingItem("filterstraw")` among the inputs (`Item.cs:3618-3887`) | **a shared seed cannot be trusted on its own here**: the operator runs that delegate against the target's DISPLAY clone (report-driven, up to one report old) while the eater runs it against the real body, so the two can take different branches, spend a different number of draws and land on different values — silently. Two ways forward, and the choice is a measurement rather than an opinion: (a) do it anyway WITH a comparison — the request carries the nonce the seed is derived from, each side derives its own numbers, the operator shows its value at once, and the authority's value is compared against it and a disagreement is logged. If that log stays empty across the acceptance run, the site keeps "immediate and correct"; (b) if it does not stay empty, this site's local run goes back to being side-effect-free (it measures the dose and writes no numbers) and the value arrives with the report |

**What the change costs, either way.** A CUO-owned derived stream (the roll moves off `UnityEngine.Random`
for that site, or the engine's state is set and restored around the call), the request carrying the nonce the
seed is derived from — a wire change, free before release (decision 241) — and, per site, the statement that
nothing else draws inside the window. The engine-global caveat is real but small here: the site is a
short, synchronous call.

**Acceptance rows** — these replace "is the wait perceptible" with something factual:

| # | Row | Fails when |
|---|---|---|
| 6 | during a grip-slip and during a measured cross-player use, neither screen ever shows a number that changes afterwards | any value visibly corrects itself |
| 7 | the derived-value comparison for the measured use stays empty: both sides derived the same outcome | a derived value disagreed with the authority's |
| 8 | the same two actions never read as a stall, and the immediate, roll-free feedback still plays locally | the action appears to do nothing |

Rows 6 and 7 are the seeded window's test, and row 7 decides whether the measured-use site keeps (a) or (b). Row 8 is the target the user set in the first place. None of the three is judged from code: they need the two-client run.

## Establish first (investigation order)

> **[1-3 done 2026-10-09 — see *Investigation*; 4 is the acceptance batch this ticket now waits on.]**

1. **Entry census with three columns.** For every entry of the cross-player item-use family (world drag =
   inventory use, wound-view drag = limb use, injection, drink, topical/apply, bandage/splint removal, CPR,
   wear, tool use), record: which side runs the native effect, which side runs a projection, and whether the
   projection path reads randomness at all. The family's entry mapping is decision 246 and the census ticket.
2. **Name every random read.** For each one: the decompiled call site (`reversing/`, file:line — that tree is
   never edited) and what it decides (a state value, an amount, a sound variant, a sprite). A roll that only
   picks a clip is not the same defect as a roll that picks a bleed or an infection value.
3. **Classify the divergence**, because the fix differs per class:
   - **state divergence** — the two machines end up with different body/limb/item facts (blocker);
   - **cadence divergence** — the roll count follows message coalescing rather than the intent, so the
     outcome differs from what a local use would have produced, even though every peer agrees;
   - **presentation divergence** — state agrees, the two screens showed different feedback.
4. **Reproduce it** before designing: a two-client run over an entry whose roll is observable on both screens
   (an injection and a drink, per the anchors above), with the outcome read back on both sides.

## Candidate mechanisms (evaluate, do not pick before step 3)

> **[Answered 2026-10-09 by §Investigation 3-4; re-scoped 2026-10-11 by the census in §2.]** The
> classification is: no state divergence, the recorded cadence limit, and ONE real divergence on screen —
> and it is ONE site, not the two §3 originally named. So D is not needed, B is already the family's shape,
> and A is what that one site takes. The list below is kept as the evaluation it was.

- **A — one temporary deterministic window (the user's proposal).** Both sides derive a seed from the action's
  own identity (the request/operation id already on the wire, the run epoch, the participants), set the
  engine's global random state to it, run the effect, then restore the previous state. It removes the
  divergence without a new round trip and without the save carrying anything. What has to be true: the window
  is a GLOBAL resource, so no other consumer may read `Random` inside it — the tree already has one precedent
  for holding consumers off a stream (`WorldGenRandomIsolation` wraps the worldgen coroutine and the guest
  waits for the baseline before a single draw) — and the seed must be derivable on both sides with no
  additional message.
- **B — carry the outcome, not the roll.** The side that owns the body rolls, and the result travels as the
  fact the other side applies (the shape the drink chain and the cross-player catalogue already use: report
  facts, never re-derive). Cost: the fact has to express the outcome, so it is a wire/typed-contract decision
  — which puts it next to `mod-api-no-opaque-envelopes`, not beside the scanner.
- **C — no roll on the projecting side.** The projection shows feedback that does not depend on the roll (or
  waits for the report). Cheapest, and honest when the consumer is presentation only.
- **D — a CUO-owned action-scoped random stream.** Deterministic per action id, but it only works if every
  native read is intercepted; the game calls `UnityEngine.Random` directly, so this is the most invasive of
  the four unless step 2 shows the reads are few and already behind one seam.

## Decision criteria

> **[Judged 2026-10-09.]** Criterion 1 HOLDS and is the finding: ownership is intact and no latency term
> entered any of it — the affected side or the host rolls, never both. Criterion 4 loses its force with it
> (`GameCheckpoint.RandomStreams` stays empty because nothing in this family needs a reproducible stream);
> criterion 2 is what the acceptance rows above test; criterion 3 is why the invariant in §4 is stated as
> "one roller per authoritative value" rather than as a window.

- Judge ownership holds: the side that owns the body judges, and latency never becomes a parameter.
- Determinism for a late joiner and for a replay: whoever arrives mid-effect must land on the same outcome.
- No new global mutable state owned by nobody; the project's rule is that state belongs to its owner.
- Whether the save must reproduce the outcome at all: `GameCheckpoint.RandomStreams` is decided-empty today
  ("no kernel domain consumes RandomStreams"), and mechanism A would keep it that way — an argument in its
  favour worth weighing against its global-window cost.

## Acceptance shape (rows written during the investigation)

Step 4 of *Establish first* is these rows: they need a game process and belong to an acceptance batch. Each is judged on what BOTH clients show and hold, not on one screen.

| # | Row | How it is judged |
|---|---|---|
| 1 | A bare-hand shrapnel pull that breaks the grip: the affected client's skin/bleed/pain before and after agree with what the host committed, and the operator's screen ends on those same values | read the limb values on the patient's own client and on the operator's after the state lands |
| 2 | The same pull replayed for a late joiner lands on the committed values, not on a fresh roll | a third client joins mid-session and reads the limb |
| 3 | ~~An injection whose liquid carries a per-call roll~~ **withdrawn as unreachable** (2026-10-25): no ordinary injectable liquid rolls per call — the per-call `Random` reads in `Liquids.cs` are `onDrink` bodies, which is row 4's chain, so this row asked for a case the game does not have. The chain that exists is row 4's; the code evidence is §3's census, cited above. | n/a |
| 4 | A drink whose liquid carries a per-call roll: same | both screens |
| 5 | A control case outside the window: an unrelated local roll (a footstep or gore clip) on either client is not perturbed by any of the above | both clients' logs |

**What the code half proves now (2026-10-11).** Rows 1-5 still need the game, but the facts they rest on
are pinned by the suite, and the one that would otherwise decay silently is pinned at runtime:

- the authority writes the values ITS OWN derived draw produced for `(operationId, pieceIndex, nonce)`, not
  a fresh roll (`ShrapnelOperationApplicationTests.BreakGrasp_WritesTheDerivedValuesOntoTheAuthoritativeLimb`);
- a build with no engine stream applies NO damage and says so instead of inventing a value, and the piece is
  still released so the session does not wedge on it (`BreakGrasp_WithNoEngineStream_LeavesTheLimbAlone`);
- every slip of a piece gets its own state, and the head flag reaches the draw
  (`ShrapnelGripSlipRollerTests`);
- the comparison stays quiet when both sides agree and fires when they do not, and a nonce of 0 is named for
  what it is (`ShrapnelGripSlipRollerTests`);
- the DRAW ORDER — the part a game update can break — is pinned offline by `ShrapnelGripSlipDrawOrderGateTests`
  and compared on every live slip, which is what makes row 7's "the comparison stays empty" a reading
  instead of an assumption.

## Batch 20261023-a: what it closed and what it found

Rows 2, 4 and 5 PASS, with the readings in [recorded checks](#verification-by-build): the late joiner's display of the patient's limb carried the committed `94.606 / 0.516` (the slip's derived `5.393552 / 0.5164161` off a `100 / 0` baseline); the groundwater drink rolled `11.446` on the patient and the authority and the operator's display both read `11.429`; and a controlled draw around the native `BreakGrasp` proved the derived window restores the engine stream exactly (`afterDraw == referenceDraw` with a working control pair, while the same call moved the displayed limb).

**Row 3 is not reachable as written.** The row asks for an injection whose liquid carries a per-call roll.
The decompiled `Liquids.cs` was re-read this run for the `onHealthUse` bodies: only two read `Random` —
`midgradestimulant`, inside the `DoTimedOp` tick that the injection starts (so the draw happens on the
patient's client over time, not per call, and there is still one roller), and `epinephrine`, whose 5 % branch
runs only while `limb.body.inCardiacArrest`. Every `Random.value < ml / 80f` this ticket's §2 lists is in
`onDrink` (`reliefcream` `:1059`, `woundglue` `:1090`) — the drink chain row 4 covers. So the row needs
re-scoping (an injection-shaped random effect that actually exists, or its removal) rather than another
batch.

**Row 8 is the user's to judge.** The drive shows the operator's displayed limb taking `skinDelta 5.394` in
the same invocation as the break — immediate feedback with no round trip — but "reads as a stall" is a
perception, so it is a residual, not a self-issued pass.

**One batch observation, not a row verdict:** a second start on the same displayed minigame answered
`started:true` without an authority `session 2 created` line, and its slip report left no authority line.
The window still opened and restored (row 5's equality); the start path was driven through the recipe's seam,
not the game's own UI, so this is recorded as something a future batch may want to look at, not as a defect
of this ticket.

## Self-check table (as delivered)

| Mechanism | Change | Evidence |
|---|---|---|
| the seed both sides derive from | `ShrapnelGripSlipSeed.Of` is a pure function of (operation id, piece index, nonce) | `Roll_DrawsFromTheSlipsOwnIdentity`, `Roll_GivesEverySlipOfTheSamePieceItsOwnState`; mutation-checked — dropping the nonce from the mix turns the second red |
| the engine stream seam | `IShrapnelGripSlipRandom` / `IShrapnelGripSlipWindow`, defaulted by `NoShrapnelGripSlipRandom` and replaced by `EngineShrapnelGripSlipRandom` | build + the normative gates; the null path is pinned by `Roll_WithNoEngineStream_AppliesNothingAndSaysSo` and by its integration twin |
| the operator's window | the native `BreakGrasp` call runs inside the derived window, and the slip is closed by the postfix or by the finalizer | not reachable at L0 — a live minigame is needed (acceptance row 6); the close is idempotent by construction |
| the authority's draw | `ShrapnelGripSlipRoller` writes the values it derived ITSELF, never the operator's | `BreakGrasp_WritesTheDerivedValuesOntoTheAuthoritativeLimb` |
| the draw order | `EngineShrapnelGripSlipRandom.DrawScript` reads the engine stream in the native order, the two unkept draws included | `ShrapnelGripSlipDrawOrderGateTests`; mutation-checked — deleting the gore clip pick turns it red. This is the one thing the fake-stream cases CANNOT see, because the fake carries a script of its own, and it is why the gate exists |
| the comparison | both sets of raw values are logged on a disagreement | `Roll_WhenTheReportedValuesDiffer_WarnsWithBothSets`, `Roll_WhenBothSidesDrewTheSameValues_StaysQuiet`; mutation-checked — `Differs => false` turns the first red |
| the wire | `GripSlipNonce` plus the four values on `MedicalOperationUpdateMsg`, carried through `ShrapnelPieceUpdate` | both integration cases run the real `SendShrapnelUpdate` path; `ProtocolVersion` stays at the frozen pre-release baseline (decision 241) |
| the limb write | the clamps are gone, so the authority's arithmetic matches the native `BreakGrasp` | the integration case asserts the exact before/after values |

**Limits.** The native half is NOT proven by the suite: L0 builds no `ShrapnelMinigame` and no living `Body`,
so that the operator's screen really draws what the authority derives, that the gore clip pick and the pitch
shift really are the only two extra draws inside that call, and what a third-party view shows once the state
lands are all acceptance rows 6-8. The comparison line is the runtime check that stands behind the first two
of those. One assumption is named rather than hidden: `Sound.Play` rolls its pitch only when the clip loaded,
so the authority's script assumes the game's own `gore1`-`gore5` resources are present — if they ever are
not, that shows up as a logged disagreement on every slip rather than as a silent split.

One asymmetry is named rather than hidden: a nonce of 0 means the reporting client held no window, and the authority then applies its OWN derived damage and compares nothing — its warning line says the other screen drew from the free-running stream, so a divergence in that case is announced as a possibility rather than measured. The packaged build always registers the window, which is why that line is the missing-registration symptom and not a routine case. Also unproven by the suite: whether the fake engine stream and the production one agree — the gate above pins the production script's ORDER, and only a live session can confirm that the engine really yields the same values on both machines.

## Non-goals

- Not the world generation baseline (`run.randomState`) or the kernel's `RandomStreams`, both already decided.
- Not a general deterministic-simulation framework: this is the cross-player item-use family only.
- Not the effects authoring surface itself — that is `mod-authored-effects.md`.

## Verification by build

- **2026-10-11, build `7e9cac221`**. Repeat with `seed-shrapnel`. Bare-hand pull: the affected client's values agree with what the host committed, and the operator's screen ends on the same values. The authority committed exactly the derived values and the operator agrees (above). The PATIENT's own body is the open half: its log does show `[MedicalOps] local target body updated (terminal=True)` — 15 s after the slip, when the session terminated — yet re-reading limb 1 on that client still returns `skinHealth 100, bleedAmount 0, pain 0`. An injection whose liquid carries a per-call roll agrees on both screens. The census already shows no measurement site rolls; driving one was not attempted. The operator's screen and the authority hold the same three numbers for the slip; nothing is corrected afterwards. `both sides derived the same values`, and no `DISAGREE` line exists anywhere in the run. Blocked — Bare-hand pull: the affected client's skin/bleed/pain agree with what the host committed, and the operator's screen ends on the same values. Blocked — The same pull replayed for a late joiner. Blocked — An injection whose liquid carries a per-call roll agrees on both screens. Blocked — A drink whose liquid carries a per-call roll agrees on both screens. Blocked — An unrelated local roll is not perturbed. Blocked — Neither screen shows a number that later changes. Blocked — The derived-value comparison stays empty. Blocked — Neither action reads as a stall.
- **2026-10-11, build `c6a35bb9`**. The authority derived and committed one slip — `session 3 grip slip 2 on piece 0 by <host> (head=False, seed -1901959984): derived skin 5.783163 bleed 0.9278045 pain 11.24498 brain 0.`, then `both sides derived the same values`, then `break-grasp applied to <guest> limb 1: skin -5.783163 bleed +0.9278045 pain +11.24498` at 12:31:26.570.571. The late-joiner replay, the injection and the drink whose liquid carries a per-call roll, the unrelated local roll, and "neither action reads as a stall".
- **2026-10-23, build `44e263cc6`**. The authority derived and committed one slip: `session 1 grip slip 2 on piece 0 by <host> (head=False, seed 363833036): derived skin 5.393552 bleed 0.5164161 pain 15.44704 brain 0.`, `both sides derived the same values.`, `break-grasp applied to <guest> limb 1: skin -5.393552 bleed +0.5164161 pain +15.44704 brain -0.` at 21:21:20.524.525. An injection whose liquid carries a per-call roll: the patient's own values and the operator's display agree once the report lands. The row's premise was re-checked against the decompiled `Liquids.cs` this run: the only `onHealthUse` bodies that read `Random` are `midgradestimulant` (inside its `DoTimedOp` tick, not per call — `Liquids.cs:513-568`) and `epinephrine` (a 5 % branch reachable only while `limb.body.inCardiacArrest` — `Liquids.cs:1347-1363`). The host's water bottle was emptied and filled with 500 ml `groundwater` through the game's own `DrainAll`/`AddLiquid` in a declared fixture. A native break that drew from the global stream would have advanced it past the first value, so equality is exactly the window's own restore. The guest opens no window at all, so its stream is untouched by construction. Judgment reserved — The same two actions never read as a stall, and the immediate, roll-free feedback still plays locally. The drive cannot measure a perceived pause.
- **2026-10-25, build `c08c99ad`**. After a failed grip on a shrapnel pull, patient and operator both read skin 94.805, bleed 0.587 and two pieces. Pain changed between samples. The late joiner and patient then read the same pain of 0.779.
