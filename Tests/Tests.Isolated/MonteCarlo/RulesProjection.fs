module Tests.Isolated.MonteCarlo.RulesProjection

open System
open Xunit
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.RulesData
open Tests.Helpers.Railroad

module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module IndexPath = Business.FinancialServices.MonteCarlo.RulesProjection.IndexPath

// Projection rules and how a rules-data value is carried into simulated years
// (REQ-MC-4.2, REQ-MC-4.3), exercised on invented rows and invented monthly inflation paths.
//
// Every expected value below is the spec's arithmetic done by hand (exact decimal arithmetic,
// shown in the comment beside it); none is obtained from the code under test.
// A path is created at its first month (the as-of month) with the configured as-of rate; months
// before it grow at that rate, months from it by the path's monthly inflation.

// =============================================================================
// Invented rules data
// =============================================================================

let private noRounding: Rounding = { mode = Down; step = 1.0 }

let emptyTables: RulesTables =
    { ordinaryBrackets = []
      capitalGainsBrackets = []
      rmdAge = []
      uniformLifetime = ({ divisors = Map.empty; openFrom = 0; openDivisor = 0.0 }: UniformLifetime)
      fullRetirementAge = { bands = []; bornOnJanuaryFirstTakesPreviousYear = false }
      ageCurve = ({ ratios = Map.empty; openFrom = 0; openRatio = 0.0 }: AgeCurve)
      payableFraction = []
      applicablePercentage =
        { byYear = Map.empty
          noCreditAboveRatioToPoverty = 4.0
          interpolationChecked = false
          checkedNote = None }
      irmaa = { tiers = []; lookbackYears = 2 }
      aca = { povertyGuidelineLagYears = 1; excessAdvanceCreditRepaymentCapped = false }
      socialSecurity =
        { indexedEarningsRounding = noRounding
          aimeRounding = noRounding
          piaRounding = noRounding
          monthlyBenefitRounding = noRounding
          spousalDelayedCredits = false
          wepGpoApply = false }
      states = Map.empty }

let row (rowId: string) (values: (int * float) list) (rule: ProjectionRule) (rounding: Rounding option) =
    RulesRow.create rowId Dollars values rule rounding "invented" true None

// The invented rules data's own real-wage differential is 3% (the published one is 1.14%), so a
// test can tell which differential was used.
let inventedRules (rows: RulesRow list) : Result<RulesData, MonteCarloError> =
    result {
        let! differential = RulesRow.create Projection.realWageDifferentialRow Ratio [ 2026, 0.03 ] Frozen None "invented" true None
        let! trend = RulesRow.create Projection.medicalTrendDefaultRow Ratio [ 2026, 0.045 ] Frozen None "invented" true None
        return! RulesData.create (Some "invented.1") (differential :: trend :: rows) emptyTables
    }

// Configured gap 0.5 points (not the 0.2 default), the rules data's 3% differential, a 4.5% trend.
let private configured: Projection.ProjectionSettings =
    { chainedGap = 0.005; realWageDifferential = 0.03; medicalTrend = 0.045 }

// The Life's consumer prices from January 2027: 1% a month for five years. Over 2027–2029 F = 1.01^36.
let private onePercentAMonthFrom2027 = IndexPath.create (Month.january 2027) 0.05 (Array.create 60 0.01)

let private valueOf settings rules path year (r: RulesRow) = r |> Projection.valueFor settings rules path year

// A value as its round-trip text, so a failure shows every digit and any error by name.
let show (r: Result<float, MonteCarloError>) =
    match r with
    | Ok v -> v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
    | Error e -> $"Error {e}"

let private check (railroad: Result<unit, MonteCarloError>) = railroad |> Result.mapError toAppError |> railroadWrapper

// =============================================================================
// The six projection rules (REQ-MC-4.2)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.2 a CPI-indexed value grows by exactly the factor F by which the Life's consumer prices grow over the span`` () =
    result {
        let! r = row "invented.cpi" [ 2027, 1000.0 ] Cpi None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules onePercentAMonthFrom2027 2030
        // 1000 × 1.01^36 = 1430.76878359158...
        Assert.Equal(1430.768783591580, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 a Chained value grows by F ÷ (1 + gap)^t over t years at the configured chained-CPI gap`` () =
    result {
        let! r = row "invented.chained" [ 2027, 1000.0 ] Chained None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules onePercentAMonthFrom2027 2030
        // 1000 × 1.01^36 ÷ 1.005^3 = 1409.52009201445...
        Assert.Equal(1409.520092014451, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 REQ-MC-3.22 a Chained value with no configured gap grows by F ÷ 1.002^t`` () =
    result {
        let! r = row "invented.chained" [ 2027, 1000.0 ] Chained None
        let! rules = inventedRules [ r ]
        let! settings = Projection.settings rules None None None
        let! v = r |> valueOf settings rules onePercentAMonthFrom2027 2030
        // 1000 × 1.01^36 ÷ 1.002^3 = 1422.21839522176...
        Assert.Equal(1422.218395221760, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 a Wage value grows by F × (1 + differential)^t over t years at the rules data's real-wage differential`` () =
    result {
        let! r = row "invented.wage" [ 2027, 1000.0 ] Wage None
        let! rules = inventedRules [ r ]
        let! settings = Projection.settings rules None None None
        let! v = r |> valueOf settings rules onePercentAMonthFrom2027 2030
        // The invented rules data's differential is 3%: 1000 × 1.01^36 × 1.03^3 = 1563.43968058767...
        Assert.Equal(1563.439680587677, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 REQ-MC-3.22 a Wage value grows at the configured real-wage differential, not the rules data's, when the configuration states one`` () =
    result {
        let! r = row "invented.wage" [ 2027, 1000.0 ] Wage None
        let! rules = inventedRules [ r ]
        let! settings = Projection.settings rules None (Some 0.01) None
        let! v = r |> valueOf settings rules onePercentAMonthFrom2027 2030
        // Configured 1%, not the rules data's 3%: 1000 × 1.01^36 × 1.01^3 = 1474.12250850318...
        // (at the rules data's 3% it would be 1563.4397).
        Assert.Equal(1474.122508503189, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 a Trend value grows by F × (1 + trend)^t over t years at the configured trend`` () =
    result {
        let! r = row "invented.trend" [ 2027, 1000.0 ] (Trend MedicalTrend) None
        let! rules = inventedRules [ r ]
        let! settings = Projection.settings rules None None (Some 0.045)
        let! v = r |> valueOf settings rules onePercentAMonthFrom2027 2030
        // 1000 × 1.01^36 × 1.045^3 = 1632.74486854216...
        Assert.Equal(1632.744868542167, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 a Frozen value equals its last law-set value in every later year whatever the Life's inflation`` () =
    let flat = IndexPath.create (Month.january 2026) 0.0 (Array.create 1200 0.0)
    let steep = IndexPath.create (Month.january 2026) 0.08 (Array.create 1200 0.02)
    result {
        let! r = row "invented.frozen" [ 2025, 400.0; 2026, 500.0 ] Frozen None
        let! rules = inventedRules [ r ]
        [ flat; steep ]
        |> List.iter (fun path ->
            let years = [ 2027..2090 ]
            let actual = years |> List.map (fun y -> r |> valueOf configured rules path y)
            Assert.Equal<string list>(years |> List.map (fun _ -> show (Ok 500.0)), actual |> List.map show))
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 a Scheduled value is the value law sets for each scheduled year whatever the Life's inflation`` () =
    let flat = IndexPath.create (Month.january 2026) 0.0 (Array.create 120 0.0)
    let steep = IndexPath.create (Month.january 2026) 0.08 (Array.create 120 0.02)
    let schedule = [ 2026, 10.0; 2027, 40.0; 2028, 20.0; 2029, 30.0 ]
    result {
        let! r = row "invented.scheduled" schedule (Scheduled None) None
        let! rules = inventedRules [ r ]
        [ flat; steep ]
        |> List.iter (fun path ->
            let actual = [ 2026..2029 ] |> List.map (fun y -> y, r |> valueOf configured rules path y |> show)
            Assert.Equal<(int * string) list>([ 2026, "10"; 2027, "40"; 2028, "20"; 2029, "30" ], actual))
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 two rows with the same last value and rule but different rounding rules (down to $50, nearest $50) project to differently rounded values, each by its own rule`` () =
    // Prices rise 4% in January 2027 and not at all after: F = 1.04 over 2027, 1000 × 1.04 = 1040.
    let path = IndexPath.create (Month.january 2027) 0.0 (Array.init 24 (fun i -> if i = 0 then 0.04 else 0.0))
    result {
        let! down = row "invented.down50" [ 2027, 1000.0 ] Cpi (Some { mode = Down; step = 50.0 })
        let! nearest = row "invented.nearest50" [ 2027, 1000.0 ] Cpi (Some { mode = Nearest; step = 50.0 })
        let! rules = inventedRules [ down; nearest ]
        let! d = down |> valueOf configured rules path 2028
        let! n = nearest |> valueOf configured rules path 2028
        // 1040 down to $50 = 1000; to the nearest $50 = 1050.
        Assert.Equal(1000.0, d)
        Assert.Equal(1050.0, n)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.2 a value projected to exactly half a step under nearest rounding rounds up to the next step`` () =
    // Prices rise 25% in January 2027 and not at all after: F = 1.25 over 2027, exact in binary.
    let path = IndexPath.create (Month.january 2027) 0.0 (Array.init 24 (fun i -> if i = 0 then 0.25 else 0.0))
    result {
        let! r = row "invented.nearest100" [ 2027, 1000.0 ] Cpi (Some { mode = Nearest; step = 100.0 })
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules path 2028
        // 1000 × 1.25 = 1250, exactly half way between 1200 and 1300; the half step rounds up to 1300
        // (rounding half to even would give 1200).
        Assert.Equal(1300.0, v)
    }
    |> check

// =============================================================================
// Carrying a value forward (REQ-MC-4.3)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.3 a value for a year law has set is used as it stands, ungrown and unrounded, even when that year is after the as-of date`` () =
    // As of January 2026; prices rise 1% a month through 2026, so growing the 2026 value would give
    // 1126.83 and rounding the 2027 value down to $50 would give 1000.
    let path = IndexPath.create (Month.january 2026) 0.05 (Array.create 36 0.01)
    result {
        let! r = row "invented.set" [ 2026, 1000.0; 2027, 1037.37 ] Cpi (Some { mode = Down; step = 50.0 })
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules path 2027
        Assert.Equal(1037.37, v)
    }
    |> check

// The Life's prices from January 2027: 0.5% a month in 2027, 1% a month in 2028, then `in2029` a month.
let private yearByYear (in2029: float) =
    IndexPath.create (Month.january 2027) 0.05 (Array.init 48 (fun i -> if i < 12 then 0.005 elif i < 24 then 0.01 else in2029))

[<Fact>]
let ``REQ-MC-4.3 the value for year Y after the last law-set year L is the year-L value times the rule's index growth over the Y − L years ending January 1 of Y`` () =
    result {
        let! r = row "invented.cpi" [ 2027, 1000.0 ] Cpi None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules (yearByYear 0.03) 2029
        // Y − L = 2 years, January 1 2027 to January 1 2029: 1000 × 1.005^12 × 1.01^12 = 1196.32513234465...
        Assert.Equal(1196.325132344658, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 the year-Y projected value is the same under two Lives that differ only in inflation during year Y`` () =
    result {
        let! r = row "invented.cpi" [ 2027, 1000.0 ] Cpi None
        let! rules = inventedRules [ r ]
        let! rising = r |> valueOf configured rules (yearByYear 0.03) 2029
        let! falling = r |> valueOf configured rules (yearByYear -0.02) 2029
        // Both: 1000 × 1.005^12 × 1.01^12 = 1196.32513234465...
        Assert.Equal(1196.325132344658, rising, 6)
        Assert.Equal(1196.325132344658, falling, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a value projected past L equals the year-L value times the whole span's index growth, rounded once, in a case where rounding each year's value would give a different result`` () =
    // Prices rise 3% each January and not otherwise. Rounded once: 1000 × 1.03^3 = 1092.727, down to
    // $50 = 1050. Rounded each year: 1030 → 1000, 1030 → 1000, 1030 → 1000.
    let path = IndexPath.create (Month.january 2027) 0.0 (Array.init 48 (fun i -> if i % 12 = 0 then 0.03 else 0.0))
    result {
        let! r = row "invented.down50" [ 2027, 1000.0 ] Cpi (Some { mode = Down; step = 50.0 })
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules path 2030
        Assert.Equal(1050.0, v)
    }
    |> check

// As of January 2031 at a configured 5%: the span 2027–2029 lies wholly before it.
let private asOf2031 (monthly: float) = IndexPath.create (Month.january 2031) 0.05 (Array.create 24 monthly)

// As of July 2028 at a configured 5%: of the span January 2027 – January 2030, eighteen months fall
// before it (as-of growth 1.05^1.5) and eighteen after (the Life's 1% a month, 1.01^18).
let private asOfJuly2028 = IndexPath.create (Month.create 2028 7) 0.05 (Array.create 36 0.01)

[<Fact>]
let ``REQ-MC-4.3 a span wholly before the as-of date grows at the configured as-of inflation rate, whatever the Life's inflation`` () =
    result {
        let! r = row "invented.cpi" [ 2027, 1000.0 ] Cpi None
        let! rules = inventedRules [ r ]
        let! a = r |> valueOf configured rules (asOf2031 0.01) 2029
        let! b = r |> valueOf configured rules (asOf2031 -0.01) 2029
        // 1000 × 1.05^2 = 1102.5 under both Lives.
        Assert.Equal(1102.5, a, 6)
        Assert.Equal(1102.5, b, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a span straddling the as-of date grows at the as-of inflation rate before the as-of date and by the Life's consumer prices after it`` () =
    result {
        let! r = row "invented.cpi" [ 2027, 1000.0 ] Cpi None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules asOfJuly2028 2030
        // 1000 × 1.05^1.5 × 1.01^18 = 1286.97075067975...
        Assert.Equal(1286.970750679752, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a Chained value over a span wholly before the as-of date grows by (1 + as-of rate)^t ÷ (1 + gap)^t`` () =
    result {
        let! r = row "invented.chained" [ 2027, 1000.0 ] Chained None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules (asOf2031 0.01) 2029
        // 1000 × 1.05^2 ÷ 1.005^2 = 1091.55713967476...
        Assert.Equal(1091.557139674761, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a Chained value over a span straddling the as-of date grows by the as-of rate before it and the Life's consumer prices after, ÷ (1 + gap)^t over the whole span`` () =
    result {
        let! r = row "invented.chained" [ 2027, 1000.0 ] Chained None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules asOfJuly2028 2030
        // 1000 × 1.05^1.5 × 1.01^18 ÷ 1.005^3 = 1267.85763830017...
        Assert.Equal(1267.857638300172, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a Wage value over a span wholly before the as-of date grows by (1 + as-of rate)^t × (1 + differential)^t`` () =
    result {
        let! r = row "invented.wage" [ 2027, 1000.0 ] Wage None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules (asOf2031 0.01) 2029
        // 1000 × 1.05^2 × 1.03^2 = 1169.64225
        Assert.Equal(1169.64225, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a Wage value over a span straddling the as-of date grows by the as-of rate before it and the Life's consumer prices after, × (1 + differential)^t over the whole span`` () =
    result {
        let! r = row "invented.wage" [ 2027, 1000.0 ] Wage None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules asOfJuly2028 2030
        // 1000 × 1.05^1.5 × 1.01^18 × 1.03^3 = 1406.30768747803...
        Assert.Equal(1406.307687478033, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a Trend value over a span wholly before the as-of date grows by (1 + as-of rate)^t × (1 + trend)^t`` () =
    result {
        let! r = row "invented.trend" [ 2027, 1000.0 ] (Trend MedicalTrend) None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules (asOf2031 0.01) 2029
        // 1000 × 1.05^2 × 1.045^2 = 1203.9575625
        Assert.Equal(1203.9575625, v, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a Trend value over a span straddling the as-of date grows by the as-of rate before it and the Life's consumer prices after, × (1 + trend)^t over the whole span`` () =
    result {
        let! r = row "invented.trend" [ 2027, 1000.0 ] (Trend MedicalTrend) None
        let! rules = inventedRules [ r ]
        let! v = r |> valueOf configured rules asOfJuly2028 2030
        // 1000 × 1.05^1.5 × 1.01^18 × 1.045^3 = 1468.64742454155...
        Assert.Equal(1468.647424541553, v, 6)
    }
    |> check

// =============================================================================
// Projecting the embedded rules data for the as-of year
// =============================================================================

[<Fact>]
let ``REQ-MC-4.3 projecting every row of the rules data for the as-of year 2026 succeeds, a row that first applies in a later year having no value in 2026`` () =
    // state.nc.constitutionalCeiling is set only from 2027 (its first year) and is not derived from
    // the wage index, so in 2026 it is not yet in force; every other row has a value in 2026.
    let rules =
        match Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters.embeddedRulesData () with
        | Ok r -> r
        | Error e -> failwith (e.ToMessage())
    let ceiling = "state.nc.constitutionalCeiling"
    result {
        let! settings = Projection.settings rules None None None
        let path = IndexPath.create (Month.january 2026) 0.03 (Array.create 1200 0.002)
        let! year = Projection.projectYear settings rules path 2026
        let! ceilingAt = rules |> RulesData.indexOf ceiling
        Assert.Equal(2026, year.year)
        Assert.Equal((RulesData.rows rules).Length, year.values.Length)
        Assert.True(Double.IsNaN year.values[ceilingAt], $"{ceiling} has {year.values[ceilingAt]} in 2026")
        let withoutValue =
            year.values
            |> Array.mapi (fun i v -> i, v)
            |> Array.filter (fun (i, v) -> i <> ceilingAt && not (Double.IsFinite v))
            |> Array.map (fun (i, _) -> RulesRow.id (RulesData.rows rules).[i])
        Assert.Empty withoutValue
        // The ceiling's own first year still projects.
        let! in2027 = Projection.projectYear settings rules path 2027
        Assert.Equal(0.035, in2027.values[ceilingAt], 9)
    }
    |> check
