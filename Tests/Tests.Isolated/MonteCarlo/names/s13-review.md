# Slice 13 — fresh review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...HEAD` on `montecarlo-build-s13-names` at 7615482.

Gate 0: `Checks/run-all.sh` 15 pass, 1 skip (traceability, off main); `dotnet build SonOfLeo.slnx -m:2` 0 warnings,
0 errors. Report tests: 68 pass, 4 fail. All four are already known: the overridden correlation (s13-failures.md) and
the three placeholders (s13-step9-concerns.md).

The report was generated from an invented stored Run (exemplar household, 84 candidates, 1,000 Lives a set) and
screenshotted in Chromium. A second copy had hostile configured text: a Floor Line named
`<script>alert(1)</script>`, another named `"><img src=x onerror=alert(2)> & Co`, a code version `<b>x</b>` and a failed
status `<i>boom</i>`. The output had no `<script` and no `<img`, so every configured string is encoded. The page has
no script element (the head's `script` is empty) and no external reference.

Checked and sound: every item of REQ-MC-14.1–14.8 is present. Amounts are in today's dollars, and the year-end chart is
deflated by each Life's own inflation. `Percentile.inclusive` is PERCENTILE.INC (position p·(n−1), linear), used for
every chart percentile. Charts have legends, a `role="img"` aria-label, a per-column `<title>` and a "Show the numbers"
table. Pass and fail are marked with ✓/✗ as well as colour. Tests take their expected values from invented inputs or
hand working, never from the writer.

| Id | Severity | Where | Problem | Fix |
|---|---|---|---|---|
| CR-1 | should-fix | MonteCarloReportWriter.fs:488, 591, 776, 777, 821, 825, 830, 966, 1117, 1140 | Interpolated format specifiers (`:N0`, `:F1`, `:F2`) use the current culture, while everything else uses `invariant`. Run under `LANG=de_DE.UTF-8`, the same stored Run gives "1.000 simulated futures" in place of "1,000", so the report's text depends on the machine (against the `write` contract "writing it twice gives the same text"). The test that expects "1,000" (Report.fs:1143) would fail on a non-English machine. | Format these with `invariant` (`.ToString("#,0", invariant)`, `.ToString("0.0", invariant)`, `.ToString("0.00", invariant)`), as `dollars` and `percent` already do. |
| CR-2 | should-fix | MonteCarloReportWriter.fs:1123–1165 (`parameterRows`), 1072 (`configurationLeaves`) | REQ-MC-14.7 asks for every parameter the Run used. A value the configuration leaves out, and that the reader defaults, is printed only if it is one of the hand-picked rows. The ACA tax household size (`defaultTaxHouseholdSize` 2 for every year not listed) is never printed, and the exemplar omits `acaTaxHouseholdByYear`, so the sample report never says the Run used 2. The same gap covers `bonusDeferralPercent` (default 0), `vestYears` (default 3) and the `carriedFromWorkingLife` items (default 0) when they are omitted. The only "omitted parameter" test (Report.fs:1156) covers the search start alone. | Print each defaulted value at the value used: for example a row "ACA tax household size: 2 in every year not listed (default)", and the resolved bonus deferral, vesting and carried amounts. Add a test name for the ACA household size default. |
| CR-3 | note | MonteCarloReportWriter.fs:1224–1231 | The known overridden-correlation failure also appears in "What was filled in or assumed". Vanguard's "Correlation: stocks and bonds" is listed with Used 0.03, filled from Historical, but the Run never used that value: both configured correlations override it. | When fixing the s13-failures.md item, apply the same fix to this table: leave out or relabel the overridden stock–bond row. |
| CR-4 | note | MonteCarloReportWriter.fs:540–558 | The curve shades a column "No Requirement (unreachable)" in both panels when either search is unreachable. In the sample, Oct–Nov 2030 have a Total Requirement but no Available one, so the Total panel draws its Requirement line inside columns its legend calls "No Requirement". | Shade each panel by its own Requirement's reachability. |
| CR-5 | note | MonteCarloReportWriter.fs:574–576 | The curve's panel titles, axis and aria-label do not state the unit; only the page subtitle says today's dollars. The year-end chart does state it ("…, today's dollars"). | Add "today's dollars" to the two panel titles or to the aria-label. |
| CR-6 | note | MonteCarloReportWriter.fs:1119, 1156–1157, 1236–1242 | Readability for a non-programmer. "Policy parameters" prints raw identifiers (`cashBucketYears = 1; bondBucketYears = 4`), repeating the plain "Cash bucket" rows. Rules rows are named by their ids (`limits.electiveDeferral`). The report says "1 years". | Drop or plain-label the policy-parameters row. Print "1 year" for a value of one. The rule ids are acceptable for audit, but a plain description beside each would help. |
| CR-7 | note | MonteCarloReportWriter.fs:987, 431–440 | The shortcut-check table's last column has an empty header, so a screen reader announces nothing for agree/disagree. The legend swatch `<svg>`s are not `aria-hidden`. | Head the column "Agrees?" and add `aria-hidden="true"` to the swatches. |
| CR-8 | note | MonteCarloReportWriter.fs:1088–1092 | `configurationLeaves` catches every exception (`with _ ->`) and prints the raw JSON. The configuration has already been parsed upstream, so this path is dead, and a bare catch-all goes against the repo's Result style. | Remove the try/with, or return a Result. |
| AR-1 | note | MonteCarloReportWriter.fs:725–728 | The year-end chart selects stored Retirement Lives by purpose and candidate only. It trusts that the FI test stored only the deciding set's test-set Lives under the first correlation; the chart-tag tests cover that through `FiTest.run`, not through the writer. | Also filter on `decidingScopeIds view` and `futureSet = Test`, as `decidingTestLives` already does, so that a wider store cannot mix Lives into the chart. |

Not reported, already ruled: the overridden-correlation failure (s13-failures.md) and the three placeholder names
(s13-step9-concerns.md).

## Disposition (fixer, 2026-12-18)

| Id | Disposition |
|---|---|
| s13-failures | Fixed. Each set's "Correlation: stocks and bonds" row gives as used the configuration's two values; a new "Note" column says the set's own value is not used and gives it. The failing test now passes. |
| CR-1 | Fixed. Every `:N0`, `:F1`, `:F2` replaced by invariant helpers (`count`, `oneDecimal`, `twoDecimals`); the Horizon age too. New test writes the same Run under the invariant culture and under de-DE and requires identical text and "1,000". |
| CR-2 | Fixed. "Thresholds and parameters" now prints the bonus deferral, the annual grant's vesting, the primary Person's future Social Security earnings, the three carried amounts and the ACA tax household size; each value the supplied configuration leaves out (degrees of freedom, chained-CPI gap and these) is marked "(default)"; the rules-data defaults read "(default: from the rules data)". Three new tests: the ACA default, five other defaults marked, configured values not marked. |
| CR-3 | Fixed with s13-failures: the filled table's Used cell gives the overriding values and its Note says the filled value is not used. New test. |
| CR-4 | Fixed. Each curve panel is shaded where its own search is unreachable. Not separately tested (presentation). |
| CR-5 | Fixed. Both panel titles end "today's dollars", and the chart's aria-label says "in today's dollars". |
| CR-6 | Fixed. Every row of "Thresholds and parameters" has its plain label with the configuration key in small text after (`<small class="key">`); policy parameters stored on the Run are given plain labels with the key after (unknown names stay raw); years print "1 year" / "4 years". Rules row ids are kept (the review calls them acceptable for audit). The configuration-as-supplied table stays raw by design. |
| CR-7 | Fixed. The shortcut-check table's last column is headed "Agrees?"; every legend swatch `<svg>` has `aria-hidden="true"`. |
| CR-8 | Fixed. `configurationLeaves` catches `JsonException` only; the new default check parses the same way. |
| AR-1 | Fixed. The year-end chart selects stored Lives by purpose, candidate, the deciding scope ids and `futureSet = Test`. New test with stray Lives of another set, correlation and Future set. |
