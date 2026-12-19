module Business.FinancialServices.MonteCarlo.YearsShort

open Business.FinancialServices.MonteCarlo

/// The months from the bankrupt month to the Horizon's last month, inclusive, in years, rounded half up to one
/// decimal; counted in whole tenths so that no floating-point rounding moves a half.
let compute (bankruptMonth: Month.Month) (horizonLastMonth: Month.Month) : float =
    let months = max 0 (Month.monthsFrom bankruptMonth horizonLastMonth + 1)
    float ((20 * months + 12) / 24) / 10.0
