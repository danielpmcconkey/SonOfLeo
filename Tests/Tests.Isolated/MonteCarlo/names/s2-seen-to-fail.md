# Slice 2 — every assertion seen to fail

Each assertion's expected value was perturbed, the slice's tests built and run, the failure read and
the perturbation put back (driver: one perturbation per test per round, nine rounds). Below: per
test, each perturbation (the replacement text) and the first line of the failure it produced.

Two tests fail against the Src as written and are recorded in `s2-failures.md`; their failing
assertions were seen to fail there (the convention-missing assertion of the missing-parameter test
was also perturbed, below).

## `REQ-MC-5.4 a stated set and n give the stated seed`

- perturbation `0x1010000000000004UL, Rng` → Assert.Equal() Failure: Values differ
- perturbation `0x2030000000000008UL` → Assert.Equal() Failure: Values differ
- perturbation `0x302000000000303AUL` → Assert.Equal() Failure: Values differ

## `REQ-MC-5.4 the seed of Future n is the same whether n is asked for alone or among a thousand other Futures of the set`

- perturbation `Assert.Equal(0x10100000000001F5UL, alone)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.Equal(0x10100000000001F5UL, among)` → Assert.Equal() Failure: Values differ

## `REQ-MC-5.4 a stated seed gives the stated first ten standard normal draws`

- perturbation `-1.144859106178614` → Expected (within 0): [-1.144859106178614; -0.8440741584847526; 0.7963574974044438; 0.016253561263491107; -1.1704135812258525; -1.6726592541069867; 0.17129948453956936; -0.42627000886935174; 1.03528975…

## `REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 5 degrees of freedom`

- perturbation `-1.5855921196076584` → Expected (within 0): [-1.5855921196076583; -0.8324368615688242; 0.9332132279179142; 0.020204933212662438; -0.9655747239016533; -1.0535789034042335; 0.088389409608868; -0.41975744623289635; 0.834256565…

## `REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 10 degrees of freedom`

- perturbation `-0.7612097601625838` → Expected (within 0): [-1.4709372088389834; -0.8755634588308456; 0.9229759300110867; 0.019546155879467387; -1.0773094669167194; -1.2740393826877845; 0.11272212885831337; -0.44173366340111114; 0.9377282…

## `REQ-MC-5.4 with parameter uncertainty on, a stated seed, stated set expected returns and stated standard deviations give the stated drawn stock and bond expected returns`

- perturbation `[| 0.07568254299815808; 0.043754816431865094 |]` → Expected (within 1E-13): [0.07568254299815808; 0.043754816431865094]
- perturbation `[| 0.07568254299615808; 0.043754816433865094 |]` → Expected (within 1E-13): [0.07568254299615808; 0.04375481643386509]

## `REQ-MC-5.4 the code version names the build's random number generator and its normal and Student-t draw algorithms`

- perturbation `"marsaglia-tsang"; "box-muller" ]` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.StartsWith(ModelVersion.generatorIdentity + "/x", identity)` → Assert.StartsWith() Failure: String start does not match

## `REQ-MC-5.6 no seed is shared between any two of the training, validation and test sets, checked over the first ten thousand Futures of each`

- perturbation `Assert.Equal(29999, training.Count)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.Equal(29999, validation.Count)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.Equal(29999, test.Count)` → Assert.Equal() Failure: Values differ
- perturbation `Set.intersect training training` → Assert.Empty() Failure: Collection was not empty
- perturbation `Set.intersect test test` → Assert.Empty() Failure: Collection was not empty
- perturbation `Set.intersect validation validation` → Assert.Empty() Failure: Collection was not empty

## `REQ-MC-5.9 a replay's first month is the configured start month's history row and each later month the next row`

- perturbation `Assert.Equal(Month.create 2008 10, f.firstMonth)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.Equal(5, f.months)` → Assert.Equal() Failure: Values differ
- perturbation `[| stock[(i + 1) % 4]; bond[i]; bill[i]; consumerPrices[i] |]` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.9 a replay's stock and bond returns each month are the history's stock and bond total returns`

- perturbation `Assert.Equal<float[]>(Array.rev stock, f.stockTotal)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.Equal<float[]>(Array.rev bond, f.bondTotal)` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.9 a replay's cash return each month is the history's bill return, not its inflation plus a real cash spread`

- perturbation `Assert.Equal<float[]>(consumerPrices |> Array.map (fun i -> i + 0.0005731895386635877), f.cash)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.NotEqual(bill[i], f.cash[i], 6)` → Assert.NotEqual() Failure: Values are within 6 decimal places

## `REQ-MC-5.9 a replay's inflation each month is the history's consumer price change`

- perturbation `Assert.Equal<float[]>(bill, replay.Value.inflation)` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.1 a Future has one stock, bond, cash and inflation return for each month from the as-of month to the horizon`

- perturbation `Assert.Equal(Month.create 2027 2, f.firstMonth)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.Equal(601, f.months)` → Assert.Equal() Failure: Values differ
- perturbation `[ 600; 600; 600; 599 ]` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.True(not (finite f.stockTotal)` → every month's four values are numbers

## `REQ-MC-5.1 a month's stock and bond returns are e to that month's drawn log return, less one`

- perturbation `-0.04207417068170402` → Expected (within 1E-15): [-0.04207417068170402; 0.006348590792937481; 0.012997195325890942]
- perturbation `-0.010856515712333228` → Expected (within 1E-15): [-0.010856515712333228; -0.0162134531340431; -0.003955563188176137]

## `REQ-MC-5.1 a month's inflation is the monthly mean plus persistence times the previous month's deviation from the mean, plus that month's shock`

- perturbation `0.004091777793648671;` → Expected (within 1E-15): [0.004091777793648671; -0.0007652234400024665; 0.0030247060496456342]

## `REQ-MC-5.1 the deviation before the first month is the configured as-of inflation less the expected rate, both converted to monthly rates`

- perturbation `0.0034636934185928946;` → Expected (within 5E-16): [0.0034636934185928946; 0.0027617648437178177; 0.0024108005567802793]

## `REQ-MC-5.1 with as-of inflation equal to the expected rate the first month's inflation is the monthly mean plus its shock`

- perturbation `0.0038885610433181976 |]` → Expected (within 5E-16): [0.0038885610433181976]

## `REQ-MC-5.1 a month's cash return is that month's inflation plus the set's monthly real cash spread`

- perturbation `(Array.create 120 (cashSpreadMonthly + 1e-14))` → Expected (within 1E-15): [0.0008295381143561622; 0.0008295381143561622; 0.0008295381143561622; 0.0008295381143561622; 0.0008295381143561622; 0.0008295381143561622; 0.0008295381143561622; 0.00082953811…

## `REQ-MC-5.2 each exemplar Assumption Set names its stated source and that source's stated publication date`

- perturbation `"as of October 30, 2026"` → Assert.Equal() Failure: Collections differ
- perturbation `[ Some "2026-10-19"; Some "2026-09-30"; Some "2026-09-30"; None ]` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.Equal(Some("1954-01", "2023-07")` → Assert.Equal() Failure: Values differ

## `REQ-MC-5.2 each exemplar Assumption Set gives every listed parameter, and each stock and bond expected return states whether it is geometric or arithmetic`

- perturbation `"Vanguard", [ 0.058;` → Assert.Equal() Failure: Collections differ
- perturbation `"BlackRock", Some Geometric, Some Arithmetic` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.2 an Assumption Set missing a listed parameter fails, naming the set and the parameter`

- perturbation `("Invented", "the bond return")` → Assert.Equal() Failure: Values differ

## `REQ-MC-5.2 the real cash spread is the set's expected cash return less its expected inflation`

- perturbation `[| 0.017; 0.008; 0.0181; 0.0068 |]` → Expected (within 1E-12): [0.017; 0.008; 0.0181; 0.0068]
- perturbation `[| 0.0014057468936966799;` → Expected (within 1E-15): [0.0014057468936966798; 0.0006642346436225299; 0.0014959632659397037; 0.0005731895386635877]

## `REQ-MC-5.2 a value filled from another set is marked filled and names that set`

- perturbation `"BlackRock", "inflation rate", Some "Historical"` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.2 a value the source publishes is not marked filled`

- perturbation `Assert.Equal(37, published.Length)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.Equal<(string * string * string option) list>([ "x", "y", None ], marked)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.Equal<string list>([ "Vanguard" ], spreadsMarked)` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.2 REQ-MC-5.8 a stock-bond override that leaves the correlations not positive semidefinite fails the Run before any Life is simulated, naming the set and the override`

- perturbation `stockBondCorrelation = 0.9 } |> Result.isError` → the set's own correlations are positive definite
- perturbation `Assert.Equal(("Invented", -0.8), (name, overridden))` → Assert.Equal() Failure: Values differ

## `REQ-MC-5.2 a set whose own correlations are not positive semidefinite fails the Run before any Life is simulated, naming the set`

- perturbation `Assert.Equal("Vanguard", name)` → Assert.Equal() Failure: Strings differ

## `REQ-MC-5.2 REQ-MC-5.8 a stock-bond override that leaves the correlations positive semidefinite but singular lets the Run proceed to generate Futures`

- perturbation `Assert.Equal(13, f.months)` → Assert.Equal() Failure: Values differ
- perturbation `Assert.True(not (finite f.stockTotal)` → every month's four values are numbers

## `REQ-MC-5.3 an arithmetic mean A and volatility sigma give annual log variance s^2 = ln(1 + sigma^2 over (1 + A)^2) and log mean ln(1 + A) less half of s^2`

- perturbation `[| 0.019827058272564903; 0.048355378987793376 |]` → Expected (within 1E-15): [0.019827058272564903; 0.04835537898779338]
- perturbation `[| 0.019827058272664903; 0.048355378987693376 |]` → Expected (within 1E-15): [0.019827058272664903; 0.048355378987693376]

## `REQ-MC-5.3 a stated geometric mean and volatility solve to the stated arithmetic mean and log variance within 1e-12`

- perturbation `[| 0.08164311800590833; 0.021645284113130783 |]` → Expected (within 1E-12): [0.08164311800590833; 0.021645284113130783]
- perturbation `[| 0.08164311800390833; 0.021645284115130783 |]` → Expected (within 1E-12): [0.08164311800390833; 0.021645284115130784]

## `REQ-MC-5.3 the geometric solve iterates until A and s^2 each change by less than 1e-12, and the result satisfies both equations`

- perturbation `-0.2, 0.9, 0.5487612183703447` → Expected (within 1E-12): [0.5487612183703447; 0.5487612183682321]
- perturbation `[| m.variance; s2 + 2e-12 |]` → Expected (within 1E-12): [0.021645284113130783; 0.021645284113130783]

## `REQ-MC-5.3 a geometric mean G gives annual log mean ln(1 + G)`

- perturbation `0.10381932863999707 |]` → Expected (within 1E-15): [0.06765864847381486; -0.2231435513142097; 0.10381932863999707]

## `REQ-MC-5.3 the monthly log mean and log variance are the annual ones divided by 12`

- perturbation `[| stockMonthlyMean; stockMonthlyVariance; bondMonthlyMean; bondMonthlyVariance * 1.000001 |] [| stock.mean` → Expected (within 1E-15): [0.005638220706151238; 0.0018037736760942319; 0.003129939617103571; 0.0002769065682460375]

## `REQ-MC-5.3 inflation's monthly deviation variance is the annual variance divided by (12 plus twice the sum for k 1 to 11 of (12 - k) times persistence to the k)`

- perturbation `[| deviationVariance * 1.000001; 2.2675296429610563e-05 |]` → Expected (within 1E-20): [7.0310424608624E-06; 2.2675296429610563E-05]
- perturbation `[| deviationVariance; 2.2675296429610563e-05 * 1.000001 |]` → Expected (within 1E-20): [7.031035429826971E-06; 2.267531910490699E-05]

## `REQ-MC-5.3 inflation's monthly shock variance is the deviation variance times one less persistence squared`

- perturbation `[| shockVariance * 1.000001; 1.584093941042951e-05 |]` → Expected (within 1E-20): [5.2732818456468E-06; 1.584093941042951E-05]
- perturbation `[| shockVariance; 1.584093941142951e-05 |]` → Expected (within 1E-20): [5.273276572370228E-06; 1.584093941142951E-05]

## `REQ-MC-5.3 with zero persistence inflation's monthly deviation and shock variances both equal the annual variance over 12`

- perturbation `[| 1.876e-05; 1.875e-05 |]` → Expected (within 1E-20): [1.876E-05; 1.875E-05]
- perturbation `[| 1.875e-05; 1.876e-05 |]` → Expected (within 1E-20): [1.875E-05; 1.876E-05]

## `REQ-MC-5.3 expected inflation and the real cash spread become monthly as (1 + r) to the 1 over 12, less one`

- perturbation `[| inflationMonthlyMean + 1e-15; cashSpreadMonthly |] [| p.inflationMean` → Expected (within 5E-16): [0.002059836269843741; 0.0008295381143461622]
- perturbation `[| inflationMonthlyMean; cashSpreadMonthly + 1e-15 |] [| p.inflationMean` → Expected (within 5E-16): [0.002059836269842741; 0.0008295381143471622]

## `REQ-MC-5.3 an income yield becomes monthly as the annual yield divided by 12`

- perturbation `[| 0.02 / 12.1; 0.03 / 12.0 |]` → Expected (within 1E-18): [0.0016528925619834713; 0.0025]
- perturbation `[| 0.02 / 12.0; 0.03 / 12.1 |]` → Expected (within 1E-18): [0.0016666666666666668; 0.0024793388429752068]

## `REQ-MC-5.3 stock monthly log returns measure the asked monthly log mean and log variance within four standard errors`

- perturbation `{ label = "stock log mean"; asked = stockMonthlyMean * 1.1; estimate = mean x` → stock log mean: asked 0.006202042776766363, measured 0.005723472825785632, -5.52 standard errors
- perturbation `{ label = "stock log variance"; asked = stockMonthlyVariance * 1.02; estimate = variance x` → stock log variance: asked 0.0018398491496161165, measured 0.0018006489989165339, -7.53 standard errors

## `REQ-MC-5.3 bond monthly log returns measure the asked monthly log mean and log variance within four standard errors`

- perturbation `{ label = "bond log mean"; asked = bondMonthlyMean * 1.1; estimate = mean x` → bond log mean: asked 0.0034429335788139282, measured 0.0031044894805874446, -9.96 standard errors
- perturbation `{ label = "bond log variance"; asked = bondMonthlyVariance * 1.02; estimate = variance x` → bond log variance: asked 0.00028244441716654113, measured 0.00027660031528902856, -7.31 standard errors

## `REQ-MC-5.3 monthly inflation measures the asked monthly mean and deviation variance within four standard errors`

- perturbation `{ label = "inflation mean"; asked = inflationMonthlyMean * 1.03; estimate = mean x` → inflation mean: asked 0.002121631357938023, measured 0.0020614278795971974, -6.42 standard errors
- perturbation `{ label = "inflation variance"; asked = deviationVariance * 1.03; estimate = variance x` → inflation variance: asked 7.24196649272178E-06, measured 7.033430751898378E-06, -7.96 standard errors

## `REQ-MC-5.3 the sum of each year's twelve monthly inflation rates measures the set's annual inflation variance within four standard errors`

- perturbation `{ label = "annual inflation variance"; asked = 0.015 * 0.015 * 1.06;` → annual inflation variance: asked 0.0002385, measured 0.00022457752354530246, -6.16 standard errors

## `REQ-MC-5.3 monthly cash returns measure the monthly inflation mean plus the monthly real cash spread, and inflation's monthly variance, within four standard errors`

- perturbation `{ label = "cash mean"; asked = (inflationMonthlyMean + cashSpreadMonthly) * 1.02;` → cash mean: asked 0.002947161871872681, measured 0.00289096599394339, -5.99 standard errors
- perturbation `{ label = "cash variance"; asked = deviationVariance * 1.03;` → cash variance: asked 7.24196649272178E-06, measured 7.033430751898378E-06, -7.96 standard errors

## `REQ-MC-5.3 REQ-MC-5.8 under each configured stock-bond value, the stock-bond draws measure that value and the stock-inflation and bond-inflation draws measure the set's own correlations, within four standard errors`

- perturbation `correlationChecks f (sb + 0.012, -0.1, -0.3) 1.0` → override -0.3: stock–bond: asked -0.288, measured -0.29940251772455034, -6.09 standard errors
- perturbation `correlationChecks f (sb, -0.1 + 0.012, -0.3) 1.0` → override -0.3: stock–inflation: asked -0.08800000000000001, measured -0.10233916478631662, -7.08 standard errors
- perturbation `correlationChecks f (sb, -0.1, -0.3 + 0.012) 1.0` → override -0.3: bond–inflation: asked -0.288, measured -0.29913387951597104, -5.95 standard errors

## `REQ-MC-5.3 REQ-MC-5.8 without an override, the stock-bond, stock-inflation and bond-inflation draws measure the set's own correlations within four standard errors`

- perturbation `(0.212, -0.1, -0.3) 1.0` → stock–bond: asked 0.212, measured 0.20007394738137263, -6.12 standard errors
- perturbation `(0.2, -0.088, -0.3) 1.0` → stock–inflation: asked -0.088, measured -0.10341372949490829, -7.61 standard errors
- perturbation `(0.2, -0.1, -0.288) 1.0` → bond–inflation: asked -0.288, measured -0.30105660502336323, -6.97 standard errors

## `REQ-MC-5.3 with fat tails on, each series' monthly log mean and log variance and its pairwise correlations measure the Assumption Set's monthly values within four standard errors`

- perturbation `{ label = "stock log mean"; asked = stockMonthlyMean * 1.1; estimate = mean stock` → stock log mean: asked 0.006202042776766363, measured 0.005821950779510119, -4.38 standard errors
- perturbation `{ label = "stock log variance"; asked = stockMonthlyVariance * 1.03; estimate = variance stock` → stock log variance: asked 0.0018578868863770588, measured 0.0018151858389918456, -4.10 standard errors
- perturbation `{ label = "bond log mean"; asked = bondMonthlyMean * 1.1; estimate = mean bond` → bond log mean: asked 0.0034429335788139282, measured 0.0032333281710887137, -6.17 standard errors
- perturbation `{ label = "bond log variance"; asked = bondMonthlyVariance * 1.03; estimate = variance bond` → bond log variance: asked 0.0002852134800799386, measured 0.0002764355056640743, -5.49 standard errors
- perturbation `{ label = "inflation mean"; asked = inflationMonthlyMean * 1.03; estimate = mean inflation` → inflation mean: asked 0.002121631357938023, measured 0.0020529002278651502, -7.78 standard errors
- perturbation `{ label = "inflation variance"; asked = v12 * 1.03;` → inflation variance: asked 1.93125E-05, measured 1.874880126511592E-05, -5.21 standard errors
- perturbation `{ label = "stock–bond"; asked = 0.22;` → stock–bond: asked 0.22, measured 0.202164759070785, -5.25 standard errors
- perturbation `{ label = "stock–inflation"; asked = -0.08;` → stock–inflation: asked -0.08, measured -0.10400394805536531, -6.86 standard errors
- perturbation `{ label = "bond–inflation"; asked = -0.28;` → bond–inflation: asked -0.28, measured -0.29672355479940415, -5.20 standard errors

## `REQ-MC-5.3 with parameter uncertainty on, the drawn stock and bond expected returns across Futures measure the set's values and the configured standard deviations within four standard errors`

- perturbation `{ label = "stock drawn mean"; asked = 0.071;` → stock drawn mean: asked 0.071, measured 0.06995055173485515, -7.42 standard errors
- perturbation `{ label = "stock drawn variance"; asked = 0.02 * 0.02 * 1.06;` → stock drawn variance: asked 0.00042400000000000006, measured 0.00040060039006987503, -5.85 standard errors
- perturbation `{ label = "bond drawn mean"; asked = 0.0405;` → bond drawn mean: asked 0.0405, measured 0.03994862532269774, -7.80 standard errors
- perturbation `{ label = "bond drawn variance"; asked = 0.01 * 0.01 * 1.06;` → bond drawn variance: asked 0.00010600000000000002, measured 0.00010073417373902307, -5.27 standard errors

## `REQ-MC-5.4 a stated set, n and Assumption Set give the stated first twelve months of the four series`

- perturbation `[| [| 0.0872294891321185;` → Expected (within 1E-15): [0.0872294891321185; 0.036796349270998396; -0.0016383437502093682; -0.0024678818645555304; -0.006677605459058156; 0.002397017976629723; 0.005541453894842509; 0.004711915780496…

## `REQ-MC-5.4 Future n of a set is identical when generated alone, after other Futures, or within a larger set`

- perturbation `Assert.Equal<float[] list>(series (future (generator invented settings) Training 4 24), series after)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.Equal<float[] list>(series (future (generator invented settings) Training 4 24), series within)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.NotEqual<float[] list>(series alone, series (future (generator invented settings) Training 5 24))` → Assert.NotEqual() Failure: Collections are equal

## `REQ-MC-5.4 with parameter uncertainty on and zero volatility, every month's stock and bond return is the monthly form of that Future's one drawn expected return`

- perturbation `(Array.create 24 0.006098133688570159)` → Expected (within 1E-16): [0.006098133688570159; 0.006098133688570159; 0.006098133688570159; 0.006098133688570159; 0.006098133688570159; 0.006098133688570159; 0.006098133688570159; 0.006098133688570159…
- perturbation `(Array.create 24 0.0035750930987664908)` → Expected (within 1E-16): [0.0035750930987664908; 0.0035750930987664908; 0.0035750930987664908; 0.0035750930987664908; 0.0035750930987664908; 0.0035750930987664908; 0.0035750930987664908; 0.00357509309…

## `REQ-MC-5.5 Future n's cumulative inflation, stock index and Equity Peak are identical when generated alone, after other Futures, or within a larger set`

- perturbation `Assert.Equal<float[] list>(tables (future (generator invented settings) Training 4 24), tables after)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.Equal<float[] list>(tables (future (generator invented settings) Training 4 24), tables within)` → Assert.Equal() Failure: Collections differ
- perturbation `Assert.NotEqual<float[] list>(tables alone, tables (future (generator invented settings) Training 5 24))` → Assert.NotEqual() Failure: Collections are equal

## `REQ-MC-5.5 a Future's cumulative inflation in each month is the product of one plus each month's inflation up to and including it`

- perturbation `[| 1.0; 1.01; 0.9898; 1.019495 |]` → Expected (within 1E-15): [1; 1.01; 0.9898; 1.019495]

## `REQ-MC-5.5 a Future's stock index is 1 at the as-of month and each later month is the previous month's index times one plus that month's stock return`

- perturbation `[| 1.1; 0.88; 0.925 |]` → Expected (within 1E-15): [1.1; 0.88; 0.925]

## `REQ-MC-5.5 a Future's Equity Peak in each month is the highest stock index reached up to and including that month`

- perturbation `[| 0.9; 1.08; 1.08; 1.1286 |]` → Expected (within 1E-15): [0.9; 1.08; 1.08; 1.1286]

## `REQ-MC-5.5 a Future whose stock returns are all negative has an Equity Peak of 1 in every month`

- perturbation `[| 1.0; 1.0; 1.0; 0.99 |], peak` → Assert.Equal() Failure: Collections differ

## `REQ-MC-5.8 a stock-bond override replaces the set's stock-bond correlation and leaves its stock-inflation and bond-inflation correlations`

- perturbation `[| [| 1.0; 0.2; -0.1 |]` → Assert.Equal() Failure: Collections differ

## Failing against the Src (seen to fail without perturbation)

- `REQ-MC-5.2 an Assumption Set missing a listed parameter fails, naming the set and the parameter` (second assertion) → Expected an error naming Vanguard's bond volatility; got: Failed to deserialize JSON string into type …AssumptionSetsInput. Missing field for record type …AssetAssumptionsInput: volatility
- `REQ-MC-5.2 a value filled from an outside source is marked filled and names that source` → Vanguard stock income yield: filledFrom Some(current); Vanguard bond income yield: filledFrom Some(current); …

## The independent Python reference

Golden values and expected values were computed with this (Python 3, run with `-I`). It is written
from the spec and the named algorithms, not from the Src's bodies.

```python
# Independent reference for slice 2 test expectations (written from the spec and the named algorithms).
import math
M64=(1<<64)-1
def splitmix(state):
    nxt=(state+0x9e3779b97f4a7c15)&M64
    z=nxt
    z=((z^(z>>30))*0xbf58476d1ce4e5b9)&M64
    z=((z^(z>>27))*0x94d049bb133111eb)&M64
    return nxt, z^(z>>31)
def rotl(x,k): return ((x<<k)|(x>>(64-k)))&M64
class Xo:
    def __init__(s,seed):
        st=seed; out=[]
        for _ in range(4):
            st,o=splitmix(st); out.append(o)
        s.s=out
    def next(s):
        s0,s1,s2,s3=s.s
        r=(rotl((s1*5)&M64,7)*9)&M64
        t=(s1<<17)&M64
        s2^=s0; s3^=s1; s1^=s2; s0^=s3; s2^=t; s3=rotl(s3,45)
        s.s=[s0,s1,s2,s3]; return r
    def uniform(s): return (s.next()>>11)*(1.0/9007199254740992.0)
class Norm:
    def __init__(s,seed): s.r=Xo(seed); s.spare=None
    def uniform(s): return s.r.uniform()
    def next(s):
        if s.spare is not None:
            v=s.spare; s.spare=None; return v
        while True:
            u=2*s.r.uniform()-1; v=2*s.r.uniform()-1; q=u*u+v*v
            if 0<q<1:
                f=math.sqrt(-2*math.log(q)/q); s.spare=v*f; return u*f
def gamma(st,shape):
    d=shape-1/3; c=1/math.sqrt(9*d)
    while True:
        x=st.next(); t=1+c*x
        if t>0:
            v=t*t*t; u=st.uniform(); x2=x*x
            if u<1-0.0331*x2*x2 or math.log(u)<0.5*x2+d*(1-v+math.log(v)): return d*v
def seed(setc,streamc,n): return (setc<<60)|(streamc<<52)|n

import sys; sys.path.insert(0,'/tmp/s2ref')
from ref import *
def geo(G,sig):
    s2=math.log(1+sig*sig/(1+G)**2)
    A=G
    for _ in range(500):
        A=(1+G)*math.exp(s2/2)-1
        s2=math.log(1+sig*sig/(1+A)**2)
    return A,s2,math.log(1+G)
def arith(A,sig):
    s2=math.log(1+sig*sig/(1+A)**2); return A,s2,math.log(1+A)-s2/2
def devvar(sig,phi): return sig*sig/(12+2*sum((12-k)*phi**k for k in range(1,12)))
def mrate(r): return (1+r)**(1/12)-1
def chol(m):
    n=3; L=[[0.0]*3 for _ in range(3)]
    for i in range(n):
        for j in range(i+1):
            s=m[i][j]-sum(L[i][k]*L[j][k] for k in range(j))
            L[i][j]=math.sqrt(s) if i==j else s/L[j][j]
    return L
def future(setp, asof, sb, nset, n, months):
    (Gs,vs,cs),(Ab,vb,cb),cash,infl,ivol,phi,spread,(si,bi)=setp
    _,s2s,ms=(geo if cs=='G' else arith)(Gs,vs)
    _,s2b,mb=(geo if cb=='G' else arith)(Ab,vb)
    ms/=12; s2s/=12; mb/=12; s2b/=12
    v=devvar(ivol,phi); sv=v*(1-phi*phi)
    m=mrate(infl); c=mrate(spread); d=mrate(asof)-m
    L=chol([[1,sb,si],[sb,1,bi],[si,bi,1]])
    sc=[math.sqrt(s2s),math.sqrt(s2b),math.sqrt(sv)]
    st=Norm(seed(nset,1,n)); out=[]
    for t in range(months):
        z=[st.next() for _ in range(3)]
        e=[sc[i]*sum(L[i][k]*z[k] for k in range(i+1)) for i in range(3)]
        d=phi*d+e[2]; inf=m+d
        out.append((math.exp(ms+e[0])-1, math.exp(mb+e[1])-1, inf+c, inf))
    return out
INV=((0.07,0.16,'G'),(0.04,0.06,'A'),0.035,0.025,0.015,0.5,0.01,(-0.1,-0.3))
if __name__=='__main__':
    print("geo .07 .16", [repr(x) for x in geo(0.07,0.16)])
    print("arith .04 .06", [repr(x) for x in arith(0.04,0.06)])
    print("arith .06 .15", [repr(x) for x in arith(0.06,0.15)])
    print("devvar .015 .5", repr(devvar(0.015,0.5)), "shock", repr(devvar(0.015,0.5)*0.75), "sum", sum((12-k)*0.5**k for k in range(1,12)))
    print("mrate .025", repr(mrate(0.025)), ".01", repr(mrate(0.01)), ".03", repr(mrate(0.03)))
    f=future(INV,0.03,0.2,1,3,12)
    for r in f: print("  [| %r; %r; %r; %r |]" % r)
```

## Fixes after test and review (2026-12-18)

Every test the fixer changed or added, seen to fail the same way: each perturbation applied, the
slice's tests built and run, the failure read, the perturbation put back (driver: one perturbation
per test per round, four rounds; no other test failed in any round). A perturbation in `Src/` is
marked so. `REQ-MC-5.2 a value filled from an outside source …` is unchanged; it was seen to fail
against the Src above and passes now that the data file names the sources.

### `REQ-MC-5.4 the seed of Future n is the same whether n is asked for alone or among a thousand other Futures of the set`

- perturbation `Array.item 501` → Expected (within 1E-09): [-0.9463191835690741; -0.9463191835690741]
- perturbation `assertClose 1e-9 [| stated + 1e-6; stated |]` → Expected (within 1E-09): [-0.946318183569074; -0.9463191835690741]

### `REQ-MC-5.6 a negative Future number is given no seed, so it cannot take a seed of another set`

- perturbation `[ true; true; false ]` → Assert.Equal() Failure: Collections differ
- perturbation `0x302000007FFFFFFEUL` → Assert.Equal() Failure: Values differ
- perturbation `if n < -1 then raise` (in `Src/Business.FinancialServices.MonteCarlo/Rng.fs`) → Assert.Equal() Failure: Collections differ

### `REQ-MC-5.4 a negative Future number is refused, with parameter uncertainty off or on`

- perturbation `Assert.Equal(-2, n)` → Assert.Equal() Failure: Values differ
- perturbation `match (match drawnParameters () with | Error e -> Error e | Ok p -> if n < 0 then Error(FutureNumberNegative n) else Ok p) with` (in `Src/Business.FinancialServices.MonteCarlo/FutureGenerators.fs`) → System.ArgumentOutOfRangeException : A Future's number cannot be negative. (Parameter 'n')

### `REQ-MC-5.4 the build's log gives fdlibm 5.3's bits at arguments on each of its branches`

- perturbation `1.38, 0x3fd49d041be0ce31L` → Expected (bit for bit): [-Infinity; -Infinity; Infinity; -744.4400719213812; -713.8013788281542; -708.3964185322641; -690.7755278982137; -2.3025850929940455; -0.6931471805599453; -0.35667494393873245; -0.2876820724517809
- perturbation `IsNaN(DeterministicMath.log 1.0)` → log of a negative or NaN is NaN

### `REQ-MC-5.4 the build's exp gives fdlibm 5.3's bits at arguments on each of its branches`

- perturbation `-720.0, 0x0000000993b4dc94L` → Expected (bit for bit): [Infinity; 0; 1; 1.0000000001; 0.9999999999; 1.00001000005; 1.3498588075760032; 0.7408182206817179; 1.6487212707001282; 0.6065306597126334; 2.7182818284590455; 0.36787944117144233; 148.41315910257
- perturbation `IsNaN(DeterministicMath.exp 0.0)` → exp of NaN is NaN

### `REQ-MC-5.4 a stated seed gives the stated first five Gamma draws for shapes 1, 2.5 and 5`

- perturbation `0.7820101453093705` → Expected (bit for bit): [0.07408856909035; 0.3501897477107049; 0.16831403936733597; 0.1278419089508823; 0.6874323044855702; 0.7820101453093705; 1.542232537882136; 1.0923093045635717; 0.9706741983370222; 2.203931981630310
- perturbation `4.721258112060759` → Expected (bit for bit): [0.07408856909035; 0.3501897477107049; 0.16831403936733597; 0.1278419089508823; 0.6874323044855702; 0.7820101453093704; 1.542232537882136; 1.0923093045635717; 0.9706741983370222; 2.203931981630310

### `REQ-MC-5.2 an Assumption Set missing a listed parameter fails, naming the set and the parameter`

- perturbation `Some("Vanguard", "bond return")` → Assert.Equal() Failure: Values differ
- perturbation `Some("J.P. Morgan", "inflation volatility")` → Assert.Equal() Failure: Values differ

### `REQ-MC-5.1 a month's stock and bond returns are e to that month's drawn log return, less one`

- perturbation `assertBits [| -0.04207417068160402;` → Expected (bit for bit): [-0.04207417068160402; 0.006348590792937481; 0.012997195325890942]
- perturbation `assertBits [| -0.010856515712233226;` → Expected (bit for bit): [-0.010856515712233226; -0.0162134531340431; -0.003955563188176137]

### `REQ-MC-5.1 a month's inflation is the monthly mean plus persistence times the previous month's deviation from the mean, plus that month's shock`

- perturbation `assertBits [| 0.004091777793548671;` → Expected (bit for bit): [0.004091777793548671; -0.0007652234400023; 0.0030247060496458285]
- perturbation `-0.0007652234400023; 0.0030247060496456342 |]` → Expected (bit for bit): [0.004091777793548782; -0.0007652234400023; 0.0030247060496456342]

### `REQ-MC-5.4 a stated set, n and Assumption Set give the stated first twelve months of the four series`

- perturbation `[| [| 0.0872294891311186;` → Expected (bit for bit): [0.0872294891311186; 0.036796349270998396; -0.001638343750209258; -0.00246788186455542; -0.006677605459058156; 0.002397017976629723; 0.005541453894842675; 0.004711915780496513; 0.00167355125726409
- perturbation `1.534958679863574e-05` → Expected (bit for bit): [0.0872294891311185; 0.036796349270998396; -0.001638343750209258; -0.00246788186455542; -0.006677605459058156; 0.002397017976629723; 0.005541453894842675; 0.004711915780496513; 0.00167355125726409

### `REQ-MC-5.1 an as-of inflation of -100 percent or less is refused, as it has no monthly rate`

- perturbation `[ Some -1.0; Some -1.5; Some -0.5 ]` → Assert.Equal() Failure: Collections differ
- perturbation `asOfInflation >= -1.0,` (in `Src/Business.FinancialServices.MonteCarlo/ParameterConversion.fs`) → Assert.Equal() Failure: Collections differ

### `REQ-MC-5.2 the Cholesky factor of a positive definite matrix is the stated lower-triangular matrix, and a matrix that is not positive semidefinite has none`

- perturbation `0.2; 0.9797958971132713; 0.0;` → Expected (bit for bit): [1; 0; 0; 0.2; 0.9797958971132713; 0; -0.1; -0.2857738033247041; 0.9530652303663865]
- perturbation `assertBits [| 2.0; 0.0; 0.0; 1.0; 3.1;` → Expected (bit for bit): [2; 0; 0; 1; 3.1; 0; -1; 1; 2]
- perturbation `[ 0.9; 1.0; 0.9 ]` → Assert.Equal() Failure: Values differ

### `REQ-MC-5.2 a zero pivot is accepted only when the remainder below it is within 10^-6 of the largest diagonal`

- perturbation `[ true; true; true; false ]` → Assert.Equal() Failure: Collections differ
- perturbation `[ true; true; false; true ]` → Assert.Equal() Failure: Collections differ

### `REQ-MC-5.3 an expected stock or bond return of -100 percent or less is refused, naming the set and the asset`

- perturbation `Some("Invented", Stock, -1.5)` → Assert.Equal() Failure: Collections differ
- perturbation `refusal (stockAt -1.1)` → Assert.Equal() Failure: Collections differ

### `REQ-MC-5.3 an Assumption Set whose expected inflation or real cash spread is -100 percent or less is refused, naming the set and the rate`

- perturbation `Some("Invented", "expected inflation", -1.2)` → Assert.Equal() Failure: Collections differ
- perturbation `inflationRate = value -1.0; realCashSpread` → Assert.Equal() Failure: Collections differ
- perturbation `not (r >= -1.0)` (in `Src/Business.FinancialServices.MonteCarlo/AssumptionSet.fs`) → Assert.Equal() Failure: Collections differ

### `REQ-MC-3.22 fat-tail degrees of freedom of 2 or less are refused, and any above 2 accepted`

- perturbation `[ Some 2.0; Some 1.5; Some -3.0; Some 2.001; None ]` → Assert.Equal() Failure: Collections differ
- perturbation `not (degrees >= 2.0)` (in `Src/Business.FinancialServices.MonteCarlo/FutureGenerators.fs`) → Assert.Equal() Failure: Collections differ

### `REQ-MC-5.9 a replay start month outside the market history is refused, naming the month and the history's span`

- perturbation `Some("2023-07", "1934-02", "2023-05")` → Assert.Equal() Failure: Collections differ
- perturbation `Month.create 1934 1; Month.create 2023 6 ]` → Assert.Equal() Failure: Collections differ

### `REQ-MC-5.9 a replay asked for more months than history holds after its start ends with history's last month`

- perturbation `Assert.Equal(12, f.months)` → Assert.Equal() Failure: Values differ
- perturbation `[| 0.039966; 0.007380; 0.049426 |]` → Assert.Equal() Failure: Collections differ
- perturbation `[| 0.004283; 0.003228 |]` → Assert.Equal() Failure: Collections differ
- perturbation `[| -0.009196 |]` → Assert.Equal() Failure: Collections differ

### The independent Java reference

The bit-for-bit expected values of these tests (the fdlibm log and exp table, the Gamma draws, the
Cholesky factors and the generated Futures of REQ-MC-5.1 and 5.4) were computed with this program,
kept outside the repository and run with OpenJDK 21 (`javac Ref.java && java Ref`). Java's
`StrictMath.log` and `StrictMath.exp` are specified to give fdlibm 5.3's results. It is written from
the spec and the named algorithms; where bits depend on the order of operations, the order is the
one stated in its header comment.

```java
// Independent reference for slice 2's golden values, written from the spec and the named algorithms.
// log, exp and sqrt are Java's StrictMath (fdlibm 5.3; sqrt is IEEE correctly rounded).
// Where bits depend on the order of floating-point operations, the order is the one the
// design and the algorithms state, written out below:
//   monthly rate: Newton on x^12 = a from x0 = 1 + (a - 1)/12, x <- x - (x^11*x - a)/(12*x^11), x^11 by
//     repeated squaring, until x stops changing (at most 100 steps); then less one;
//   geometric solve from A0 = G, s2_0 = ln(1 + sig^2/((1+A)(1+A))) until |dA| and |ds2| < 1e-12;
//   draw e_i = sum_j ((sd_i * L_ij) * z_j), summed left to right.
import java.util.*;
public class Ref {
    static long splitState;
    static long splitmix() {
        splitState += 0x9e3779b97f4a7c15L;
        long z = splitState;
        z = (z ^ (z >>> 30)) * 0xbf58476d1ce4e5b9L;
        z = (z ^ (z >>> 27)) * 0x94d049bb133111ebL;
        return z ^ (z >>> 31);
    }
    static final class Xo {
        long s0, s1, s2, s3;
        Xo(long seed) { splitState = seed; s0 = splitmix(); s1 = splitmix(); s2 = splitmix(); s3 = splitmix(); }
        long next() {
            long r = Long.rotateLeft(s1 * 5, 7) * 9;
            long t = s1 << 17;
            s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = Long.rotateLeft(s3, 45);
            return r;
        }
        double uniform() { return (next() >>> 11) * (1.0 / 9007199254740992.0); }
    }
    static final class Norm {
        Xo r; double spare; boolean has;
        Norm(long seed) { r = new Xo(seed); }
        double uniform() { return r.uniform(); }
        double next() {
            if (has) { has = false; return spare; }
            while (true) {
                double u = 2.0 * r.uniform() - 1.0, v = 2.0 * r.uniform() - 1.0, s = u * u + v * v;
                if (s < 1.0 && s > 0.0) {
                    double f = StrictMath.sqrt(-2.0 * StrictMath.log(s) / s);
                    spare = v * f; has = true; return u * f;
                }
            }
        }
    }
    static double gamma(Norm st, double a) {
        double d = a - 1.0 / 3.0, c = 1.0 / StrictMath.sqrt(9.0 * d);
        while (true) {
            double x = st.next(), t = 1.0 + c * x;
            if (t > 0.0) {
                double v = t * t * t, u = st.uniform(), x2 = x * x;
                if (u < 1.0 - 0.0331 * x2 * x2 || StrictMath.log(u) < 0.5 * x2 + d * (1.0 - v + StrictMath.log(v))) return d * v;
            }
        }
    }
    static double ipow(double x, int n) { double r = 1.0, b = x; int e = n; while (e > 0) { if ((e & 1) == 1) r = r * b; b = b * b; e >>= 1; } return r; }
    static double root12(double a) {
        double x = 1.0 + (a - 1.0) / 12.0;
        for (int i = 0; i < 100; i++) { double x11 = ipow(x, 11); double nx = x - (x11 * x - a) / (12.0 * x11); boolean moving = nx != x; x = nx; if (!moving) break; }
        return x;
    }
    static double mrate(double r) { return root12(1.0 + r) - 1.0; }
    static double logVar(double a, double sig) { return StrictMath.log(1.0 + sig * sig / ((1.0 + a) * (1.0 + a))); }
    // {monthly mean, monthly variance}
    static double[] moments(boolean geometric, double e, double sig) {
        if (!geometric) { double s2 = logVar(e, sig); return new double[] { (StrictMath.log(1.0 + e) - s2 / 2.0) / 12.0, s2 / 12.0 }; }
        double a = e, s2 = logVar(e, sig);
        for (int i = 0; i < 1000; i++) {
            double na = (1.0 + e) * StrictMath.exp(s2 / 2.0) - 1.0, ns2 = logVar(na, sig);
            boolean done = Math.abs(na - a) < 1e-12 && Math.abs(ns2 - s2) < 1e-12;
            a = na; s2 = ns2;
            if (done) return new double[] { StrictMath.log(1.0 + e) / 12.0, s2 / 12.0 };
        }
        throw new RuntimeException("not converged");
    }
    static double[][] chol(double[][] m) {
        int n = m.length; double[][] l = new double[n][n];
        for (int i = 0; i < n; i++) for (int j = 0; j <= i; j++) {
            double s = m[i][j];
            for (int k = 0; k < j; k++) s = s - l[i][k] * l[j][k];
            if (i == j) l[i][i] = StrictMath.sqrt(s); else l[i][j] = s / l[j][j];
        }
        return l;
    }
    static double devVar(double sig, double phi) { double sum = 0.0; for (int k = 1; k <= 11; k++) sum = sum + (12 - k) * ipow(phi, k); return sig * sig / (12.0 + 2.0 * sum); }
    // The invented set: stock 7% G vol 16%; bond 4% A vol 6%; inflation 2.5% vol 1.5% phi 0.5; spread 1%.
    static double[][] future(double sb, double si, double bi, double asOf, long seed, int months) {
        double[] st = moments(true, 0.07, 0.16), bd = moments(false, 0.04, 0.06);
        double phi = 0.5, v = devVar(0.015, phi), sv = v * (1.0 - phi * phi);
        double m = mrate(0.025), c = mrate(0.01), d = mrate(asOf) - m;
        double[][] L = chol(new double[][] { { 1, sb, si }, { sb, 1, bi }, { si, bi, 1 } });
        double[] sc = { StrictMath.sqrt(st[1]), StrictMath.sqrt(bd[1]), StrictMath.sqrt(sv) };
        double[][] l = new double[3][3];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) l[i][j] = sc[i] * L[i][j];
        Norm z = new Norm(seed); double[][] out = new double[months][];
        for (int t = 0; t < months; t++) {
            double z1 = z.next(), z2 = z.next(), z3 = z.next();
            double e1 = l[0][0] * z1, e2 = l[1][0] * z1 + l[1][1] * z2, e3 = l[2][0] * z1 + l[2][1] * z2 + l[2][2] * z3;
            d = phi * d + e3; double inf = m + d;
            out[t] = new double[] { StrictMath.exp(st[0] + e1) - 1.0, StrictMath.exp(bd[0] + e2) - 1.0, inf + c, inf };
        }
        return out;
    }
    static String r(double x) { return Double.toString(x) + " (0x" + Long.toHexString(Double.doubleToRawLongBits(x)) + ")"; }
    public static void main(String[] args) {
        double[] logIn = { 0.0, -0.0, -1.0, Double.NaN, Double.POSITIVE_INFINITY, Double.MIN_VALUE, 1e-310, Double.MIN_NORMAL,
            1e-300, 0.1, 0.5, 0.7, 0.75, 0.9, 1.0, 1.0 + 1e-7, 1.0 - 1e-7, 2.0, 2.0 * (1.0 + 1e-7), 1.1, 1.3, 1.38, 1.4, 1.42, 1.5, 3.0, 10.0, 1e300, Double.MAX_VALUE };
        for (double x : logIn) System.out.println("log " + r(x) + " = " + r(StrictMath.log(x)));
        double[] expIn = { Double.NaN, Double.POSITIVE_INFINITY, Double.NEGATIVE_INFINITY, 0.0, 1e-10, -1e-10, 1e-5, 0.3, -0.3, 0.5, -0.5, 1.0, -1.0,
            5.0, -5.0, 100.0, -100.0, 709.0, 709.782712893384, 710.0, -708.0, -720.0, -740.0, -745.0, -745.2, -746.0 };
        for (double x : expIn) System.out.println("exp " + r(x) + " = " + r(StrictMath.exp(x)));
        System.out.println("-- 5.1 uncorrelated training 0, as-of 3%");
        for (double[] row : future(0, 0, 0, 0.03, 0x1010000000000000L, 3)) System.out.println(Arrays.toString(row));
        System.out.println("-- 5.4 invented, training 3, as-of 3%");
        for (double[] row : future(0.2, -0.1, -0.3, 0.03, 0x1010000000000003L, 12)) System.out.println(Arrays.toString(row));
        for (double shape : new double[] { 1.0, 2.5, 5.0 }) {
            Norm g = new Norm(0x1020000000000000L); StringBuilder sb = new StringBuilder("gamma " + shape + ":");
            for (int i = 0; i < 5; i++) sb.append(' ').append(gamma(g, shape));
            System.out.println(sb);
        }
        double[][] L = chol(new double[][] { { 1, 0.2, -0.1 }, { 0.2, 1, -0.3 }, { -0.1, -0.3, 1 } });
        System.out.println("chol " + Arrays.deepToString(L));
        double[][] L2 = chol(new double[][] { { 4, 2, -2 }, { 2, 10, 2 }, { -2, 2, 6 } });
        System.out.println("chol2 " + Arrays.deepToString(L2));
    }
}
```

The arguments of the log table were chosen on each branch of `e_log.c` with this classifier (Python,
run with `-I`), which repeats only the branch conditions of fdlibm's source:

```python
import struct
def bits(x): return struct.unpack('<q', struct.pack('<d', x))[0]
def hi(x): return bits(x) >> 32
def lo(x): return bits(x) & 0xffffffff
def logbranch(x):
    hx=hi(x); lx=lo(x); k=0
    if hx < 0x00100000:
        if (hx & 0x7fffffff)==0 and lx==0: return 'zero'
        if hx<0: return 'negative'
        k-=54; x*=2.0**54; hx=hi(x); pre='subnormal+'
    else: pre=''
    if hx>=0x7ff00000: return pre+'inf/nan'
    k+=(hx>>20)-1023; hx&=0x000fffff
    i=(hx+0x95f64)&0x100000
    k+=(i>>20)
    if (0x000fffff&(2+hx))<3: return pre+'tiny f, k=%d'%k
    i2=(hx-0x6147a)|(0x6b851-hx)
    return pre+('i2>0' if i2>0 else 'i2<=0')+', k=%d'%k
import sys
for s in sys.argv[1:]:
    x=float(s); print(s, logbranch(x))
```
