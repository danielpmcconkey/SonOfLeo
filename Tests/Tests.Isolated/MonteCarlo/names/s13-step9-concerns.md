# Slice 13 — step 9 concerns

## Applying the independent name review (step 7, before the Src was read)

Applied: every rewrite proposed for names scoring below 80, the parallelism fixes (Stress-free share split per
Requirement; the year-end chart's "deciding set's, not another set's"; the Assumption Set "nothing filled" negative),
and names for uncovered clauses 1–4. The build lead's slice rulings 1, 2 and 5 added three names (the excluded
account, the failing grid amounts, the year-end chart in today's dollars).

Not applied, with reasons:
- Grader's uncovered item 5 (a universal "every value filled under REQ-MC-2.7"): REQ-MC-2.7 fills one kind of value,
  the Roth contribution basis, and REQ-MC-2.1 the other (an account counted at zero). Both have names; nothing is left.
- Name 5 (Projected Split): the proposed "the two summing to the projected total" is offered on condition the
  report prints a total; REQ-MC-14.1 asks only for the split, so the rewrite takes the "that set's own, not another
  set's" form instead.
- Name 34 ("and says so"): kept by slice ruling 3.
- The "Stress-free share with its standard error" (name 9): the grader doubted the standard error. It follows from
  REQ-MC-12.6 ("each share p with its standard error"), so it is kept as its own name citing REQ-MC-12.6.
- Clauses of other slices' requirements were not given names here: REQ-MC-12.6's "a test share is reported as
  failing when it misses its threshold by more than two standard errors" and REQ-MC-12.13's percentile-Lives report
  (both slice 11's requirements).

## Step 9 (after reading the Src)

The report writer (`ReportWriters/MonteCarloReportWriter.fs`) shows the stored Run's figures; it computes only the chart
percentiles, the year-end chart's values, which candidate the year-end chart is for, and the quarter/half/three-quarters
milestones. Most report names therefore reach their claim as "the report shows the stored figure for this set,
Requirement, correlation and Future set, and not a neighbour's", which is what the report can get wrong. Three names
claim a computation the report never makes and that another slice's tests already hold; they are left failing as
placeholders:

- `REQ-MC-14.1 the reported median Years Short is the median over the bankrupt Lives only, a Life that reaches the
  Horizon not counting as zero`: the median is computed by the FI test and stored (`RequirementMeasure.medianYearsShort`);
  the report prints it. The claim is held by Search.fs, `REQ-MC-12.6 REQ-MC-14.1 the median Years Short is the
  inclusive-interpolation median over the bankrupt Lives only, Lives reaching the Horizon left out`. A report-level body
  could only echo an invented stored median. Proposed: withdraw this name as a duplicate (its "none, not zero" sibling
  is written here, because the report renders "none").
- `REQ-MC-14.3 a Life that crossed at an earlier candidate counts as crossed at every later candidate` and
  `REQ-MC-14.3 a Life that meets no candidate's Requirement counts as crossed at no candidate`: the report receives only
  the stored share crossed by each candidate (`HouseholdPath.shareCrossed`), never a Life's crossing. The claims are
  REQ-MC-12.8's, held by PathAndPosition.fs (`a Life meeting the Requirement at one candidate and missing it at the next
  still crosses at the first`, `the share crossed by a candidate counts every Life that crossed at or before it`, `a
  Life meeting no candidate's Requirement does not cross`). Proposed: withdraw both as duplicates.

How some names are reached (no change of claim):

- REQ-MC-14.5's four "which Retirement Lives" names (Total not Available Requirement, first correlation, test set, the
  deciding set) are decided by the FI test's chart phase (`FiTest.chartPhase`), not the report, which draws whatever
  Lives the Run stored for the chart. They are written through `FiTest.run` with stand-in Lives, each Life's outcome
  tagged with the request it answered. The deciding-set, first-correlation and test-set facets overlap Search.fs's
  `REQ-MC-12.3 the charts are drawn from the deciding set's Projection Lives under the first correlation value`; the
  Total-Requirement facet is new.
- `REQ-MC-14.2 each Life's available funds and countable wealth on the chart are deflated to today's dollars by that
  Life's own inflation`: the stored Projection Life already holds today's dollars (`availableToday`, `countableToday`),
  deflated before storage (no code stores them yet; slice 14). The test holds the report to showing them as stored, each
  Life with a different cumulative inflation, so a second deflation would show. The deflation itself is REQ-MC-12.8's
  and the store's.
- `REQ-MC-14.1 REQ-MC-12.12 ...` sensitivity names ("computed from Lives run with scheduled benefits", etc.): the
  computation is the FI test's (`Scopes`); the report test holds each sensitivity column to its own scope's stored
  Requirements, different from the base.
- REQ-MC-14.4's verdicts and meets flags are the FI test's (`PassRule`, `PositionCheck`), stored; the report tests feed
  stored rows consistent with REQ-MC-12.2 (strict, no two-standard-error allowance, ruling 4) and REQ-MC-12.5, with a
  row on each side of each boundary, and hold the report to them.
- `REQ-MC-14.7 the report prints every value of every Assumption Set in the Run with its set's source and date` leaves
  out each set's stock–bond correlation: the configuration overrides it, so the Run never uses it, and the next name
  says what is printed for it.

Carried here from earlier slices: `s3-carried.md`'s REQ-MC-2.8 report line is the name `REQ-MC-2.8 REQ-MC-14.8 the
report names each Investment Account left out of the Portfolio because none of its owners is the primary Person or the
spouse` (slice ruling 1): written and passing. No other `s*-carried.md` carries anything to slice 13.

Noticed, no name claims it (no change made): the "Gaps in what was read from your books" table also lists brokerage
holdings with no reported lots ("taken as bought on the as-of date"). REQ-MC-2.6's rule for lots is not a value REQ-MC-14.8
asks to be named; harmless.

## Build lead's ruling (fixer, 2026-12-18)

The three duplicate names above are withdrawn and their placeholders deleted from `Report.fs`; slice 11's tests hold
their claims:

- `REQ-MC-14.1 the reported median Years Short is the median over the bankrupt Lives only, a Life that reaches the
  Horizon not counting as zero` (held by Search.fs, the REQ-MC-12.6 REQ-MC-14.1 median Years Short name).
- `REQ-MC-14.3 a Life that crossed at an earlier candidate counts as crossed at every later candidate` and
  `REQ-MC-14.3 a Life that meets no candidate's Requirement counts as crossed at no candidate` (held by
  PathAndPosition.fs's REQ-MC-12.8 crossing names).
