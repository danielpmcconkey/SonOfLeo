# Slice 9 — placeholders carried to a later slice

Each stays as named (the contract), marked `[<Fact(Skip = "carried to slice N: ...")>]`. Slice N's test writer
un-skips and writes it.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-9.2 a plan is made in each January after the Retirement Date and in the Retirement Date's month, and in no other` | AnnualPlan.fs | 10 | Who makes the plans, and in which months, is the Retirement Life's (build plan, slice 9). |

## Written here, carried from earlier slices

The ten names carried to slice 9 (s5-carried.md: three; s8-carried.md: seven) are written in slice 9's files and
their skipped placeholders deleted from Healthcare.fs, RetirementMonth.fs and TaxSettlement.fs: REQ-MC-8.2 ×2,
REQ-MC-8.3, REQ-MC-7.9 ×2 and REQ-MC-7.10 in AnnualPlan.fs; REQ-MC-3.12 ×2 and REQ-MC-3.14 ×2 in Buckets.fs. All pass.
