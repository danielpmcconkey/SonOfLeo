# Slice 11: step 9 concerns

## From the independent name review (step 7), not added here

Uncovered clauses of a requirement another slice owns (REQ-MC-14.1, slice 13: the report). Not
named in slice 11; slice 13's namer should cover them:

- "the Projected Split", per candidate, under the deciding set and each other set.
- "each replay's result", at the Available and the Total Requirement, under each correlation value.
- "The Start State's Portfolio by tax treatment."

The grader also noted that the waiver of the generator-interface requirement of spec section 5
says "The two switches are tested", and that only one switch (parameter uncertainty) appears in a
slice 11 name. The other switch (fat tails) is a generator matter (slice 2), not the FI test's.

Kept against the grader's rewrite, by the slice ruling: `REQ-MC-12.2 a candidate with no replay
start month covering the window passes or fails on the bankrupt and Stress-free shares alone`.

## Step 9 (after reading the Src)

No committed name is aimed wrong. Notes for the reader:

- Six names are carried to slice 10 (`s11-carried.md`): they claim what the real Life runner does with a request.
- The stand-in Lives (`Tests/Tests.Isolated/MonteCarlo/FiTestStubs.fs`, new, compiled before
  HouseholdConfiguration.fs so the carried slice 3 and 5 tests can use it) answer each request with an outcome the test
  chooses and record every request. Several names ("Lives receiving scheduled benefits", "rescaled to the tested pair",
  "from its own state, not rescaled") are shown through the request the orchestration makes (its variant, pair,
  source and n); that the Life honours the request is slice 10's.
- `REQ-MC-12.12 the curve is the same with every sensitivity as with none`: parameter uncertainty has no switch in
  the Src (it always runs), so "none" is a Run without the alternate rules set and spouse's income; the
  parameter-uncertainty sensitivity runs in both.
- Replays are lived only under the first correlation value (their history does not depend on it, and their starting
  Life is the first correlation's median, REQ-MC-12.3). The replay deciding a grid point and the one recorded at the
  Requirement are two requests for the same Life (`stopAtWindowEnd` true, then false); the 12.7 "one replay Life"
  name counts the deciding requests.
