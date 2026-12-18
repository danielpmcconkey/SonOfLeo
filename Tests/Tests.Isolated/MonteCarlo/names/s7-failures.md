# Slice 7 — tests failing against the Src (step 11)

| Test | Observed | Expected | Src or spec |
|---|---|---|---|
| `REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends cash, no exchange is made inside a tax-deferred account` (AssetClassReduction.fs) | Below the Equity Peak, brokerage holding only stocks, 401k cash 10,000: the brokerage sells 4,000 of stocks and the Src exchanges 4,000 of the 401k's cash for stocks (one exchange; 401k cash 6,000). | No exchange; the 401k unchanged. | **Spec.** REQ-MC-10.4 describes the mirroring exchange only for bonds ("while the bucket rule spends bonds ... an equal value of bonds is exchanged for stocks"); it says nothing about cash. The Src (`AssetClassReduction.fromAccount` and `exchanges`, used by `Funding.withdraw`) mirrors whatever class the bucket rule spends, as the build plan's business description does ("an equal value of the bucket's class is exchanged"). The name was reworded at step 7 to what the spec's text says (grader, scored 50, "confirm with the spec owner"). Either reading is defensible; the spec owner should say whether cash is mirrored, and the name or the Src follows. |

No other test fails. 64 of the 66 slice 7 tests that are not carried pass; the two carried here pass.

**Resolved (fixer, 2026-12-18):** ruled spec-side. Cash is mirrored like bonds; the test is renamed to claim that
and passes; REQ-MC-10.4 clarified (`spec-edits.md` S7-1).
