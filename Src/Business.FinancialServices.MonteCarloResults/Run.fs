module Business.FinancialServices.MonteCarloResults.Run

open System
open NodaTime
open NodaTime.Text
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open App.DataAccessLayer.DalError
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo.ModelVersion
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.MonteCarloResultsError
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type AlternateRulesFile = { version: string; contents: string }

type FutureSetSize = { futureSet: FutureSetId; lives: int }

/// A Run's header. The Start State, household configuration, rules data, alternate rules files, Assumption Sets and
/// market history are kept exactly as the Run read them.
type Run =
    { runId: Guid
      startedAt: Instant
      status: RunStatus
      asOfDate: LocalDate
      startState: string
      householdConfig: string
      rulesDataVersion: string
      rulesData: string
      alternateRules: AlternateRulesFile list
      assumptionSets: string
      marketHistoryVersion: string
      marketHistorySha256: string
      marketHistoryCsv: string
      futureSets: FutureSetSize list
      policy: PolicyReference
      codeVersion: string
      modelVersion: ModelVersion
      rerunOf: Guid option
      // A fingerprint of the stored inputs, for a resume to check; none on a Run stored before it.
      inputsSha256: string option }

type private FutureSetSizeJson = { futureSet: string; lives: int }

type private PolicyParameterJson = { parameterName: string; parameterValue: float }

type private PolicyJson = { policyName: string; policyVersion: int; parameters: PolicyParameterJson list }

let private statusToColumns (status: RunStatus) : string * string option * Instant option =
    match status with
    | Running -> "Running", None, None
    | Ended(RunCompleted, completedAt) -> "Completed", None, Some completedAt
    | Ended(RunFailed failureMessage, completedAt) -> "Failed", Some failureMessage, Some completedAt

let private statusFromColumns
    (status: string)
    (failureMessage: string option)
    (completedAt: Instant option)
    : Result<RunStatus, IAppError> =
    match status, failureMessage, completedAt with
    | "Running", None, None -> Ok Running
    | "Completed", None, Some instant -> Ok(Ended(RunCompleted, instant))
    | "Failed", Some message, Some instant -> Ok(Ended(RunFailed message, instant))
    | ("Running" | "Completed" | "Failed"), _, _ ->
        Error(ResultsStoredRowInconsistent("run", $"status {status} disagrees with its failure message or completion instant"))
    | other, _, _ -> Error(ResultsRunStatusUnknown other)

let private futureSetsToJson (futureSets: FutureSetSize list) : Result<string, IAppError> =
    futureSets
    |> List.map (fun (size: FutureSetSize) -> { FutureSetSizeJson.futureSet = futureSetToString size.futureSet; lives = size.lives })
    |> Json.toJson

let private policyToJson (policy: PolicyReference) : Result<string, IAppError> =
    let parameters =
        policy.parameters |> List.map (fun (name, value) -> { parameterName = name; parameterValue = value })
    Json.toJson { policyName = policy.policy.name; policyVersion = policy.policy.version; parameters = parameters }

/// A fingerprint of a Run's stored inputs, which a resume checks: SHA-256, as lowercase hex, over every input a re-run or a
/// resume reads from the header, each part prefixed with its length so no two sets of inputs run together the same.
let inputsFingerprint (run: Run) : string =
    let invariant (value: float) = value.ToString("R", Globalization.CultureInfo.InvariantCulture)
    let parts =
        [ LocalDatePattern.Iso.Format run.asOfDate
          run.startState
          run.householdConfig
          run.rulesDataVersion
          run.rulesData
          string run.alternateRules.Length ]
        @ (run.alternateRules |> List.collect (fun file -> [ file.version; file.contents ]))
        @ [ run.assumptionSets
            run.marketHistoryVersion
            run.marketHistorySha256
            run.marketHistoryCsv
            run.futureSets |> List.map (fun size -> $"{futureSetToString size.futureSet}={size.lives}") |> String.concat ","
            $"{run.policy.policy.name}|{run.policy.policy.version}"
            run.policy.parameters |> List.map (fun (name, value) -> $"{name}={invariant value}") |> String.concat ","
            run.codeVersion
            $"{run.modelVersion.major}.{run.modelVersion.minor}" ]
    let framed = parts |> List.map (fun part -> $"{part.Length}:{part}") |> String.concat ""
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes framed) |> Convert.ToHexStringLower

let persist (context: ResultsContext) (run: Run) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.run(run_id, started_at, completed_at, status, failure_message, as_of_date, start_state,
            household_config, rules_data_version, rules_data, alternate_rules, assumption_sets, market_history_version,
            market_history_sha256, market_history_csv, future_sets, policy, code_version, model_major, model_minor,
            rerun_of, inputs_sha256)
        values (@run_id, @started_at, @completed_at, @status, @failure_message, @as_of_date, @start_state::json,
            @household_config::json, @rules_data_version, @rules_data::json, @alternate_rules::json,
            @assumption_sets::json, @market_history_version, @market_history_sha256, @market_history_csv, @future_sets,
            @policy, @code_version, @model_major, @model_minor, @rerun_of, @inputs_sha256);"""
    result {
        let status, failureMessage, completedAt = statusToColumns run.status
        let! alternateRules = Json.toJson run.alternateRules
        let! futureSets = futureSetsToJson run.futureSets
        let! policy = policyToJson run.policy
        let parameters =
            [ { name = "@run_id"; value = UniqueId run.runId }
              { name = "@started_at"; value = DbInstant run.startedAt }
              { name = "@completed_at"; value = NullableDbInstant completedAt }
              { name = "@status"; value = CharString status }
              { name = "@failure_message"; value = NullableCharString failureMessage }
              { name = "@as_of_date"; value = DbLocalDate run.asOfDate }
              { name = "@start_state"; value = CharString run.startState }
              { name = "@household_config"; value = CharString run.householdConfig }
              { name = "@rules_data_version"; value = CharString run.rulesDataVersion }
              { name = "@rules_data"; value = CharString run.rulesData }
              { name = "@alternate_rules"; value = CharString alternateRules }
              { name = "@assumption_sets"; value = CharString run.assumptionSets }
              { name = "@market_history_version"; value = CharString run.marketHistoryVersion }
              { name = "@market_history_sha256"; value = CharString run.marketHistorySha256 }
              { name = "@market_history_csv"; value = CharString run.marketHistoryCsv }
              { name = "@future_sets"; value = Jsonb futureSets }
              { name = "@policy"; value = Jsonb policy }
              { name = "@code_version"; value = CharString run.codeVersion }
              { name = "@model_major"; value = Integer run.modelVersion.major }
              { name = "@model_minor"; value = Integer run.modelVersion.minor }
              { name = "@rerun_of"; value = NullableUniqueId run.rerunOf }
              { name = "@inputs_sha256"; value = NullableCharString run.inputsSha256 } ]
        return! executeResultsNonQuery (context |> getResultsTransaction) queryStatement parameters ExactlyOne
    }

/// Ends a running Run, stamping it with this operation's instant.
let markCompleted (context: ResultsContext) (completion: RunCompletion) (runId: Guid) : Result<unit, IAppError> =
    let status, failureMessage, completedAt =
        statusToColumns (Ended(completion, context |> getInitiationInstant))
    let queryStatement =
        """
        update montecarlo.run
        set status = @status, failure_message = @failure_message, completed_at = @completed_at
        where run_id = @run_id and status = 'Running';"""
    let parameters =
        [ { name = "@run_id"; value = UniqueId runId }
          { name = "@status"; value = CharString status }
          { name = "@failure_message"; value = NullableCharString failureMessage }
          { name = "@completed_at"; value = NullableDbInstant completedAt } ]
    executeResultsNonQuery (context |> getResultsTransaction) queryStatement parameters ExactlyOne
    |> whenNoRows (ResultsRunNotRunning runId)

let private readHeaderJson<'T> (runId: Guid) (column: string) (json: string) : Result<'T, IAppError> =
    Json.fromJson<'T> json
    |> Result.mapError (fun e -> ResultsRunHeaderUnreadable(runId, column, e.ToMessage()) :> IAppError)

let private reconstitute raw : Result<Run, IAppError> =
    result {
        let runId, startedAt, completedAt, statusStr, failureMessage, asOfDate, startState, householdConfig,
            rulesDataVersion, rulesData, alternateRulesJson, assumptionSets, marketHistoryVersion, marketHistorySha256,
            marketHistoryCsv, futureSetsJson, policyJson, codeVersion, modelMajor, modelMinor, rerunOf, inputsSha256 = raw
        let! status = statusFromColumns statusStr failureMessage completedAt
        let! alternateRules = readHeaderJson<AlternateRulesFile list> runId "alternate_rules" alternateRulesJson
        let! futureSetsRaw = readHeaderJson<FutureSetSizeJson list> runId "future_sets" futureSetsJson
        let! futureSets =
            futureSetsRaw
            |> List.map (fun (size: FutureSetSizeJson) ->
                size.futureSet
                |> futureSetFromString
                |> Result.map (fun futureSet -> { FutureSetSize.futureSet = futureSet; lives = size.lives }))
            |> convertListOfResultsToResultsList
        let! policy = readHeaderJson<PolicyJson> runId "policy" policyJson
        let policyReference =
            { policy = { name = policy.policyName; version = policy.policyVersion }
              parameters = policy.parameters |> List.map (fun (p: PolicyParameterJson) -> p.parameterName, p.parameterValue) }
        return
            { runId = runId
              startedAt = startedAt
              status = status
              asOfDate = asOfDate
              startState = startState
              householdConfig = householdConfig
              rulesDataVersion = rulesDataVersion
              rulesData = rulesData
              alternateRules = alternateRules
              assumptionSets = assumptionSets
              marketHistoryVersion = marketHistoryVersion
              marketHistorySha256 = marketHistorySha256
              marketHistoryCsv = marketHistoryCsv
              futureSets = futureSets
              policy = policyReference
              codeVersion = codeVersion
              modelVersion = { major = modelMajor; minor = modelMinor }
              rerunOf = rerunOf
              inputsSha256 = inputsSha256 }
    }

let private mapRawForDbRead (row: RowReader) =
    (row |> RowReader.getUuid "run_id"),
    (row |> RowReader.getInstant "started_at"),
    (row |> RowReader.getInstantOption "completed_at"),
    (row |> RowReader.getString "status"),
    (row |> RowReader.getStringOption "failure_message"),
    (row |> RowReader.getDate "as_of_date"),
    (row |> RowReader.getString "start_state"),
    (row |> RowReader.getString "household_config"),
    (row |> RowReader.getString "rules_data_version"),
    (row |> RowReader.getString "rules_data"),
    (row |> RowReader.getString "alternate_rules"),
    (row |> RowReader.getString "assumption_sets"),
    (row |> RowReader.getString "market_history_version"),
    (row |> RowReader.getString "market_history_sha256"),
    (row |> RowReader.getString "market_history_csv"),
    (row |> RowReader.getString "future_sets"),
    (row |> RowReader.getString "policy"),
    (row |> RowReader.getString "code_version"),
    (row |> RowReader.getInt "model_major"),
    (row |> RowReader.getInt "model_minor"),
    (row |> RowReader.getUuidOption "rerun_of"),
    (row |> RowReader.getStringOption "inputs_sha256")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<Run, IAppError> =
    let select =
        "mcr.run_id, mcr.started_at, mcr.completed_at, mcr.status, mcr.failure_message, mcr.as_of_date, "
        + "mcr.start_state, mcr.household_config, mcr.rules_data_version, mcr.rules_data, mcr.alternate_rules, "
        + "mcr.assumption_sets, mcr.market_history_version, mcr.market_history_sha256, mcr.market_history_csv, "
        + "mcr.future_sets, mcr.policy, mcr.code_version, mcr.model_major, mcr.model_minor, mcr.rerun_of, mcr.inputs_sha256"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows context select "montecarlo.run mcr" None "mcr.run_id = @run_id" "mcr.run_id" parameters mapRawForDbRead reconstitute
    |> Result.bind (fun runs ->
        match runs with
        | [ run ] -> Ok run
        | _ -> Error(ResultsRunIdDoesntExist runId :> IAppError))
