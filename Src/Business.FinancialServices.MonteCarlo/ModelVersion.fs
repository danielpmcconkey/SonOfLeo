module Business.FinancialServices.MonteCarlo.ModelVersion

type ModelVersion = { major: int; minor: int }

// 2.0: the annual plan's method became configurable, with the estimate the default (follow-up build, 2026-12-19).
// 3.0: the turning-65 split, the law's spousal benefit, earnings with deferrals added back, the Funded Ratio's
// healthcare by age and Medicare, and the rule of 55's designated Roth account (fourth build, 2026-12-20).
// 3.1: the money search bisects the grid and tests only the amounts it needs; what a Life does is unchanged (sixth
// build, 2026-12-22).
// 3.2: the two correlation values' searches agree on each Requirement, which can raise one; what a Life does is
// unchanged (seventh build, 2026-12-23).
let current = { major = 3; minor = 2 }

/// Whether a Run of this version tested every amount on its grids, as every version before 3.1 did.
let testedEveryGridAmount (version: ModelVersion) : bool = (version.major, version.minor) < (3, 1)

/// Whether every Requirement of a Run of this version passed under both correlation values: every version before 3.1
/// tested both at every amount, 3.1 tested each value's own search alone, and from 3.2 the searches agree.
let requirementsPassedUnderBothCorrelations (version: ModelVersion) : bool = (version.major, version.minor) <> (3, 1)

type PolicyId = { name: string; version: int }

let baselinePolicy = { name = "baseline"; version = 1 }

let generatorIdentity = "xoshiro256starstar+splitmix64/polar-pair/marsaglia-tsang/fdlibm53/seedv1"
