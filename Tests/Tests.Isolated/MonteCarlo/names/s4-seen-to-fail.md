# Slice 4 — every assertion seen to fail (constraint 3)

Each perturbation was applied, the Taxes and Rental tests rebuilt and run, the failure read, and the
perturbation reverted (a /tmp-held script, seven rounds: round k perturbs the k-th assertion of every test,
so each of the 138 assertions was perturbed alone within its test). A number is perturbed by +1, a boolean
flipped, a text given a trailing X. Every perturbed run failed, and every failure shows the perturbed value
as Expected. Failure text is xUnit's, abridged to the lines that show the values.

- **Rental.fs** `REQ-MC-7.8 a year's suspended loss is added to the configured suspended losses carried into the next year`
  - perturbation: `eq 17000.0 -> eq 17001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 17001 (rounded from 17001)`
    - `Actual:   17000 (rounded from 17000)`
- **Rental.fs** `REQ-MC-7.8 an asset in service for a whole year depreciates by its basis divided by 27.5 that year`
  - perturbation: `eq 10000.0 -> eq 10001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10001 (rounded from 10001)`
    - `Actual:   10000 (rounded from 10000)`
- **Rental.fs** `REQ-MC-7.8 an asset placed in service in a month depreciates in that year by its full-year amount times the months from that month's mid-point to year end over 12`
  - perturbation: `eq (10000.0 * 8.5 / 12.0) -> eq ((10000.0 * 8.5 / 12.0) + 1.0)`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 7084.3333329999996 (rounded from 7084.333333333333)`
    - `Actual:   7083.3333329999996 (rounded from 7083.333333333333)`
  - perturbation: `eq (10000.0 * 0.5 / 12.0) -> eq ((10000.0 * 0.5 / 12.0) + 1.0)`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 417.66666700000002 (rounded from 417.66666666666669)`
    - `Actual:   416.66666700000002 (rounded from 416.66666666666669)`
- **Rental.fs** `REQ-MC-7.8 an asset whose recovery period has ended adds no depreciation in later years`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Rental.fs** `REQ-MC-7.8 an asset's depreciation in the year its recovery period ends is the remainder that brings its total to its basis`
  - perturbation: `eq 9500.0 -> eq 9501.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 9501 (rounded from 9501)`
    - `Actual:   9500 (rounded from 9500)`
  - perturbation: `eq 330000.0 -> eq 330001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 330001 (rounded from 330001)`
    - `Actual:   330000 (rounded from 330000)`
- **Rental.fs** `REQ-MC-7.8 in a later loss year suspended losses are released only up to the allowance left after that year's own loss`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
  - perturbation: `eq 3000.0 -> eq 3001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 3001 (rounded from 3001)`
    - `Actual:   3000 (rounded from 3000)`
- **Rental.fs** `REQ-MC-7.8 suspended losses beyond a later year's rental profit are released only as far as that year's allowance permits and the rest stays suspended`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
  - perturbation: `eq 10000.0 -> eq 10001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10001 (rounded from 10001)`
    - `Actual:   10000 (rounded from 10000)`
- **Rental.fs** `REQ-MC-7.8 the 25,000 allowance and its phase-out from 100,000 to 150,000 are unchanged in a year decades on under high inflation`
  - perturbation: `eq -25000.0 -> eq -24999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -24999 (rounded from -24999)`
    - `Actual:   -25000 (rounded from -25000)`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   -0 (rounded from -0)`
- **Rental.fs** `REQ-MC-7.8 the allowance falls by half of MAGI over 100,000, so at 120,000 a 20,000 loss is deducted to 15,000 and 5,000 suspended`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
  - perturbation: `eq 5000.0 -> eq 5001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 5001 (rounded from 5001)`
    - `Actual:   5000 (rounded from 5000)`
- **Rental.fs** `REQ-MC-7.8 the allowance is computed on MAGI before the rental loss is subtracted, so a loss that would carry MAGI below 100,000 still faces the phase-out`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
  - perturbation: `eq 10000.0 -> eq 10001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10001 (rounded from 10001)`
    - `Actual:   10000 (rounded from 10000)`
- **Rental.fs** `REQ-MC-7.8 the configured suspended losses are released against a later year's rental profit up to that profit, whatever MAGI is`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   -0 (rounded from -0)`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
  - perturbation: `eq 3000.0 -> eq 3001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 3001 (rounded from 3001)`
    - `Actual:   3000 (rounded from 3000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Rental.fs** `REQ-MC-7.8 the rental's net result for a year is its rent less its tagged Floor Lines less its Loan's interest less the year's depreciation`
  - perturbation: `eq 17000.0 -> eq 17001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 17001 (rounded from 17001)`
    - `Actual:   17000 (rounded from 17000)`
- **Rental.fs** `REQ-MC-7.8 two households in the phase-out range differing only in taxable Social Security deduct the same rental loss`
  - perturbation: `eq 34000.0 -> eq 34001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 34001 (rounded from 34001)`
    - `Actual:   34000 (rounded from 34000)`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
  - perturbation: `eq -15000.0 -> eq -14999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -14999 (rounded from -14999)`
    - `Actual:   -15000 (rounded from -15000)`
- **Rental.fs** `REQ-MC-7.8 with MAGI at or below 100,000 a rental loss over 25,000 is deducted to 25,000 and the rest suspended`
  - perturbation: `eq -25000.0 -> eq -24999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -24999 (rounded from -24999)`
    - `Actual:   -25000 (rounded from -25000)`
  - perturbation: `eq 15000.0 -> eq 15001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 15001 (rounded from 15001)`
    - `Actual:   15000 (rounded from 15000)`
- **Rental.fs** `REQ-MC-7.8 with MAGI at or below 100,000 the household, taken to participate actively, deducts a rental loss of up to 25,000 in full`
  - perturbation: `eq -25000.0 -> eq -24999.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: -24999 (rounded from -24999)`
    - `Actual:   -25000 (rounded from -25000)`
  - perturbation: `eq 75000.0 -> eq 75001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 75001 (rounded from 75001)`
    - `Actual:   75000 (rounded from 75000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Rental.fs** `REQ-MC-7.8 with MAGI of 150,000 or more no rental loss is deductible and all of it is suspended`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   -0 (rounded from -0)`
  - perturbation: `eq 10000.0 -> eq 10001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10001 (rounded from 10001)`
    - `Actual:   10000 (rounded from 10000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   -0 (rounded from -0)`
  - perturbation: `eq 10000.0 -> eq 10001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10001 (rounded from 10001)`
    - `Actual:   10000 (rounded from 10000)`
- **Taxes.fs** `REQ-MC-7.7 North Carolina taxable income leaves out Social Security in full and is not reduced by the federal standard or senior deductions`
  - perturbation: `eq 94000.0 -> eq 94001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 94001 (rounded from 94001)`
    - `Actual:   94000 (rounded from 94000)`
  - perturbation: `eq 1376.55 -> eq 1377.55`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1377.55 (rounded from 1377.55)`
    - `Actual:   1376.55 (rounded from 1376.55)`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 a conversion withdrawn before 59 and a half within five taxable years of the conversion year adds 10 percent of the conversion's taxable amount to federal tax and nothing to that year's ordinary income`
  - perturbation: `eqBool true -> eqBool false`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: False`
    - `Actual:   True`
  - perturbation: `eqBool false -> eqBool true`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: True`
    - `Actual:   False`
  - perturbation: `eq 60000.0 -> eq 60001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 60001 (rounded from 60001)`
    - `Actual:   60000 (rounded from 60000)`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 a distribution from a tax-deferred account before 59 and a half adds 10 percent of its taxable amount to federal tax and is counted in income once, not again for the additional tax`
  - perturbation: `eqBool true -> eqBool false`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: False`
    - `Actual:   True`
  - perturbation: `eqBool false -> eqBool true`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: True`
    - `Actual:   False`
  - perturbation: `eq 80000.0 -> eq 80001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80001 (rounded from 80001)`
    - `Actual:   80000 (rounded from 80000)`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
  - perturbation: `eq 9414.55 -> eq 9415.55`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 9415.5499999999993 (rounded from 9415.5499999999993)`
    - `Actual:   9414.5499999999993 (rounded from 9414.5499999999993)`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 a non-qualified HSA withdrawal before 65 adds its amount to ordinary income once and 20 percent of it to federal tax`
  - perturbation: `eqBool true -> eqBool false`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: False`
    - `Actual:   True`
  - perturbation: `eq 70000.0 -> eq 70001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 70001 (rounded from 70001)`
    - `Actual:   70000 (rounded from 70000)`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 a non-qualified HSA withdrawal from 65 adds its amount to ordinary income and no additional tax`
  - perturbation: `eqBool false -> eqBool true`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: True`
    - `Actual:   False`
  - perturbation: `eq 70000.0 -> eq 70001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 70001 (rounded from 70001)`
    - `Actual:   70000 (rounded from 70000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 an employer-plan distribution after separation in or after the calendar year the owner turns 55 adds no additional tax`
  - perturbation: `eqBool true -> eqBool false`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: False`
    - `Actual:   True`
  - perturbation: `eqBool true -> eqBool false`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: False`
    - `Actual:   True`
  - perturbation: `eqBool false -> eqBool true`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: True`
    - `Actual:   False`
  - perturbation: `eqBool false -> eqBool true`
    - `Assert.Equal() Failure: Values differ`
    - `Expected: True`
    - `Actual:   False`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 the senior deduction is 6,000 per spouse 65 or older less 6 percent of MAGI over 150,000`
  - perturbation: `eq 43900.0 -> eq 43901.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 43901 (rounded from 43901)`
    - `Actual:   43900 (rounded from 43900)`
  - perturbation: `eq 38050.0 -> eq 38051.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 38051 (rounded from 38051)`
    - `Actual:   38050 (rounded from 38050)`
  - perturbation: `eq 47500.0 -> eq 47501.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 47501 (rounded from 47501)`
    - `Actual:   47500 (rounded from 47500)`
  - perturbation: `eq 35500.0 -> eq 35501.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 35501 (rounded from 35501)`
    - `Actual:   35500 (rounded from 35500)`
- **Taxes.fs** `REQ-MC-7.7 a Roth conversion adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`
  - perturbation: `eq 80000.0 -> eq 80001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80001 (rounded from 80001)`
    - `Actual:   80000 (rounded from 80000)`
  - perturbation: `eq 2840.0 -> eq 2841.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2841 (rounded from 2841)`
    - `Actual:   2840 (rounded from 2840)`
  - perturbation: `eq 10300.0 -> eq 10301.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10301 (rounded from 10301)`
    - `Actual:   10300 (rounded from 10300)`
- **Taxes.fs** `REQ-MC-7.7 a capital loss carryforward offsets the next year's capital gains first, then up to 3,000 of ordinary income, and only what remains carries on`
  - perturbation: `eq 13000.0 -> eq 13001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 13001 (rounded from 13001)`
    - `Actual:   13000 (rounded from 13000)`
  - perturbation: `eq 73000.0 -> eq 73001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 73001 (rounded from 73001)`
    - `Actual:   73000 (rounded from 73000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
  - perturbation: `eq 57000.0 -> eq 57001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 57001 (rounded from 57001)`
    - `Actual:   57000 (rounded from 57000)`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
  - perturbation: `eq 58000.0 -> eq 58001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 58001 (rounded from 58001)`
    - `Actual:   58000 (rounded from 58000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Taxes.fs** `REQ-MC-7.7 a household configuration naming a state the rules data does not carry fails the Run with an error naming that state`
  - perturbation: `eqText "TX" -> eqText "TXX"`
    - `Assert.Equal() Failure: Strings differ`
    - `↓ (pos 2)`
    - `Expected: "TXX"`
  - perturbation: `eqText "NC" -> eqText "NCX"`
    - `Assert.Equal() Failure: Strings differ`
    - `↓ (pos 2)`
    - `Expected: "NCX"`
- **Taxes.fs** `REQ-MC-7.7 a long-term loss offsets short-term gains before the bracket rates apply`
  - perturbation: `eq 15000.0 -> eq 15001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 15001 (rounded from 15001)`
    - `Actual:   15000 (rounded from 15000)`
  - perturbation: `eq 18640.0 -> eq 18641.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 18641 (rounded from 18641)`
    - `Actual:   18640 (rounded from 18640)`
- **Taxes.fs** `REQ-MC-7.7 a net capital loss of 3,000 or less offsets ordinary income in full and leaves no carryforward`
  - perturbation: `eq 57000.0 -> eq 57001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 57001 (rounded from 57001)`
    - `Actual:   57000 (rounded from 57000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
  - perturbation: `eq 59000.0 -> eq 59001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 59001 (rounded from 59001)`
    - `Actual:   59000 (rounded from 59000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Taxes.fs** `REQ-MC-7.7 a net capital loss over 3,000 offsets 3,000 of ordinary income and carries the rest to the next year`
  - perturbation: `eq 57000.0 -> eq 57001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 57001 (rounded from 57001)`
    - `Actual:   57000 (rounded from 57000)`
  - perturbation: `eq 7000.0 -> eq 7001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 7001 (rounded from 7001)`
    - `Actual:   7000 (rounded from 7000)`
- **Taxes.fs** `REQ-MC-7.7 a net capital loss reduces net investment income by exactly the part of it allowed under the 3,000 limit`
  - perturbation: `eq 48000.0 -> eq 48001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 48001 (rounded from 48001)`
    - `Actual:   50000 (rounded from 50000)`
  - perturbation: `eq 47000.0 -> eq 47001.0` (run alone, with the first assertion set to the observed 50,000 so this one is reached; the test is red on Src, see s4-failures.md)
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 47001 (rounded from 47001)`
    - `Actual:   50000 (rounded from 50000)`
- **Taxes.fs** `REQ-MC-7.7 a positive rental net result adds its amount to net investment income`
  - perturbation: `eq 30000.0 -> eq 30001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 30001 (rounded from 30001)`
    - `Actual:   30000 (rounded from 30000)`
- **Taxes.fs** `REQ-MC-7.7 a positive rental net result adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`
  - perturbation: `eq 80000.0 -> eq 80001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80001 (rounded from 80001)`
    - `Actual:   80000 (rounded from 80000)`
  - perturbation: `eq 2840.0 -> eq 2841.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2841 (rounded from 2841)`
    - `Actual:   2840 (rounded from 2840)`
  - perturbation: `eq 10300.0 -> eq 10301.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10301 (rounded from 10301)`
    - `Actual:   10300 (rounded from 10300)`
- **Taxes.fs** `REQ-MC-7.7 a rental loss leaves net investment income unchanged`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
  - perturbation: `eq 10000.0 -> eq 10001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10001 (rounded from 10001)`
    - `Actual:   10000 (rounded from 10000)`
- **Taxes.fs** `REQ-MC-7.7 a short-term gain adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income, not by the long-term rates`
  - perturbation: `eq 80000.0 -> eq 80001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80001 (rounded from 80001)`
    - `Actual:   80000 (rounded from 80000)`
  - perturbation: `eq 2840.0 -> eq 2841.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2841 (rounded from 2841)`
    - `Actual:   2840 (rounded from 2840)`
  - perturbation: `eq 10300.0 -> eq 10301.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10301 (rounded from 10301)`
    - `Actual:   10300 (rounded from 10300)`
- **Taxes.fs** `REQ-MC-7.7 a short-term loss offsets long-term gains before the long-term rates apply`
  - perturbation: `eq 15000.0 -> eq 15001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 15001 (rounded from 15001)`
    - `Actual:   15000 (rounded from 15000)`
  - perturbation: `eq 17590.0 -> eq 17591.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 17591 (rounded from 17591)`
    - `Actual:   17590 (rounded from 17590)`
- **Taxes.fs** `REQ-MC-7.7 a tax-deferred withdrawal adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`
  - perturbation: `eq 80000.0 -> eq 80001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80001 (rounded from 80001)`
    - `Actual:   80000 (rounded from 80000)`
  - perturbation: `eq 2840.0 -> eq 2841.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2841 (rounded from 2841)`
    - `Actual:   2840 (rounded from 2840)`
  - perturbation: `eq 10300.0 -> eq 10301.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10301 (rounded from 10301)`
    - `Actual:   10300 (rounded from 10300)`
- **Taxes.fs** `REQ-MC-7.7 a year's federal tax applies that year's married-filing-jointly brackets and standard deduction, so one taxable income in 2026 and 2027 is taxed by each year's own figures`
  - perturbation: `eq 117800.0 -> eq 117801.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 117801 (rounded from 117801)`
    - `Actual:   117800 (rounded from 117800)`
  - perturbation: `eq 15340.0 -> eq 15341.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 15341 (rounded from 15341)`
    - `Actual:   15340 (rounded from 15340)`
  - perturbation: `eq 116800.0 -> eq 116801.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 116801 (rounded from 116801)`
    - `Actual:   116800 (rounded from 116800)`
  - perturbation: `eq 14779.0 -> eq 14780.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 14780 (rounded from 14780)`
    - `Actual:   14779 (rounded from 14779)`
- **Taxes.fs** `REQ-MC-7.7 federal tax on an income where the joint and single schedules differ equals the joint schedule's figure`
  - perturbation: `eq 15340.0 -> eq 15341.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 15341 (rounded from 15341)`
    - `Actual:   15340 (rounded from 15340)`
- **Taxes.fs** `REQ-MC-7.7 interest adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`
  - perturbation: `eq 80000.0 -> eq 80001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80001 (rounded from 80001)`
    - `Actual:   80000 (rounded from 80000)`
  - perturbation: `eq 2840.0 -> eq 2841.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2841 (rounded from 2841)`
    - `Actual:   2840 (rounded from 2840)`
  - perturbation: `eq 10300.0 -> eq 10301.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 10301 (rounded from 10301)`
    - `Actual:   10300 (rounded from 10300)`
- **Taxes.fs** `REQ-MC-7.7 net investment income is interest plus dividends plus net capital gains plus a positive rental net result, and nothing else`
  - perturbation: `eq 15000.0 -> eq 15001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 15001 (rounded from 15001)`
    - `Actual:   15000 (rounded from 15000)`
- **Taxes.fs** `REQ-MC-7.7 qualified dividends and long-term gains fill taxable income above ordinary income, so the part of them below the 15 percent breakpoint is taxed at 0 percent and the part above at 15 percent`
  - perturbation: `eq 127800.0 -> eq 127801.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 127801 (rounded from 127801)`
    - `Actual:   127800 (rounded from 127800)`
  - perturbation: `eq 7175.0 -> eq 7176.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 7176 (rounded from 7176)`
    - `Actual:   7175 (rounded from 7175)`
- **Taxes.fs** `REQ-MC-7.7 state tax for North Carolina is the year's scheduled flat rate on federal AGI less the state standard deduction of 25,500`
  - perturbation: `eq 2972.55 -> eq 2973.55`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2973.5500000000002 (rounded from 2973.5500000000002)`
    - `Actual:   2972.5500000000002 (rounded from 2972.5499999999997)`
  - perturbation: `eq 2600.05 -> eq 2601.05`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2601.0500000000002 (rounded from 2601.0500000000002)`
    - `Actual:   2600.0500000000002 (rounded from 2600.0500000000002)`
- **Taxes.fs** `REQ-MC-7.7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
  - perturbation: `eq 100000.0 -> eq 100001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 100001 (rounded from 100001)`
    - `Actual:   100000 (rounded from 100000)`
  - perturbation: `eq 1900.0 -> eq 1901.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1901 (rounded from 1901)`
    - `Actual:   1900 (rounded from 1900)`
- **Taxes.fs** `REQ-MC-7.7 the deductible part of a rental loss reduces ordinary income by that part`
  - perturbation: `eq 105000.0 -> eq 105001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 105001 (rounded from 105001)`
    - `Actual:   105000 (rounded from 105000)`
  - perturbation: `eq 8240.0 -> eq 8241.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 8241 (rounded from 8241)`
    - `Actual:   8240 (rounded from 8240)`
- **Taxes.fs** `REQ-MC-7.7 the net investment income tax is 3.8 percent of MAGI over 250,000 when that is less than net investment income`
  - perturbation: `eq 1900.0 -> eq 1901.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1901 (rounded from 1901)`
    - `Actual:   1900 (rounded from 1900)`
- **Taxes.fs** `REQ-MC-7.7 the net investment income tax is 3.8 percent of net investment income when that is less than MAGI over 250,000`
  - perturbation: `eq 760.0 -> eq 761.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 761 (rounded from 761)`
    - `Actual:   760 (rounded from 760)`
- **Taxes.fs** `REQ-MC-7.7 the senior deduction is zero in every year from 2029`
  - perturbation: `eq 48400.0 -> eq 48401.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 48401 (rounded from 48401)`
    - `Actual:   48400 (rounded from 48400)`
  - perturbation: `eq 36350.0 -> eq 36351.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 36351 (rounded from 36351)`
    - `Actual:   36350 (rounded from 36350)`
  - perturbation: `eq 36100.0 -> eq 36101.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 36101 (rounded from 36101)`
    - `Actual:   36100 (rounded from 36100)`
  - perturbation: `eq 34150.0 -> eq 34151.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 34151 (rounded from 34151)`
    - `Actual:   34150 (rounded from 34150)`
- **Taxes.fs** `REQ-MC-7.7 with MAGI at or below 250,000 the net investment income tax is zero however large net investment income is`
  - perturbation: `eq 250000.0 -> eq 250001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 250001 (rounded from 250001)`
    - `Actual:   250000 (rounded from 250000)`
  - perturbation: `eq 250000.0 -> eq 250001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 250001 (rounded from 250001)`
    - `Actual:   250000 (rounded from 250000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Taxes.fs** `REQ-MC-7.7 with all of taxable income below the 15 percent breakpoint, qualified dividends and long-term gains are taxed at 0 percent`
  - perturbation: `eq 67800.0 -> eq 67801.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 67801 (rounded from 67801)`
    - `Actual:   67800 (rounded from 67800)`
  - perturbation: `eq 780.0 -> eq 781.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 781 (rounded from 781)`
    - `Actual:   780 (rounded from 780)`
- **Taxes.fs** `REQ-MC-7.7 with provisional income above 44,000 taxable Social Security is the lesser of 85 percent of the benefits and (85 percent of the excess over 44,000 plus the lesser of the tier-one amount and 6,000)`
  - perturbation: `eq 28100.0 -> eq 28101.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 28101 (rounded from 28101)`
    - `Actual:   28100 (rounded from 28100)`
  - perturbation: `eq 5700.0 -> eq 5701.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 5701 (rounded from 5701)`
    - `Actual:   5700 (rounded from 5700)`
  - perturbation: `eq 17000.0 -> eq 17001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 17001 (rounded from 17001)`
    - `Actual:   17000 (rounded from 17000)`
- **Taxes.fs** `REQ-MC-7.7 with provisional income at or below 32,000 no Social Security is taxable`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
  - perturbation: `eq 12000.0 -> eq 12001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 12001 (rounded from 12001)`
    - `Actual:   12000 (rounded from 12000)`
  - perturbation: `eq 0.0 -> eq 1.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 1 (rounded from 1)`
    - `Actual:   0 (rounded from 0)`
- **Taxes.fs** `REQ-MC-7.7 with provisional income between 32,000 and 44,000 taxable Social Security is the lesser of half the benefits and half the excess over 32,000`
  - perturbation: `eq 3000.0 -> eq 3001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 3001 (rounded from 3001)`
    - `Actual:   3000 (rounded from 3000)`
  - perturbation: `eq 2000.0 -> eq 2001.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 2001 (rounded from 2001)`
    - `Actual:   2000 (rounded from 2000)`
- **Taxes.fs** `REQ-MC-7.7 with taxable income above the 20 percent breakpoint, the part of qualified dividends and long-term gains above it is taxed at 20 percent`
  - perturbation: `eq 727800.0 -> eq 727801.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 727801 (rounded from 727801)`
    - `Actual:   727800 (rounded from 727800)`
  - perturbation: `eq 102880.0 -> eq 102881.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 102881 (rounded from 102881)`
    - `Actual:   102880 (rounded from 102880)`
- **Taxes.fs** `REQ-MC-7.7 with taxable income between the 15 and 20 percent breakpoints, the part of qualified dividends and long-term gains between them is taxed at 15 percent`
  - perturbation: `eq 227800.0 -> eq 227801.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 227801 (rounded from 227801)`
    - `Actual:   227800 (rounded from 227800)`
  - perturbation: `eq 22175.0 -> eq 22176.0`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 22176 (rounded from 22176)`
    - `Actual:   22175 (rounded from 22175)`

## Fixer (2026-12-18): tests changed or added for the slice 4 rulings

Each perturbation was applied, the test run alone, and the Src restored.

- **Taxes.fs** `REQ-MC-7.7 a Roth conversion adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`
  - perturbation: Src: drop `+ income.rothConversions` from ordinary income in `TaxForYear.compute`
    - `Assert.Equal() Failure: Values are not within 6 decimal places`
    - `Expected: 80000`
    - `Actual:   0`
- **Taxes.fs** `REQ-MC-7.7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income`
  - perturbation: Src: drop `+ income.rothConversions` from ordinary income (the new conversion case)
    - `Expected: 1900`
    - `Actual:   0`
- **Taxes.fs** `REQ-MC-7.7 the deductible part of a rental loss reduces net investment income by that part`
  - perturbation: Src: floor the rental term at zero in `netInvestmentIncome` (the old reading)
    - `Expected: 2000`
    - `Actual:   10000`
- **Taxes.fs** `REQ-MC-7.7 a net capital loss reduces net investment income by exactly the part of it allowed under the 3,000 limit`
  - perturbation: Src: pass the net gains without `- capital.lossDeducted` (the old code)
    - `Expected: 48000`
    - `Actual:   50000`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 a conversion withdrawn before 59 and a half within five taxable years of the conversion year adds 10 percent of the conversion's taxable amount to federal tax and nothing to that year's ordinary income`
  - perturbation: Src: `earlyDistributionApplies` with `<=` (59½ itself counted early)
    - `Assert.Equal() Failure: Values differ`
    - `Expected: False`
    - `Actual:   True`
- **Taxes.fs** `REQ-MC-7.7 federal tax with qualified dividends and long-term gains never exceeds the ordinary bracket tax on the whole of taxable income`
  - perturbation: Src: `incomeTax` returns `stacked` without the 1(h)(1) cap
    - `Expected: 11504`
    - `Actual:   11534`
- **Taxes.fs** `REQ-MC-7.7 the 3,000 offset against ordinary income uses up carryforward only as far as taxable income before the offset absorbs it, and the rest carries on`
  - perturbation: Src: carry out `capital.carryforwardOut` (the full 3,000 always used up)
    - `Expected: 9200`
    - `Actual:   7000`
- **Taxes.fs** `REQ-MC-7.7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it`
  - perturbation: Src: `attainsAgeByYearEnd` attains the age on the birthday itself (no `PlusDays(-1)`)
    - `Assert.Equal() Failure: Values differ`
    - `Expected: True`
    - `Actual:   False`
- **RulesProjection.fs** `REQ-MC-4.3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026`
  - perturbation: Src: remove the not-in-force branch of `projectYear` (the old code)
    - `Rules row state.nc.constitutionalCeiling has no value for 2026; its first year is 2027.`

### Each new assertion perturbed alone within its test (five rounds; round k perturbs the k-th new assertion of every changed or added test)

Every round failed exactly the perturbed tests, each showing the perturbed value as Expected:

```
## round 1: 7 perturbations
PERTURB eq 2000.0 whole.adjustedGrossIncome -> eq 2001.0 whole.adjustedGrossIncome
PERTURB eq 100000.0 converted.netInvestmentIncome -> eq 100001.0 converted.netInvestmentIncome
PERTURB eqBool true -> eqBool false
PERTURB eq 100000.0 result.taxableIncome -> eq 100001.0 result.taxableIncome
PERTURB eq 30000.0 partly.adjustedGrossIncome -> eq 30001.0 partly.adjustedGrossIncome
PERTURB eqBool true (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 1)) 65 2025) -> eqBool false (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 1)) 65 2025)
PERTURB Assert.Equal(2026, year.year) -> Assert.Equal(2027, year.year)
FAILED 7 federal tax with qualified dividends and long-term gains never exceeds the ordinary bracket tax on the whole of taxable income
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 100001 (rounded from 100001)
    Actual:   100000 (rounded from 100000)
FAILED 3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026
    Assert.Equal() Failure: Values differ
    Expected: 2027
    Actual:   2026
FAILED 7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it
    Assert.Equal() Failure: Values differ
    Expected: False
    Actual:   True
FAILED 7 the deductible part of a rental loss reduces net investment income by that part
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 2001 (rounded from 2001)
    Actual:   2000 (rounded from 2000)
FAILED 7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 100001 (rounded from 100001)
    Actual:   100000 (rounded from 100000)
FAILED 7 the 3,000 offset against ordinary income uses up carryforward only as far as taxable income before the offset absorbs it, and the rest carries on
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 30001 (rounded from 30001)
    Actual:   30000 (rounded from 30000)
FAILED 7 REQ-MC-6.5 a conversion withdrawn before 59 and a half within five taxable years of the conversion year adds 10 percent of the conversion's taxable amount to federal tax and nothing to that year's ordinary income
    Assert.Equal() Failure: Values differ
    Expected: False
    Actual:   True
## round 2: 7 perturbations
PERTURB eq 2000.0 whole.netInvestmentIncome -> eq 2001.0 whole.netInvestmentIncome
PERTURB eq 1900.0 converted.netInvestmentIncomeTax -> eq 1901.0 converted.netInvestmentIncomeTax
PERTURB // Interest 60,000; 20,000 of a conversion -> // Interest 60,000; 20,000 of a conversion
PERTURB eq 11504.0 result.federalIncomeTax -> eq 11505.0 result.federalIncomeTax
PERTURB eq 9200.0 partly -> eq 9201.0 partly
PERTURB eqBool false (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 1)) 65 2024) -> eqBool true (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 1)) 65 2024)
PERTURB Assert.Equal((RulesData.rows rules).Length, year.values.Length) -> Assert.Equal((RulesData.rows rules).Length + 1, year.values.Length)
FAILED 7 federal tax with qualified dividends and long-term gains never exceeds the ordinary bracket tax on the whole of taxable income
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 11505 (rounded from 11505)
    Actual:   11504 (rounded from 11504)
FAILED 7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it
    Assert.Equal() Failure: Values differ
    Expected: True
    Actual:   False
FAILED 7 the deductible part of a rental loss reduces net investment income by that part
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 2001 (rounded from 2001)
    Actual:   2000 (rounded from 2000)
FAILED 7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 1901 (rounded from 1901)
    Actual:   1900 (rounded from 1900)
FAILED 7 the 3,000 offset against ordinary income uses up carryforward only as far as taxable income before the offset absorbs it, and the rest carries on
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 9201 (rounded from 9201)
    Actual:   9200 (rounded from 9200)
FAILED 7 REQ-MC-6.5 a conversion withdrawn before 59 and a half within five taxable years of the conversion year adds 10 percent of the conversion's taxable amount to federal tax and nothing to that year's ordinary income
    Assert.Equal() Failure: Values differ
    Expected: True
    Actual:   False
FAILED 3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026
    Assert.Equal() Failure: Values differ
    Expected: 132
    Actual:   131
## round 3: 4 perturbations
PERTURB eq 105000.0 part.adjustedGrossIncome -> eq 105001.0 part.adjustedGrossIncome
PERTURB eq 17000.0 none.adjustedGrossIncome -> eq 17001.0 none.adjustedGrossIncome
PERTURB eqBool false (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 2)) 65 2025) -> eqBool true (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 2)) 65 2025)
PERTURB Assert.True(Double.IsNaN year.values[ceilingAt] -> Assert.True(not (Double.IsNaN year.values[ceilingAt])
FAILED 3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026
    state.nc.constitutionalCeiling has NaN in 2026
FAILED 7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it
    Assert.Equal() Failure: Values differ
    Expected: True
    Actual:   False
FAILED 7 the deductible part of a rental loss reduces net investment income by that part
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 105001 (rounded from 105001)
    Actual:   105000 (rounded from 105000)
FAILED 7 the 3,000 offset against ordinary income uses up carryforward only as far as taxable income before the offset absorbs it, and the rest carries on
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 17001 (rounded from 17001)
    Actual:   17000 (rounded from 17000)
## round 4: 4 perturbations
PERTURB eq 35000.0 part.netInvestmentIncome -> eq 35001.0 part.netInvestmentIncome
PERTURB eq 10000.0 none.carriedOut -> eq 10001.0 none.carriedOut
PERTURB eqBool true (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 2)) 65 2026) -> eqBool false (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 2)) 65 2026)
PERTURB Assert.Empty withoutValue -> Assert.NotEmpty withoutValue
FAILED 3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026
    Assert.NotEmpty() Failure: Collection was empty
FAILED 7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it
    Assert.Equal() Failure: Values differ
    Expected: False
    Actual:   True
FAILED 7 the deductible part of a rental loss reduces net investment income by that part
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 35001 (rounded from 35001)
    Actual:   35000 (rounded from 35000)
FAILED 7 the 3,000 offset against ordinary income uses up carryforward only as far as taxable income before the offset absorbs it, and the rest carries on
    Assert.Equal() Failure: Values are not within 6 decimal places
    Expected: 10001 (rounded from 10001)
    Actual:   10000 (rounded from 10000)
## round 5: 2 perturbations
PERTURB eqBool true (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 12, 31)) 65 2026) -> eqBool false (FederalTax.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 12, 31)) 65 2026)
PERTURB Assert.Equal(0.035, in2027 -> Assert.Equal(0.036, in2027
FAILED 7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it
    Assert.Equal() Failure: Values differ
    Expected: False
    Actual:   True
FAILED 3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026
    Assert.Equal() Failure: Values are not within 9 decimal places
    Expected: 0.035999999999999997 (rounded from 0.035999999999999997)
    Actual:   0.035000000000000003 (rounded from 0.035000000000000003)
```
