#!/usr/bin/env bash
# Builds a throwaway sonofleo_test database, and beside it the simulator's results database
# sonofleo_montecarlo_test, on this machine's local PostgreSQL, for ephemeral environments
# (cloud sessions, containers) with no database of their own.
# Never point this at a real server: it drops and recreates both databases.
#
# Needs: PostgreSQL 16 installed locally, run as root (it starts the service and
# uses the postgres superuser over the local socket).
#
# Usage:  bash Tests/Tests.Integrated/setup-throwaway-test-db.sh
#         export SONOFLEO_TEST_CONNSTR="Host=localhost;Database=sonofleo_test;Username=sonofleo_test;Password=sonofleo_test"
#         export SONOFLEO_MONTECARLO_TEST_CONNSTR="Host=localhost;Database=sonofleo_montecarlo_test;Username=sonofleo_test;Password=sonofleo_test"
#         dotnet test Tests/Tests.Integrated
set -euo pipefail
cd "$(dirname "$0")/../.."

pg_isready -q -h localhost || service postgresql start >/dev/null
for _ in {1..20}; do pg_isready -q -h localhost && break; sleep 0.5; done
pg_isready -q -h localhost || { echo 'PostgreSQL did not start.'; exit 1; }

psql_su() { su postgres -c "psql -v ON_ERROR_STOP=1 -q $*"; }

# Roles the migration scripts grant to. Local, throwaway credentials only.
for role in sonofleo_test sonofleo_migrator leobloom_hobson; do
    psql_su "-c \"do \\\$\\\$ begin
        if not exists (select from pg_roles where rolname = '$role') then
            create role $role login password '$role';
        end if; end \\\$\\\$\""
done

# Drops and recreates a database, then applies every schema script of its family after the one-off
# CreateDatabase script, in timestamp order.
build_database() {
    local database=$1 scripts=$2
    psql_su "-c 'drop database if exists $database'"
    # Owned by postgres, as in every environment: the test role owns nothing and can create nothing.
    psql_su "-c 'create database $database owner postgres'"
    for f in "$scripts"/*.sql; do
        [[ "$(basename "$f")" == *-CreateDatabase.sql ]] && continue
        sed 's/{ENV}/test/g' "$f" | su postgres -c "psql -v ON_ERROR_STOP=1 -q -d $database" >/dev/null ||
            { echo "Failed applying $f"; exit 1; }
    done
}

build_database sonofleo_test DbMigration/Scripts
build_database sonofleo_montecarlo_test DbMigration/MonteCarloScripts

echo 'sonofleo_test and sonofleo_montecarlo_test are ready. Set:'
echo '  export SONOFLEO_TEST_CONNSTR="Host=localhost;Database=sonofleo_test;Username=sonofleo_test;Password=sonofleo_test"'
echo '  export SONOFLEO_MONTECARLO_TEST_CONNSTR="Host=localhost;Database=sonofleo_montecarlo_test;Username=sonofleo_test;Password=sonofleo_test"'
