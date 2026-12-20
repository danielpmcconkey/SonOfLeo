#!/usr/bin/env bash
# Enforces: the simulator's results store reaches only the montecarlo schema (design AR-9, REQ-MC-13.1).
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

# SQL in the results store names no schema but montecarlo; no other Src names montecarlo.
sql='\b(from|join|into|update|truncate)\s+[a-z_]+\.'
other=$(grep -rniP --include='*.fs' "$sql" "$dir" | grep -viP "\b(from|join|into|update|truncate)\s+montecarlo\.")
if [[ -n "$other" ]]; then
    echo "$other"
    echo 'The results store names a schema other than montecarlo.'
    exit 1
fi

outside=$(grep -rniP --include='*.fs' '\bmontecarlo\.[a-z_]+' Src --exclude-dir=Business.FinancialServices.MonteCarloResults | grep -viP '\bBusiness\.FinancialServices\.MonteCarlo')
if [[ -n "$outside" ]]; then
    echo "$outside"
    echo 'montecarlo tables named outside the results store.'
    exit 1
fi
