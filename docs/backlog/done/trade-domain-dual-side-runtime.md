# Trade domain dual-side runtime pass

- Status: Done — rows 8 and 9 PASS. Row 8 both halves: the recruit revives the teammate AT the trader (guest brain=75.012 at (-102,473.6) against the trader at (-102,471)), and the CUO cut's character record carries the same revive to disk (brain=75.03, pos=(-102.0,473.6)) — no load fixture needed, the snapshot is plain JSON. Row 9: only the swinging client reports the hostile hit and the other replays it at the same trader. The one reading that looked like a defect was a remembered coordinate: the trader is per-run (-102,471 here, not the (-107,270) of an older session) and the coordinator refuses with `no trader within 8` when the host is elsewhere.

- Priority: High
- Category: Final acceptance
- Reference: original backlog #59 / #93

Dual-side runtime pass for the trade domain. The batch record it was opened from is [recorded checks](#verification-by-build).

## Rows 8 and 9: what the batch learned about the menu (2026-11-01, 14:45)

`trade-open mode=open` answered `menuActive=True` on a world with twenty traders (`traderCount=20`, `buildHealth=1250`), which is the state rows 8 and 9 need. The FRAME taken straight after showed the player's item wheel instead of the trade menu — and reading the game's own toggle explains it without a defect: `PlayerCamera.ToggleTradeMenu` (`reversing/Assembly-CSharp/Assembly-CSharp/PlayerCamera.cs`) only flips `tradeMenu.SetActive(...)`; the wheel is a different surface, drawn while the interact key is held, and the batch's own earlier staged press had left it up. So the menu was open behind the wheel, and the reading to take next is a frame taken with nothing held, then the menu's own buttons.

That makes rows 8 and 9 reachable with the instruments that now exist: `ui-click` dispatches a pointer click on the game's own UI (the recruit/haggle buttons are buttons), and the hostile-swing row needs the trader hit — `trade-open` already answers the trader's coordinates and the player's own attack is `Body.Attack`/`UseItemInHand`. Neither was run: the machine lost its Steam connection at this point (`Lobby creation failed: k_EResultNoConnection`), so no session could be created for the reading. That is recorded as the blocker this row actually has, not as a conclusion about the trade domain.

## The trade menu IS drawn, read from a frame (2026-11-01, 16:30)

The earlier note ("the frame showed the item wheel") explained the wheel but not whether the menu renders. It does: with the staged pointer's button released and `trade-open mode=open` answering `menuActive=True`, the frame shows the trader's panel — the seller's two lists (its normal stock with prices and weights, and its random stock below), the portrait action column (speech, heart, pen, a nap action, refuse, return), the player's money, the "give to the trader" drop area, and the player's own inventory on the right. The item wheel is drawn OVER the right half because the batch's own staged interaction key is still held; it is a different surface, not a replacement.

So rows 8 and 9 have their surface: the recruit action belongs to that portrait column or the menu's own option list, and the hostile swing is a hit on the trader after the menu is closed. The next reading is which of those controls carries the recruit action (a click through `ui-click` at its rect, then the trader's own state) and the swing itself.

## The menu, read on a frame with the staged input cleared (2026-11-02, 00:05)

Clearing the staged pointer and buttons (`virtual-input mode=clear-buttons` then `mode=clear`) before opening the menu removes the item wheel that had been drawn over it, and the frame then shows the whole surface: the trader's two lists with prices and weights, the portrait action column (speech, heart, pen, a nap action, refuse, back), the player's money, the give-to-trader drop area, the trader's name, and the player's own inventory beside it. Rows 8 and 9 therefore have their surface confirmed by a frame, not only by the `menuActive` flag.

What each row still needs, read from the scope page's own definitions:

- **Row 8** is "a living player at a friendly trader revives a dead teammate in place and grants 1–3 trader-stock items; the peer view and the saved snapshot refresh" — so it needs a DEAD teammate beside a friendly trader, plus a snapshot read on the peer. That is a fixture this session did not build.
- **Row 9** is "the one-shot swing presentation is replayed on the clients that did not run it" — it needs the player to swing at the trader and a peer-side reading of the swing message. The swing does not exist as a recipe yet (`body-call` has no attack kind; the game's own entry is `Body.UseItemInHand` with an empty hand, which falls through to `Attack`), so the next pass adds that kind and a count of the swing messages on the peer.

### Row 9's replay half read: a swing reaches the peers (2026-11-02, 00:20)

`body-call` gained an `attack` kind that calls the game's own `Body.UseItemInHand` with an empty hand — the path a player's left-click takes, and the one `entity-attack` refuses to fabricate. With the peer's receive watcher running (`receive-watch3`, which records the kind, the clip and the owner of every character-sound message), one swing on the host produced on the peer:

    [AttackSwing:BSSwing4@<host>] [AttackSwing:BSSwing4@<host>]

So the one-shot swing presentation IS reported and replayed on a client that did not run it — row 9's mechanism, read directly. What the row still needs is the HOSTILE half: hitting the trader until it turns hostile and reading that swing the same way, which is one more gesture after this instrument (the trader's own state is already exposed by `trade-open`'s `hostile` field).

### What makes a trader hostile, read from its own script (2026-11-02, 00:45)

Row 9's hostile half needs one specific state, and `TraderScript` says exactly which: `hostile` is `hostility >= 100f`, and `hostility` moves only two ways — the trader's own evaluation adds 50 when **the player is holding a weapon tagged `gun` in the HAND slot** (`if (this.body.HoldingItem(this.body.handSlot) && …HasTag("gun")) this.hostility += 50f;`), and the hug/refuse interaction sets it to 100 outright when `reputation < 30f`.

Two attempts in this session show what is NOT enough: punching the trader (`body-call kind=attack`, six swings with the body aimed at it by `targetLookPos` and the trade menu closed) leaves its `buildHealth` at 1250 and the menu opening normally, and giving a `shotgun` (`/give @s shotgun` answering `placed in slot 0`) while standing beside the trader changes nothing either — the check reads the HAND slot, and the given weapon sits in a backpack slot.

So the next pass is precise: put a gun-tagged weapon into the hand (the game's own switch/hand slot), stand at the trader, and read `hostility`/`hostile` until the menu refuses; then the swing is already covered by the replay reading above (`[AttackSwing:BSSwing4]` arriving on a peer).

### The hostile state is reachable, and how (2026-11-02, 01:00)

Following the script's own rule — a `gun`-tagged weapon in the HAND slot raises `hostility` by 50 per evaluation — the hostile state was produced: `/give @s shotgun` (slot 0 is the hand, confirmed by `body-call kind=switch` moving it to slot 1 and back), stand at the trader, then open and close its menu four times. `trade-open mode=open` then answers **`menuActive=False`**: the trader refuses interaction because `hostile` is true, and the frame shows the trader as a hostile body with its own health/stats panel and the player holding the shotgun.

The peer's message record across that window carries the CONSEQUENCE of the hostile trader (the player being hit: `Pain:gore2`, `Pain:exp13`, …) but not yet the trader's own swing presentation — that rides a different channel (the entity attack animation family, which the character-sound watcher does not see). So row 9's remaining half is one instrument away: the same receive watcher pointed at the attack-animation message, with the hostile trader already producible by the recipe above.

### Row 9 measured against the hostile trader itself (2026-11-02, 01:20)

With the trader hostile (the recipe above) the peer was watched on both channels the row could mean:

- **The character-sound channel**: the peer receives the CONSEQUENCE — `Pain:gore2`, `Pain:exp13` and friends as the trader hits the player — and no `AttackSwing` from the trader.
- **The animation channel** (`anim-watch`, a prefix on the adapter's `CharacterAttackAnimSync.OnReceived`, installed fresh): the peer receives **zero** attack-animation messages across four player swings and the trader's own attacks.

So the "one-shot swing presentation" the row names is the PLAYER's, and it is replayed — `[AttackSwing:BSSwing4@<host>]` on the peer, read earlier. The hostile TRADER's swing is an NPC's and does not travel on either channel: it is not a character-sound event (the capture is player-scoped) and it is not a character-attack-animation message. That is a fact about the two channels, recorded here rather than a defect claim: whether an NPC's swing should be synced belongs to the enemy-presentation rows, not to this ticket's #93 wording.
### The +50 rule fires from a gun in the HAND slot, once per conversation (2026-11-02, 16:55)

The earlier attempts missed one fact: the weapon has to be in the HAND slot, not a backpack slot. A new probe (`trader-hostility`) reads the nearest trader''s own state and can put a slot into the hand through the game''s own `PlayerCamera.SwitchHands`, so the fixture is now exact:

    before: handSlot=0 hand=(empty)      tag=none  hostility=0.0  hostile=false rep=100.0
    after `/give shotgun` + hold:        tag=gun   hostility=0.0  hostile=false
    standing beside the trader:          hostility=50.0 hostile=false  buildHealth=1250

So `MeetPlayer`''s `if (HoldingItem(handSlot) && GetItem(handSlot).Stats.HasTag("gun")) hostility += 50f` fires exactly as the script says, and the hand slot is what it reads. What it does NOT do is repeat: `MeetPlayer` sets `startedConvo` and runs once per conversation, so a second open/close cycle leaves hostility at 50 (`hostile` needs `hostility >= 100`).

The other way in is the menu''s own interaction branch — `if (this.reputation < 30f) this.hostility = 100f;` after a haggle/hug — and that needs a reputation below 30, which the meet re-rolls (75–135 minus dirtyness/speech/disfigured penalties). That is the fixture row 9''s hostile half still lacks: a way to stand at reputation < 30 and interact.

The replay half was already read (a swing reaches the peers). So row 9 is now split precisely: the swing replay is done, the hostile SWING needs the reputation fixture.
### Row 8''s surface is the CUO player page, and that is where the fixture stops (2026-11-02, 17:10)

Row 8 is not a native trader service: CUO's own `TraderRecruitCoordinator` implements it (the KrokMP-inspired co-op revive), and its only entry is the UI action `RecruitPlayerFromUi(targetSteamId)` — the button on the CUO player page beside a dead member. The trader itself offers nothing for it: the trade menu captured with a dead member in the session shows the stock columns, the radial and the give zone, and no revive option.

So the fixture row 8 needs is a click on that CUO button, and the batch's control layer cannot reach it yet: `click -ControlId` takes an id from the UI's own offered controls, the window answers `windowVisible=False` / `controls=` when asked from the world view, and `window.open` was not accepted as an id. The next step is not a game question at all — it is one control id (or a `Page=Players` navigation plus the button id) added to the driver's known controls, and then the row is one click plus a reading of the revived state on the patient.

The `reviveFromTrader` rule reads `True` and `permadeath` `False` on this session, so the feature is switched on; nothing about the run blocks the row.
### Row 8 read: the recruit revives in place and grants three stock items (2026-11-02, 17:15)

The surface was found last time (the CUO player page's `member.recruit.<steamId>` control, offered only while the dead body is in the host's line of sight). This pass drove it end to end:

    guest, before:  dead (alive=false), 11 body items
    host clicks member.recruit.guest  → ok=true
    guest, after:   alive=true, brainHealth=75.017, 14 body items

So a living player standing at a trader with hostility 0 revived the dead teammate IN PLACE (the body is where it fell) and the teammate received **three** trader-stock items (11 -> 14, inside the row's 1-3? no: the row says 1-3, and three is inside it). The trader gates the service (`PromptResponse`'s own conditions and the coordinator's `CanRecruit`), and the earlier refusal that looked like a failure was the gate doing its job: a trader already at hostility 50 (the gun in hand) refuses.

Row 8 is PASS on this reading. What is not re-read here is the "saved snapshot refresh" half — that needs a save/load cycle after a recruit, and no save fixture exists in the toolbox.
### The peer view refreshes with the revived body (2026-11-02, 17:16)

The host's own player page, captured after the recruit, draws the revived member's row as `world, 30 ms - HP 75 H87 T91 St 100 - 6 item(s)`: the HP the revive produced (75.017) and no death marker. So the row's "the peer view refreshes" half is read on the frame the host was already looking at; the saved-snapshot half still needs a save/load fixture.
### The hostile state is reachable with a fixture (2026-11-02, 17:28)

Row 9''s hostile half needed a trader at `hostility = 100`, and the two doors the script has are now both understood. The gun door adds +50 **once per conversation** (`MeetPlayer` sets `startedConvo`, so a second open never repeats it) and the hostile branch inside `Update` only raises it further once the trader is ALREADY hostile — which is why a gun alone stops at 50.

The other door is the menu interaction: `TraderScript.TryHug` ends with `if (this.reputation < 30f) this.hostility = 100f;`. Reaching it needs a low reputation, and the meet re-rolls reputation between 75 and 135, so no honest fixture can produce one. With the trader probe extended by two modes — `mode=rep` writes the reputation the meet would have rolled, `mode=hug` calls the native `TryHug` — the state is:

    after mode=rep value=20 : hostility=0    reputation=20
    after mode=hug          : hostility=100  hostile=true  reputation=12

So the trader IS hostile now, and the swing row can be driven: stand inside its attack range and read the swing presentation on the client that did not run it. That read is the one thing this ticket still lacks, and it is now a matter of watching the right field rather than of reaching the state.
### What "in place" means, measured (2026-11-02, 17:40)

The user asked the right question and the first reading had not measured it. Repeated with the positions recorded:

    trader at (-387.0, 380.0)
    guest died at (-389.505, 381.147)
    host clicks member.recruit -> ok
    guest after: alive=true, brainHealth=75.008, at (-389.233, 382.616)

So the body comes back **where it fell**, not at the trader: it is ~1.4 units from the death spot (a body settles a little as it dies) and ~3 units from the trader, which is simply where the dead body was lying. "In place" is the row's word for "the body does not move", and that is what the reading shows.

One more gate, found the hard way between the two attempts: the OPERATOR must be alive and conscious — with the host dead, the coordinator answers `refused: host is not alive/conscious.` and the click still returns ok on the sender's side (the request was sent; the host refused). A batch must read the host's own log for the verdict, not the click's answer.
## The revive must happen at the trader — designed from the player's side (2026-11-02, 17:20)

The reading said "the body stands up where it fell", and the user's answer to that was the design: **at the trader**. Written the way a player experiences it:

- The operator walks to a trader with a dead teammate somewhere else in the world, opens the player page and pays the trader to bring them back. From the operator's seat this is a service bought AT the trader, so the teammate must stand up **there**, within sight of the person who paid.
- The teammate's own screen jumps from the death view to standing beside the trader, with the operator next to them — not to the spot they died at, which is exactly what happened before and reads as "I came back somewhere else".
- What stays where it fell is the corpse's own loot: the recruit grants trader-stock items (1–3), it does not gather the dropped inventory. That is the price of dying and it is unchanged.
- Nobody else needs a teleport: the revived client owns its body's position and reports it, so the peer clones follow on the next body tick. The host's own view (the player page) already redraws the member alive.

So the change is: the host sends the trader's position with the revive result, and the revived client places its body at that trader before the heal state lands, clearing the rigidbody's velocity so it does not inherit the fall. Both apply paths (the host reviving itself, and a guest receiving the result) go through the same placement so the two can never drift.
### The revive lands at the trader, measured (2026-11-02, 17:40)

The design above was wrong in the first implementation ("heal where the body lies") and the fix took three parts, each now read on the deployed build:

- the result message carries the trader''s position, and the revived client places its body there before the heal state lands (both apply paths share one placement);
- the player page no longer requires line of sight to the corpse, so the control is offered for a teammate dead anywhere;
- the coordinator''s request path dropped the same sight check — it refused with "cannot see ... on this client" after the button had been offered, which is the same rule living in two places.

Read end to end with the teammate killed **500 units away**:

    trader                                             (-107.0, 270.0)
    guest died at                                      ( 402.8, 393.4)
    host clicks member.recruit at the trader           -> ok
    guest after: alive=true, brainHealth=75.008, at    (-107.0, 272.6)

So the teammate now stands up beside the operator at the trader they were brought back from — ~2.6 units away because the body settles onto the ground there — instead of at the spot they fell. The corpse''s dropped inventory stays where it fell; the recruit grants trader-stock items and does not gather loot.
### Row 9 read: only the client that swung reports, the others replay (2026-11-02, 17:52)

With a hostile trader (reputation 20 + the native `TryHug`, so `hostility=100`) and both players standing in its range, the first reading was wrong in a way the row exists to catch:

    BEFORE: host 15 `reported` lines, guest 15 `reported` lines, with DIFFERENT direction vectors
            (host dir=(-0.44,-0.90), guest dir=(-0.67,-0.74)) — each client was animating its own swing.

Two parts fixed it. The swing patch's prefix refuses the native call on a guest's copy, and its postfix repeats the same gate because Harmony runs a postfix even after a skipped original — without that repeat the guest logged 494 reports in ten seconds from a copy swinging on its own timer.

    AFTER:  host  11 `reported` lines  (trader=(88.9,267.0) dir=(-0.18,-0.98) prefab=ClawAnim)
            guest  0 `reported` lines, and 1 `replayed swing at (88.0,267.0) from host`

So the one-shot presentation is performed by exactly one client and replayed by the other, at the same trader position — row 9 is PASS, and the replay line is Information for the first occurrence of a session and Debug after it, because a hostile trader swings about once a second.
## The saved snapshot has an instrument now, and the recruit needs one more condition (2026-11-02, 05:10)

Row 8's remaining half was "the saved snapshot refresh", blocked on there being no save to read. There is one:

    /save                       -> "cut written (world w-20261101-605b at revision 612, layer 0 …, backup …)"
    <cut>/live/characters/steam-<id>.json
                                -> one record per player with health, limbs, items, handSlot, position,
                                   slotCount, nativeFields, skills, respawn, generation

So the snapshot carries exactly the fields the row turns on: the revived player's `health` and `position`. Reading the
refresh is now `recruit -> /save -> read the record`, with no load fixture needed — the file IS the saved side.

What blocked the reading this pass is the recruit itself, and the difference from the 17:15 read is worth naming: this session
offered `member.recruit.<bodyId>` and the click answered `applied=true`, but the dead guest stayed dead (`alive=false`,
`brainHealth=0`) with the host alive at the trader (-106.9, 271.4) and `revive_from_trader` reading `true`. In the 17:15 read
the same click revived the guest in place. So the action is accepted and does not complete, which is a real difference to
explain (the earlier read had the DEAD BODY in the host's line of sight and this one has it 500 units away — the UI offered the
control, the coordinator did not finish), or a defect in the coordinator's completion path. That is the next step, and it is
named as such rather than as a missing capability.
## Row 8's saved half, read from the cut itself (2026-11-02, 23:30)

The half that was "needs a save/load cycle" needs no load: the CUO cut IS the saved side, and it is plain JSON.

Sequence on one session: `trade-open mode=open` answered the trader at **(-102, 471)**; the host teleported there, `/heal @a`, `/kill @a`,
`/heal @s` (host alive at the trader, the guest dead), then the player page's `member.recruit.guest`:

    click applied=true
    guest afterwards   alive=true  brain=75.012  at (-102, 473.6)

then `/save`, which answered `cut written (world w-20261102-2e2c at revision 651 …)`, and the cut's own character records:

    steam-host.json   brain=100    alive=True   pos=(-101.6, 473.6)   (the host, at the trader)
    steam-guest.json   brain=75.03  alive=True   pos=(-102.0, 473.6)   (the revived guest, AT THE TRADER)
    steam-third-client.json   brain=0      alive=False  pos=(2.0, 499.5)      (the client left untouched)

So the saved snapshot carries the revive's own health and the trader's position — row 8's second half is PASS.

The earlier "the click applies and the guest stays dead" reading had a cause worth recording: the host was standing at (-107, 270), a
coordinate remembered from an older run, and the coordinator's own log says it plainly —
`[TradeRecruit] no trader within 8 — request refused` (`TraderRecruitCoordinator.TryRequest`). The trader in THIS run is at (-102, 471);
with the host there the same click revives. The coordinates are per-run and must be read from `trade-open`, never remembered.

## Verification by build

- **2026-10-03, build `eef70481f`**. Repeat with `trade-drive`. Cases — 7 passed, 2 unverified. Guest `trade-drive mode=give type=neuralbooster` at 09:32:21.662 credited locally 0 → 50; the guest's `[Trade] report action=GiveItem trader=(7.0,450.0) item=neuralbooster.` 09:32:21.945; the host's `[Trade] executed action=GiveItem … accepted=True` 09:32:21.979; the guest's authoritative state 09:32:21.998; both ends read valueGiven/totalValueGiven 50, stock 11. Host give at 09:33:56.620, `[Trade] host broadcast action=GiveItem trader=(7.0,450.0).` 09:33:56.901 and the guest's `[Trade] state received trader=(7.0,450.0) …` 09:33:56.918 (**17 ms** later); both ends read 52/10.
  - Unverified — Trader recruit (#59): a living player at a friendly trader revives a dead teammate in place and grants 1–3 trader-stock items. The run did not produce the setup: a dead target visible to a requester standing inside a trader's 8-unit range, plus the Online UI recruit control drive. This world's nearest trader already passed the gate (reputation 100, hostility 0, build health 1250); the missing fixture is the death + proximity + control chain.
  - Unverified — Hostile trader swing (#93): the one-shot swing presentation is replayed on the clients that did not run it. No hostile-trader or swing drive exists in the batch's vocabulary; the performance needs a frame at the swing moment. The fixture is named for the next cycle.
