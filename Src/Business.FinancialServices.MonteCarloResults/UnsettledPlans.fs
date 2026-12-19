module Business.FinancialServices.MonteCarloResults.UnsettledPlans

open System
open App.Utility.IAppError
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// A Run's plans that did not settle within the iteration limit, under one Assumption Set (spec-edits CV-1).
type UnsettledPlans =
    { runId: Guid
      assumptionSet: string
      lives: int64
      livesWithUnsettledPlan: int64
      plans: int64
      unsettledPlans: int64 }

type private UnsettledPlansJson =
    { run_id: Guid
      assumption_set: string
      lives: int64
      lives_with_unsettled_plan: int64
      plans: int64
      unsettled_plans: int64 }

let private toJsonRow (counts: UnsettledPlans) : UnsettledPlansJson =
    { run_id = counts.runId
      assumption_set = counts.assumptionSet
      lives = counts.lives
      lives_with_unsettled_plan = counts.livesWithUnsettledPlan
      plans = counts.plans
      unsettled_plans = counts.unsettledPlans }

let persistBatch (context: ResultsContext) (counts: UnsettledPlans list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.unsettled_plans(run_id, assumption_set, lives, lives_with_unsettled_plan, plans,
            unsettled_plans)
        select r.run_id, r.assumption_set, r.lives, r.lives_with_unsettled_plan, r.plans, r.unsettled_plans
        from jsonb_to_recordset(@rows) as r(run_id uuid, assumption_set text, lives bigint,
            lives_with_unsettled_plan bigint, plans bigint, unsettled_plans bigint);"""
    counts |> List.map toJsonRow |> insertRows context queryStatement

let private reconstitute raw : Result<UnsettledPlans, IAppError> =
    let runId, assumptionSet, lives, livesWithUnsettledPlan, plans, unsettledPlans = raw
    Ok
        { runId = runId
          assumptionSet = assumptionSet
          lives = lives
          livesWithUnsettledPlan = livesWithUnsettledPlan
          plans = plans
          unsettledPlans = unsettledPlans }

let private mapRawForDbRead (row: RowReader) =
    (row |> RowReader.getUuid "run_id"),
    (row |> RowReader.getString "assumption_set"),
    (row |> RowReader.getInt64 "lives"),
    (row |> RowReader.getInt64 "lives_with_unsettled_plan"),
    (row |> RowReader.getInt64 "plans"),
    (row |> RowReader.getInt64 "unsettled_plans")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<UnsettledPlans list, IAppError> =
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        "mcup.run_id, mcup.assumption_set, mcup.lives, mcup.lives_with_unsettled_plan, mcup.plans, mcup.unsettled_plans"
        "montecarlo.unsettled_plans mcup"
        None
        "mcup.run_id = @run_id"
        "mcup.assumption_set"
        parameters
        mapRawForDbRead
        reconstitute
