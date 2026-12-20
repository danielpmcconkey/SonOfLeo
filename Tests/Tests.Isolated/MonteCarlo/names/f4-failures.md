# Fourth build (montecarlo-build-4) — tests failing against the Src

Against the Src at 04c7cd9, with the tests at 47feca5, the full suite (`dotnet test SonOfLeo.slnx --no-build`, both
connection strings set) gives:

- isolated: 1,876 of 1,877 pass;
- integrated: 1,944 of 1,944 pass.

One test fails. It is left failing. No test was weakened and no Src was changed.

| Test | Observed | Expected | Why |
|---|---|---|---|
| `PathAndPosition` `REQ-MC-12.9 with the policy not rolling the Roth employer plan into the Roth IRA, the Roth employer plan counts as locked before its owner is 59 and a half, its contribution basis included` | `[(1022700, 1327700); (1217700, 1327700)]` | `[(972700, 1327700); (1217700, 1327700)]` | **Name, not Src.** Q11 (F4-9): where the rule of 55 applies, it reaches the designated Roth account, which then counts whole in available funds before 59½. On the exemplar at 2030-07 it applies, so the Src counts the Roth 401k (50,000 more than the name's 972,700, which leaves out its 38,000 basis). The name says "locked" with no rule-of-55 qualifier and was missed from f4-names.md's renegotiation list. A ruling is needed: f4-step9-concerns.md C-1. |

Resolved by ruling F4-C1 (spec-edits.md): renamed "… when the rule of 55 does not apply to it", the rule turned off in
the setup, expected 2030-07 position 472,700. It passes.

## Known failures checked

- `Sanity` `REQ-MC-12.15 … every candidate passes under every Assumption Set and both correlation values` (ample
  money, 19 of 24 before this build) now **passes** (f4-step9-concerns.md O-1).
- `Sanity` `REQ-MC-12.15 … every Forced Equity Sale … exhausted`, renegotiated (F4-4), passes. Its method is lenient
  (C-7).

## Checks

`bash Checks/run-all.sh`: 15 passed, 0 failed, 1 skipped (check-traceability, which is enforced only on main).
