module Business.FinancialServices.MonteCarlo.Rmd

open NodaTime
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState

/// The RMD age for the Person's date of birth, in years (70.5 for 70½).
let rmdAge (rules: RulesData) (birthdate: LocalDate) : Result<float, MonteCarloError> =
    let band =
        (RulesData.tables rules).rmdAge
        |> List.tryFind (fun b ->
            (b.bornOnOrAfter |> Option.forall (fun d -> birthdate >= d))
            && (b.bornOnOrBefore |> Option.forall (fun d -> birthdate <= d)))
    match band with
    | Some b -> Ok b.ageYears
    | None ->
        let born = birthdate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
        let detail = $"no band for a birthdate of {born}"
        Error(RulesTableBandInvalid("rmdAge", detail))

// An RMD age is reached on the birthday itself (as the IRS counts it), not the day before as Social Security counts
// ages: a Person born on January 1 reaches it in the year of that birthday, not the year before.

/// The first year with a required distribution: the year the Person reaches the RMD age, on the birthday.
let firstYear (rules: RulesData) (birthdate: LocalDate) : Result<int, MonteCarloError> =
    rmdAge rules birthdate
    |> Result.map (fun age ->
        let months = int (System.Math.Round(age * 12.0))
        (Ages.dateAtAge birthdate (months / 12) (months % 12)).Year)

/// The age the Person reaches on their birthday in the year.
let ageInYear (birthdate: LocalDate) (year: int) : int = year - birthdate.Year

/// The Uniform Lifetime divisor for an age. An age below the table's first takes the first age's divisor.
let divisor (rules: RulesData) (age: int) : Result<float, MonteCarloError> =
    let table = (RulesData.tables rules).uniformLifetime
    let youngest = if table.divisors.IsEmpty then table.openFrom else table.divisors |> Map.toList |> List.head |> fst
    let looked = max age youngest
    if looked >= table.openFrom then
        Ok table.openDivisor
    else
        match table.divisors |> Map.tryFind looked with
        | Some d -> Ok d
        | None ->
            let detail = $"no divisor for age {looked}"
            Error(RulesTableBandInvalid("uniformLifetime", detail))

/// The year's minimum distribution from one tax-deferred account: its prior December 31 balance over the divisor for
/// the owner's age in the year, from the year the owner attains the RMD age; none before.
let minimumFor (rules: RulesData) (ownerBirthdate: LocalDate) (year: int) (priorDecember31Balance: float<usd>) : Result<float<usd>, MonteCarloError> =
    result {
        let! first = firstYear rules ownerBirthdate
        if year < first then
            return 0.0<usd>
        else
            let! d = divisor rules (ageInYear ownerBirthdate year)
            return max 0.0<usd> priorDecember31Balance / d
    }

type Distribution =
    { account: int
      minimum: float<usd>
      withdrawnThisYear: float<usd>
      distributed: float<usd> }

/// December's top-up. Each distribution is taken as the account's stocks (an equal value exchanged from stocks into
/// what it sells instead, inside tax-deferred accounts, where it holds too few) and reinvested as brokerage stocks, so
/// the household's mix is unchanged, except the tax withheld from it into household cash (withheld).
type TopUp =
    { distributions: Distribution list
      total: float<usd>
      withheld: float<usd>
      stocksSold: float<usd>
      stocksBought: float<usd> }

/// Distributes, from each tax-deferred account whose owner has reached the first RMD year, whatever of its minimum
/// the year's withdrawals from it have not met, withholding `withholdingShare` of each distribution into household
/// cash for the year's tax and reinvesting the rest. Arrays are by account index.
let topUpWithholding
    (withholdingShare: float)
    (ctx: Context)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (atPeak: bool)
    (priorDecember31: float<usd>[])
    (withdrawnThisYear: float<usd>[])
    (s: LifeState)
    : Result<TopUp, MonteCarloError> =
    let year = Month.year month
    let mutable stocksSold = 0.0<usd>
    let mutable stocksBought = 0.0<usd>
    let classHolding (account: int) (c: AssetClass) : float<usd> =
        let mutable total = 0.0<usd>
        for slot in s.layout.accountSlots[account] do
            if s.layout.slotClass[slot] = c then
                total <- total + slotValue slot s
        total
    let takeAsStocks (account: int) (amount: float<usd>) : float<usd> =
        let mutable taken = 0.0<usd>
        for r in AssetClassReduction.fromAccount atPeak [ Stocks, amount ] (classHolding account) do
            let slot = positionSlot ctx account r.sold
            let sold = min r.amount (slotValue slot s)
            setSlotValue slot (slotValue slot s - sold) s
            taken <- taken + sold
            if r.sold = Stocks then
                stocksSold <- stocksSold + sold
            else
                let holders =
                    TaxDeferredOrder.exchangeOrder ctx retirementDate s
                    |> List.map (fun a -> a, classHolding a Stocks)
                for target, part in AssetClassReduction.exchanges holders sold do
                    let fromSlot = positionSlot ctx target Stocks
                    let intoSlot = positionSlot ctx target r.sold
                    setSlotValue fromSlot (slotValue fromSlot s - part) s
                    setSlotValue intoSlot (slotValue intoSlot s + part) s
                    stocksSold <- stocksSold + part
        taken
    let reinvest (amount: float<usd>) =
        if amount > 0.0<usd> then
            match s.layout.brokerage with
            | Some b ->
                let slot = positionSlot ctx b Stocks
                setSlotValue slot (slotValue slot s + amount) s
                setSlotBasis slot (slotBasis slot s + amount) s
                addShares slot (month |> Month.addMonths 12) amount s
                stocksBought <- stocksBought + amount
            | None -> setHouseholdCash (householdCash s + amount) s
    let accounts =
        ctx.runTables.accounts |> Array.filter (fun a -> AccountKind.isTaxDeferred a.kind) |> List.ofArray
    accounts
    |> List.map (fun entry ->
        let a = entry.index
        let owner = (ProjectionLife.accountFacts ctx a).ownerBirthdate
        minimumFor ctx.rules owner year priorDecember31[a]
        |> Result.map (fun minimum ->
            let shortfall = minimum - withdrawnThisYear[a]
            let distributed =
                if shortfall > 0.0<usd> then takeAsStocks a (min shortfall (accountBalance a s)) else 0.0<usd>
            let withheld = distributed * min 1.0 (max 0.0 withholdingShare)
            setHouseholdCash (householdCash s + withheld) s
            reinvest (distributed - withheld)
            { account = a
              minimum = minimum
              withdrawnThisYear = withdrawnThisYear[a]
              distributed = distributed }))
    |> sequenceResults
    |> Result.map (fun distributions ->
        { distributions = distributions
          total = distributions |> List.sumBy _.distributed
          withheld = distributions |> List.sumBy (fun d -> d.distributed * min 1.0 (max 0.0 withholdingShare))
          stocksSold = stocksSold
          stocksBought = stocksBought })

/// December's top-up with nothing withheld.
let topUp (ctx: Context) (retirementDate: Month.Month) (month: Month.Month) (atPeak: bool) (priorDecember31: float<usd>[]) (withdrawnThisYear: float<usd>[]) (s: LifeState) : Result<TopUp, MonteCarloError> =
    topUpWithholding 0.0 ctx retirementDate month atPeak priorDecember31 withdrawnThisYear s
