namespace CostOfLiving.Web.Services
{
    public class TaxCalculationService
    {
        private static readonly Dictionary<string, decimal> StandardDeductions = new()
        {
            { "Single", 14600m },
            { "Married Joint", 29200m },
            { "Married Separate", 14600m },
            { "Head of Household", 21900m },
            { "Qualifying Widow", 29200m }
        };

        // 2024 Federal Tax Brackets (Single)
        private static readonly List<(decimal Min, decimal Rate)> FedTaxBracketsSingle = new()
        {
            (0m, 0.10m),
            (11600m, 0.12m),
            (47150m, 0.22m),
            (100525m, 0.24m),
            (191950m, 0.32m),
            (243725m, 0.35m),
            (609350m, 0.37m)
        };

        // 2024 Federal Tax Brackets (Married Filing Jointly)
        private static readonly List<(decimal Min, decimal Rate)> FedTaxBracketsMfj = new()
        {
            (0m, 0.10m),
            (23200m, 0.12m),
            (94300m, 0.22m),
            (201050m, 0.24m),
            (383900m, 0.32m),
            (487450m, 0.35m),
            (731200m, 0.37m)
        };

        // 2024 Federal Tax Brackets (Head of Household)
        private static readonly List<(decimal Min, decimal Rate)> FedTaxBracketsHoh = new()
        {
            (0m, 0.10m),
            (16550m, 0.12m),
            (63100m, 0.22m),
            (100500m, 0.24m),
            (191950m, 0.32m),
            (243700m, 0.35m),
            (609350m, 0.37m)
        };

        private static readonly Dictionary<string, decimal> StateTaxRates = new()
        {
            { "AL", 0.05m }, { "AK", 0m }, { "AZ", 0.0555m }, { "AR", 0.0599m }, { "CA", 0.093m },
            { "CO", 0.044m }, { "CT", 0.0699m }, { "DE", 0.066m }, { "FL", 0m }, { "GA", 0.0575m },
            { "HI", 0.108m }, { "ID", 0.058m }, { "IL", 0.0495m }, { "IN", 0.0323m }, { "IA", 0.0843m },
            { "KS", 0.0657m }, { "KY", 0.0575m }, { "LA", 0.0425m }, { "ME", 0.085m }, { "MD", 0.0875m },
            { "MA", 0.05m }, { "MI", 0.04m }, { "MN", 0.0985m }, { "MS", 0.0500m }, { "MO", 0.0575m },
            { "MT", 0.06m }, { "NE", 0.0684m }, { "NV", 0m }, { "NH", 0m }, { "NJ", 0.0885m },
            { "NM", 0.059m }, { "NY", 0.0882m }, { "NC", 0.0475m }, { "ND", 0m }, { "OH", 0.0575m },
            { "OK", 0.0575m }, { "OR", 0.099m }, { "PA", 0.0307m }, { "RI", 0.0675m }, { "SC", 0.0575m },
            { "SD", 0m }, { "TN", 0m }, { "TX", 0m }, { "UT", 0.0495m }, { "VT", 0.0875m },
            { "VA", 0.0575m }, { "WA", 0m }, { "WV", 0.065m }, { "WI", 0.0764m }, { "WY", 0m }
        };

        private static readonly Dictionary<string, decimal> SalesTaxRates = new()
        {
            { "AL", 0.0915m }, { "AK", 0m }, { "AZ", 0.0805m }, { "AR", 0.0975m }, { "CA", 0.0725m },
            { "CO", 0.07m }, { "CT", 0.0635m }, { "DE", 0m }, { "FL", 0.07m }, { "GA", 0.0735m },
            { "HI", 0.04m }, { "ID", 0.06m }, { "IL", 0.0825m }, { "IN", 0.07m }, { "IA", 0.07m },
            { "KS", 0.092m }, { "KY", 0.06m }, { "LA", 0.0945m }, { "ME", 0.055m }, { "MD", 0.06m },
            { "MA", 0.0625m }, { "MI", 0.06m }, { "MN", 0.0725m }, { "MS", 0.07m }, { "MO", 0.0815m },
            { "MT", 0m }, { "NE", 0.07m }, { "NV", 0.0815m }, { "NH", 0m }, { "NJ", 0.0625m },
            { "NM", 0.08475m }, { "NY", 0.0815m }, { "NC", 0.07m }, { "ND", 0.055m }, { "OH", 0.0755m },
            { "OK", 0.0915m }, { "OR", 0m }, { "PA", 0.06m }, { "RI", 0.07m }, { "SC", 0.07625m },
            { "SD", 0.07m }, { "TN", 0.0955m }, { "TX", 0.0825m }, { "UT", 0.071m }, { "VT", 0.06m },
            { "VA", 0.0575m }, { "WA", 0.0915m }, { "WV", 0.06m }, { "WI", 0.05m }, { "WY", 0.04m }
        };

        private List<(decimal Min, decimal Rate)> GetTaxBrackets(string filingStatus)
        {
            if (filingStatus.Contains("Married Joint"))
                return FedTaxBracketsMfj;
            if (filingStatus.Contains("Head"))
                return FedTaxBracketsHoh;
            return FedTaxBracketsSingle;
        }

        public decimal CalculateSalesTaxDeduction(decimal monthlyRemaining, string stateAbbr)
        {
            if (monthlyRemaining <= 0)
                return 0;

            var salesTaxRate = SalesTaxRates.TryGetValue(stateAbbr, out var rate) ? rate : 0;
            return Math.Round(monthlyRemaining * salesTaxRate * 100) / 100;
        }

        public decimal CalculateFederalTax(decimal taxableIncome, string filingStatus)
        {
            if (taxableIncome <= 0)
                return 0;

            var brackets = GetTaxBrackets(filingStatus);
            decimal tax = 0;

            for (int i = 0; i < brackets.Count; i++)
            {
                var currentBracketMin = brackets[i].Min;
                var nextBracketMin = i < brackets.Count - 1 ? brackets[i + 1].Min : decimal.MaxValue;
                var currentBracketRate = brackets[i].Rate;

                if (taxableIncome > currentBracketMin)
                {
                    var amountInBracket = Math.Min(taxableIncome, nextBracketMin) - currentBracketMin;
                    tax += amountInBracket * currentBracketRate;
                }
                else
                {
                    break;
                }
            }

            return Math.Round(tax * 100) / 100;
        }

        public class NetIncomeResult
        {
            public decimal NetIncome { get; set; }
            public decimal FederalTax { get; set; }
            public decimal StateTax { get; set; }
            public decimal Fica { get; set; }
            public decimal Contribution401k { get; set; }
        }

        public NetIncomeResult CalculateNetIncome(
            decimal grossIncome,
            string stateAbbr,
            string filingStatus,
            decimal contributionRate401k = 0)
        {
            if (grossIncome <= 0 || string.IsNullOrEmpty(filingStatus))
            {
                return new NetIncomeResult
                {
                    NetIncome = 0,
                    FederalTax = 0,
                    StateTax = 0,
                    Fica = 0,
                    Contribution401k = 0
                };
            }

            // FICA: Social Security 6.2% (capped at $168,600 wage base) + Medicare 1.45%
            var ssTax = Math.Round(Math.Min(grossIncome, 168600) * 0.062m * 100) / 100;
            var medicareTax = Math.Round(grossIncome * 0.0145m * 100) / 100;
            var fica = Math.Round((ssTax + medicareTax) * 100) / 100;

            // 401k pre-tax contribution (reduces taxable income)
            var contribution401k = Math.Round(grossIncome * contributionRate401k * 100) / 100;

            // Taxable income after standard deduction and 401k pre-tax contribution
            var standardDeduction = StandardDeductions.TryGetValue(filingStatus, out var deduction)
                ? deduction
                : StandardDeductions["Single"];
            var taxableIncome = Math.Max(0, grossIncome - standardDeduction - contribution401k);

            // Federal income tax
            var federalTax = CalculateFederalTax(taxableIncome, filingStatus);

            // State income tax (most states follow federal AGI, subtract 401k)
            var stateRate = StateTaxRates.TryGetValue(stateAbbr, out var rate) ? rate : 0;
            var stateTax = Math.Round((grossIncome - contribution401k) * stateRate * 100) / 100;

            // Net take-home after all deductions
            var netIncome = Math.Round((grossIncome - federalTax - stateTax - fica - contribution401k) * 100) / 100;

            return new NetIncomeResult
            {
                NetIncome = netIncome,
                FederalTax = federalTax,
                StateTax = stateTax,
                Fica = fica,
                Contribution401k = contribution401k
            };
        }
    }
}
