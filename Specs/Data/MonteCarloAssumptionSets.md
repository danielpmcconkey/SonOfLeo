# Monte Carlo — Assumption Sets, version 2026-09-30.1

Published capital-market forecasts and one historical set, in the shape REQ-MC-5.2 requires.
Compiled 2026-12-17. Every set describes US markets as of **2026-09-30**, except the
Historical set, which describes 1954-01 to 2023-06. Each set's values are stored with every Run
that uses it (REQ-MC-13.2).

The household configuration names the deciding set (REQ-MC-12.11). The most cautious today is
Vanguard: its stock forecast is the lowest and leaves almost no premium over bonds.

## Conventions

- Percentages are annual. **Geo** marks a geometric (compound) mean; **Arith** marks an arithmetic one
  (REQ-MC-5.3 converts either).
- **Volatility** is the annual standard deviation of returns. For inflation it is the
  standard deviation of a year's inflation (REQ-MC-5.2).
- **Filled** marks a value the source does not publish, taken from the named set
  (REQ-MC-5.2, REQ-MC-14.8).
- The stock–bond correlation is overridden by the Run's two configured values (REQ-MC-5.8);
  the set's own figure is reported, not used, for the FI test.

## Summary

| | Vanguard | J.P. Morgan | BlackRock | Historical |
|---|---|---|---|---|
| Stocks: return | 5.70 Geo | 7.50 Geo | 8.78 Arith | 10.94 Geo |
| Stocks: volatility | 14.8 | 17.96 | 19.39 | 17.02 |
| Stocks: income yield | 1.11 filled (current) | 1.11 filled (current) | 1.11 filled (current) | 2.95 |
| Bonds: return | 5.60 Geo | 5.60 Geo | 5.05 Arith | 5.49 Geo |
| Bonds: volatility | 6.3 | 4.68 | 4.74 | 9.33 |
| Bonds: income yield | 5.05 filled (current) | 5.05 filled (current) | 5.05 filled (current) | 5.61 |
| Cash: return | 3.70 | 3.20 | 3.81 | 4.25 |
| Inflation: rate | 2.00 | 2.40 | 2.00 filled (Vanguard) | 3.56 |
| Inflation: volatility | 1.7 | 1.87 | 1.7 filled (Vanguard) | 2.85 |
| Inflation: monthly persistence | 0.549 filled (Historical) | 0.549 filled (Historical) | 0.549 filled (Historical) | 0.549 |
| Real cash spread (cash − inflation) | 1.70 | 0.80 | 1.81 | 0.69 |
| Correlation stock–bond | 0.03 filled (Historical) | 0.30 | −0.06 (approximate, below) | 0.03 |
| Correlation stock–inflation | −0.20 filled (Historical) | −0.01 | −0.20 filled (Historical) | −0.20 |
| Correlation bond–inflation | −0.12 filled (Historical) | −0.24 | −0.12 filled (Historical) | −0.12 |

## Vanguard

- **Source:** Vanguard Capital Markets Model, 10-year annualised return forecasts, "as of
  September 30, 2026", Vanguard economic and market outlook, return-forecasts page
  (corporate.vanguard.com/content/corporatesite/us/en/corp/vemo/vemo-return-forecasts.html). The
  page now shows a later run; the 2026-09-30 run is preserved at the Internet Archive (capture
  2026-10-29) and in the page's chart dataset (datawrapper.dwcdn.net/i0PwL/10/dataset.csv).
- **Convention:** "Forecasts represent the distribution of geometric returns." Horizon 10 years.
- Vanguard publishes ranges around the median — 2 points for equities, 1 for fixed income — so
  each return here is the range's midpoint. Volatility is Vanguard's "median volatility".

| Item | Range | Value used |
|---|---|---|
| US large-cap equities | 4.7–6.7 | 5.70, volatility 14.8 |
| US aggregate bonds | 5.1–6.1 | 5.60, volatility 6.3 |
| US cash | 3.2–4.2 | 3.70 |
| US inflation | 1.5–2.5 | 2.00, volatility 1.7 |

For reference, the same run's broad US equities were 4.8–6.8 (volatility 15.0) and
intermediate-term Treasuries 4.3–5.3 (5.1). Vanguard publishes no correlations and no
persistence.

## J.P. Morgan

- **Source:** J.P. Morgan Asset Management, *2027 Long-Term Capital Market Assumptions*
  (released 2026-10-19; data as of 2026-09-30), report p. 67, "2027 estimates and correlations |
  U.S. dollar assumptions". The report PDF was public, no login; preserved at the Internet
  Archive (capture 2026-10-20) of
  am.jpmorgan.com/content/dam/jpm-am-aem/global/en/insights/portfolio-insights/ltcma/noindex/ltcma-2027-report.pdf.
- **Convention:** compound and arithmetic returns both published; compound used. Horizon 10–15
  years.

| Row (p. 67) | Compound | Arithmetic | Volatility |
|---|---|---|---|
| U.S. Inflation | 2.40 | 2.42 | 1.87 |
| U.S. Cash | 3.20 | 3.20 | 0.68 |
| U.S. Aggregate Bonds | 5.60 | 5.70 | 4.68 |
| U.S. Large Cap | 7.50 | 8.95 | 17.96 |

Correlations (same page): large cap–aggregate bonds 0.30; large cap–inflation −0.01; aggregate
bonds–inflation −0.24. (The report's p. 47 Exhibit B, a separate "illustrative" matrix built on
a different lookback, shows large cap–aggregate 0.40; the main matrix is used.)

## BlackRock

- **Source:** BlackRock Investment Institute, Capital Market Assumptions, "November 2026, data
  as of 30 September 2026", the free downloadable workbook, sheet "Starting point", USD rows. Only
  the figures below are quoted; the workbook is not redistributed.
- **Horizon:** 30-year figures, the nearest to a retirement's length. (10-year: US large cap
  9.77, US aggregate 5.73, cash 4.34.)
- **Convention: not stated** in the workbook. Treated as **arithmetic**, the cautious reading:
  read as geometric, the stock figure would be about 1.9 points higher.

| Row | 30-year return | Volatility |
|---|---|---|
| US large cap equities (MSCI USA) | 8.78 | 19.39 |
| US aggregate bond index | 5.05 | 4.74 |
| US cash (3-month Treasury bill) | 3.81 | — |

- **Correlations:** BlackRock gives each asset's correlation only with two composites,
  "Government bonds" and "Equities": US large cap −0.02 / 0.87; US aggregate 0.78 / −0.06. The
  stock–bond figure here is the aggregate's correlation with equities (−0.06), an approximation.
- Inflation is not published.

## Historical

- **Source:** `MarketHistory.csv` (this folder), months 1954-01 to 2023-06 (834 months).
  1954 begins the period after the 1951 Treasury–Federal Reserve Accord freed bond yields.
- **Method:**
  - Returns are geometric means of the monthly series, annualised.
  - Volatilities and correlations come from calendar-year returns (69 full years), because
    Shiller's monthly averages damp monthly volatility (`MarketHistory.md`).
  - Persistence is the lag-one autocorrelation of monthly inflation.
  - Income yields are Shiller's mean dividend yield and mean 10-year Treasury yield over the
    period.
- Bonds are 10-year Treasuries, not the aggregate index.

| Item | Value |
|---|---|
| Stocks | 10.94 Geo, volatility 17.02, mean dividend yield 2.95 |
| Bonds (10-year Treasury) | 5.49 Geo, volatility 9.33, mean yield 5.61 |
| Cash (3-month bill) | 4.25 Geo |
| Inflation | 3.56 Geo, volatility 2.85 (calendar years), monthly persistence 0.549 |
| Correlations (calendar years) | stock–bond 0.03, stock–inflation −0.20, bond–inflation −0.12 |

## Current income yields (filled into the forecast sets)

No forecaster publishes the income share of its return. The forecast sets use the yields of the
day.

| Yield | Value | Source |
|---|---|---|
| S&P 500 indicated dividend yield | 1.11 | S&P Dow Jones Indices, S&P 500 monthly factsheet, "Dividend Yield are as of September 30, 2026" (Internet Archive capture 2026-10-19) |
| US aggregate bonds, 30-day SEC yield | 5.05 | iShares Core U.S. Aggregate Bond ETF (AGG) product page, "30 Day SEC Yield as of Oct 01, 2026" (Internet Archive capture 2026-10-04); the index's yield to worst is behind a login |
