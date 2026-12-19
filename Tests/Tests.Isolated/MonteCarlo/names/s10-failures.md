# Slice 10 — tests failing against the Src

No test fails against the Src. Every slice 10 name (97) and every name carried here (20) has a body; 115 pass.

Two tests are left failing on purpose, as `Assert.Fail` naming the concern: their names cannot be reached (step 9,
s10-step9-concerns.md C-1 and C-2). Neither is a Src defect.

| Test | Observed | Expected | Why |
|---|---|---|---|
| `REQ-MC-11.1 rent reduces the Funded Ratio's present value from its level in the month, a price-indexed rent growing at expected inflation` (FundedRatio.fs) | `Assert.Fail` (step-9 concern). | — | **Name.** REQ-MC-3.18 makes rent fixed nominal; no price-indexed rent can be configured, and the Src (rightly) takes rent as a fixed nominal flow. |
| `REQ-MC-9.1 a Retirement Life given a policy other than the baseline makes that policy's withdrawals in each month, not the baseline's` (RetirementLife.fs) | `Assert.Fail` (step-9 concern). | — | **Name.** REQ-MC-9.1: version 1 implements the baseline policy only; nothing can give a Life another policy. |

The plan's known PlanDidNotConverge (the health credit across the Medicaid limit before 59½, /tmp/mc/cliff-fix.md) was
not met by any test: the plain household has no healthcare cost unless a test gives it, and the marketplace Lives
keep their income above the Medicaid limit (about 150% of the poverty line).
