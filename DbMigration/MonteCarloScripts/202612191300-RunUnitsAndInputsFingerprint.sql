-- A Run stores its results as it goes, one unit at a time, and an interrupted Run is resumed by its id (REQ-MC-13.6).
-- The header records a fingerprint of the inputs it stored, so a resume can refuse inputs changed since. Runs stored
-- before this script have none, and are never resumed.

ALTER TABLE IF EXISTS montecarlo.run ADD COLUMN IF NOT EXISTS inputs_sha256 text;

-- Table: montecarlo.run_unit
-- One row for each unit a Run has stored, written in the same transaction as the unit's results: the unit's name,
-- its place in the order the units were stored, the Lives it simulated and the seconds it took (for the progress
-- command's hours left, REQ-MC-13.7), a present-position unit's replay verdict, and the unit's counts of unsettled
-- plans by Assumption Set (summed into unsettled_plans by the Run's last unit).

CREATE TABLE IF NOT EXISTS montecarlo.run_unit
(
    run_id uuid NOT NULL,
    unit_name text NOT NULL,
    ordinal integer NOT NULL,
    lives bigint NOT NULL,
    seconds double precision NOT NULL,
    replays_passed boolean,
    tallies jsonb NOT NULL,
    CONSTRAINT run_unit_pkey PRIMARY KEY (run_id, unit_name),
    CONSTRAINT run_unit_ordinal_key UNIQUE (run_id, ordinal),
    CONSTRAINT run_unit_counts_check CHECK (ordinal >= 1 AND lives >= 0 AND seconds >= 0),
    CONSTRAINT run_unit_run_id_fkey FOREIGN KEY (run_id)
        REFERENCES montecarlo.run (run_id) MATCH SIMPLE
        ON UPDATE NO ACTION
        ON DELETE CASCADE
);

ALTER TABLE IF EXISTS montecarlo.run_unit OWNER to sonofleo_migrator;

REVOKE ALL ON montecarlo.run_unit FROM leobloom_hobson;

GRANT SELECT ON montecarlo.run_unit TO leobloom_hobson;

GRANT SELECT, INSERT, UPDATE, DELETE ON montecarlo.run_unit TO sonofleo_{ENV};
