# Block-break first-writer-wins dual-side runtime confirmation

- Status: Done
- Acceptance (20261001-x): rows 1–5 pass — two senders broke one cell in both orders and once concurrently; the host refused the second report and the loser's drop was destroyed on its own client, while the winner's drop was claimed by every peer; the reverse round (guest first, host 800 ms late) showed the host applying the guest's write.
- Priority: High
- Category: Final acceptance

Dual-side runtime confirmation of first-writer-wins block-break behavior.

## Verification by build

- **2026-10-01, build `725fe0f4d`**. Cases — 5 passed. Host-vs-guest rounds R3/R4: both ends executed the break on a solid cell (`blockBefore` 9→0 and 6→0). The host's own write is the one it kept, and it refused the other sender's report (row 2). One `refused` verdict per race round and no duplicate accept/relay: `[BlockBreak] <third-client>'s break report refused (the cell's break belongs to another writer) — 1 block drop(s) … rejected` at 21:04:16.943 and again at 21:05:13.781, one line each; the accepted side in R8 is the applied write above. Loser, guest side: `[ItemReject] block drop third-client-item-3 (scrapmetal) refused — destroying the local copy`, and in R3 `[ItemReject] block drop third-client-item-2 (plasticchunk) refused …`. Host side of the same rounds: `1 block drop(s) + 0 building drop(s) rejected`. R8: the guest's write went first (tag A: `blockBefore` 2→0) and the host's late write landed on the already-air cell (tag B: 0→0). The host applied the guest's write (`op=29 … OnBlockSet Committed(1)`, 21:09:09.144) and the third client saw that write.
  - Passed — A third peer sees exactly one result.
