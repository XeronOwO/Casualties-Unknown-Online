# Mod networking and session compatibility

[Documentation](../README.md) > [Reference](README.md) > Mod networking and session compatibility

---

Look up the contract for typed messages, declared packets and session admission.

## Values

Every mod-authored datum that crosses a CUO surface — a message, a packet's payload, a runtime status
value, a runtime data slot, a mod-state entry — is a **`ModValue`**, the framework's own typed data model.
Bytes are never the contract: where CUO
defines the shape a contract is typed, and where the MOD defines it the framework still has to be able to
validate it, bound it structurally, log it and show it, which an opaque blob prevents.

```csharp
context.Network.Broadcast(ModValue.Map(
    ("kind", ModValue.Text("ping")),
    ("count", ModValue.Integer(3)),
    ("tags", ModValue.List(ModValue.Text("a"), ModValue.Text("b")))));
```

- **Kinds**: `Boolean`, `Integer` (`long`), `Number` (`double`), `Text`, `Binary`, `List`, `Map`. Two
  numeric kinds because one `double` cannot carry a Steam id past 2^53 without silently rounding it, and
  there is no null kind: absence is structural — a `false` from a `Try`, a map field that is not there.
- **Build**: `ModValue.Boolean` / `.Integer` / `.Number` / `.Text` / `.Binary` / `.List(params …)` /
  `.Map(params (string Key, ModValue Value)[])`. A value is immutable and copies what it is handed, so it
  is safe to share and to cache. A null argument is an `ArgumentNullException`; a null `params` array
  means an empty container.
- **Read**: `Kind`, `TryGetBoolean` / `TryGetInteger` / `TryGetNumber` / `TryGetText` / `TryGetBinary`,
  `TryGetField(name, out value)`, and `Items` / `Fields` — **null** unless the kind is `List` / `Map`, so
  a wrong kind cannot read as "empty". An integer reads as a number as well; a number never reads as an
  integer.
- **The binary leaf**: `Binary` is the one place a mod says "this value really is bytes", on purpose. A mod
  with its own compact encoding puts it there; the framework never interprets it.
- **Budgets**: depth 8, 4096 values per graph, 1024 entries per list or map, 16 KiB of text, 256 bytes per
  field name, 32 KiB per binary leaf — plus the surface's own cap on the encoded total (64 KiB on the
  wire).
- **Refusals**: nothing validates a value except the framework's encoder, so accepting a value IS being
  able to encode it. A refusal names the path inside the model and the budget it broke —
  `$.targets[3].hp: a number must be finite to travel` — in the same shape every other refusal takes.
- **Logging**: `ToString()` renders a bounded, JSON-shaped form, so a framework log line never scales with
  a payload.

## Mod messages

`IModNetwork` — report/directed semantics, star topology, **no auto-relay**:

| Call | Host | Guest | Notes |
|---|---|---|---|
| `SendToHost(value)` | no-op | reports to the host's copy of the mod | outside a session: no-op |
| `SendToPeer(steamId, value)` | sends to one member's copy | no-op | |
| `Broadcast(value)` | every member **including** the host's own copy (local fire with its own SteamId) | no-op | the "all sides run this" call |
| `MessageReceived` | `(senderSteamId, value)` — a report (guest) or the host's own broadcast | a directed or broadcast frame | |

The mod must declare `SendNetworkMessage`: undeclared sends are refused at the sender (no-op plus a
log) and undeclared receives are dropped. The [value](glossary.md) is a typed `ModValue` (see
[Values](#values)), never opaque bytes; unknown mod ids are dropped with a log. Frames are reliable at the
transport; the per-sender rate limit is 20/s sustained with a 40-frame burst (`ModRateLimitPolicy`).

**A drop is accepted loss.** An over-burst frame is dropped with a log and never queued, and nothing is
re-sent: `ModMessage` and the mod-status transport (`ModStatusTransport`) are loss-tolerant by design —
they carry values with no backfill, so the next message, never a retry, is the recovery. Only
the command request/result pair has a settlement, and it is the requester's own deadline.

**64 KiB value cap** — framework policy (`ModChannel.MaxPayloadBytes`), not a line limit: measured on the
ENCODED value, refused at the sender and re-checked at the receiver. A value the framework cannot encode —
the budgets in [Values](#values) — is refused with one log line naming the path inside it.

The tunnel is the *anonymous* form of the mod frame: one value per mod and one callback. A mod
that has more than one message type, or wants the host to fan a report out, declares packets instead —
see [Declared packets](#declared-packets) below. Both forms ride the same frame and the same rate limit.

## Optional cosmetic messages

A `NetworkMode.Cosmetic` mod with `ModPermission.SendNetworkMessage` can call
`context.Network.SendCosmetic(recipient, value)`. Subscribe to `CosmeticReceived`
to receive the original member ID and the decoded `ModValue`. Unsubscribe on stop.
Use a current member ID. Keep each encoded message within 64 KiB. The host checks
membership and the channel declared at handshake, stamps the sender and forwards
only to the intended participant. The host can do this without loading the mod.
Normal mod messages and declared packets keep their existing routing.

Treat data as untrusted and optional. Version it, bound work per frame and tolerate
a missing recipient, dropped frames and late joins. Clear remote state on departure
and session end. The host can see forwarded data. This channel does not promise
confidentiality or grant authority to change gameplay. Skin Sync demonstrates
revisioned announcements, missing-chunk requests and in-memory reuse.

## Declared packets

`IModContext.Packets` (`IModPackets`, **experimental**) is the surface a mod with behaviour of its own
builds its messages on. The mod declares a packet once — an id it owns, who may send it, which copies run
its chain, and the chain itself — and CUO owns everything else: the frame, the routing, the relay and the
refusal story.

```csharp
context.Packets.Register(new ModPacket("machine.use",
    ModPacketSender.GuestOnly,        // who may start it
    ModPacketDelivery.HostOnly,       // which copies run the chain
    new ModPacketHandler(ModPacketStage.Validate, ctx =>
    {
        if (!ctx.Value.TryGetInteger(out var step) || step is < 1 or > 10)
        {
            ctx.Refuse($"a use carries one charge step in 1..10; this value was {ctx.Value}");
        }
    }),
    new ModPacketHandler(ModPacketStage.Apply, ctx => machine.Charge(ctx, ctx.SenderSteamId))));

context.Packets.SendToHost("machine.use", ModValue.Integer(3));   // a guest reports; the framework routes it
```

**The identity is the mod's.** The packet id rides the frame beside the mod id (`ModMessageMsg.PacketId`),
so the receiving copy routes by the mod's own name for its message instead of a convention inside the
value. A packet id the receiving copy has not declared is dropped with a log — never guessed at — and an
EMPTY id means the anonymous tunnel form above. The declaration is the same on every side that runs the
mod, so a packet's shape is part of what the mod's version identifies.

**Who may start it** is declared, and enforced twice — at the sender before the frame leaves, and again at
the host when a member's frame arrives. The two `HostOnly` spellings below are different axes: this one is
about who may START the packet, the delivery table's is about which copies RUN it:

| `ModPacketSender` | A guest's `SendToHost` | A host-side send | A member's frame, at the host |
|---|---|---|---|
| `AnyMember` | accepted | accepted | accepted |
| `GuestOnly` | accepted | refused | accepted (it is the report the declaration asks for) |
| `HostOnly` | refused | accepted | refused |

A guest never re-judges it on an inbound frame: the only peer a guest hears from is the host, and the host
already judged the report before relaying it. `ctx.SenderSteamId` follows the same rule — a relayed
delivery carries the relaying host, not the member that reported it, so a mod that needs the original
reporter puts it in its own payload (an `EveryMember` reporter sees its own id in its own local run, which
is the only place that identity is visible).

**Who runs the chain** is declared as the packet's delivery, and it is the rule the host relays by. The
sender's own copy runs it only under `EveryMember`; a relay always goes to every member except the frame's
sender:

| Call | `HostOnly` | `EveryOtherMember` | `EveryMember` |
|---|---|---|---|
| `SendToHost` (guest) | the host | the host, then the other members | the reporter, then the host and the other members |
| `SendToHost` (host) | the host's own copy | refused — the declaration excludes the sender, and the host has no other copy | the host's own copy |
| `SendToPeer` (host) | refused — no member copy may run it | that member | the host, then that member |
| `Broadcast` (host) | refused | every other member (not the host's own copy) | every member, the host's own copy included |
| `SendToPeer` / `Broadcast` (guest) | refused | refused | refused — the star has no member-to-member channel |

**The chain runs in stages.** `Validate` runs before the framework relays or applies, `Apply` runs the
effect, `Observe` runs after it and cannot refuse. The stages run in that fixed order whatever order they
were declared in, and the declared order is kept inside one stage — so the two boundaries a mod orders its
own handlers against are the framework's own steps. `ctx.Refuse(reason)` is a `Validate`-stage call: the
first refusal ends the delivery, so no later handler runs and the host relays nothing. Calling it in a
later stage is a logged no-op, because the packet has already been applied.

**The failure story is explicit.** A handler that throws is isolated and logged with the mod id, the packet
id and the stage, and the chain continues — one broken handler cannot wedge the receive path or swallow the
other members' delivery. A frame from a peer that never completed a handshake reaches no chain, an
undeclared packet id is dropped, and a declaration retired mid-chain still finishes the run it started.

**Rails**: declaring and sending require `SendNetworkMessage`; ids use the canonical lower-case grammar
content ids use; at most 64 declared packets per mod, 16 handlers per packet and 64 KiB per payload; frames
ride the tunnel's own per-sender rate limit (20/s, burst 40), which bounds what a PEER can make a copy do —
a local run is the mod's own call in its own frame and spends no budget. A packet this copy is already
running is refused rather than run again, because a chain that sends its own packet would otherwise recurse
until the stack ends the process, and a packet id that is not a legal id is dropped before anything echoes
it. Every call that can refuse answers false with one framework log line naming the reason, and nothing is
queued or re-sent.

**A declared packet is transient.** The framework never buffers, replays or persists one, and it adds no
late-join state: a mod that needs a late joiner to know something re-sends it on
[`PlayerJoined`](mod-api.md#lifecycle-and-the-context), or keeps it in `State` / `Data`.

## Handshake consistency

The guest's declared mod list rides the handshake (`HandshakeMsg.Mods`). The host validates before the
member is created:

| Host has | Guest has | Verdict |
|---|---|---|
| `RequiresAllPlayers` / `Synchronized` / `Authoritative` | missing, SemVer-precedence-unequal, or permission-unequal | **reject** |
| any mode | same id but a different `NetworkMode` while either side is state-bearing | **reject** |
| `HostOnly` | missing | pass (host-side logic) |
| `ClientOnly` / `Cosmetic` | missing or a different version | pass (local surfaces) |
| — | claims `RequiresAllPlayers` / `Synchronized` / `Authoritative` the host lacks | **reject** |
| — | malformed list (empty or duplicated id, invalid mode/permissions, unparseable state-bearing version) | **reject** |
| discovery not yet run | anything | **"pending" refusal** — the guest's 1 s retry re-runs the check |
| any mode | same mod id and version, but a **different content set** | **report** — the member is admitted and the host records the difference, naming the mod and both [content fingerprints](glossary.md); never a refusal (the comparison cannot be complete enough to gate entry) |
| any mode | same mod id, a **different declared native binding** (a declaration against none included) | **allow / warn / require** by the host's `NativeBindingParity` rule: allow is silent, warn (the default) admits the member and records the mismatch, require rejects — naming the mod and both declarations |

**Content parity** is reported, never judged, and that is a ruling rather than a gap. Each `ModInfoMsg` carries
the [content fingerprint](glossary.md) of the content its mod registered — the mod id, the content id, the
content kind and the schema version of every entry, hashed as one canonical text — and the host compares it
with its own, **per mod id**, for a mod both sides list; a difference is recorded with the mod, both
fingerprints and the mode, and the member is admitted. Equal id and version does not imply an equal
fingerprint: a declaration may compute its members, so two copies of one mod version can register different
content — an entry whose id depends on the machine, or a set that follows local configuration — and before
this comparison nothing noticed. Two things it deliberately does **not** cover, both of which a mod author has
to know. A computed member's own VALUE is never hashed (it is not stable enough to hash, and hashing it would
report differences that are not differences), so a definition whose values differ under an equal address set
is admitted silently, and the change has to declare itself: the mod version, or the entry's schema version, is
the only place it can be stated. And the comparison is taken AT THE HANDSHAKE, so content a mod registers
later (a `TryRegister` from `Update`) is recorded by the next save and compared with nobody. The absent value
is "this mod registered no content" on both sides, never an unknown one — so two content-less copies match,
content on one side only is a difference like any other, and a peer too old to report fingerprints reads as
"none" (pre-release every client in a session comes from this tree).

**Native-binding parity** is judged apart from those rows because it is a declared fact, not a network
contract. Each `ModInfoMsg` carries the mod's `NativeBinding`; the host compares it with its own
declaration **per mod id**, and only for a mod both sides list — a mod only one side lists has no
counterpart to compare, and the rows above already decide who may lack what. A blank declaration is
"none" on both sides (the same normalization discovery applies), so a blank and an absent declaration
are the same answer, while a declaration against none is a difference. The rule is the host's
`HostRules` → `NativeBindingParity` entry (`allow` / `warn` / `require`, default `warn`), editable on
the Online UI's Rules page and through the console's `/gamerule nativeBindingParity <value>` command. Warn is the default because the
declaration is new: a host that refused by default would lock out every session whose host updated
first, and an undeclared binding is invisible anyway. The comparison is exact after trimming (ordinal,
case-sensitive): two spellings that differ only in surrounding whitespace match, two casings do not —
a third-party author must spell the binding identically to pass a `require` host.

If the host requires a match, `HandshakeRefusedMsg` identifies the mod with `ModBinding` (dimension 7). An empty value means that side declared nothing. The joining player sees the explanation in their own CUO language.

What parity proves: for a mod both sides list, the two sides' declarations agree, so a host that
requires it knows every admitted member either declared the same binding or was refused. What it does
**not** prove: an undeclared binding is undetectable (CUO takes no anti-cheat stance,
[The modification policy](modification-policy.md)), so a mod that binds the game without declaring it
passes every check; and an equal declaration does not prove equal behaviour — the same name may cover
different patches. A host that chooses `allow` carries the risk knowingly, and a `warn` mismatch leaves
the log line as its record.

Versions are strict SemVer, and for state-bearing modes the comparison is **precedence equality**
(build metadata ignored). Compatibility ranges are not inferred; the surface they would have to be
checked against is the stability levels in [The modification policy](modification-policy.md) and the reviewed
public surface in `docs/contracts/abstractions-api-baseline.txt`, enforced by `ApiSurfaceGateTests`.

**The identity block and its refusal.** Beside the mod list, every handshake declares the game build
(`Application.version`), the CUO build (`<version>+<commit>`) and the save/kernel schema this client
reads. Equality is the rule on all three, as it is on the wire protocol: a different game build changes
the native calls behind the same bytes, a different CUO build changes the message handling, and a
different save schema changes the archive layout. A mismatch is refused with the dimension named — the
host's log and the guest's own status line both say which value differed and both values — and the
member's session ends instead of retrying forever. A client-only mod difference never refuses; only the
identity dimensions and the state-bearing mod rules above do. Capability negotiation is not part of this
block yet: the future member is additive (an unknown capability is ignored by a peer that does not know
it), and its degradation rules belong to the adapter capability catalog's stages 2-3.

## Related reading

- [The mod API contract](mod-api.md)
- [The modification policy](modification-policy.md)
- [Glossary](glossary.md)
- [Send a message](../how-to/send-a-network-message.md)
- [Protocol messages](protocol-messages.md)

---

[Documentation](../README.md) > [Reference](README.md) > Mod networking and session compatibility
