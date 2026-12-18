# Slice 12: failures against the Src (step 11)

None. All 28 written tests pass against the slice 12 Src (merge of `montecarlo-build-s12`).

One test failed on its first run because of the test itself, not the Src. `REQ-MC-11.1 a Run's aggregates read
back ...` compared the Requirement measures as a list in the order written. The store reads them back ordered by
Future set name, and the order they come back in is not part of the claim. The comparison now sorts both sides
by Future set, and every value is still compared.

The one test still failing is the step 9 concern in `s12-step9-concerns.md`. It is a placeholder, not a
failure against the Src.
