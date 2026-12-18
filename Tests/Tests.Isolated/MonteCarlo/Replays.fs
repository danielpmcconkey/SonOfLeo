module Tests.Isolated.MonteCarlo.Replays

open Xunit

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers the minimum window gives one replay Life for each candidate, tested pair and Assumption Set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers exactly the minimum window gives a replay`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers one month less than the minimum window gives no replay`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers the window cut short at the Horizon, though less than the configured minimum window, gives a replay`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay starts from the state at the candidate of the validation median Life by countable wealth, rescaled to the tested pair`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 each Assumption Set's replays start from that set's own validation median Life under the first correlation value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay's month at the candidate lives the history of the replay start month, and each later month the next month of history`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay whose history ends before the Horizon lives as many months as history holds`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay whose history runs past the Horizon stops at the Horizon`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay never bankrupt whose Funded Ratio at the window's end equals K passes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay never bankrupt whose Funded Ratio at the window's end is below K fails`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay whose Funded Ratio falls below K inside the window but is at least K at the window's end passes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay bankrupt in the window's last month fails`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay bankrupt in the month after the window ends passes when its Funded Ratio at the window's end is at least K`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 the window is the configured minimum window counted from the candidate, not from the replay start month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 when the Horizon comes before the window's end the window ends at the Horizon and the replay is judged there`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay's recorded Life continues past the window's end until history runs out or the Horizon, whichever comes first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 the same replay judged under two Assumption Sets with different expected inflation gets, under each, the Funded Ratio computed at that set's expected inflation`` () =
    Assert.Fail "placeholder: not yet written"
