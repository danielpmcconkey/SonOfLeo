# Sixth build (montecarlo-build-6): the money search — names

Named from `Specs/Behavioral/MonteCarlo.md` alone, as edited at 4b9b722 (REQ-MC-3.22, 12.4 *The search*, 12.14). No
file under `Src/`, no design or build report, and no existing test body was read. Existing test *names* were read, and
the first lines of the existing test files (module header, comment, `open`s, collection attribute) for the conventions.
Each name is committed as a failing placeholder. "F6-C*n*" is a concern at the end of this file.

## Names: `Tests.Isolated/MonteCarlo/MoneySearch.fs`

| Name | REQ / source | Score |
|---|---|---|
| `REQ-MC-12.4 whichever grid amount is the least to pass, every amount below it failing and every amount above it passing, the search gives that amount as the Requirement and tests at most one, plus the base-2 logarithm of the grid's size rounded up, plus the confirmation count amounts` | 12.4 The search | 90 |
| `REQ-MC-12.4 on $50,000 steps to a $3,000,000 ceiling with a confirmation count of 2 and exactly the amounts from $2,000,000 up passing, the search tests $3,000,000, $1,450,000, $2,200,000, $1,800,000, $2,000,000, $1,900,000 and $1,950,000 in that order, then $2,050,000 and $2,100,000, and no other amount` | 12.4 The search, Example (F6-C1) | 94 |
| `REQ-MC-12.4 with an even number of grid amounts between the greatest known failure and the least known pass, the search tests the lower of the two middle ones next, the first halving counting zero among the amounts between` | 12.4 lower of two middles; none yet, below zero (F6-C1) | 90 |
| `REQ-MC-12.4 on bands of uneven steps, the search halves by grid position: the amount it tests next has as many grid amounts on one side as on the other, or one fewer below, whatever the dollars between them` | 12.4 midway by grid position | 91 |
| `REQ-MC-12.4 a search in which every grid amount passes tests zero itself before giving a Requirement of zero, then confirms the amounts directly above zero` | 12.4 The search | 88 |
| `REQ-MC-12.4 a search in which only the ceiling passes gives the ceiling as the Requirement after testing the amount directly below it and finding it fails, and confirms nothing` | 12.4 the ceiling itself has passed | 91 |
| `REQ-MC-12.4 a search that fails at its ceiling is unreachable after testing exactly one amount, the ceiling` | 12.4 tests nothing else | 95 |
| `REQ-MC-12.4 a search runs each amount's Lives at most once, though the halving, the confirmations and a resumed search all come to it` | 12.4 Only the amounts tested are simulated (F6-C3) | 88 |
| `REQ-MC-12.4 a search none of whose confirmations fails has a result, passing or failing, for each of the configured number of grid amounts directly above its Requirement, and has tested above them only amounts the halving came to` | 12.4 the configured confirmation count | 88 |
| `REQ-MC-12.4 where fewer grid amounts than the confirmation count lie between the least passing amount and the ceiling, the search confirms those and gives that least passing amount as the Requirement` | 12.4 fewer where the ceiling comes first | 88 |
| `REQ-MC-12.4 a confirmation amount the halving already found passing counts toward the confirmation count, and no further amount is tested in its place` | 12.4 grid amounts directly above it (F6-C3) | 91 |
| `REQ-MC-12.4 with a confirmation count of zero, the search tests nothing after the halving ends and gives the least amount the halving found passing as the Requirement, though the amount directly above it would fail` | 12.4 a count of zero confirms nothing | 93 |
| `REQ-MC-12.4 every configured confirmation amount is tested even when a lower one has failed` | 12.4 the greatest failing confirmation (implied) | 91 |
| `REQ-MC-12.4 after a failing confirmation the search resumes with the grid amount midway between that failure and the ceiling, and its Requirement is the least passing amount above the failure, not the amount that was being confirmed` | 12.4 the search resumes (F6-C2) | 92 |
| `REQ-MC-12.4 when both of two confirmation amounts fail, the search resumes above the greater and tests nothing more below it` | 12.4 greatest failing confirmation | 91 |
| `REQ-MC-12.4 when the greater of two confirmation amounts fails and the lesser passes, the Requirement is above the greater, not the lesser` | 12.4 greatest failing confirmation | 92 |
| `REQ-MC-12.4 when the lesser of two confirmation amounts fails and the greater passes, as does every amount above it, the Requirement is the greater` | 12.4 the search resumes | 92 |
| `REQ-MC-12.4 a failing confirmation directly below the ceiling gives the ceiling as the Requirement` | 12.4 the search resumes; the ceiling has passed | 93 |
| `REQ-MC-12.4 the least passing amount a resumed search finds is confirmed by the full confirmation count in its turn, and a failure there resumes the search again above it` | 12.4 as before | 90 |
| `REQ-MC-12.4 every tested amount that failed above a tested passing one is reported, whether a confirmation or a resumed halving tested it, and no amount that passed or was not tested is` | 12.4 Unreachable: every tested amount that fails | 92 |
| `REQ-MC-12.4 an amount that would fail above the confirmations, never tested, is not reported and leaves the Requirement as it is` | 12.4 Only the amounts the search tests | 90 |
| `REQ-MC-12.4 the Available search tests the Available ceiling first and never an amount above it, while the Total search tests the ceiling first and halves the grid below that` | 12.4 The ceilings; The search | 91 |
| `REQ-MC-12.4 an Available search failing at the Available ceiling tests that one amount, and the Total search still halves to its Requirement` | 12.4 Unreachable: the other search is unaffected | 91 |
| `REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search confirms its least passing amount on the amounts directly above it even when they lie above the Available ceiling` | 12.4 The ceilings: one search runs to the ceiling | 87 |
| `REQ-MC-12.4 where the Projected Split's locked funds are zero, no amount is tested but those of the one search from the ceiling` | 12.4 The ceilings: one search serves both | 88 |
| `REQ-MC-12.4 the amounts tested under each correlation value follow from that value's own outcomes: changing the other value's outcomes changes none of them` | 12.4 The search runs under each correlation value | 92 |
| `REQ-MC-12.4 a search failing at its ceiling under one correlation value is still halved to its least passing amount under the other` | 12.4 The search runs under each correlation value | 90 |
| `REQ-MC-3.22 REQ-MC-12.4 with no confirmation count given, the confirmation count is 2` | 3.22 default | 94 |
| `REQ-MC-3.22 REQ-MC-12.4 a given confirmation count is the value used, replacing the default of 2` | 3.22 | 90 |
| `REQ-MC-3.22 REQ-MC-12.4 a confirmation count of zero is accepted and is the value used` | 3.22 zero or more | 93 |
| `REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a negative confirmation count fails the Run before any Life is simulated with an error naming the confirmation count` | 3.22 (F6-C5) | 93 |
| `REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a confirmation count that is not a whole number fails the Run before any Life is simulated with an error naming the confirmation count` | 3.22 (F6-C5) | 93 |
| `REQ-MC-14.7 a confirmation count the configuration omitted is printed as 2, marked default` | 14.7; 3.22 | 93 |
| `REQ-MC-12.4 REQ-MC-14.1 the report gives a share, a verdict or a place in the failing amounts to no grid amount its search did not test` | 12.4 an amount it does not test has no shares | 88 |
| `REQ-MC-12.4 REQ-MC-14.1 the report says each Requirement is the least passing amount found by halving the grid and confirmed on the configured number of amounts above it, and nowhere says that every larger amount passes` | 12.4 found by bisection and confirmed above (F6-C8) | 85 |
| `REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's search never tested, the report never prints under that value the other value's shares, or shares of zero` | 12.4; 14.1 (F6-C4) | 84 |
| `REQ-MC-12.14 two tested amounts with untested grid amounts between them are named when a share moves the wrong way between them by more than two standard errors of the difference` | 12.14 every pair of tested amounts | 93 |
| `REQ-MC-12.14 a grid amount the search did not test is in no named pair, though its neighbours were tested` | 12.14 tested amounts | 89 |
| `REQ-MC-12.4 on the invented exemplar, each search whose results, had every grid amount been tested, would pass at every amount above the least that passes gives the same Requirement as testing every grid amount does, and at least one search is such a search` | 12.4 | 89 |
| `REQ-MC-12.4 on the invented exemplar, each amount a search tests has the same Life-by-Life outcomes and verdict as when every grid amount is tested` | 12.4; 12.2 | 92 |
| `REQ-MC-12.4 on the invented exemplar, a search with no failing confirmation tests at most one, plus the base-2 logarithm of its grid's size rounded up, plus the confirmation count amounts, where testing every grid amount tests its grid's size` | 12.4 | 90 |

## Names: `Tests.Integrated/MonteCarlo/MoneySearchStored.fs`

| Name | REQ / source | Score |
|---|---|---|
| `REQ-MC-12.4 a stored Run holds a grid point for every amount its searches tested and for no other grid amount` | 12.4 Only the amounts tested are stored | 93 |
| `REQ-MC-13.2 REQ-MC-13.4 REQ-MC-12.4 a Run given a confirmation count other than the default, re-run from its stored inputs, tests exactly the amounts the recorded Run tested` | 13.2; 13.4; 3.22 | 91 |
| `REQ-MC-13.7 REQ-MC-12.4 under one correlation value alone, with untested grid amounts above and below it, progress gives as a candidate's Requirement the amount that value's search found, with the shares stored for that amount` | 13.7 (F6-C6) | 91 |
| `REQ-MC-13.7 REQ-MC-12.4 progress lists every tested amount that failed above a tested passing one, and no grid amount without a stored grid point` | 13.7 (F6-C6) | 91 |
| `REQ-MC-13.7 REQ-MC-12.4 once both correlation values are stored but not the measurement, at a Requirement one value's search never tested progress never gives under that value the other value's shares, or shares of zero` | 13.7; 12.4 (F6-C4) | 84 |
| `REQ-MC-12.14 REQ-MC-13.7 progress names a wrong-way pair of stored amounts that have untested grid amounts between them` | 12.14; 13.7 | 91 |

## Name review (step 7)

**Not independent.** The session had no tool to spawn a grader agent, so the test agent applied
`Skills/TestNameReview/references/grader-prompt.md` to its own names. The scores above are self-given, on the final
names. An independent pass is still owed.

Findings, and what was done:

1. *Bound on the number tested* — "tests far fewer amounts" has no number. Now the exact worst case, one (the ceiling)
   plus ⌈log₂(grid size)⌉ plus the confirmation count; checked against a small model of the spec's rule for every
   boundary on every grid of 2 to 200 amounts, where it holds and is reached. The bound is universal over the boundary, not
   one instance.
2. *The worked example* — asserts order as well as the set. It is an instance on purpose: the instance is the spec's own.
3. *Uneven bands* — "bisects by position" named the mechanism. Now says what is true of the amount tested next.
4. *Requirement of zero, and at the ceiling* — the answers alone are met by never testing the last neighbour; each name
   now requires the deciding neighbour (or zero itself) to have been tested.
5. *Confirmation count* — "tests the confirmation amounts" was one-sided. The name now also denies testing extra
   amounts above them. The cut-short, already-tested and zero-count cases have their own names.
6. *Failing confirmation* — drafted as one name, "resumes above and finds the right Requirement": three conditions
   (lesser fails, greater fails, both fail) that separate different wrong implementations. Split into parallel names.
7. *Failures above a pass* — "is reported" was one-sided; closed with "no amount that passed or was not tested is". The
   untested failure has a name of its own because the old search reported it.
8. *Correlation values* — "searched separately" is unfalsifiable from outside. Now a claim about which outcomes the
   tested amounts depend on.
9. *End to end* — "matches the walk where it is monotone" passes emptily when no search is monotone; the name now
   requires at least one that is.
10. *Shares at a Requirement the other correlation value never tested* (84, both files) — left deliberately weak: it
    forbids wrong figures without saying which figure is right, because the spec contradicts itself (F6-C4). To be
    strengthened when that is ruled.
11. *Report wording* (85) — wording is a soft thing to hold; kept because the old sentence is now false.
12. *Reads each amount once* (88) — the condition is awkwardly worded but it is one universal claim; kept.

Uncovered clauses, left unnamed on purpose: the candidate's Requirement as the larger of the two values', unreachable
under either, the grid's amounts, the bands' faults, and 12.14's formulas (existing names); the count stored with the
Run's configuration (existing 13.2 names say every configured value, value for value; the re-run name exercises it);
`estimate` (no requirement, F6-C7); the *Why* and *Resolution* notes.

## Existing names the new spec contradicts

Candidates for renegotiation; nothing was changed.

1. Search.fs `REQ-MC-12.4 the Available search tests no grid amount above the Available ceiling, while the Total search
   tests every grid amount to the ceiling` — the second half is false. Superseded by the new Available/Total name: retire.
2. Search.fs `REQ-MC-12.4 every grid amount failing above a passing one is reported, each of two separate cliffs
   included` — "every tested amount"; a cliff beyond the confirmations is never seen.
3. Report.fs `REQ-MC-12.4 REQ-MC-14.1 the report lists every grid amount that fails above a passing one` — "every tested
   amount".
4. MonteCarloResume.fs `REQ-MC-13.7 progress reports, for each candidate finished under a set and correlation value, …
   and every failing grid amount above a passing one` — "every tested amount that failed".
5. MonteCarloResume.fs `REQ-MC-13.7 under one correlation value alone, progress gives as a candidate's Requirement that
   value's least grid amount at and above which every grid amount passes` — "every tested amount" (F6-C6).
6. MonteCarloResume.fs `REQ-MC-13.7 REQ-MC-12.4 progress gives as a candidate's Requirement the stored second-band grid
   amount at and above which every grid amount passes, …` — the same.
7. Sanity.fs `REQ-MC-12.14 on any two of a search's grid amounts, a bankruptcy share that rises …`, its Stress-free
   sibling, and `REQ-MC-12.14 on the invented exemplar, … no pair of grid amounts moves …` — "tested amounts".

True only on some set-ups, so the names may stand but step 9 must check the bodies' grids and confirmation count:

8. Search.fs `REQ-MC-12.4 a candidate passing at 100 and 120 upward but failing at 110 has a Requirement of 120, not 100`
   — holds only if the halving lands on 100 with a count of at least one, or never lands on 100.
9. Search.fs `REQ-MC-12.4 a grid amount failing above a passing one under the second correlation value only is reported`
   — only if that amount is tested.
10. FiTestOrchestration.fs `REQ-MC-12.12 the parameter-uncertainty sensitivity reports replay results, test-set shares and
    cliffs …` — the same.
11. Report.fs `REQ-MC-14.1 REQ-MC-12.6 at each Requirement and correlation value the validation-set and test-set shares
    are each computed from that Future set's Lives alone, …`, the 14.1 bankruptcy- and Stress-free-share names "under
    each correlation value", and MonteCarloResume.fs's two "shares at them" / "once both correlation values" names —
    depend on F6-C4.

## Concerns

- **F6-C1 The worked example contradicts the rule.** The rule starts with no known failure, "none yet, below zero", so on
  the example's grid (61 amounts, zero at position 0, the ceiling at 60) sixty amounts lie between, and the lower of the
  two middles is position 29, **$1,450,000**. The example says $1,500,000, then $2,250,000, which is what follows if zero
  is treated as the known failure. By the rule the order is $3,000,000, $1,450,000, $2,200,000, $1,800,000, $2,000,000,
  $1,900,000, $1,950,000, then $2,050,000 and $2,100,000: nine amounts, the example's "about nine". By the example's
  start it is eight. Both give $2,000,000. The names follow the rule. Proposed: correct the example's figures.
- **F6-C2 Where a resumed search ends.** "The search resumes between it and the ceiling" throws away passing amounts
  already known above the failure. In the example, if $2,100,000 also failed, the search would next test $2,550,000,
  though $2,200,000 is known to pass. Resuming below the least known pass above the failure would test fewer amounts,
  and can give a different Requirement when results are not monotone. The names follow the text (the ceiling).
  To be ruled: is "the ceiling" meant?
- **F6-C3 Amounts met twice.** The spec does not say what happens when a confirmation, or a resumed halving, comes to an
  amount already tested. (It happens: with the boundary one position lower or higher, the halving has often tested the
  amount directly above.) Read as: its known result is used, it counts toward the confirmation count, it is not
  simulated or stored twice. Nor does the spec give the confirmations' order among themselves; since all of them are
  tested it cannot change a result, and the example's name takes them from the lowest up.
- **F6-C4 Shares at a Requirement one correlation value never tested.** The biggest one. Each correlation value is
  searched on its own and the Requirement is the larger. The value with the smaller one may never have tested the larger
  amount. But REQ-MC-14.1 wants, at each Requirement "under each correlation value", the validation shares, median Years
  Short and replay results; REQ-MC-12.6 reports the test shares "beside the validation figures" under both values; and
  REQ-MC-13.7 gives "the shares at them" once both values are done and before the measurement. REQ-MC-12.4 now says an
  untested amount "has no shares". It also means nothing has shown that the Requirement passes under the other value,
  which the old walk guaranteed. Choices: (a) test the larger Requirement under the other value too (in the
  measurement unit), and say what happens if it fails there; (b) have the measurement simulate the validation set there
  for the report only; (c) report "not tested". Recommended: (a) or (b); (c) leaves holes in the report's main table.
- **F6-C5 A bad confirmation count.** The spec says the count is "a whole number of zero or more" but, unlike the bands
  and the ceilings, never says that another value fails the Run before any Life, naming it. REQ-MC-3.1 covers only
  missing and unrecognised items. The names assume the same treatment. Proposed: add the sentence to REQ-MC-12.4.
- **F6-C6 REQ-MC-13.7 is stale.** It still says a Requirement under one value is the "least amount at and above which
  every grid amount passes" and lists "every failing grid amount above a passing one". Neither can be known from the
  tested amounts. With "tested amount" for "grid amount" both are right: the least tested amount at and above which every
  tested amount passes is always the search's Requirement, since every amount tested above it passed and the amount
  directly below it failed. That reading also still fits Runs stored by the old walk.
- **F6-C7 Nothing in the spec covers `estimate`.** No requirement mentions the command (the only `estimate` in the spec
  is the annual plan's method), so no test of it can be named. `progress`'s hours left is specified, as the mean Lives of
  the stored units of the same kind; that stays valid, but an unreachable search now runs one amount rather than a
  whole grid, so units of one kind may differ more and an early figure be further off. If `estimate` matters, it needs
  a requirement: which amounts it assumes per search, and how it treats Lives stopped early.
- **F6-C8 The report's wording has no requirement.** §14 does not ask the report to say how a Requirement was found, or
  that untested amounts have no shares. The names rest on REQ-MC-12.4 ("found by bisection and confirmed above"; "has no
  shares"). Proposed: a sentence in REQ-MC-14.1.
- **F6-C9 "Least amount that passes" is not always what is reported.** REQ-MC-12.4 defines each Requirement as the least
  amount that passes. After a failing confirmation the reported amount is above a lower one that passed, and an untested
  amount may pass below or fail above. The definition holds only where results are monotone; the procedure is what the
  names test. Proposed: say the Requirement is the amount *The search* gives.
- **F6-C10 "Every rule that walks the grid" is stale.** *The grid* lists the failing amounts, REQ-MC-12.14, "the report's
  curve" and `progress` as walking every grid amount; they now read only tested ones. And no requirement in §14
  describes a curve over grid amounts (REQ-MC-14.2 charts Requirements over candidates), so whether some chart should
  draw gaps, joins or points cannot be said or tested from the spec.
- **F6-C11 The one search and the Available ceiling.** With locked funds zero, the one search's confirmations can lie above
  the Available ceiling. If the least pass is at or just below the Available ceiling and a confirmation above it fails,
  the Requirement moves above the Available ceiling and the Available Requirement becomes unreachable, though a search
  of its own would have passed at that ceiling. This follows from the text, and a name covers the confirmations
  running past it; flagged as a consequence that may not be intended.
- **F6-C12 REQ-MC-12.14 sees much less.** It now has only about nine amounts a search, clustered at the boundary, many of the
  failing ones decided early on few Lives. A wrong-way move elsewhere is no longer detected. That is Dan's decision as
  quoted, not an error, but "More money never makes a candidate worse" is now checked only there.

## Independent review (step 7, by an agent that had not seen the reasoning or the Src)

It read only the grader prompt, the requirement text as edited (spec-edits F6-1 to F6-7) and the names. 39 of the 47
names scored 90 or more. Every finding was taken before any Src was written; the tables above keep the first drafts.

| Score | Name (as drafted) | Weakness | Now |
|---|---|---|---|
| 72 | `progress` at a Requirement one value never tested "never gives..." | silence satisfies it | "progress says that value has no shares there, and gives neither..." |
| 74 | the report at such a Requirement "never prints..." | omission satisfies it | "prints ... that value's own measurement ... over all N Lives" |
| 78 | "a search none of whose confirmations fails has a result, passing or failing" | contradicts itself | "gives a Requirement only when the configured number of grid amounts directly above it ... were tested and passed" |
| 80 | the report gives no share to an untested amount | the measurement's figures are such a share | "apart from the measurement's figures at a Requirement" |
| 84 | fewer amounts than the count below the ceiling | false if one fails | "all passing" added |
| 86 | the greater of two fails | a bound, not an amount | "the Requirement is the least of those" |
| 87 | a stored Run holds a point for every tested amount | a Run-wide union satisfies it | "for each candidate, Assumption Set, correlation value and search" |
| 88 | after a failing confirmation | true only where monotone above; "midway" loose | both stated |

Uncovered clause found: REQ-MC-12.6's validation Lives at a Requirement one value's search never tested. Name added.
