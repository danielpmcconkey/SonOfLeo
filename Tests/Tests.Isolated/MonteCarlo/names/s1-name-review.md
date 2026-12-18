# Slice 1 name review — REQ-MC-4.2, REQ-MC-4.3

Graded with the rubric in `Skills/TestNameReview/references/grader-prompt.md`.

**Limitation:** the namer's session had no tool to spawn a separate grading agent, so this pass
was run by the namer against the rubric, not by an independent agent. Treat its scores as a
self-review; an independent pass is still owed before step 9.

Inputs: the verbatim text of REQ-MC-4.2 and REQ-MC-4.3 (Specs/Behavioral/MonteCarlo.md §4),
the spec's waived table, and the 41 draft names.

## Names, weakest first (draft → revision)

| Score | Draft | Weak against | Resolution |
|---|---|---|---|
| 45 | `4.2 projected values carry their rounding rule` | names machinery; one row rounding at all satisfies it | Rewritten: two rows, same value and rule, different rounding (down to $50 vs nearest $50) project to differently rounded values, each by its own rule |
| 55 | `4.3 projected values are rounded once` | a projection with no drift case passes it | Rewritten: several years past L, rounded once, and differs from rounding each year where that would drift |
| 60 | `4.3 values before the as-of date use the as-of inflation rate` | two conditions (wholly before, straddling) in one name; one-sided | Split: span wholly before; span straddling (as-of rate before, Life's prices after) |
| 60 | `4.3 gap, differential and trend still apply before the as-of date` | three conditions in one name | Split into three parallel names |
| 65 | `4.3 MFJ IRMAA thresholds derived from single` | "derived" is unfalsifiable | Rewritten: single to nearest $1,000 by CPI, MFJ exactly twice it |
| 68 | `4.3 bracket edges are projected from their own value` | permits a test where 2× single equals MFJ by chance | Rewritten: MFJ edge is its own 2027 value grown and rounded down to $50, not twice the projected single edge (the two roundings differ) |
| 70 | `4.3 COLA follows its row` | soft: "follows its row" names no outcome | Split: COLA = Life's inflation over twelve months to September, rounded to 0.1%; zero when prices fell |
| 72 | `4.3 the wage base never falls` | sound; "never" across all years is not one case | Rewritten: stays at prior year's base when the formula gives less |
| 75 | `4.2 each poverty guideline projects ... rounded to $10` | rounding direction unstated (spec finding, below) | Kept; the direction is the spec's to settle |
| 75 | `4.2 each Medicare premium ... by the medical trend` | no rounding claim (the row states none; spec finding) | Kept |
| 80–95 | the remaining 31 | — | Accepted as drafted. Formula names (F ÷ (1+gap)^t, F × (1+d)^t, F × (1+trend)^t) state the exact expected value; "whatever the Life's inflation" closes the Frozen/Scheduled names; the published-vs-formula names (2026/2027 bend points and wage base, 2027 IRMAA surcharges 83.70 not 83.76) are negative-direction checks on "used as it stands" |

Sibling parallelism: the six rule names share "a <Rule> value grows by …"; the three
pre-as-of names share "the <adjustment> still … over the part of the span before the as-of
date".

## Uncovered clauses

All clauses of REQ-MC-4.2 and 4.3 have a name after revision:

- 4.2 six rules: CPI, Chained (+ 0.2 default), Wage (rules-data differential + configured
  override), Frozen, Scheduled, Trend; each with its formula over t years.
- 4.2 "each carries its rounding rule": the generic rounding name plus per-row names in RulesData.fs.
- 4.3 own last known value; derived only where the row says (bend points, wage base, married
  IRMAA thresholds, IRMAA surcharges); a row stating its own method (COLA, wage base floor,
  IRMAA top threshold); law-set value used as it stands; Y − L years ending January 1 of Y;
  inflation in Y itself excluded; rounded once; as-of rate before the as-of date; gap,
  differential and trend still applied there.

Ignored: REQ-MC-4.1 (waived) and the *Why* paragraphs (rationale, not behaviour).

## Clauses that could not be named honestly (spec findings)

1. **IRMAA top MFJ threshold.** Rules data §10.2 says MFJ = 2× single, and that the top
   threshold (500,000 single / 750,000 MFJ) is Frozen through 2027 and CPI from 2028. 750,000 is
   1.5× 500,000. From 2028 the MFJ top is either 2× the projected single top (a jump to about
   1,000,000) or its own 750,000 grown by CPI (REQ-MC-4.3's "own last known value"). Only the
   single top is named.
2. **COLA across the as-of date.** The COLA row uses the Life's inflation over the twelve months
   to September. When those months precede the as-of date the Future holds no prices for them,
   and REQ-MC-4.3's as-of stand-in is written for "every other row", not for a row with its own
   method. No name says what the COLA is then.
3. **Rounding missing or undirected.** REQ-MC-4.2 says each rule carries its rounding, but the
   Medicare premiums, deductibles, Part D cap and IRMAA surcharges state none, and the poverty
   guidelines ("rounded to $10") and AWI ("to the cent") give no direction. Their names make no
   rounding claim beyond the row's words.
