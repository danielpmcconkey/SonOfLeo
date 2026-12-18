# Monte Carlo — Market History, version 2023-06.1

`MarketHistory.csv`: monthly US market history for the simulator's historical replays
(REQ-MC-5.9) and the Historical assumption set (`MonteCarloAssumptionSets.md`). Compiled
2026-12-17. The version is stored with every Run (REQ-MC-13.2).

## Columns

| Column | Meaning |
|---|---|
| `month` | `YYYY-MM`. Each row is the return over that month |
| `stock` | S&P Composite total return (price change plus dividends), nominal, as a fraction |
| `bond` | 10-year US Treasury total return, nominal, as a fraction |
| `cash` | 3-month Treasury bill return: the previous month's quoted yield ÷ 12 |
| `inflation` | Change in the US Consumer Price Index (CPI-U, not seasonally adjusted) |

Rows run **1934-02 to 2023-06**, 1,073 months, six decimal places. The start is the first month
with a bill rate for the previous month. The end is the last month for which the stock series
has dividends.

## Sources

- **Stocks, bonds, inflation:** Robert J. Shiller, "U.S. Stock Markets 1871–Present and CAPE
  Ratio" (`ie_data.xls`, Data sheet), from shillerdata.com, as downloaded 2026-12-13. Columns
  used: Date, Consumer Price Index, Real Total Return Price, Monthly Total Bond Returns.
  - `stock` = month-on-month change in (Real Total Return Price × CPI).
  - `bond` = Monthly Total Bond Returns − 1. Shiller computes it from the 10-year Treasury yield
    (GS10).
  - `inflation` = month-on-month change in CPI.
- **Cash:** Board of Governors of the Federal Reserve System, 3-Month Treasury Bill Secondary
  Market Rate (series TB3MS), via FRED, Federal Reserve Bank of St. Louis, as downloaded
  2026-12-13.

The source files are not in the repository; these series are derived from them. The
derivation script lives with the operator's planning records. Both stay out by design: third-party
files are not redistributed here (2026-12-17). A reader can check a copy against the sources with
the column definitions above and the check values below.

## Caveats

- **Monthly averages.** Shiller's stock prices are monthly averages of daily closes, so monthly
  stock returns are smoothed: their volatility × √12 is 12.2% (1954–2023), against 17.0% from
  calendar years. A replay's path over a year is right; its month-to-month swings are damped.
  Assumption sets therefore take volatility from calendar years.
- **Bonds are 10-year Treasuries,** longer than the intermediate bonds an investor's bond fund
  typically holds, so replayed bond swings are somewhat larger.
- **Cash** is a bill yield, not a savings-account rate.
- **The series ends 2023-06** (Shiller's dividends end there). A replay starting in 2000 has 23½
  years of history. REQ-MC-12.7's minimum window decides which starts qualify.

## Check values

For a reader verifying a copy: 2008-10 is stock −0.201946, bond 0.026574, cash 0.000942,
inflation −0.010101. 1966-01 is 0.019823, −0.013466, 0.003650, 0.000000.
