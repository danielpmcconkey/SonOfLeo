-- A Requirement's median Years Short is NULL when no Life on the Future set went bankrupt: there is no Years Short
-- to take a median of, and 0 would read as a real median.

ALTER TABLE IF EXISTS montecarlo.requirement_measure ALTER COLUMN median_years_short DROP NOT NULL;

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

ALTER TABLE IF EXISTS montecarlo.unsettled_plans OWNER to sonofleo_migrator;

REVOKE ALL ON montecarlo.unsettled_plans FROM leobloom_hobson;

GRANT SELECT ON montecarlo.unsettled_plans TO leobloom_hobson;

GRANT SELECT, INSERT, UPDATE, DELETE ON montecarlo.unsettled_plans TO sonofleo_{ENV};
