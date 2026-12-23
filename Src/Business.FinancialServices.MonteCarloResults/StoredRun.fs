module Business.FinancialServices.MonteCarloResults.StoredRun

open System
open App.Utility.IAppError
open App.Utility.Result
open Business.FinancialServices.MonteCarloResults.ResultsContext

/// Everything the report reads of a stored Run. Grid points are left out: the report reads them apart, for the
/// failing amounts above a passing one and the more-money check.
type StoredRun =
    { run: Run.Run
      scopes: RunScope.RunScope list
      projectionLives: ProjectionLife.ProjectionLife list
      projectedSplits: ProjectedSplit.ProjectedSplit list
      requirements: Requirement.Requirement list
      requirementMeasures: RequirementMeasure.RequirementMeasure list
      replayResults: ReplayResult.ReplayResult list
      retirementLives: RetirementLife.RetirementLife list
      presentPositions: PresentPosition.PresentPosition list
      positionChecks: PositionCheck.PositionCheck list
      householdPath: HouseholdPath.HouseholdPath list
      unsettledPlans: UnsettledPlans.UnsettledPlans list }

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<StoredRun, IAppError> =
    result {
        let! run = runId |> Run.fetchByRunId context
        let! scopes = runId |> RunScope.fetchByRunId context
        let! projectionLives = runId |> ProjectionLife.fetchByRunId context
        let! projectedSplits = runId |> ProjectedSplit.fetchByRunId context
        let! requirements = runId |> Requirement.fetchByRunId context
        let! requirementMeasures = runId |> RequirementMeasure.fetchByRunId context
        let! replayResults = runId |> ReplayResult.fetchByRunId context
        let! retirementLives = runId |> RetirementLife.fetchByRunId context
        let! presentPositions = runId |> PresentPosition.fetchByRunId context
        let! positionChecks = runId |> PositionCheck.fetchByRunId context
        let! householdPath = runId |> HouseholdPath.fetchByRunId context
        let! unsettledPlans = runId |> UnsettledPlans.fetchByRunId context
        return
            { run = run
              scopes = scopes
              projectionLives = projectionLives
              projectedSplits = projectedSplits
              requirements = requirements
              requirementMeasures = requirementMeasures
              replayResults = replayResults
              retirementLives = retirementLives
              presentPositions = presentPositions
              positionChecks = positionChecks
              householdPath = householdPath
              unsettledPlans = unsettledPlans }
    }
