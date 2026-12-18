#!/usr/bin/env bash
# Enforces: the simulator's results store reaches the results database only (design AR-9).
# Nothing under Src/Business.FinancialServices.MonteCarloResults/ may use SonOfLeo's transaction type
# or SonOfLeo's execute functions; it goes through ResultsTransaction and the executeResults* functions.
# The project references all of App.DataAccessLayer, so the compiler alone does not stop this.
set -u
cd "$(dirname "$0")/.."

dir='Src/Business.FinancialServices.MonteCarloResults'
pattern='\b(DbTransaction|createDbTransaction|createNoTransaction|runWithAutoCompleteTransaction|executeReaderQuery|executeReader|executeNonQuery|executeScalar|ExecuteNonQuery|ExecuteScalar)\b'

hits=$(grep -rnE --include='*.fs' "$pattern" "$dir")

if [[ -n "$hits" ]]; then
    echo "$hits"
    echo 'SonOfLeo transaction or execute function used in the results store; use ResultsTransaction and executeResults*.'
    exit 1
fi
