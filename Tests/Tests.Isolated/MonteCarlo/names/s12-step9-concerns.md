# Slice 12: step 9 concerns

## From applying the independent name review (step 7)

- Grader's uncovered clause 2, REQ-MC-11.1 "The results database keeps each Life's record where the
  report uses it": no name added here. The slice 12 ruling assigns the choice of which Lives get a
  per-Life record (percentile Lives, the chart's Lives, replays, the present-position test) and the
  report's read path to the report slice. This slice names per-Life and aggregate round trips only.
- Grader's uncovered clause 3, REQ-MC-13.2 "Every Run records a header" (a Run whose header lacks a
  field is refused): first added as a placeholder, then withdrawn before any body was written. Per
  the build plan this slice owns no requirement (REQ-MC-13.2 belongs to slice 14), so under the
  general rulings an uncovered clause is noted here, not named. At this layer the header is an F#
  record whose every field is required, so a missing field cannot be built; whether a Run can be
  stored without a header is slice 14's to name.

## Step 9 (after reading the Src)

- `REQ-MC-2.2 a Run explained after SonOfLeo's data for its as-of date has changed shows the Start
  State it stored, not the changed read` (the grader's rewrite, applied because it scored 70): left
  failing. It cannot be reached honestly at slice 12. Nothing here explains a Run: the report (slice
  13) and the Run (slice 14) do not exist yet. The store also cannot reach SonOfLeo at all, because
  `ResultsTransaction` holds a connection to the results database only. So changing SonOfLeo's data
  for the as-of date can have no effect that a test here could see, and the "not the changed read"
  half would pass however the store behaved. The requirement belongs to slice 14, and slice 14 is
  where this name can be written: run, change SonOfLeo's as-of data, then explain. Suggest moving
  the name there. At this layer the store's half of REQ-MC-2.2 (the Start State is kept whole, as
  read) is covered by the three other REQ-MC-2.2 names.
- `REQ-MC-13.2 a stored Run's start instant reads back as the same instant to the tick`: written
  with an instant at microsecond precision (sub-second digits not zero), because `Clock.now`
  truncates every instant the application makes to the microsecond, which is what `timestamptz`
  stores. An instant with 100-ns ticks would come back truncated, but the application never makes
  one. The spec says only "start instant", so this is not a softening. If the build lead reads
  "to the tick" as 100 ns, the name is aimed past the spec.
