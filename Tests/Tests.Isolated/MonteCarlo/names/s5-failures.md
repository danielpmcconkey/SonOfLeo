# Slice 5: tests failing against the Src (step 11)

## 1. A credit at exactly 138% of the poverty line

- **Test:** `Healthcare.fs`, `REQ-MC-8.2 ACA income of exactly 138 percent of the poverty line receives no credit and the household pays the full premium`
- **Observed:** credit 16,385.74 (four people, 2027, income 45,540 = 1.38 × 33,000, benchmark
  1,500 a month). That is the 133–150 band's 3.5447% applied.
- **Expected:** 0.00, and a month's outflow of the full 1,500.
- **Src or spec:** Src, under the build lead's ruling of 2026-12-18. The rules data (§9.3) puts
  the Medicaid line at "up to 133% ... plus a 5-point disregard: 138%", so income of exactly 138%
  is Medicaid-eligible and gets no credit. `AcaCredit.forYear` withholds the credit only when
  `ratio < lowerLimit`, and should use `<=`. REQ-MC-8.2 still says "Below the rules data's lower
  limit". The ruling has the fixer change that to "at or below". Until then the spec's text and
  the Src agree, and the rules data and the ruling disagree with both.

**Fixed (2026-12-18).** `AcaCredit.forYear` gives no credit at or below the lower limit, and REQ-MC-8.2
now says "At or below" (`spec-edits.md` Slice 5 a; flagged in `flags.md`). The test passes.
