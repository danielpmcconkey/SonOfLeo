# Monte Carlo — Rules Data, version 2027.1

Public law as year-keyed data for the retirement simulator (`Specs/Behavioral/MonteCarlo.md`,
§4). Every value here is public law or a published government figure. Nothing in this file
describes any household. Which state's law applies, the household's benchmark premium and
everything else about a household come from the household configuration.

**Version:** 2027.1, compiled 2026-12-17. It carries law as enacted on that date. The version is
stored with every Run (REQ-MC-4.4).

## Conventions

- **Year** means the tax year, coverage year or calendar year the value applies to, unless the
  row says otherwise.
- Each table gives the values law has set and, under **Projection**, the rule that carries the
  value into simulated years (REQ-MC-4.2). The projection vocabulary:
  - **CPI** — indexed by the Life's consumer-price inflation.
  - **Chained** — indexed by the Life's consumer-price inflation less the configured
    chained-CPI gap.
  - **Wage** — indexed by the Life's wage index (§12).
  - **Frozen** — the last value, for ever.
  - **Scheduled** — the value law sets per year; after the last scheduled year, the row says.
  - **Trend** — grown at a configured rate over the Life's consumer-price inflation.
- A projected value is projected from its own last known value and rounded once, as REQ-MC-4.3
  says: the last known value times the growth of the rule's index over the years from the last
  known year to the year projected, ending on January 1 of that year. Where a row names the
  twelve months law measures only to describe law's practice (for example, to August 31), the
  simulator uses REQ-MC-4.3's period. A row whose **Projection** states its own method or period
  follows the row: the cost-of-living adjustment (§8.4), the bend points and wage base derived
  from the wage index (§8.1, §8.3), and the IRMAA thresholds and surcharges (§10.2).
- **Chained** uses the configured chained-CPI gap (REQ-MC-3.22; default 0.2 percentage points a
  year, from the Bureau of Labor Statistics' C-CPI-U questions and answers, question 8: the
  average difference in December-to-December changes, 2001–2023).
- **Source** gives the primary document. Every value was read in that document by a researcher
  on 2026-12-17, except rows marked "Hobson's reading, not checked"; the values marked **✔**
  Hobson re-read in the document himself. A row marked "not checked" is an **assumption**: the
  simulator uses it as written and the report names it (REQ-MC-14.8).
  **Derived** values are arithmetic on sourced values, with the arithmetic stated. **Proposed**
  marks a proposed regulation, not final law.
- Amounts are dollars; percentages are percent.
- **Rounding** where a row states none: a projected value is kept to the cent, except every
  Medicare premium (the Part B standard premium and the Part D base beneficiary premium), which
  goes to the nearest $0.10. The poverty guidelines go to the nearest $10 and the wage index to
  the cent, as their rows say. Rounding to the nearest step takes a half step up, as every tie a
  row here states does.

---

## 1. Federal income tax

### 1.1 Rate brackets — taxable income at which each rate starts

| Rate | MFJ 2026 | MFJ 2027 | Single 2026 | Single 2027 |
|---|---|---|---|---|
| 10% | 0 | 0 | 0 | 0 |
| 12% | 24,800 | 25,600 ✔ | 12,400 | 12,800 |
| 22% | 100,800 | 104,050 ✔ | 50,400 | 52,025 |
| 24% | 211,400 | 218,250 ✔ | 105,700 | 109,125 |
| 32% | 403,550 | 416,650 | 201,775 | 208,325 |
| 35% | 512,450 | 529,100 | 256,225 | 264,550 |
| 37% | 768,700 | 793,650 | 640,600 | 661,375 |

- **Source:** 2026 Rev. Proc. 2025-32 §4.01 Tables 1 and 3; 2027 Rev. Proc. 2026-35 §3.01
  Tables 1 and 3.
- **Projection:** Chained. Law indexes by C-CPI-U, average of the twelve months ending August 31
  of the prior year (26 USC 1(f)(3), (f)(6)(B)). Round down to $50 for MFJ; to $25 for single
  (1(f)(7), 1(j)(3)(B)(ii)).
- The edges up to and including the 12%/22% boundary are indexed from a 2016 base and the rest
  from 2017 (1(j)(3)(B)(i) as amended by P.L. 119-21 §70101(b)). Going forward every edge
  grows by the same factor, so this only matters in that each edge is stored, never derived
  from another (REQ-MC-4.3).
- TCJA rates are permanent (P.L. 119-21 §70101(a)).

### 1.2 Deductions

| Item | 2026 | 2027 | Projection | Source |
|---|---|---|---|---|
| Standard deduction, MFJ | 32,200 | 33,200 ✔ | Chained, round down $50 | Rev. Proc. 2025-32 §4.14; 2026-35 §3.15 |
| Standard deduction, single | 16,100 | 16,600 | Chained, round down $50 | same |
| Additional deduction 65+, per married person | 1,650 | 1,700 ✔ | Chained, round down $50 | same, §63(f) |
| Additional deduction 65+, unmarried | 2,050 | 2,100 | Chained, round down $50 | same |
| Senior deduction, per person 65+ by year end | 6,000 | 6,000 | Scheduled: 2025–2028; **zero from 2029** | 26 USC 151(d)(5)(C), P.L. 119-21 §70103 |
| Senior deduction phase-out | 6% of MAGI over 150,000 MFJ / 75,000 single | same | Frozen (to 2028) | same |

- Senior-deduction MAGI is AGI plus exclusions under §§911, 931, 933. Not indexed.
- Itemised deductions (including the state-and-local tax cap) are not modelled: the simulator
  takes the standard deduction.

### 1.3 Qualified dividends and long-term gains

| Rate starts at | MFJ 2026 | MFJ 2027 | Single 2026 | Single 2027 |
|---|---|---|---|---|
| 0% | 0 | 0 | 0 | 0 |
| 15% | 98,900 | 102,100 ✔ | 49,450 | 51,050 |
| 20% | 613,700 | 633,600 ✔ | 545,500 | 563,200 |

- **Source:** Rev. Proc. 2025-32 §4.03; Rev. Proc. 2026-35 §3.03.
- **Projection:** Chained, round down $50 (1(j)(5)(C)).
- Taxable income, not ordinary income, sets the breakpoint: gains stack above ordinary income.

### 1.4 Frozen thresholds

| Item | Value | Source |
|---|---|---|
| Net investment income tax | 3.8% of the lesser of net investment income and MAGI over 250,000 MFJ / 200,000 single | 26 USC 1411(a), (b); no indexing provision |
| Capital loss deductible against ordinary income | 3,000 a year (1,500 married filing separately); the rest carries forward | 26 USC 1211(b)(1), 1212(b) |

**Projection:** Frozen.

### 1.5 Taxation of Social Security benefits

| Item | MFJ | Single |
|---|---|---|
| Base amount | 32,000 | 25,000 |
| Adjusted base amount | 44,000 | 34,000 |

- **Source:** 26 USC 86(c). **Projection:** Frozen.
- Provisional income = MAGI (AGI without §86 and without §§85(c), 135, 137, 221, 911, 931,
  933, plus tax-exempt interest) plus half the year's benefits (86(b)).
- Taxable amount (86(a)):
  - provisional income up to the base amount: zero;
  - above the base, up to the adjusted base: the lesser of ½ the benefits and ½ the excess over
    the base;
  - above the adjusted base: the lesser of 85% of the benefits and 85% of the excess over the
    adjusted base plus the lesser of (the tier-one amount, ½ × (adjusted base − base)).

## 2. Additional taxes on early withdrawals

| Item | Rule | Source |
|---|---|---|
| Early distribution from a qualified plan or IRA | Additional 10% of the taxable amount before age 59½ | 26 USC 72(t)(1), (2)(A)(i) |
| Rule of 55 | No additional tax on distributions from an employer plan after separation from service in or after the calendar year the employee turns 55. Not for IRAs. Lost on rolling the plan to an IRA | 72(t)(2)(A)(v), 72(t)(3)(A). "Calendar year" is IRS guidance (Pub. 575; Notice 87-13 Q&A-20), not the statute's words |
| Roth conversion, five-year clock | The taxable amount of each conversion, withdrawn within the five taxable years beginning with the conversion year, bears the 72(t) additional tax unless an exception applies (e.g. 59½) | 26 USC 408A(d)(3)(F) |
| HSA non-qualified withdrawal | Ordinary income plus an additional 20%; from 65 (the Medicare age), ordinary income only | 26 USC 223(f)(2), (f)(4)(A), (C) |

**Projection:** Frozen (statutory percentages and ages).

## 3. Contribution limits

| Item | 2026 | 2027 | Projection | Source |
|---|---|---|---|---|
| Employee elective deferral (402(g)) | 24,500 | 25,500 ✔ | CPI, round down $500 | Notice 2025-67; Notice 2026-66 |
| Catch-up, age 50+ (414(v)(2)(B)(i)) | 8,000 | 8,500 ✔ | CPI, round down $500 | same |
| Catch-up, ages 60–63 in the year (414(v)(2)(E)(i)) — replaces the age-50 amount | 11,250 | 11,750 ✔ | CPI, round down $500 | same |
| Roth catch-up wage threshold: prior-year FICA wages above this make catch-ups Roth | 150,000 (2025 wages) | 155,000 (2026 wages) ✔ | CPI, round down $5,000 | same; 414(v)(7)(A) |
| HSA, self-only coverage | 4,400 | 4,500 ✔ | Chained (twelve months to March 31), round to nearest $50 ✔ | Rev. Proc. 2025-19 §2.01; Rev. Proc. 2026-24 |
| HSA, family coverage | 8,750 | 9,000 ✔ | Chained (twelve months to March 31), round to nearest $50 ✔ | same |
| HSA catch-up, age 55+ | 1,000 | 1,000 | Frozen | 26 USC 223(b)(3)(B) |

- HSA indexing: 26 USC 223(g) (C-CPI-U via 1(f)(3), March 31 in place of August 31; nearest $50).
- The deferral and catch-up rounding ($500) and the Roth catch-up threshold rounding ($5,000)
  are Hobson's reading of 402(g)(4), 414(v)(2)(C), (E)(ii) and (v)(7), **not checked in the
  statute**; the 2026→2027 steps (+1,000, +500, +500, +5,000) are consistent with them.
- A Person's age for a limit is the age reached by December 31 of the year.

## 4. Required minimum distributions

### 4.1 Applicable age by birth date

| Born | RMD age | Source |
|---|---|---|
| before 1949-07-01 | 70½ | 26 CFR 1.401(a)(9)-2(b)(2) |
| 1949-07-01 – 1950-12-31 | 72 | same |
| 1951 – 1958 | 73 | same |
| 1959 | 73 | **Proposed** 26 CFR 1.401(a)(9)-2(b)(2)(v), REG-103529-23, 89 FR 58644 (2024-07-19). The final rule reserves this paragraph; the statute (401(a)(9)(C)(v)) is ambiguous for 1959 |
| 1960 or later | 75 | 26 CFR 1.401(a)(9)-2(b)(2); 26 USC 401(a)(9)(C)(v)(II) |

The first RMD is for the year the Person reaches the RMD age. Roth IRAs and Roth employer plans
have no lifetime RMDs.

### 4.2 Uniform Lifetime Table — divisor by age reached in the year

Source: 26 CFR 1.401(a)(9)-9(c), Table 2 (distribution years from 2022). **Projection:** Frozen.

| Age | Divisor | Age | Divisor | Age | Divisor |
|---|---|---|---|---|---|
| 72 | 27.4 | 89 | 12.9 | 106 | 4.3 |
| 73 | 26.5 | 90 | 12.2 | 107 | 4.1 |
| 74 | 25.5 | 91 | 11.5 | 108 | 3.9 |
| 75 | 24.6 | 92 | 10.8 | 109 | 3.7 |
| 76 | 23.7 | 93 | 10.1 | 110 | 3.5 |
| 77 | 22.9 | 94 | 9.5 | 111 | 3.4 |
| 78 | 22.0 | 95 | 8.9 | 112 | 3.3 |
| 79 | 21.1 | 96 | 8.4 | 113 | 3.1 |
| 80 | 20.2 | 97 | 7.8 | 114 | 3.0 |
| 81 | 19.4 | 98 | 7.3 | 115 | 2.9 |
| 82 | 18.5 | 99 | 6.8 | 116 | 2.8 |
| 83 | 17.7 | 100 | 6.4 | 117 | 2.7 |
| 84 | 16.8 | 101 | 6.0 | 118 | 2.5 |
| 85 | 16.0 | 102 | 5.6 | 119 | 2.3 |
| 86 | 15.2 | 103 | 5.2 | 120+ | 2.0 |
| 87 | 14.4 | 104 | 4.9 | | |
| 88 | 13.7 | 105 | 4.6 | | |

The Joint Life table (a spouse more than ten years younger and the sole beneficiary) is not
carried; the simulator uses this table for every account.

## 5. Roth ordering

| Item | Rule | Source |
|---|---|---|
| Roth IRA withdrawal order | Contributions, then conversions (oldest first; within one, the taxable part first), then earnings. All of a Person's Roth IRAs are one for this purpose | 26 USC 408A(d)(4)(A), (B) ✔ |
| Qualified distribution, Roth IRA | Age 59½ (or death, disability), and not within the five taxable years beginning with the first year for which the Person made a contribution to any Roth IRA | 408A(d)(2)(A), (B) |
| Qualified distribution, Roth employer plan | The same, but the five years begin with the first year of a designated Roth contribution to that plan (or to an earlier plan rolled into it) | 402A(d)(2)(A), (B) |
| Roth employer plan, non-qualified distribution | Basis and earnings in proportion to the account balance: the account is a separate contract, split under 72(e)(8) | 402A(d)(4); 26 CFR 1.402A-1, Q&A-3; 26 USC 72(e)(8)(B) |
| Roth employer plan rolled to a Roth IRA | Permitted. The part that is basis (investment in the contract) becomes regular Roth IRA contributions for the ordering rule; the rest is earnings. The Roth IRA's five-year period is its own, determined independently of the plan's | 402A(c)(3)(A); 26 CFR 1.408A-10, Q&A-3(a), Q&A-4(a) |

## 6. Rental real estate: depreciation and passive activity losses

| Item | Value | Source |
|---|---|---|
| Depreciation, residential rental property | Straight line over 27.5 years, mid-month convention: property placed in service (or disposed of) in a month is treated as placed in service (or disposed of) at the month's mid-point | 26 USC 168(b)(3)(B), 168(c), 168(d)(2), 168(d)(4)(B); "residential rental property" as 168(e)(2)(A) defines it |
| Active-participation allowance | 25,000 a year | 26 USC 469(i)(2) |
| Phase-out | Reduced by 50% of MAGI over 100,000 (gone at 150,000); married filing separately and living together: none | 469(i)(3)(A), (i)(5) |
| MAGI for the phase-out | AGI without taxable Social Security, without §§85(c), 135, 137 exclusions, without §§219, 221, 250 deductions, and without any passive loss | 469(i)(3)(E) |
| Disallowed loss | Suspended and carried to the next year as a deduction allocable to the activity | 469(b) |
| Full taxable disposition | Suspended losses become non-passive | 469(g)(1)(A) |

**Projection:** Frozen (no indexing provision in §469(i); its amounts are fixed in the text).

The depreciation row was read in the statute by a researcher on 2026-12-18.

## 7. State income tax

The household configuration names the state. v1 carries one state.

### 7.1 North Carolina

| Item | Value | Source |
|---|---|---|
| Flat rate | 2026 3.99%; 2027–2029 3.49%; 2030–2032 3.24%; 2033 on 2.99% | G.S. 105-153.7(a) as rewritten by S.L. 2026-41 §44.1(a) |
| Revenue-triggered cuts | 0.25 point per trigger met, floor 2.49%, for tax years 2035–2040, each conditional on General Fund revenue exceeding a stated amount | G.S. 105-153.7(a1). **Not modelled:** v1 holds 2.99% from 2033 |
| Constitutional ceiling | 3.5% from tax years beginning 2027 (S.L. 2026-4; ratified at the 2026-11-03 election, about 62% in favour — news reports; certification not read) | Art. V §2(6). Above every scheduled rate; no effect on the simulator |
| Standard deduction | MFJ 25,500; single 12,750 | G.S. 105-153.5(a)(1) |
| Social Security | Deducted in full | G.S. 105-153.5(b)(3) |
| Starting point | Federal AGI. Federal deductions below AGI (standard, senior) do not carry over | G.S. 105-153.4 — not read; from the structure of 105-153.5 |
| Retirement distributions, gains, interest | Taxable at the flat rate | G.S. 105-153.5(b) has no general exclusion |
| Medicaid expansion | Yes, since 2023-12-01 (G.S. 108A-54.3C; ends if the federal share for the group falls below 90%, which it has not) | NCDHHS, 2026-11-25 |

**Projection:** Scheduled to 2033, then Frozen. The standard deduction is Frozen (it changes only
by legislation).

The codified G.S. 105-153.7 and NCDOR's rate page lagged S.L. 2026-41 for some months. Read
rates from the session law.

## 8. Social Security

### 8.1 Benefit formula

| Item | Rule | Source |
|---|---|---|
| Eligibility year | The year the Person reaches 62 | 20 CFR 404.212(b) |
| Indexing year | Eligibility year − 2 (the year reaching 60) | 20 CFR 404.211(d)(1) |
| Indexed earnings | Each year's taxed earnings × AWI(indexing year) / AWI(that year), to the cent; years after the indexing year at face value | 404.211(c), (d) |
| AIME | Highest 35 years of indexed earnings (zeros count) ÷ 420, rounded down to the dollar | 404.211(e), (f) |
| PIA | 90% of AIME to the first bend point, 32% to the second, 15% above; rounded down to $0.10 | 42 USC 415(a)(1)(A); 20 CFR 404.212(c) |
| Bend points | 180 and 1,085 × AWI(eligibility year − 2) / 9,779.44, to the nearest $1 (a $0.50 rounds up) | 42 USC 415(a)(1)(B) |
| COLA | Applies to the PIA from December of the eligibility year, whether or not claimed | 20 CFR 404.271(b) |
| Monthly benefit | Rounded down to the dollar after reductions | 20 CFR 404.304(f) |

| Bend points for eligibility year | First | Second | Source |
|---|---|---|---|
| 2026 | 1,286 | 7,749 | 90 FR 49047 (FR Doc. 2025-19763) |
| 2027 | 1,340 ✔ | 8,077 ✔ | 91 FR 67380 (FR Doc. 2026-21796) |

**Projection:** Wage (the formula above, on the Life's projected AWI).

### 8.2 National Average Wage Index

Source: 20 CFR 404 Subpart C App. I (1951–1990); the annual Federal Register determinations
(1991–2025), 2025 from 91 FR 67380 ✔. 2009 and 2016 are the corrected values (75 FR 74123;
82 FR 59937). **Projection:** Wage, from 2025, to the cent.

```
1951,2799.16  1952,2973.32  1953,3139.44  1954,3155.64  1955,3301.44
1956,3532.36  1957,3641.72  1958,3673.80  1959,3855.80  1960,4007.12
1961,4086.76  1962,4291.40  1963,4396.64  1964,4576.32  1965,4658.72
1966,4938.36  1967,5213.44  1968,5571.76  1969,5893.76  1970,6186.24
1971,6497.08  1972,7133.80  1973,7580.16  1974,8030.76  1975,8630.92
1976,9226.48  1977,9779.44  1978,10556.03 1979,11479.46 1980,12513.46
1981,13773.10 1982,14531.34 1983,15239.24 1984,16135.07 1985,16822.51
1986,17321.82 1987,18426.51 1988,19334.04 1989,20099.55 1990,21027.98
1991,21811.60 1992,22935.42 1993,23132.67 1994,23753.53 1995,24705.66
1996,25913.90 1997,27426.00 1998,28861.44 1999,30469.84 2000,32154.82
2001,32921.92 2002,33252.09 2003,34064.95 2004,35648.55 2005,36952.94
2006,38651.41 2007,40405.48 2008,41334.97 2009,40711.61 2010,41673.83
2011,42979.61 2012,44321.67 2013,44888.16 2014,46481.52 2015,48098.63
2016,48642.15 2017,50321.89 2018,52145.80 2019,54099.99 2020,55628.60
2021,60575.07 2022,63795.13 2023,66621.80 2024,69846.57 2025,72800.33
```

### 8.3 Contribution and benefit base (wage base)

Source: 20 CFR 404.1047 (1951–1992); the annual Federal Register determinations (1993–2027),
2027 from 91 FR 67380 ✔. 1937–1950 from the crediting rules (secondary).

```
1937-1950,3000  1951-1954,3600  1955-1958,4200  1959-1965,4800  1966-1967,6600
1968-1971,7800  1972,9000   1973,10800  1974,13200  1975,14100  1976,15300
1977,16500  1978,17700  1979,22900  1980,25900  1981,29700  1982,32400
1983,35700  1984,37800  1985,39600  1986,42000  1987,43800  1988,45000
1989,48000  1990,51300  1991,53400  1992,55500  1993,57600  1994,60600
1995,61200  1996,62700  1997,65400  1998,68400  1999,72600  2000,76200
2001,80400  2002,84900  2003,87000  2004,87900  2005,90000  2006,94200
2007,97500  2008,102000 2009,106800 2010,106800 2011,106800 2012,110100
2013,113700 2014,117000 2015,118500 2016,118500 2017,127200 2018,128400
2019,132900 2020,137700 2021,142800 2022,147000 2023,160200 2024,168600
2025,176100 2026,184500 2027,192300
```

**Projection:** Wage. The base for year *Y* is the larger of the prior base and
60,600 × AWI(Y−2) / AWI(1992), rounded to the nearest $300 (a multiple of $150 rounds up). It
never falls (42 USC 430(b)). Law also holds it flat in a year after a zero COLA (430(a)); the
simulator ignores that case.

### 8.4 Cost-of-living adjustment

| Effective December of | COLA | Source |
|---|---|---|
| 2000 (paid from Jan 2001) | 3.5% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2001 (paid from Jan 2002) | 2.6% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2002 (paid from Jan 2003) | 1.4% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2003 (paid from Jan 2004) | 2.1% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2004 (paid from Jan 2005) | 2.7% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2005 (paid from Jan 2006) | 4.1% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2006 (paid from Jan 2007) | 3.3% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2007 (paid from Jan 2008) | 2.3% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2008 (paid from Jan 2009) | 5.8% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2009 (paid from Jan 2010) | 0.0% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2010 (paid from Jan 2011) | 0.0% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2011 (paid from Jan 2012) | 3.6% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2012 (paid from Jan 2013) | 1.7% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2013 (paid from Jan 2014) | 1.5% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2014 (paid from Jan 2015) | 1.7% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2015 (paid from Jan 2016) | 0.0% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2016 (paid from Jan 2017) | 0.3% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2017 (paid from Jan 2018) | 2.0% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2018 (paid from Jan 2019) | 2.8% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2019 (paid from Jan 2020) | 1.6% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2020 (paid from Jan 2021) | 1.3% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2021 (paid from Jan 2022) | 5.9% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2022 (paid from Jan 2023) | 8.7% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2023 (paid from Jan 2024) | 3.2% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2024 (paid from Jan 2025) | 2.5% | SSA Office of the Chief Actuary, Cost-of-Living Adjustments (ssa.gov/oact/cola/colaseries.html) |
| 2025 (paid from Jan 2026) | 2.8% | 90 FR 49047 |
| 2026 (paid from Jan 2027) | 3.6% ✔ | 91 FR 67380 |

The rows 2000 to 2024 are the enacted adjustments as SSA's Office of the Chief Actuary lists them
(the year the adjustment is effective with December's benefit, as above), read in that table on
2026-12-19 (2026-12-19).

**Projection:** CPI. Law uses CPI-W, third-quarter average over the third quarter of the last
COLA year, rounded to the nearest 0.1% (20 CFR 404.275); the simulator uses the Life's
inflation over the twelve months to September, rounded to 0.1%, never below zero. Months of those
twelve before the as-of date grow at the configured as-of inflation rate, as for every row
(REQ-MC-4.3).

### 8.5 Claiming age

| Born | Full retirement age |
|---|---|
| 1937 or earlier | 65 |
| 1938 | 65 and 2 months |
| 1939 | 65 and 4 months |
| 1940 | 65 and 6 months |
| 1941 | 65 and 8 months |
| 1942 | 65 and 10 months |
| 1943 – 1954 | 66 |
| 1955 | 66 and 2 months |
| 1956 | 66 and 4 months |
| 1957 | 66 and 6 months |
| 1958 | 66 and 8 months |
| 1959 | 66 and 10 months |
| 1960 or later | 67 |

Source: 20 CFR 404.409(a). Someone born on January 1 takes the previous year's row.

| Item | Rule | Source |
|---|---|---|
| Attaining an age | The day before the birthday anniversary | 20 CFR 404.2(c)(4) |
| First month of a benefit claimed before FRA | The first month the Person is the claiming age **throughout**: the birth month if born on the 1st or 2nd, otherwise the following month. Worker and spouse alike | 20 CFR 404.311(a)(2), 404.330(c); POMS RS 00615.015 |
| First month at or after FRA | The month the age is attained | 404.311(a)(1); POMS RS 00615.015 |
| Worker reduction before FRA | 5/9 of 1% a month for the first 36 months early, 5/12 of 1% for each further month | 20 CFR 404.410(a) |
| Delayed retirement credit (born 1943 or later) | 2/3 of 1% a month from FRA to 70 | 20 CFR 404.313(b)(2) |
| Spousal benefit | Up to ½ the worker's PIA; paid only while the worker is entitled; with deemed filing, a Person entitled to both is paid their own benefit, reduced at the worker rate, plus the excess of the spousal benefit (½ the worker's PIA) over their own PIA, reduced at the spousal rate, never below zero | 20 CFR 404.330, 404.333; 42 USC 402(k)(3)(A), 402(q)(1), 402(q)(3)(B); 42 USC 402(r) as amended by P.L. 114-74 §831 (born 1954-01-02 or later) |
| Spousal reduction before the spouse's FRA | 25/36 of 1% a month for the first 36 months, 5/12 of 1% for each further month | 20 CFR 404.410(b) |
| Spousal delayed credits | None | 42 USC 402(w); 20 CFR 404.313(e)(2) |
| WEP / GPO | Repealed from January 2024 | P.L. 118-273 |

**Projection:** Frozen.

### 8.6 Payable benefits

The 2026 Trustees Report (intermediate) projects the combined OASDI trust funds depleted in the
third quarter of 2034, after which income pays 83% of scheduled benefits, declining to 65% by
2100 (House Doc. 119-163, Highlights and Table II.A1 ✔).

The report prints no year-by-year table. Years between 2034 and 2080 are **derived**: the
non-interest income rate over the cost rate, Table IV.B1 (OASDI, intermediate), which runs
slightly above the report's payable figure. 2081–2099 interpolate linearly to the report's 2100
figure. Between listed years, interpolate linearly.

```
2026-2033,100.0  2034,83.0  2035,83.4  2040,81.5  2045,79.8  2050,78.3
2055,76.0  2060,73.4  2065,71.3  2070,69.4  2075,67.5  2080,66.3  2100,65.0
```

2034 and 2100 are the report's figures. **Projection:** Frozen at 65.0 after 2100.

## 9. ACA premium tax credit

### 9.1 Status

The enhanced credits of 2021–2025 (no 400% cap) expired 2025-12-31. No extension is law as of
2026-12-17: H.R. 1834 passed the House 2026-01-08 and has been on the Senate calendar since
2026-02-10; S. 3385 failed cloture 2025-12-11. Checked against every public law of the 119th
Congress through P.L. 119-163 (2026-12-12). The 400% cap applies to 2027 (26 USC
36B(c)(1)(A), (E)).

### 9.2 Applicable percentage — required contribution as a percentage of household income

| Income as % of poverty line | 2026 initial → final | 2027 initial → final |
|---|---|---|
| under 133 | 2.10 | 2.15 ✔ |
| 133 – 150 | 3.14 → 4.19 | 3.23 → 4.30 ✔ |
| 150 – 200 | 4.19 → 6.60 | 4.30 → 6.78 ✔ |
| 200 – 250 | 6.60 → 8.44 | 6.78 → 8.66 ✔ |
| 250 – 300 | 8.44 → 9.96 | 8.66 → 10.22 ✔ |
| 300 – 400 | 9.96 | 10.22 ✔ |
| over 400 | no credit | no credit |

- **Source:** Rev. Proc. 2025-25 §3.01; Rev. Proc. 2026-26 §3.01.
- Within a band the percentage rises linearly from initial to final (26 CFR 1.36B-3(g) —
  Hobson's reading, not checked).
- **Projection:** Frozen at the 2027 table. Law moves the table each year by premium growth over
  income growth (36B(b)(3)(A)(ii)), which the simulator does not model.

### 9.3 Credit rules

| Item | Rule | Source |
|---|---|---|
| Credit | Benchmark premium less the applicable percentage × household income; zero if negative | 36B(b)(2) |
| Eligible income | 100% to 400% of the poverty line | 36B(c)(1)(A) |
| Medicaid line, expansion states | Adults under 65 up to 133% of the poverty line, plus a 5-point disregard: 138% | 42 USC 1396a(a)(10)(A)(i)(VIII), 1396a(e)(14)(I) |
| Household income (MAGI) | AGI + tax-exempt interest + non-taxable Social Security + excluded foreign income | 36B(d)(2)(B) |
| Poverty line used | The guideline most recently published on the first day of open enrollment for the coverage year — in practice the prior year's | 36B(d)(3)(B); 45 CFR 155.300 |
| Repayment of excess advance credit | No cap, from 2026 | P.L. 119-21 §71305 |

### 9.4 HHS poverty guidelines, 48 contiguous states and DC

| Household size | 2025 | 2026 |
|---|---|---|
| 1 | 15,650 | 15,960 |
| 2 | 21,150 | 21,640 |
| 3 | 26,650 | 27,320 |
| 4 | 32,150 | 33,000 |
| 5 | 37,650 | 38,680 |
| 6 | 43,150 | 44,360 |
| 7 | 48,650 | 50,040 |
| 8 | 54,150 | 55,720 |
| each additional | 5,500 | 5,680 |

- **Source:** HHS/ASPE poverty guidelines; 2026 at 91 FR (2026-01-15, FR Doc. 2026-00755).
- 2026 guidelines apply to 2027 coverage.
- **Projection:** CPI (HHS updates by the CPI-U), per row, rounded to $10.

### 9.5 Premium by age

The benchmark (second-lowest-cost silver) premium for an age is the configured age-21 premium
for the household's rating area times the age's ratio. The configured premium is the
household's (it varies by county). Its growth is the configured medical trend.

Federal default age curve. Source: CMS, "State Specific Age Curve Variations" (2017), Default
column ✔ (0–14, 21, 50, 55, 60, 63, 64+). States with their own curves (AL, DC, MA, MN, MS,
OR, UT) are not carried; North Carolina uses the default. **Projection:** Frozen.

```
0-14,0.765  15,0.833  16,0.859  17,0.885  18,0.913  19,0.941  20,0.970
21,1.000  22,1.000  23,1.000  24,1.000  25,1.004  26,1.024  27,1.048
28,1.087  29,1.119  30,1.135  31,1.159  32,1.183  33,1.198  34,1.214
35,1.222  36,1.230  37,1.238  38,1.246  39,1.262  40,1.278  41,1.302
42,1.325  43,1.357  44,1.397  45,1.444  46,1.500  47,1.563  48,1.635
49,1.706  50,1.786  51,1.865  52,1.952  53,2.040  54,2.135  55,2.230
56,2.333  57,2.437  58,2.548  59,2.603  60,2.714  61,2.810  62,2.873
63,2.952  64+,3.000
```

## 10. Medicare

### 10.1 Premiums and deductibles

| Item (monthly unless stated) | 2026 | 2027 | Source |
|---|---|---|---|
| Part B standard premium | 202.90 | 209.40 | CMS fact sheets; 2027: 91 FR 74570 |
| Part B annual deductible | 283 | 292 | same |
| Part A inpatient deductible | 1,736 | 1,776 ✔ | 2027: 91 FR 74582 (FR Doc. 2026-23603) |
| Part D base beneficiary premium | 38.99 | 41.33 | CMS Part D bid notice 2026-07-28 |
| Part D annual deductible | 615 | 700 | CY2027 Rate Announcement, Table V-2 |
| Part D annual out-of-pocket cap | 2,100 | 2,400 | same |

**Projection:** Trend, by the configured medical trend, which applies to every Medicare amount
(REQ-MC-8.4). Its default is Part B's: 4.5 points over CPI — **derived** from the 2026
Medicare Trustees Report, Table V.E2 (intermediate): Part B premium 209.50 (2027 projected)
→ 360.60 (2035), 7.0% a year nominal, against the Social Security Trustees' 2.4% CPI;
1.070 / 1.024 − 1 = 4.5%. The same table projects the Part D base premium jumping from 46.44
(2029) to 68.93 (2030), when its 6% annual growth cap ends; v1 does not model the step.

### 10.2 Income-related monthly adjustment (IRMAA)

| MAGI, MFJ, 2026 | Part B / Part D surcharge 2026 | MAGI, MFJ, 2027 | Part B / Part D surcharge 2027 |
|---|---|---|---|
| ≤ 218,000 | 0 / 0 | ≤ 224,000 | 0 / 0 |
| ≤ 274,000 | 81.20 / 14.50 | ≤ 282,000 | 83.70 / 15.40 |
| ≤ 342,000 | 202.90 / 37.50 | ≤ 354,000 | 209.40 / 39.70 |
| ≤ 410,000 | 324.60 / 60.40 | ≤ 424,000 | 335.00 / 64.00 |
| < 750,000 | 446.30 / 83.30 | < 750,000 | 460.60 / 88.30 |
| ≥ 750,000 | 487.00 / 91.00 | ≥ 750,000 | 502.40 / 96.40 |

Single thresholds are half of each MFJ figure except the top, which is 500,000 (2026: 109,000 /
137,000 / 171,000 / 205,000; 2027: 112,000 / 141,000 / 177,000 / 212,000).

- **Source:** CMS 2026 and 2027 Parts A & B fact sheets; 42 USC 1395r(i).
- **Income:** MAGI = AGI + tax-exempt interest (non-taxable Social Security is **not** added),
  from the tax year two years before (1395r(i)(4); 20 CFR 418.1010).
- **Threshold projection:** CPI, single thresholds rounded to the nearest $1,000, MFJ = 2× single
  (1395r(i)(5)). The top threshold (500,000 single / 750,000 MFJ) is Frozen through 2027 and CPI
  from 2028. The MFJ top is not twice the single top: from 2028 it is projected from its own
  750,000 by CPI, rounded to the nearest $1,000.
- **Surcharge projection (derived):** law sets the premium at 35/50/65/80/85% of cost against
  the standard 25% for Part B, and the Part D surcharge against a base of 25.5%. So the surcharges
  are multiples of the projected premiums:
  - Part B: 0.4, 1.0, 1.6, 2.2, 2.4 × the Part B premium;
  - Part D: 9.5/25.5, 24.5/25.5, 39.5/25.5, 54.5/25.5, 59.5/25.5 × the base premium.

  Checked against 2027: Part B gives 83.76 / 209.40 / 335.04 / 460.68 / 502.56 (published, from
  unrounded cost: 83.70 / 209.40 / 335.00 / 460.60 / 502.40); Part D gives 15.40 / 39.71 /
  64.02 / 88.33 / 96.44.

## 11. What is not carried

- Itemised deductions and the state-and-local tax cap (the simulator takes the standard
  deduction).
- Alternative minimum tax.
- The Social Security earnings test (the simulator stops earnings at retirement and claims after
  it).
- Medigap and Medicare Advantage premiums (household configuration: supplemental coverage).
- Any state but North Carolina.

## 12. Economic assumptions from public sources

The wage index for Wage-projected values. Futures carry inflation but no wage series, so the
Life's wage index grows each year by the Life's consumer-price inflation plus the real-wage
differential.

| Item | Value | Source |
|---|---|---|
| Real-wage differential | 1.14% a year | 2026 Social Security Trustees Report, intermediate, average covered wage 2035–2100: 3.57% nominal against 2.40% CPI-W (§V.B ✔). 1.0357 / 1.024 − 1 = 1.14% |
| AWI growth 2026–2035 (for reference) | 4.5, 4.0, 4.2, 4.3, 4.5, 4.5, 4.4, 4.2, 3.9, 3.8% | same, Table V.C1 / VI.G1 |

The real-wage differential is a default; the Run may override it (stored with the Run).
