# Step 0 — the working mode

Measured history: [why.md](why.md).

## The round opens here

- First act: `tools/act.ps1 -Step 0`; it opens the record and prints this file in full. A step printed before it is
  void; a truncated print is repeated.
- A turn ends only when: the item is finished; the user must decide; a destructive or other-affecting action needs
  confirmation; or a subagent runs.

## Between those ends: tool calls

- No progress reports, no lists of what remains. Test: if what was last written describes a result and no call
  follows, delete it and make the call. Answering the user does not end the turn.

## Purpose before depth

- Rules are boundaries, not maximization targets: purpose and impact set depth. A clear path runs as one chain; an
  uncertain link is split; a question gets an answer, not a work item. When the next step would be a guess, say what is
  known and what decision is needed.

## One work item, one chain

- Read → judge → change → build → gates → suite → commit → deploy → verify on the running game, no report between
  links. A red gate, compile error, dirty tree or hard fixture is a reason to continue, never to stop, revert, weaken a
  check or declare done. Progress is a judged row, a fixed defect, a moved ticket or a green gate.

## Reading the rules

- Read the step you are about to work in, both files, in full, at entry - every round; a head, tail or piped print is
  not a read. Enter it with `-Intent` or the printer refuses. A correction lands where it is read, in checkable words,
  this round.

## The item's own list

- The step's constraint says what class of work this is; the ITEM's list says what it will be held to: `-Rules
  "<clause>; ..."` (three at least, twelve characters each) into the gitignored `.acceptance/work-item-rules.json`,
  answered at the end with `-Verdicts "kept (where it held); broken (what broke); ..."`. A bare `kept` is refused; a
  broken clause is named, never rounded up.
- The commit hook (`tools/check-item-rules.ps1`) refuses an unanswered list and prints the broken ones - the fallback,
  not the point.

## The precheck, when the item touches source

- The list catches forgetting, not knowing and doing anyway: `-Precheck "<origin file:line -> caller -> scope ->
  player>"` records the moment, the client count and how many `src` files were already dirty. The note needs two
  `file:line` anchors.
- The commit hook refuses while a changed `src` file is newer than the timestamp, while the recorded count was not
  zero, and while an anchor names a file or line the tree does not have. A check taken over a dirty source needs one
  verdict saying so.

## The documents outrank the plan

- Before touching a surface, read the page that owns it: design corpus, ticket, recipe or tool contract; where a plan
  or habit disagrees, the page wins and the plan is rewritten. Check every name it states against the game's own data;
  a missing fact is read before work starts.
