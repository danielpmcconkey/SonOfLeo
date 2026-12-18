# Slice 12: tests carried to a later slice

| Name | File | Target slice | Why |
|---|---|---|---|
| REQ-MC-2.2 a Run explained after SonOfLeo's data for its as-of date has changed shows the Start State it stored, not the changed read | Tests/Tests.Integrated/MonteCarlo/ResultsStore.fs | 14 | Nothing explains a Run before slice 14 (the Run), and the results store holds no connection to SonOfLeo, so changing SonOfLeo's as-of data can have no effect a slice 12 test could see. Slice 14 writes it: run, change SonOfLeo's as-of data, explain. |
