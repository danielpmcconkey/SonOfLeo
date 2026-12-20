-- More money never worse (REQ-MC-12.14) compares grid amounts with the paired standard error of the difference, from
-- each Life's outcome at both amounts. A grid point keeps its Lives' outcomes, Life 1 first, as bit strings: bit k of
-- byte k / 8 (least significant first) is Life k + 1's. Points stored before this script have none (null), and the
-- check falls back to the independent error for them.

ALTER TABLE IF EXISTS montecarlo.grid_point ADD COLUMN IF NOT EXISTS bankrupt_lives bytea;

ALTER TABLE IF EXISTS montecarlo.grid_point ADD COLUMN IF NOT EXISTS stress_free_lives bytea;
