# Slice 4 — tests failing against the Src (step 11)

## `REQ-MC-7.7 a net capital loss reduces net investment income by exactly the part of it allowed under the 3,000 limit`

- **Observed:** interest 50,000 and a net long-term loss of 2,000 give net investment income 50,000
  (and a net loss of 10,000 also gives 50,000).
- **Expected:** 48,000, and 47,000 for the 10,000 loss (only 3,000 of it is allowed).
- **Src or spec: Src.** `NetInvestmentIncomeTax.netInvestmentIncome` floors the net gain term at zero
  (`max 0.0<usd> netGainsAfterLossLimit`), and `TaxForYear.compute` passes it
  `shortTermGainAsOrdinary + netCapitalGain`, which is never negative. The capital loss the year
  deducts under the 3,000 limit (`capitalLossDeducted`) therefore never reaches net investment
  income. Law counts it: the net gain in 26 USC 1411(c)(1)(A)(iii) takes into account the capital loss
  allowed under 1211(b), up to 3,000, against other investment income (Treas. Reg. 1.1411-4(d)(2)).
  The slice's business description says the same ("net gains after the loss limit"), and the committed
  name says it outright. A note for Hobson: REQ-MC-7.7 and rules data §1.4 do not spell out how a net
  capital loss enters net investment income; if the ruling goes the other way, it is a spec line that
  is missing, not this test that changes.
