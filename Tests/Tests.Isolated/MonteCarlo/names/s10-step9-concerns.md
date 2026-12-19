# Slice 10 — step 9 concerns

Step 7 (the name review made before the Src was read) is recorded in s10-name-review.md. These are the concerns found
writing the tests. None changed what a name asserts; where the way a test reaches its behaviour is not the obvious one,
it says so.

- **C-1 (name): the price-indexed rent name cannot be reached.** `REQ-MC-11.1 rent reduces the Funded Ratio's present
  value from its level in the month, a price-indexed rent growing at expected inflation` describes a rent that grows
  with prices; REQ-MC-3.18 makes every rent amount fixed nominal from its start month, and the configuration has no
  indexation for it. Left failing (`Assert.Fail`). Suggested rename: `REQ-MC-11.1 rent reduces the Funded Ratio's
  present value as a fixed nominal flow, discounted at the nominal rate`. Related reading: `FundedRatio.scheduleFor`
  subtracts each later month's scheduled rent (a schedule's later step included), while the Funded Ratio's definition
  starts the flows "at their levels in the Life in that month"; for a fixed nominal schedule known in advance the Src's
  reading seems the intended one, but the spec does not say so.
- **C-2 (name, mine): the 9.1 name cannot be reached in version 1.** I reworded the drafted `... withdraws as that
  policy decides` to `... makes that policy's withdrawals in each month, not the baseline's` in the step-7 review; both
  need a second policy, and REQ-MC-9.1 says version 1 implements the baseline only. Left failing (`Assert.Fail`).
  The reachable part (every Life records the policy and parameters it ran under) is covered by the other 9.1 names.
  Suggest the name be withdrawn or carried to the version that adds a policy.
- **C-3 (Src, possible defect, no name): a short Horizon fails the runner's Future tables.** `LifeRunner.futureFor`
  generates the Future from the as-of month to the Horizon only; `FutureTables.build` then projects every rules row
  the household needs, including a Person's AWI-indexing year after the Horizon, and fails: the plain household with
  the Horizon at 60 (January 2030) gives "Rules row socialSecurity.awi for 2038 needs the Life's inflation through
  2030-02". A configuration with a Horizon before the spouse's indexing year cannot run. The runner and replay tests
  use the Horizon at 80; the WorkingLife.fs carried tests use a 720-month Future for the same reason.
- **C-4 (harness): compile order.** The carried names stay in their files (ruling 6). Five of those files compiled
  before the Life harness (Rescale.fs) and were moved after ReplayLife.fs in Tests.Isolated.fsproj (Replays,
  FiTestOrchestration, SocialSecurity, AssetClassReduction, TaxSettlement; nothing else depends on them). WorkingLife.fs
  and RetirementMonth.fs are used by the harness, so their carried tests have their own: WorkingLife.fs lives the
  Retirement Life through `Life.runRetirementOn` on its own working-month harness; RetirementMonth.fs's Lump Sum name
  reads `FundedRatio.presentValue` on its context. The perturbation `Check` moved from Rescale.fs to WorkingLife.fs
  so all of these can use it.
- **C-5 (reach): carried "nothing is paid after the Retirement Date" names.** Read through the household's total money
  (every account and household cash) month by month in a Retirement Life with every return zero, nothing charged and
  the test's money replaced by household cash alone: any salary, deferral, match, contribution, bonus or vesting would
  raise it. Where the Retirement Date's year had wages, the months are cut before December (the settlement of the tax
  on them), or compared from January on. Each also shows the same flow paid in a working month, where one exists.
- **C-6 (reading): Years Short of a Life that reaches the Horizon.** The outcome has `bankruptcy = None`, not a Years
  Short of zero; the tests read None as zero, as the spec's "zero for a Life that reaches the Horizon".
- **C-7 (reading): the Funded Ratio at the Horizon's last month is always fully funded** (nothing remains to fund after
  it, so the present value is zero). A replay window cut at the Horizon is therefore judged on an infinite ratio; the
  replay Funded Ratio name is tested with a window ending before the Horizon.
- **C-8 (reading): Futures under two correlations share their stock draws.** Under one Assumption Set, Future n's stock
  returns are the same at -0.3 and 0.3; the bond returns differ. The 12.2 name ("the two correlation values' Futures
  differ") holds; it is asserted on the bond series and the whole Future.
- **C-9 (Src, observation): `replayWindow` is None for a replay that is neither bankrupt nor lives to its window's
  end** (history ending first). The FI test only asks replays whose history covers the window, so no name reaches it.
- **C-10 (count): 20 carried names, not 19.** The 19 in the s*-carried.md tables carried to slice 10, plus slice 9's
  `REQ-MC-9.2 a plan is made in each January after the Retirement Date and in the Retirement Date's month, and in no
  other month` (s9-step9-concerns.md C-3). All 20 are written, their Skip removed.
