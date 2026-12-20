module Business.FinancialServices.MonteCarlo.ModelVersion

type ModelVersion = { major: int; minor: int }

// 2.0: the annual plan's method became configurable, with the estimate the default (follow-up build, 2026-12-19).
// 3.0: the turning-65 split, the law's spousal benefit, earnings with deferrals added back, the Funded Ratio's
// healthcare by age and Medicare, and the rule of 55's designated Roth account (fourth build, 2026-12-20).
let current = { major = 3; minor = 0 }

type PolicyId = { name: string; version: int }

let baselinePolicy = { name = "baseline"; version = 1 }

let generatorIdentity = "xoshiro256starstar+splitmix64/polar-pair/marsaglia-tsang/fdlibm53/seedv1"
