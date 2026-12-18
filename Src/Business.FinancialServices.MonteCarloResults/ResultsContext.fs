module Business.FinancialServices.MonteCarloResults.ResultsContext

open NodaTime
open App.DataAccessLayer.SimulationResults

/// One results operation: its transaction on the results database and its single instant.
type ResultsContext = private { resultsTransaction: ResultsTransaction; initiationInstant: Instant }

let create (resultsTransaction: ResultsTransaction) (initiationInstant: Instant) : ResultsContext =
    { resultsTransaction = resultsTransaction; initiationInstant = initiationInstant }

let getResultsTransaction (context: ResultsContext) = context.resultsTransaction

let getInitiationInstant (context: ResultsContext) = context.initiationInstant
