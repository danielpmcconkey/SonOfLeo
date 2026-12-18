# Slice 7 — placeholders carried to a later slice

Each stays as named (the contract), marked `[<Fact(Skip = "carried to slice N: ...")>]`. Slice N's test writer
un-skips and writes it.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-6.5 REQ-MC-9.9 each Person's first required minimum distribution is for the calendar year that Person reaches their own birth year's RMD age, and none is required in an earlier year, whatever the other Person's age` | Funding.fs | 8 | Required minimum distributions (REQ-MC-9.9) are topped up in the retirement month's December; slice 7 makes none. |
| `REQ-MC-6.5 REQ-MC-9.9 a Person's required minimum distribution is drawn only from that Person's own tax-deferred accounts, the other Person's accounts unchanged` | Funding.fs | 8 | Same. |
| `REQ-MC-6.5 REQ-MC-3.20 each Person's Social Security benefit is first paid in the month the rules data gives for that Person's own claiming age and birthdate, whatever the other Person's age` | Funding.fs | 8 | Benefits are paid in a Life by the retirement month (REQ-MC-7.2). The start month per Person is already tested by slice 5 (`REQ-MC-3.20 REQ-MC-6.5 ...` in SocialSecurity.fs); this name claims the payment in a Life. |
| `REQ-MC-10.4 a brokerage stock sale fully mirrored by an exchange in a month deeper in Drawdown than the configured depth is not a Forced Equity Sale` | AssetClassReduction.fs | 10 | Forced Equity Sales are judged and recorded by the Retirement Life (REQ-MC-11.1). `fundMonth` reports `stocksSold` and `stocksBought`, exchanges included, for it to judge from. |
| `REQ-MC-10.4 a brokerage stock sale only partly mirrored in a month deeper in Drawdown than the configured depth is a Forced Equity Sale` | AssetClassReduction.fs | 10 | Same. |

## Written here, carried from earlier slices

- `REQ-MC-7.7 REQ-MC-6.5 an IRA distribution after separation in the year the owner turns 55 still adds 10 percent of
  its taxable amount to federal tax` (Taxes.fs, from `s4-carried.md`): written and passing. The funding order's
  judgement by account kind (`TaxDeferredOrder.carriesAdditionalTax`: the IRA carries it, the last employer plan does
  not, for an owner separated in the year they turn 55), then the year's tax on that base (2,000 on 20,000). The
  funding order never takes such a withdrawal (REQ-MC-9.8); `fundMonth`'s `earlyDistributionBase` is always 0.
- `REQ-MC-8.7 REQ-MC-6.5 a non-qualified HSA withdrawal in the month the holder turns 65 on the 15th bears the
  additional tax, and one in the next month does not` (Healthcare.fs, from `s5-carried.md`): written and passing,
  through `HsaPolicy.withdrawal`, which takes the holder's birthdate and the month.
