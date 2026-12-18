# Slice 4 — placeholders carried to a later slice

Each stays as named (the contract) and is marked `Skip = "carried to slice N: …"`. Slice N's test
writer un-skips it and writes it. Slice 4's Src computes a year's tax from annual totals; none of these
can be reached honestly through it (`s4-step9-concerns.md`, step 9). N is the first slice in
`Architecture/MonteCarlo/build-plan.md` that builds the behaviour.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-7.7 the income of every month in a calendar year is taxed together on the year's total, not month by month` | `Taxes.fs` | 8 | The year's income is summed from its months where `TaxSettlement` settles the year's tax in December. |
| `REQ-MC-7.7 REQ-MC-6.5 the standard deduction grows by the additional 65-or-older amount for each spouse 65 or older by year end` | `Taxes.fs` | 8 | The count of spouses 65 or older by year end is made where the year's tax record is assembled. It should count with `FederalTax.attainsAgeByYearEnd`, which applies the rules data's "attaining an age is the day before the birthday", so a spouse born on 1 January counts in the year before the 65th birthday (fixer ruling CR-5). |
| `REQ-MC-7.7 REQ-MC-6.5 an IRA distribution after separation in the year the owner turns 55 still adds 10 percent of its taxable amount to federal tax` | `Taxes.fs` | 7 | Whether a distribution comes from an IRA or the employer plan (so whether the rule of 55 can apply) is the funding order's (`Funding`, `TaxDeferredOrder`). |
| `REQ-MC-7.8 no rental net result, depreciation or suspended loss arises for any month before the Retirement Date` | `Rental.fs` | 8 | The rental's months count from the Retirement Date in `RetirementMonth`; the Projection Life (slice 6) models no rent. |
| `REQ-MC-7.8 a Floor Line not tagged to the rental does not reduce the rental's net result` | `Rental.fs` | 8 | Which Floor Lines are the rental's expenses is chosen where `RetirementMonth` gathers the year's rental figures. |
| `REQ-MC-7.8 in the Retirement Date's year the net result counts rent, tagged Floor Lines and Loan interest only from the Retirement Date's month` | `Rental.fs` | 8 | The Retirement Date's month starts the rental's year in `RetirementMonth`. |
| `REQ-MC-7.8 the principal part of the rental Loan's payments does not reduce the rental's net result while the interest part does` | `Rental.fs` | 8 | The Loan's interest is split from principal (slice 3's amortisation) where the year's rental expenses are gathered. |
| `REQ-MC-7.8 each asset depreciates from its own basis and month placed in service, and the year's depreciation is the sum over the assets` | `Rental.fs` | 8 | `Depreciation.forYear` works on one asset; summing the configured assets is done where the year's rental figures are gathered. |
