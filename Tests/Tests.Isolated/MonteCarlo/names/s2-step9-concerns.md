# Slice 2 — step 9 concerns

## Name review applied (step 7)

Clauses the independent grader found uncovered that belong to other slices, skipped here per the
slice rulings:

- REQ-MC-5.5 "whatever its Retirement Date, policy or rules set — experiences the identical Future":
  slice 10. The REQ-MC-5.5 names kept here pin "Future n and its index, Peak and cumulative
  inflation are the same whatever else is generated", as the build plan cites 5.5 for.
- REQ-MC-5.8 "The FI test is run under the two configured values": REQ-MC-12.2's slice.
- REQ-MC-5.9 the income split by the Historical Assumption Set's yields (REQ-MC-7.4) and "Market
  history is an input file versioned with the Run": later slices.

Dropped: `REQ-MC-5.8 the exemplar configuration's two stock-bond values are one negative and one
positive`. It states a fact about a data file, not behaviour; the signs are validated at
configuration (slice 3).
