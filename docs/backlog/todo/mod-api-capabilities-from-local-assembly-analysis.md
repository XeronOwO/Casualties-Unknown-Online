# Reusable Mod API capabilities need a grounded capability review

- Status: Todo
- Priority: High
- Category: Mod API / author experience
- Source: Owner feedback, 2026-12-27

## Goal

Use dnSpyEx to inspect locally available compiled Mod assemblies and identify reusable capabilities that CUO should expose to future Mod authors. Implement the worthwhile framework APIs that emerge from the analysis without porting or implementing any analyzed Mod.

## Scope

1. Follow each candidate behavior from its entry point through game calls, saved state, callbacks, assets and multiplayer-sensitive effects.
2. For each candidate, identify the author need, repeated or framework-owned plumbing, required authority and lifecycle, and a public contract that fits CUO's architecture.
3. Distinguish general capabilities from behavior tightly coupled to one Mod. Implement the selected general capabilities with focused tests and author-facing documentation. Record a concise reason when a plausible candidate is intentionally not exposed.
4. Do not copy decompiled implementation code, reproduce Mod-specific assets or content, or build a CUO version of an analyzed Mod.
5. Keep source paths, package identities and package-specific implementation details out of tracked tickets, examples, commits, evidence and published documentation. Track only the generic capability and contract decisions needed by CUO authors.

## Design

The current design reference is [docs/design/cross-cutting/surface-composition.md](../../design/cross-cutting/surface-composition.md). It supplies the shared authority, lifecycle and player-facing surface boundaries for this ticket.

## Acceptance

1. The local assemblies are examined with dnSpyEx, and a complete set of relevant candidate capabilities is traced far enough to assess reusability, authority, persistence and lifecycle.
2. Each candidate receives an evidence-based decision to expose, defer or decline. The decision record contains no package name, local path or identifying details.
3. Every selected API is implemented as a reusable Mod contract, with tests that cover its normal use and relevant failure or lifecycle path.
4. API documentation and examples explain how an independent Mod author uses the new contract. No analyzed Mod is migrated, ported or implemented as part of this work.
