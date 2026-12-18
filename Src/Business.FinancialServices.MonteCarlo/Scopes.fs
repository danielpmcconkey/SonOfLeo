module Business.FinancialServices.MonteCarlo.Scopes

open Business.FinancialServices.MonteCarlo.SharedContracts

type GroupKind =
    | MainSearch
    | AlternateRulesSensitivity
    | ParameterUncertaintySensitivity

// One rules set and Assumption Set with both correlation values: Futures, Projection Lives and replays are held for
// the group, and every variant searched in it starts from the group's Projection Lives.
type ResidencyGroup =
    { kind: GroupKind
      rulesVersion: string
      assumptionSet: string
      projectionVariant: ScopeVariant
      searchedVariants: ScopeVariant list }

/// The deciding set's main search with the sensitivities that reuse its Projection Lives, then each alternate rules
/// set, then every other Assumption Set's main search, then parameter uncertainty.
let residencyGroups
    (decidingSet: string)
    (assumptionSets: string list)
    (currentRulesVersion: string)
    (alternateRulesVersions: string list)
    (spouseIncomeConfigured: bool)
    : ResidencyGroup list =
    let group kind rules set projectionVariant searched =
        { kind = kind
          rulesVersion = rules
          assumptionSet = set
          projectionVariant = projectionVariant
          searchedVariants = searched }
    let decidingVariants =
        [ Baseline; ScheduledSocialSecurity ] @ (if spouseIncomeConfigured then [ SpouseIncome ] else [])
    let deciding = group MainSearch currentRulesVersion decidingSet Baseline decidingVariants
    let alternates =
        alternateRulesVersions
        |> List.map (fun rules -> group AlternateRulesSensitivity rules decidingSet Baseline [ Baseline ])
    let others =
        assumptionSets
        |> List.filter (fun set -> set <> decidingSet)
        |> List.map (fun set -> group MainSearch currentRulesVersion set Baseline [ Baseline ])
    let uncertainty =
        group ParameterUncertaintySensitivity currentRulesVersion decidingSet ParameterUncertainty [ ParameterUncertainty ]
    deciding :: alternates @ others @ [ uncertainty ]

// A Projection Life does not depend on the search; its scope names the Available search.
let projectionScope (correlation: float) (group: ResidencyGroup) : Scope =
    { searchKind = AvailableSearch
      rulesVersion = group.rulesVersion
      assumptionSet = group.assumptionSet
      stockBondCorrelation = correlation
      variant = group.projectionVariant }

let retirementScope (variant: ScopeVariant) (search: SearchKind) (correlation: float) (group: ResidencyGroup) : Scope =
    { searchKind = search
      rulesVersion = group.rulesVersion
      assumptionSet = group.assumptionSet
      stockBondCorrelation = correlation
      variant = variant }
