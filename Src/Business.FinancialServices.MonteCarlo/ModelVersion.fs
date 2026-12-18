module Business.FinancialServices.MonteCarlo.ModelVersion

type ModelVersion = { major: int; minor: int }

let current = { major = 1; minor = 0 }

type PolicyId = { name: string; version: int }

let baselinePolicy = { name = "baseline"; version = 1 }

let generatorIdentity = "xoshiro256starstar+splitmix64/polar-pair/marsaglia-tsang/fdlibm53/seedv1"
