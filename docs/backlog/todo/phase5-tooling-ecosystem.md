# Mod developer tools and diagnostics

- Status: Todo
- Priority: Medium
- Category: Mod API / tooling

## Design

Use the custody rules in `docs/design/model/item-custody.md` as a sample mod's test contract and the
authority rules in `docs/design/model/authority-and-judgement.md` for tests of host-only operations.

Start with a minimal mod template that builds against the public API, a test host that runs without
game assemblies, and diagnostics for manifests, dependencies and invalid content. Reuse the loader's
rules. A mod author should be able to build the sample in a fresh directory and see an actionable
diagnostic for a bad declaration or dependency without launching Unity.

Next cover packaging, install conflicts, API reference generation and diagnostics for support.
Mod distribution, automatic installation, a compatibility database and dedicated hosting depend
on actual distribution or public hosting needs.
