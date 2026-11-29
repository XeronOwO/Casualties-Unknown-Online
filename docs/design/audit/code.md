# Code audit: the corpus against the code, both directions

The ticket audit (`README.md`) checks every ticket against the code and the corpus. This ledger is the other axis: it takes
the CORPUS page by page and checks its rules against the code, in both directions —

- **code → page**: a detail the code has and the page does not state (a threshold, a state, a field's meaning) is added to
  the page;
- **page → code**: every rule the page states is found in the code, or the disagreement is judged: `page-wrong` (the page is
  corrected), `code-drift` (a ticket is filed, with the rule, the code and the difference), or `needs-decision` (the
  question goes to the user with both sides quoted).

## Verdicts

| Verdict | Meaning |
|---|---|
| `agrees` | the code implements the rule as the page states it |
| `page-wrong` | the page overstates, understates or misnames what the code does; the page is corrected in this cycle |
| `code-drift` | the code contradicts a rule the page holds from a record; a ticket is filed rather than the code changed |
| `needs-decision` | the records do not settle which side is right; the user is asked with both sides quoted |

## Audit by area

- [Mechanics](code-mechanics.md) (65 rows)
- [Items](code-items.md) (27 rows)
- [Player-facing surfaces](code-surfaces.md) (38 rows)
- [Authority and state model](code-model.md) (36 rows)
- [Cross-cutting rules](code-cross-cutting.md) (43 rows)
- [Implementation walkthrough](code-implementation.md) (26 rows)
