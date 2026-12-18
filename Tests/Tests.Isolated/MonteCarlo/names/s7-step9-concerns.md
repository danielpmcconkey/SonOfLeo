# Slice 7 — step 9 concerns

## From applying the independent name review (step 7, before reading Src)

- **REQ-MC-9.3 "the plan was not rolled to an IRA"** (grader's Uncovered 1): no name, by the slice ruling. No
  policy in version 1 rolls the employer plan to an IRA, so the condition cannot be reached.
- **REQ-MC-9.11 "unless the rule of 55 applies"** to a Roth employer plan's earnings (grader's Uncovered 4): no
  name, by the slice ruling. The Available-funds definition (§1) gives the rule of 55 only to the plan the
  configuration names as the primary Person's last, and the ruling reads it as not reaching the Roth employer
  plan (the least favourable reading). Flagged for the spec owner: REQ-MC-9.11 states a branch that the
  definition makes unreachable. The spec should either drop "unless the rule of 55 applies" or say which
  Roth employer plan it can reach.
- **REQ-MC-10.4 cash mirroring** (grader 50): REQ-MC-10.4 describes the mirroring exchange only for bonds
  ("while the bucket rule spends bonds ... an equal value of bonds is exchanged"). The draft name claimed a
  cash exchange that nothing in the spec states. Reworded to what the spec says, as the grader proposed:
  `... while the bucket rule spends cash, no exchange is made inside a tax-deferred account`. The spec is
  silent on this case rather than explicit; flagged for the spec owner to confirm.
- **REQ-MC-6.5 exception "except where the rules data says otherwise"** (grader's Uncovered 3). The rules data
  carries such overrides: §8.5's first month of a Social Security benefit (birth month for those born on the
  1st or 2nd when claiming early; the month the age is attained at or after FRA) and "attaining an age is the
  day before the birthday", and §4's "the first RMD is for the year the Person reaches the RMD age". The
  Social Security ones are already named and tested by slice 5 (`REQ-MC-3.20 REQ-MC-6.5 ...` in
  SocialSecurity.fs). The grader's two rewrites for the Social Security and RMD names ("first paid in the
  first month on whose first day that Person is at their own claiming age"; "RMDs begin in the first month on
  whose first day that Person is at their own RMD age") would contradict those overrides, so they were fixed
  instead to the rules data's own terms:
  - `REQ-MC-6.5 REQ-MC-3.20 each Person's Social Security benefit is first paid in the month the rules data gives for that Person's own claiming age and birthdate, whatever the other Person's age`
  - `REQ-MC-6.5 REQ-MC-9.9 each Person's first required minimum distribution is for the calendar year that Person reaches their own birth year's RMD age, and none is required in an earlier year, whatever the other Person's age`
  - `REQ-MC-6.5 REQ-MC-9.9 a Person's required minimum distribution is drawn only from that Person's own tax-deferred accounts, the other Person's accounts unchanged`
- **REQ-MC-9.8 bracket fill** (grader's Uncovered 2): added, citing REQ-MC-9.5 (slice 9's), which defines the
  bracket fill.
- The grader's rewrites for names scoring 80 to 85 were applied as well where it proposed one (older owner
  "even when the younger owner's holds the larger balance"; "is first drawn" for the spouse's IRA; "no Roth
  earnings are drawn"). Each only strengthens the claim.
