-- Every table hangs off montecarlo.run with on delete cascade, so a Run's results can be deleted and regenerated.
-- The inputs a Run used are stored as json, not jsonb: json keeps the text exactly as read.

-- Table: montecarlo.run

CREATE TABLE IF NOT EXISTS montecarlo.run
(
    run_id uuid NOT NULL,
    started_at timestamp with time zone NOT NULL,
    completed_at timestamp with time zone,
    status text NOT NULL,
    failure_message text,
    as_of_date date NOT NULL,
    start_state json NOT NULL,
    household_config json NOT NULL,
    rules_data_version text NOT NULL,
    rules_data json NOT NULL,
    alternate_rules json NOT NULL,
    assumption_sets json NOT NULL,
    market_history_version text NOT NULL,
    market_history_sha256 text NOT NULL,
    market_history_csv text NOT NULL,
    future_sets jsonb NOT NULL,
    policy jsonb NOT NULL,
    code_version text NOT NULL,
    model_major integer NOT NULL,
    model_minor integer NOT NULL,
    rerun_of uuid,
    inputs_sha256 text,
    CONSTRAINT run_pkey PRIMARY KEY (run_id),
    CONSTRAINT run_status_check CHECK (status IN ('Running', 'Completed', 'Failed')),
    CONSTRAINT run_failure_message_check CHECK ((status = 'Failed') = (failure_message IS NOT NULL)),
    CONSTRAINT run_completed_at_check CHECK ((status = 'Running') = (completed_at IS NULL)),
    CONSTRAINT run_rerun_of_fkey FOREIGN KEY (rerun_of)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE SET NULL
);

-- Table: montecarlo.run_scope

CREATE TABLE IF NOT EXISTS montecarlo.run_scope
(
    scope_id uuid NOT NULL,
    run_id uuid NOT NULL,
    kind text NOT NULL,
    rules_version text NOT NULL,
    assumption_set text NOT NULL,
    correlation double precision NOT NULL,
    correlation_ordinal integer NOT NULL,
    CONSTRAINT run_scope_pkey PRIMARY KEY (scope_id),
    CONSTRAINT run_scope_kind_check
        CHECK (kind IN ('Main', 'ScheduledSocialSecurity', 'SpouseIncome', 'AlternateRules', 'ParameterUncertainty')),
    CONSTRAINT run_scope_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS run_scope_run_id_idx ON montecarlo.run_scope (run_id);

-- Table: montecarlo.projection_life

CREATE TABLE IF NOT EXISTS montecarlo.projection_life
(
    scope_id uuid NOT NULL,
    future_set text NOT NULL,
    n integer NOT NULL,
    first_candidate date NOT NULL,
    available_today double precision[] NOT NULL,
    countable_today double precision[] NOT NULL,
    cumulative_inflation double precision[] NOT NULL,
    CONSTRAINT projection_life_pkey PRIMARY KEY (scope_id, future_set, n),
    CONSTRAINT projection_life_future_set_check CHECK (future_set IN ('Training', 'Validation', 'Test')),
    CONSTRAINT projection_life_scope_id_fkey FOREIGN KEY (scope_id)
        REFERENCES montecarlo.run_scope (scope_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.projected_split

CREATE TABLE IF NOT EXISTS montecarlo.projected_split
(
    run_id uuid NOT NULL,
    kind text NOT NULL,
    rules_version text NOT NULL,
    assumption_set text NOT NULL,
    candidate date NOT NULL,
    available_today double precision NOT NULL,
    locked_today double precision NOT NULL,
    median_n integer NOT NULL,
    CONSTRAINT projected_split_pkey PRIMARY KEY (run_id, kind, rules_version, assumption_set, candidate),
    CONSTRAINT projected_split_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.grid_point

CREATE TABLE IF NOT EXISTS montecarlo.grid_point
(
    scope_id uuid NOT NULL,
    candidate date NOT NULL,
    search text NOT NULL,
    amount_today double precision NOT NULL,
    passed boolean NOT NULL,
    decided_by text NOT NULL,
    lives_evaluated integer NOT NULL,
    bankrupt_count integer NOT NULL,
    stress_free_count integer NOT NULL,
    bankrupt_lives bytea,
    stress_free_lives bytea,
    CONSTRAINT grid_point_pkey PRIMARY KEY (scope_id, candidate, search, amount_today),
    CONSTRAINT grid_point_search_check CHECK (search IN ('Available', 'Total')),
    CONSTRAINT grid_point_decided_by_check CHECK (decided_by IN ('Replay', 'Counts', 'Full')),
    CONSTRAINT grid_point_scope_id_fkey FOREIGN KEY (scope_id)
        REFERENCES montecarlo.run_scope (scope_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.requirement

CREATE TABLE IF NOT EXISTS montecarlo.requirement
(
    run_id uuid NOT NULL,
    kind text NOT NULL,
    rules_version text NOT NULL,
    assumption_set text NOT NULL,
    candidate date NOT NULL,
    search text NOT NULL,
    amount_today double precision,
    least_passing_by_correlation double precision[] NOT NULL,
    CONSTRAINT requirement_pkey PRIMARY KEY (run_id, kind, rules_version, assumption_set, candidate, search),
    CONSTRAINT requirement_search_check CHECK (search IN ('Available', 'Total')),
    CONSTRAINT requirement_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.requirement_measure

CREATE TABLE IF NOT EXISTS montecarlo.requirement_measure
(
    run_id uuid NOT NULL,
    kind text NOT NULL,
    rules_version text NOT NULL,
    assumption_set text NOT NULL,
    candidate date NOT NULL,
    search text NOT NULL,
    correlation double precision NOT NULL,
    future_set text NOT NULL,
    bankrupt_share double precision NOT NULL,
    bankrupt_se double precision NOT NULL,
    stress_free_share double precision NOT NULL,
    stress_free_se double precision NOT NULL,
    median_years_short double precision,
    test_failing boolean NOT NULL,
    CONSTRAINT requirement_measure_pkey
        PRIMARY KEY (run_id, kind, rules_version, assumption_set, candidate, search, correlation, future_set),
    CONSTRAINT requirement_measure_future_set_check CHECK (future_set IN ('Training', 'Validation', 'Test')),
    CONSTRAINT requirement_measure_requirement_fkey
        FOREIGN KEY (run_id, kind, rules_version, assumption_set, candidate, search)
        REFERENCES montecarlo.requirement (run_id, kind, rules_version, assumption_set, candidate, search) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.replay_result

CREATE TABLE IF NOT EXISTS montecarlo.replay_result
(
    run_id uuid NOT NULL,
    kind text NOT NULL,
    rules_version text NOT NULL,
    assumption_set text NOT NULL,
    candidate date NOT NULL,
    search text NOT NULL,
    amount_today double precision NOT NULL,
    start_month date NOT NULL,
    passed boolean NOT NULL,
    bankrupt_month date,
    years_short double precision,
    window_months integer NOT NULL,
    funded_ratio_at_window_end double precision,
    fully_funded_at_window_end boolean NOT NULL,
    CONSTRAINT replay_result_pkey
        PRIMARY KEY (run_id, kind, rules_version, assumption_set, candidate, search, amount_today, start_month),
    CONSTRAINT replay_result_search_check CHECK (search IN ('Available', 'Total')),
    CONSTRAINT replay_result_bankrupt_check CHECK ((bankrupt_month IS NULL) = (years_short IS NULL)),
    CONSTRAINT replay_result_funded_ratio_check
        CHECK (fully_funded_at_window_end = (funded_ratio_at_window_end IS NULL)),
    CONSTRAINT replay_result_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.retirement_life

CREATE TABLE IF NOT EXISTS montecarlo.retirement_life
(
    retirement_life_id uuid NOT NULL,
    run_id uuid NOT NULL,
    purpose text NOT NULL,
    scope_id uuid NOT NULL,
    future_set text NOT NULL,
    n integer NOT NULL,
    candidate date NOT NULL,
    available_today double precision NOT NULL,
    locked_today double precision NOT NULL,
    bankrupt boolean NOT NULL,
    bankrupt_month date,
    years_short double precision,
    lowest_funded_ratio double precision,
    fully_funded boolean NOT NULL,
    lowest_funded_ratio_month date NOT NULL,
    stress_free boolean NOT NULL,
    forced_equity_sales jsonb NOT NULL,
    year_end_year integer[] NOT NULL,
    year_end_portfolio double precision[] NOT NULL,
    year_end_countable double precision[] NOT NULL,
    year_end_cumulative_inflation double precision[] NOT NULL,
    year_taxes double precision[] NOT NULL,
    year_healthcare double precision[] NOT NULL,
    year_credit double precision[] NOT NULL,
    CONSTRAINT retirement_life_pkey PRIMARY KEY (retirement_life_id),
    CONSTRAINT retirement_life_purpose_check CHECK (purpose IN ('TotalRequirementChart', 'ApproximationCheck')),
    CONSTRAINT retirement_life_future_set_check CHECK (future_set IN ('Training', 'Validation', 'Test')),
    CONSTRAINT retirement_life_bankrupt_check
        CHECK (bankrupt = (bankrupt_month IS NOT NULL) AND bankrupt = (years_short IS NOT NULL)),
    CONSTRAINT retirement_life_funded_ratio_check CHECK (fully_funded = (lowest_funded_ratio IS NULL)),
    CONSTRAINT retirement_life_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE,
    CONSTRAINT retirement_life_scope_id_fkey FOREIGN KEY (scope_id)
        REFERENCES montecarlo.run_scope (scope_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS retirement_life_run_id_idx ON montecarlo.retirement_life (run_id);

-- Table: montecarlo.present_position

CREATE TABLE IF NOT EXISTS montecarlo.present_position
(
    run_id uuid NOT NULL,
    assumption_set text NOT NULL,
    correlation double precision NOT NULL,
    future_set text NOT NULL,
    bankrupt_share double precision NOT NULL,
    stress_free_share double precision NOT NULL,
    replays_passed boolean NOT NULL,
    passed boolean NOT NULL,
    CONSTRAINT present_position_pkey PRIMARY KEY (run_id, assumption_set, correlation, future_set),
    CONSTRAINT present_position_future_set_check CHECK (future_set IN ('Training', 'Validation', 'Test')),
    CONSTRAINT present_position_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.position_check

CREATE TABLE IF NOT EXISTS montecarlo.position_check
(
    run_id uuid NOT NULL,
    candidate date NOT NULL,
    available_today double precision NOT NULL,
    countable_today double precision NOT NULL,
    meets boolean NOT NULL,
    CONSTRAINT position_check_pkey PRIMARY KEY (run_id, candidate),
    CONSTRAINT position_check_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.household_path

CREATE TABLE IF NOT EXISTS montecarlo.household_path
(
    run_id uuid NOT NULL,
    candidate date NOT NULL,
    share_crossed double precision NOT NULL,
    CONSTRAINT household_path_pkey PRIMARY KEY (run_id, candidate),
    CONSTRAINT household_path_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.unsettled_plans
-- A Run's plans that did not settle within the iteration limit, counted per Assumption Set (spec-edits CV-1), so the
-- household can see them in the report's Run facts.

CREATE TABLE IF NOT EXISTS montecarlo.unsettled_plans
(
    run_id uuid NOT NULL,
    assumption_set text NOT NULL,
    lives bigint NOT NULL,
    lives_with_unsettled_plan bigint NOT NULL,
    plans bigint NOT NULL,
    unsettled_plans bigint NOT NULL,
    CONSTRAINT unsettled_plans_pkey PRIMARY KEY (run_id, assumption_set),
    CONSTRAINT unsettled_plans_counts_check
        CHECK (0 <= lives_with_unsettled_plan AND lives_with_unsettled_plan <= lives
               AND 0 <= unsettled_plans AND unsettled_plans <= plans),
    CONSTRAINT unsettled_plans_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

-- Table: montecarlo.run_unit
-- One row for each unit a Run has stored, written in the same transaction as the unit's results: the unit's name,
-- its place in the order the units were stored, the Retirement Lives it simulated, the Projection Lives stored with
-- it (a group's first stored unit) and the seconds it took (for the progress command's hours left), a present-position
-- unit's replay verdict, and the unit's counts of unsettled
-- plans by Assumption Set (summed into unsettled_plans by the Run's last unit).

CREATE TABLE IF NOT EXISTS montecarlo.run_unit
(
    run_id uuid NOT NULL,
    unit_name text NOT NULL,
    ordinal integer NOT NULL,
    lives bigint NOT NULL,
    projection_lives bigint NOT NULL,
    seconds double precision NOT NULL,
    replays_passed boolean,
    tallies jsonb NOT NULL,
    CONSTRAINT run_unit_pkey PRIMARY KEY (run_id, unit_name),
    CONSTRAINT run_unit_ordinal_key UNIQUE (run_id, ordinal),
    CONSTRAINT run_unit_counts_check CHECK (ordinal >= 1 AND lives >= 0 AND projection_lives >= 0 AND seconds >= 0),
    CONSTRAINT run_unit_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

ALTER TABLE IF EXISTS montecarlo.run OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.run_scope OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.projection_life OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.projected_split OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.grid_point OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.requirement OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.requirement_measure OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.replay_result OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.retirement_life OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.present_position OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.position_check OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.household_path OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.unsettled_plans OWNER to sonofleo_migrator;
ALTER TABLE IF EXISTS montecarlo.run_unit OWNER to sonofleo_migrator;

REVOKE ALL ON ALL TABLES IN SCHEMA montecarlo FROM leobloom_hobson;

GRANT SELECT ON ALL TABLES IN SCHEMA montecarlo TO leobloom_hobson;

GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA montecarlo TO sonofleo_{ENV};
