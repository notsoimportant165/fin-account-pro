using System;
using System.Collections.Generic;
using System.IO;

namespace FinAccountPro.Tests
{
    internal static class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void AssertTrue(bool cond, string name)
        {
            if (cond)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.WriteLine("FAIL: " + name);
            }
        }

        private static void AssertEqual(decimal expected, decimal actual, decimal tol, string name)
        {
            if (Math.Abs(expected - actual) <= tol)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.WriteLine(string.Format("FAIL: {0} | Expected: {1}, Actual: {2}", name, expected, actual));
            }
        }

        public static int Main()
        {
            TestForwardPricingWithStackedDiscount();
            TestTaxInclusiveExtraction();
            TestReverseMarginSolvers();
            TestInvalidPricingGuards();
            TestBreakEvenAndSensitivity();
            TestLedgerAndFinancialSummary();
            TestLoanAndDepreciation();
            TestJsonPersistenceAndCsv();
            TestIndianTaxAndBackup();

            Console.WriteLine(string.Format("Tests finished: {0} passed, {1} failed.", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void TestForwardPricingWithStackedDiscount()
        {
            PricingInput pi = new PricingInput
            {
                SolveMode = PricingSolveMode.FromListPrice,
                UnitCost = 50m,
                FreightPerUnit = 5m,
                OtherLandingCost = 5m,
                UnitOverhead = 2m,
                ListPrice = 100m,
                DiscountMode = DiscountMode.Percentage,
                PrimaryDiscountValue = 10m,
                SecondaryCashDiscountPercent = 5m,
                TaxMode = TaxPricingMode.TaxExclusive,
                TaxRatePercent = 10m,
                PaymentFeePercent = 2m,
                PaymentFeeFlat = 0.50m,
                Quantity = 5
            };

            PricingResult r = AccountingEngine.CalculatePricing(pi);
            AssertTrue(r.IsValid, "Forward pricing valid");
            AssertEqual(60m, r.LandedCost, 0.01m, "Landed cost = 60");
            AssertEqual(62m, r.TotalUnitCostWithOverhead, 0.01m, "Total unit cost = 62");
            // 100 - 10% = 90; 90 - 5% = 85.50
            AssertEqual(14.50m, r.TotalDiscountAmount, 0.01m, "Stacked discount = 14.50");
            AssertEqual(14.50m, r.EffectiveDiscountPercent, 0.01m, "Effective disc % = 14.50");
            AssertEqual(85.50m, r.NetSellingPriceExclTax, 0.01m, "Net selling = 85.50");
            AssertEqual(8.55m, r.TaxAmount, 0.01m, "Tax = 8.55");
            AssertEqual(94.05m, r.FinalInvoicePrice, 0.01m, "Final invoice = 94.05");
            // Fee: 94.05 * 2% + 0.50 = 1.881 + 0.50 = 2.381 -> 2.38
            AssertEqual(2.38m, r.PaymentFeeAmount, 0.01m, "Fee = 2.38");
            // Gross profit = 85.50 - 60 = 25.50; Margin = 25.50 / 85.50 = 29.82%
            AssertEqual(25.50m, r.GrossProfit, 0.01m, "Gross profit = 25.50");
            AssertEqual(29.82m, r.GrossMarginPercent, 0.02m, "Gross margin % = 29.82");
            AssertEqual(42.50m, r.MarkupPercent, 0.02m, "Markup % = 42.50");
            // Net profit = 85.50 - 62 - 2.381 = 21.119 -> 21.12
            AssertEqual(21.12m, r.NetProfit, 0.02m, "Net profit = 21.12");
            AssertEqual(105.60m, r.BatchNetProfit, 0.05m, "Batch net profit x5");
        }

        private static void TestTaxInclusiveExtraction()
        {
            PricingInput pi = new PricingInput
            {
                SolveMode = PricingSolveMode.FromListPrice,
                UnitCost = 60m,
                ListPrice = 110m,
                DiscountMode = DiscountMode.FlatAmount,
                PrimaryDiscountValue = 0m,
                TaxMode = TaxPricingMode.TaxInclusive,
                TaxRatePercent = 10m
            };
            PricingResult r = AccountingEngine.CalculatePricing(pi);
            AssertEqual(100m, r.NetSellingPriceExclTax, 0.01m, "Tax inclusive net = 100");
            AssertEqual(10m, r.TaxAmount, 0.01m, "Tax inclusive tax = 10");
            AssertEqual(110m, r.FinalInvoicePrice, 0.01m, "Tax inclusive final = 110");
            AssertEqual(40m, r.GrossProfit, 0.01m, "Gross profit = 40");
            AssertEqual(40m, r.GrossMarginPercent, 0.01m, "Gross margin = 40%");
        }

        private static void TestReverseMarginSolvers()
        {
            // Target Net Margin 30% with 10% discount, 10% tax-exclusive, 2.5% fee + 0.50 flat
            PricingInput pi = new PricingInput
            {
                SolveMode = PricingSolveMode.FromTargetNetMargin,
                UnitCost = 40m,
                UnitOverhead = 5m,
                TargetPercentOrAmount = 30m,
                DiscountMode = DiscountMode.Percentage,
                PrimaryDiscountValue = 10m,
                TaxMode = TaxPricingMode.TaxExclusive,
                TaxRatePercent = 10m,
                PaymentFeePercent = 2.5m,
                PaymentFeeFlat = 0.50m
            };
            PricingResult r = AccountingEngine.CalculatePricing(pi);
            AssertTrue(r.IsValid, "Reverse net margin solver valid");
            AssertEqual(30m, r.NetMarginPercent, 0.05m, "Achieves exact 30% net margin");

            // Verify forward roundtrip with solved ListPrice reproduces same net margin
            pi.SolveMode = PricingSolveMode.FromListPrice;
            pi.ListPrice = r.ListPrice;
            PricingResult fwd = AccountingEngine.CalculatePricing(pi);
            AssertEqual(30m, fwd.NetMarginPercent, 0.15m, "Forward roundtrip matches 30% net margin");

            // Target Gross Margin 50% on cost 50 -> Net Sell 100
            PricingInput gm = new PricingInput
            {
                SolveMode = PricingSolveMode.FromTargetGrossMargin,
                UnitCost = 50m,
                TargetPercentOrAmount = 50m,
                DiscountMode = DiscountMode.Percentage,
                PrimaryDiscountValue = 20m,
                TaxMode = TaxPricingMode.TaxExclusive,
                TaxRatePercent = 0m
            };
            PricingResult gmr = AccountingEngine.CalculatePricing(gm);
            AssertEqual(100m, gmr.NetSellingPriceExclTax, 0.01m, "50% gross margin on 50 cost => net sell 100");
            AssertEqual(125m, gmr.ListPrice, 0.01m, "With 20% disc => list price 125");
        }

        private static void TestInvalidPricingGuards()
        {
            PricingInput badMargin = new PricingInput
            {
                SolveMode = PricingSolveMode.FromTargetGrossMargin,
                UnitCost = 50m,
                TargetPercentOrAmount = 100m
            };
            PricingResult r1 = AccountingEngine.CalculatePricing(badMargin);
            AssertTrue(!r1.IsValid, "100% gross margin rejected");

            PricingInput badDisc = new PricingInput
            {
                SolveMode = PricingSolveMode.FromTargetNetMargin,
                UnitCost = 50m,
                TargetPercentOrAmount = 20m,
                DiscountMode = DiscountMode.Percentage,
                PrimaryDiscountValue = 100m
            };
            PricingResult r2 = AccountingEngine.CalculatePricing(badDisc);
            AssertTrue(!r2.IsValid, "100% discount in reverse mode rejected");
        }

        private static void TestBreakEvenAndSensitivity()
        {
            BreakEvenInput be = new BreakEvenInput
            {
                FixedCosts = 3000m,
                VariableCostPerUnit = 20m,
                ListPrice = 50m,
                DiscountPercent = 0m,
                ProjectedUnits = 150m
            };
            BreakEvenResult r = AccountingEngine.CalculateBreakEven(be);
            AssertTrue(r.IsViable, "Break-even viable");
            AssertEqual(100m, r.BreakEvenUnits, 0.01m, "BE units = 100");
            AssertEqual(5000m, r.BreakEvenRevenue, 0.01m, "BE rev = 5000");
            AssertEqual(1500m, r.ProjectedNetProfit, 0.01m, "Proj profit = 1500");
            AssertTrue(r.SensitivityRows.Count == 7, "7 sensitivity rows");

            // At 20% discount: Price=40, Profit/unit=20 vs baseline 30 => need 50% more volume
            AssertEqual(50m, r.SensitivityRows[4].VolumeChangeNeededPercent, 0.01m, "20% discount requires +50% volume");

            // Non-viable guard
            be.ListPrice = 15m;
            BreakEvenResult bad = AccountingEngine.CalculateBreakEven(be);
            AssertTrue(!bad.IsViable, "Non-viable break-even caught");
        }

        private static void TestLedgerAndFinancialSummary()
        {
            AppDataStore store = new AppDataStore();
            LedgerEntry sale = new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.Sale,
                Quantity = 10m,
                UnitCostPrice = 30m,
                UnitListPrice = 60m,
                DiscountPercent = 10m,
                TaxRatePercent = 10m,
                TaxInclusive = false,
                FeeAmount = 14m
            };
            AccountingEngine.ComputeLedgerEntry(sale);
            // Gross=600, Disc=60, Net=540, Tax=54, Total=594, COGS=300, Profit=540-300-14=226
            AssertEqual(540m, sale.NetAmountExclTax, 0.01m, "Sale net = 540");
            AssertEqual(54m, sale.TaxAmount, 0.01m, "Sale tax = 54");
            AssertEqual(226m, sale.ProfitAmount, 0.01m, "Sale profit = 226");

            LedgerEntry exp = new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.Expense,
                Category = "Rent",
                Quantity = 1m,
                UnitCostPrice = 100m,
                TaxRatePercent = 10m,
                TaxInclusive = false
            };
            AccountingEngine.ComputeLedgerEntry(exp);

            store.Ledger.Add(sale);
            store.Ledger.Add(exp);

            FinancialSummary sum = AccountingEngine.Summarize(store, null, null);
            AssertEqual(540m, sum.NetSalesRevenue, 0.01m, "Summary net sales = 540");
            AssertEqual(240m, sum.GrossProfit, 0.01m, "Summary gross profit = 240");
            AssertEqual(126m, sum.NetOperatingProfit, 0.01m, "Summary net profit = 126");
            AssertEqual(44m, sum.NetTaxLiability, 0.01m, "Net tax = 54 - 10 = 44");
        }

        private static void TestLoanAndDepreciation()
        {
            LoanResult lr = AccountingEngine.CalculateLoan(12000m, 0m, 12);
            AssertEqual(1000m, lr.MonthlyEmi, 0.01m, "0% loan EMI = 1000");
            AssertEqual(0m, lr.Schedule[11].RemainingBalance, 0.01m, "Loan ends at 0 balance");

            LoanResult lrInt = AccountingEngine.CalculateLoan(10000m, 12m, 12);
            AssertEqual(888.49m, lrInt.MonthlyEmi, 0.05m, "12% APR 12-mo EMI = 888.49");

            List<DepreciationRow> sl = AccountingEngine.CalculateDepreciation(10000m, 2000m, 4, DepreciationMethod.StraightLine);
            AssertEqual(2000m, sl[0].DepreciationExpense, 0.01m, "SL yr1 dep = 2000");
            AssertEqual(2000m, sl[3].ClosingBookValue, 0.01m, "SL final value = salvage");

            List<DepreciationRow> rb = AccountingEngine.CalculateDepreciation(10000m, 1000m, 5, DepreciationMethod.ReducingBalance);
            AssertEqual(1000m, rb[4].ClosingBookValue, 0.05m, "RB final value = salvage");
        }

        private static void TestJsonPersistenceAndCsv()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "finaccount_test_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppDataStore sample = DataStorage.CreateSampleData();
                DataStorage.Save(tmp, sample);
                AppDataStore loaded = DataStorage.Load(tmp);
                AssertTrue(loaded.Products.Count == sample.Products.Count, "JSON product count preserved");
                AssertTrue(loaded.Ledger.Count == sample.Ledger.Count, "JSON ledger count preserved");
                AssertEqual(sample.Products[0].ListPrice, loaded.Products[0].ListPrice, 0.001m, "JSON decimal precision preserved");
                AssertTrue(DataStorage.EscapeCsv("a,b\"c") == "\"a,b\"\"c\"", "CSV escaping handles quotes and commas");
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        private static void TestIndianTaxAndBackup()
        {
            IndianTaxInput corp = new IndianTaxInput
            {
                EntityType = "sec115baa",
                AnnualTurnover = 5000000m,
                BookProfit = 1000000m
            };
            IndianTaxResult r1 = AccountingEngine.CalculateIndianCompanyTax(corp);
            AssertEqual(251680m, r1.TotalTax, 1m, "Sec 115BAA 10L tax = 2,51,680");

            IndianTaxInput prop = new IndianTaxInput
            {
                EntityType = "prop_new_115bac",
                AnnualTurnover = 3000000m,
                BookProfit = 1200000m
            };
            IndianTaxResult r2 = AccountingEngine.CalculateIndianCompanyTax(prop);
            AssertEqual(0m, r2.TotalTax, 0.01m, "Sec 115BAC <= 12L zero tax with 87A rebate");

            string bkp = Path.Combine(Path.GetTempPath(), "finaccount_bkp_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppDataStore sample = DataStorage.CreateSampleData();
                DataStorage.ExportBackupJson(bkp, sample);
                AppDataStore restored = DataStorage.ImportBackupJson(bkp);
                AssertTrue(restored.Settings.CurrencySymbol == "₹", "Backup/Restore preserves INR symbol");
                AssertTrue(restored.Ledger.Count == sample.Ledger.Count, "Backup/Restore preserves ledger count");
                AssertTrue(restored.Parties != null && restored.Parties.Count == sample.Parties.Count, "Backup/Restore preserves parties");
            }
            finally
            {
                if (File.Exists(bkp)) File.Delete(bkp);
            }

            // Quote exclusion & CreditNote reversal in Summarize
            AppDataStore qStore = new AppDataStore();
            qStore.Settings.CurrencySymbol = "₹";
            LedgerEntry leSale = new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.Sale,
                Quantity = 1m,
                UnitCostPrice = 500m,
                UnitListPrice = 1000m,
                TaxRatePercent = 18m
            };
            AccountingEngine.ComputeLedgerEntry(leSale);
            LedgerEntry leQuote = new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.Quote,
                Quantity = 1m,
                UnitCostPrice = 2000m,
                UnitListPrice = 5000m,
                TaxRatePercent = 18m
            };
            AccountingEngine.ComputeLedgerEntry(leQuote);
            LedgerEntry leCn = new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.CreditNote,
                Quantity = 1m,
                UnitCostPrice = 100m,
                UnitListPrice = 200m,
                TaxRatePercent = 18m
            };
            AccountingEngine.ComputeLedgerEntry(leCn);
            qStore.Ledger.Add(leSale);
            qStore.Ledger.Add(leQuote);
            qStore.Ledger.Add(leCn);
            FinancialSummary qSum = AccountingEngine.Summarize(qStore, null, null);
            AssertEqual(800m, qSum.NetSalesRevenue, 0.01m, "Quote excluded and CreditNote reverses revenue (1000 - 200 = 800)");
            AssertEqual(144m, qSum.OutputTaxCollected, 0.01m, "CreditNote reverses Output GST (180 - 36 = 144)");
        }
    }
}
