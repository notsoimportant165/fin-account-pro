using System;
using System.Collections.Generic;
using System.Globalization;

namespace FinAccountPro
{
    public static class AccountingEngine
    {
        public static decimal Clamp(decimal value, decimal min, decimal max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static decimal Round2(decimal value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        public static PricingResult CalculatePricing(PricingInput input)
        {
            PricingResult res = new PricingResult();
            res.IsValid = true;
            res.ValidationMessage = "OK";
            res.Quantity = input.Quantity < 1 ? 1 : input.Quantity;

            decimal unitCost = Math.Max(0m, input.UnitCost);
            decimal freight = Math.Max(0m, input.FreightPerUnit);
            decimal otherLanding = Math.Max(0m, input.OtherLandingCost);
            decimal overhead = Math.Max(0m, input.UnitOverhead);

            decimal landedCost = unitCost + freight + otherLanding;
            decimal totalCostWithOverhead = landedCost + overhead;

            res.LandedCost = Round2(landedCost);
            res.TotalUnitCostWithOverhead = Round2(totalCostWithOverhead);

            decimal taxRate = Math.Max(0m, input.TaxRatePercent) / 100m;
            decimal taxFactor = 1m + taxRate;
            decimal feeRate = Math.Max(0m, input.PaymentFeePercent) / 100m;
            decimal flatFee = Math.Max(0m, input.PaymentFeeFlat);

            decimal d1 = 0m;
            decimal d2 = 0m;
            if (input.DiscountMode == DiscountMode.Percentage)
            {
                d1 = Clamp(input.PrimaryDiscountValue, 0m, 100m) / 100m;
                d2 = Clamp(input.SecondaryCashDiscountPercent, 0m, 100m) / 100m;
            }
            decimal effectiveDiscFrac = 1m - ((1m - d1) * (1m - d2));

            decimal listPrice = 0m;
            decimal primDiscAmt = 0m;
            decimal secDiscAmt = 0m;
            decimal totalDisc = 0m;
            decimal discountedPrice = 0m;

            if (input.SolveMode == PricingSolveMode.FromListPrice)
            {
                listPrice = Math.Max(0m, input.ListPrice);
                if (input.DiscountMode == DiscountMode.Percentage)
                {
                    primDiscAmt = listPrice * d1;
                    decimal afterPrim = listPrice - primDiscAmt;
                    secDiscAmt = afterPrim * d2;
                    totalDisc = primDiscAmt + secDiscAmt;
                    discountedPrice = listPrice - totalDisc;
                }
                else
                {
                    totalDisc = Math.Min(listPrice, Math.Max(0m, input.PrimaryDiscountValue));
                    primDiscAmt = totalDisc;
                    secDiscAmt = 0m;
                    discountedPrice = listPrice - totalDisc;
                }
            }
            else
            {
                // Reverse-solve required Net Selling Price (Excl. Tax)
                decimal targetNetSelling = 0m;

                if (input.SolveMode == PricingSolveMode.FromTargetGrossMargin)
                {
                    decimal g = input.TargetPercentOrAmount / 100m;
                    if (g >= 1m)
                    {
                        res.IsValid = false;
                        res.ValidationMessage = "Target Gross Margin % must be strictly less than 100%.";
                        return res;
                    }
                    if (g < -10m) g = -10m;
                    targetNetSelling = landedCost / (1m - g);
                }
                else if (input.SolveMode == PricingSolveMode.FromTargetNetMargin)
                {
                    decimal m = input.TargetPercentOrAmount / 100m;
                    decimal denom = 1m - m - (feeRate * taxFactor);
                    if (denom <= 0m)
                    {
                        res.IsValid = false;
                        res.ValidationMessage = "Target Net Margin % plus effective payment fees cannot reach or exceed 100%.";
                        return res;
                    }
                    targetNetSelling = (totalCostWithOverhead + flatFee) / denom;
                }
                else if (input.SolveMode == PricingSolveMode.FromTargetMarkup)
                {
                    decimal k = input.TargetPercentOrAmount / 100m;
                    targetNetSelling = landedCost * (1m + k);
                    if (targetNetSelling < 0m) targetNetSelling = 0m;
                }
                else if (input.SolveMode == PricingSolveMode.FromTargetNetProfit)
                {
                    decimal targetProfit = input.TargetPercentOrAmount;
                    decimal denom = 1m - (feeRate * taxFactor);
                    if (denom <= 0m)
                    {
                        res.IsValid = false;
                        res.ValidationMessage = "Effective payment fee rate cannot reach or exceed 100%.";
                        return res;
                    }
                    targetNetSelling = (totalCostWithOverhead + flatFee + targetProfit) / denom;
                    if (targetNetSelling < 0m) targetNetSelling = 0m;
                }

                if (input.TaxMode == TaxPricingMode.TaxExclusive)
                {
                    discountedPrice = targetNetSelling;
                }
                else
                {
                    discountedPrice = targetNetSelling * taxFactor;
                }

                if (input.DiscountMode == DiscountMode.Percentage)
                {
                    if (effectiveDiscFrac >= 1m)
                    {
                        res.IsValid = false;
                        res.ValidationMessage = "Effective discount cannot be 100% when solving for List Price.";
                        return res;
                    }
                    listPrice = discountedPrice / (1m - effectiveDiscFrac);
                    primDiscAmt = listPrice * d1;
                    secDiscAmt = (listPrice - primDiscAmt) * d2;
                    totalDisc = primDiscAmt + secDiscAmt;
                }
                else
                {
                    totalDisc = Math.Max(0m, input.PrimaryDiscountValue);
                    listPrice = discountedPrice + totalDisc;
                    primDiscAmt = totalDisc;
                    secDiscAmt = 0m;
                }
            }

            decimal netSellingExclTax;
            decimal finalInvoicePrice;
            decimal taxAmount;

            if (input.TaxMode == TaxPricingMode.TaxExclusive)
            {
                netSellingExclTax = discountedPrice;
                finalInvoicePrice = discountedPrice * taxFactor;
                taxAmount = finalInvoicePrice - netSellingExclTax;
            }
            else
            {
                finalInvoicePrice = discountedPrice;
                netSellingExclTax = taxFactor > 0m ? (discountedPrice / taxFactor) : discountedPrice;
                taxAmount = finalInvoicePrice - netSellingExclTax;
            }

            decimal paymentFee = finalInvoicePrice > 0m
                ? (finalInvoicePrice * feeRate) + flatFee
                : 0m;

            decimal grossProfit = netSellingExclTax - landedCost;
            decimal grossMarginPct = netSellingExclTax > 0m ? (grossProfit / netSellingExclTax) * 100m : 0m;
            decimal markupPct = landedCost > 0m ? (grossProfit / landedCost) * 100m : 0m;

            decimal netProfit = netSellingExclTax - totalCostWithOverhead - paymentFee;
            decimal netMarginPct = netSellingExclTax > 0m ? (netProfit / netSellingExclTax) * 100m : 0m;
            decimal totalOutlay = totalCostWithOverhead + paymentFee;
            decimal roiPct = totalOutlay > 0m ? (netProfit / totalOutlay) * 100m : 0m;

            decimal effDiscPct = listPrice > 0m ? (totalDisc / listPrice) * 100m : 0m;

            res.ListPrice = Round2(listPrice);
            res.PrimaryDiscountAmount = Round2(primDiscAmt);
            res.SecondaryDiscountAmount = Round2(secDiscAmt);
            res.TotalDiscountAmount = Round2(totalDisc);
            res.EffectiveDiscountPercent = Round2(effDiscPct);

            res.DiscountedPrice = Round2(discountedPrice);
            res.NetSellingPriceExclTax = Round2(netSellingExclTax);
            res.TaxAmount = Round2(taxAmount);
            res.FinalInvoicePrice = Round2(finalInvoicePrice);

            res.PaymentFeeAmount = Round2(paymentFee);
            res.GrossProfit = Round2(grossProfit);
            res.GrossMarginPercent = Round2(grossMarginPct);
            res.MarkupPercent = Round2(markupPct);

            res.NetProfit = Round2(netProfit);
            res.NetMarginPercent = Round2(netMarginPct);
            res.RoiOnCostPercent = Round2(roiPct);

            decimal qty = res.Quantity;
            res.BatchRevenueExclTax = Round2(netSellingExclTax * qty);
            res.BatchCost = Round2(totalCostWithOverhead * qty);
            res.BatchDiscount = Round2(totalDisc * qty);
            res.BatchTax = Round2(taxAmount * qty);
            res.BatchFees = Round2(paymentFee * qty);
            res.BatchInvoiceTotal = Round2(finalInvoicePrice * qty);
            res.BatchNetProfit = Round2(netProfit * qty);

            return res;
        }

        public static BreakEvenResult CalculateBreakEven(BreakEvenInput input)
        {
            BreakEvenResult res = new BreakEvenResult();
            decimal fixedCosts = Math.Max(0m, input.FixedCosts);
            decimal varCost = Math.Max(0m, input.VariableCostPerUnit);
            decimal listPrice = Math.Max(0m, input.ListPrice);
            decimal discFrac = Clamp(input.DiscountPercent, 0m, 100m) / 100m;
            decimal projUnits = Math.Max(0m, input.ProjectedUnits);

            decimal effPrice = listPrice * (1m - discFrac);
            decimal contrib = effPrice - varCost;
            decimal contribRatio = effPrice > 0m ? (contrib / effPrice) * 100m : 0m;

            res.EffectiveSellingPrice = Round2(effPrice);
            res.ContributionMarginPerUnit = Round2(contrib);
            res.ContributionMarginRatioPercent = Round2(contribRatio);

            res.ProjectedRevenue = Round2(effPrice * projUnits);
            res.ProjectedTotalCost = Round2(fixedCosts + (varCost * projUnits));
            res.ProjectedNetProfit = Round2(res.ProjectedRevenue - res.ProjectedTotalCost);

            if (contrib <= 0m)
            {
                res.IsViable = false;
                res.Message = "Not viable: Effective selling price must exceed variable cost per unit.";
                res.BreakEvenUnits = 0m;
                res.BreakEvenRevenue = 0m;
                res.MarginOfSafetyUnits = 0m;
                res.MarginOfSafetyPercent = 0m;
            }
            else
            {
                res.IsViable = true;
                decimal beUnits = fixedCosts / contrib;
                decimal beRev = beUnits * effPrice;
                res.BreakEvenUnits = Round2(beUnits);
                res.BreakEvenRevenue = Round2(beRev);
                res.MarginOfSafetyUnits = Round2(projUnits - beUnits);
                res.MarginOfSafetyPercent = projUnits > 0m ? Round2(((projUnits - beUnits) / projUnits) * 100m) : 0m;
                res.Message = "Viable: Positive contribution margin.";
            }

            // Sensitivity table across 0%..30% discounts
            decimal baseContrib0 = listPrice - varCost;
            decimal[] discountSteps = new decimal[] { 0m, 5m, 10m, 15m, 20m, 25m, 30m };
            for (int i = 0; i < discountSteps.Length; i++)
            {
                decimal dPct = discountSteps[i];
                decimal dPrice = listPrice * (1m - (dPct / 100m));
                decimal dProfit = dPrice - varCost;
                decimal dMargin = dPrice > 0m ? (dProfit / dPrice) * 100m : 0m;
                decimal dBeUnits = dProfit > 0m ? fixedCosts / dProfit : -1m;

                decimal volChangePct = 0m;
                if (dPct == 0m)
                {
                    volChangePct = 0m;
                }
                else if (dProfit <= 0m)
                {
                    volChangePct = -9999m; // Sentinel for impossible
                }
                else if (baseContrib0 > 0m)
                {
                    volChangePct = ((baseContrib0 / dProfit) - 1m) * 100m;
                }

                DiscountImpactRow row = new DiscountImpactRow();
                row.DiscountPercent = dPct;
                row.EffectivePrice = Round2(dPrice);
                row.ProfitPerUnit = Round2(dProfit);
                row.GrossMarginPercent = Round2(dMargin);
                row.BreakEvenUnits = dBeUnits >= 0m ? Round2(dBeUnits) : -1m;
                row.VolumeChangeNeededPercent = volChangePct == -9999m ? -9999m : Round2(volChangePct);
                res.SensitivityRows.Add(row);
            }

            return res;
        }

        public static void ComputeLedgerEntry(LedgerEntry entry)
        {
            decimal qty = Math.Max(0m, entry.Quantity);
            decimal discFrac = Clamp(entry.DiscountPercent, 0m, 100m) / 100m;
            decimal taxRate = Math.Max(0m, entry.TaxRatePercent) / 100m;
            decimal taxFactor = 1m + taxRate;
            decimal fee = Math.Max(0m, entry.FeeAmount);

            if (entry.EntryType == LedgerEntryType.Sale || entry.EntryType == LedgerEntryType.Quote || entry.EntryType == LedgerEntryType.CreditNote)
            {
                decimal gross = qty * Math.Max(0m, entry.UnitListPrice);
                decimal disc = gross * discFrac;
                decimal afterDisc = gross - disc;

                decimal netExclTax;
                decimal total;
                if (entry.TaxInclusive)
                {
                    total = afterDisc;
                    netExclTax = taxFactor > 0m ? total / taxFactor : total;
                }
                else
                {
                    netExclTax = afterDisc;
                    total = netExclTax * taxFactor;
                }

                decimal tax = total - netExclTax;
                decimal cogs = (entry.EntryType == LedgerEntryType.Sale || entry.EntryType == LedgerEntryType.CreditNote)
                    ? qty * Math.Max(0m, entry.UnitCostPrice) : 0m;
                decimal profit = entry.EntryType == LedgerEntryType.Sale
                    ? (netExclTax - cogs - fee)
                    : (entry.EntryType == LedgerEntryType.CreditNote ? -(netExclTax - cogs) : 0m);

                entry.GrossAmount = Round2(gross);
                entry.DiscountAmount = Round2(disc);
                entry.NetAmountExclTax = Round2(netExclTax);
                entry.TaxAmount = Round2(tax);
                entry.TotalAmount = Round2(total);
                entry.CogsAmount = Round2(cogs);
                entry.ProfitAmount = Round2(profit);
            }
            else if (entry.EntryType == LedgerEntryType.Purchase || entry.EntryType == LedgerEntryType.Expense || entry.EntryType == LedgerEntryType.DebitNote)
            {
                decimal gross = qty * Math.Max(0m, entry.UnitCostPrice);
                decimal disc = gross * discFrac;
                decimal afterDisc = gross - disc;

                decimal netExclTax;
                decimal total;
                if (entry.TaxInclusive)
                {
                    total = afterDisc;
                    netExclTax = taxFactor > 0m ? total / taxFactor : total;
                }
                else
                {
                    netExclTax = afterDisc;
                    total = netExclTax * taxFactor;
                }

                decimal tax = total - netExclTax;

                entry.GrossAmount = Round2(gross);
                entry.DiscountAmount = Round2(disc);
                entry.NetAmountExclTax = Round2(netExclTax);
                entry.TaxAmount = Round2(tax);
                entry.TotalAmount = Round2(total);
                entry.CogsAmount = 0m;
                entry.ProfitAmount = entry.EntryType == LedgerEntryType.Expense ? -Round2(netExclTax + fee) : 0m;
            }
            else // OtherIncome
            {
                decimal gross = qty * Math.Max(0m, entry.UnitListPrice);
                decimal disc = gross * discFrac;
                decimal afterDisc = gross - disc;

                decimal netExclTax;
                decimal total;
                if (entry.TaxInclusive)
                {
                    total = afterDisc;
                    netExclTax = taxFactor > 0m ? total / taxFactor : total;
                }
                else
                {
                    netExclTax = afterDisc;
                    total = netExclTax * taxFactor;
                }

                decimal tax = total - netExclTax;

                entry.GrossAmount = Round2(gross);
                entry.DiscountAmount = Round2(disc);
                entry.NetAmountExclTax = Round2(netExclTax);
                entry.TaxAmount = Round2(tax);
                entry.TotalAmount = Round2(total);
                entry.CogsAmount = 0m;
                entry.ProfitAmount = Round2(netExclTax - fee);
            }

            if (entry.EntryType == LedgerEntryType.Quote)
            {
                entry.PaymentStatus = string.IsNullOrEmpty(entry.ConvertedInvoiceId) ? "Open Quote" : "Converted";
                entry.PaidAmount = 0m;
                entry.BalanceDue = 0m;
                return;
            }

            if (!entry.PaidAmount.HasValue)
            {
                entry.PaidAmount = string.Equals(entry.PaymentStatus, "Unpaid", StringComparison.OrdinalIgnoreCase) ? 0m : entry.TotalAmount;
            }
            decimal paidVal = Clamp(Round2(entry.PaidAmount.Value), 0m, entry.TotalAmount);
            entry.PaidAmount = paidVal;
            entry.BalanceDue = Round2(entry.TotalAmount - paidVal);
            if (entry.BalanceDue <= 0.01m)
            {
                entry.PaymentStatus = "Paid";
                entry.BalanceDue = 0m;
                entry.PaidAmount = entry.TotalAmount;
            }
            else if (paidVal > 0m)
            {
                entry.PaymentStatus = "Partial";
            }
            else
            {
                entry.PaymentStatus = "Unpaid";
            }
        }

        public static FinancialSummary Summarize(AppDataStore store, DateTime? startDate, DateTime? endDate)
        {
            FinancialSummary s = new FinancialSummary();

            if (store.Products != null)
            {
                for (int i = 0; i < store.Products.Count; i++)
                {
                    ProductItem p = store.Products[i];
                    if (p.StockQty > 0)
                    {
                        s.InventoryCostValuation += p.StockQty * p.TotalCostPrice;
                        decimal effSell = p.ListPrice * (1m - (Clamp(p.DefaultDiscountPercent, 0m, 100m) / 100m));
                        s.InventoryRetailValuation += p.StockQty * effSell;
                    }
                    if (p.StockQty <= p.ReorderLevel)
                    {
                        s.LowStockCount++;
                    }
                }
            }

            if (store.Ledger != null)
            {
                for (int i = 0; i < store.Ledger.Count; i++)
                {
                    LedgerEntry e = store.Ledger[i];
                    if (startDate.HasValue && e.Date.Date < startDate.Value.Date) continue;
                    if (endDate.HasValue && e.Date.Date > endDate.Value.Date) continue;

                    string monthKey = e.Date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                    if (!s.MonthlySeries.ContainsKey(monthKey))
                    {
                        s.MonthlySeries[monthKey] = new decimal[3]; // 0: Rev, 1: Cost+Exp, 2: NetProfit
                    }

                    bool isInter = string.Equals(e.GstSupplyType, "inter", StringComparison.OrdinalIgnoreCase);
                    decimal paid = e.PaidAmount.HasValue ? e.PaidAmount.Value : e.TotalAmount;
                    decimal bal = Math.Max(0m, Round2(e.TotalAmount - paid));

                    if (e.EntryType == LedgerEntryType.Quote) continue;

                    if (e.EntryType == LedgerEntryType.Sale)
                    {
                        s.SaleCount++;
                        s.GrossSalesAtList += e.GrossAmount;
                        s.TotalDiscountsGiven += e.DiscountAmount;
                        s.NetSalesRevenue += e.NetAmountExclTax;
                        s.TotalCogs += e.CogsAmount;
                        s.TotalPaymentFees += e.FeeAmount;
                        s.OutputTaxCollected += e.TaxAmount;
                        s.TotalReceivables += bal;
                        if (isInter) s.OutputIgst += e.TaxAmount;
                        else { s.OutputCgst += e.TaxAmount / 2m; s.OutputSgst += e.TaxAmount / 2m; }
                        s.TotalCashInflow += paid - e.FeeAmount;

                        s.MonthlySeries[monthKey][0] += e.NetAmountExclTax;
                        s.MonthlySeries[monthKey][1] += e.CogsAmount + e.FeeAmount;
                        s.MonthlySeries[monthKey][2] += e.ProfitAmount;
                    }
                    else if (e.EntryType == LedgerEntryType.CreditNote)
                    {
                        s.NetSalesRevenue -= e.NetAmountExclTax;
                        s.TotalCogs -= e.CogsAmount;
                        s.OutputTaxCollected -= e.TaxAmount;
                        s.TotalReceivables = Math.Max(0m, s.TotalReceivables - bal);
                        if (isInter) s.OutputIgst -= e.TaxAmount;
                        else { s.OutputCgst -= e.TaxAmount / 2m; s.OutputSgst -= e.TaxAmount / 2m; }
                        s.TotalCashOutflow += paid;

                        s.MonthlySeries[monthKey][0] -= e.NetAmountExclTax;
                        s.MonthlySeries[monthKey][1] -= e.CogsAmount;
                        s.MonthlySeries[monthKey][2] += e.ProfitAmount;
                    }
                    else if (e.EntryType == LedgerEntryType.DebitNote)
                    {
                        s.TotalPurchases -= e.NetAmountExclTax;
                        s.InputTaxPaid -= e.TaxAmount;
                        s.TotalPayables = Math.Max(0m, s.TotalPayables - bal);
                        if (isInter) s.InputIgst -= e.TaxAmount;
                        else { s.InputCgst -= e.TaxAmount / 2m; s.InputSgst -= e.TaxAmount / 2m; }
                        s.TotalCashInflow += paid;
                    }
                    else if (e.EntryType == LedgerEntryType.OtherIncome)
                    {
                        s.OtherIncome += e.NetAmountExclTax;
                        s.TotalPaymentFees += e.FeeAmount;
                        s.OutputTaxCollected += e.TaxAmount;
                        s.TotalReceivables += bal;
                        if (isInter) s.OutputIgst += e.TaxAmount;
                        else { s.OutputCgst += e.TaxAmount / 2m; s.OutputSgst += e.TaxAmount / 2m; }
                        s.TotalCashInflow += paid - e.FeeAmount;

                        s.MonthlySeries[monthKey][0] += e.NetAmountExclTax;
                        s.MonthlySeries[monthKey][1] += e.FeeAmount;
                        s.MonthlySeries[monthKey][2] += e.ProfitAmount;
                    }
                    else if (e.EntryType == LedgerEntryType.Purchase)
                    {
                        s.PurchaseCount++;
                        s.TotalPurchases += e.NetAmountExclTax;
                        s.InputTaxPaid += e.TaxAmount;
                        if (e.IsRcm) s.RcmTaxPayable += e.TaxAmount;
                        s.TotalPayables += bal;
                        if (isInter) s.InputIgst += e.TaxAmount;
                        else { s.InputCgst += e.TaxAmount / 2m; s.InputSgst += e.TaxAmount / 2m; }
                        s.TotalCashOutflow += paid + e.FeeAmount;
                    }
                    else if (e.EntryType == LedgerEntryType.Expense)
                    {
                        s.ExpenseCount++;
                        decimal expCost = e.NetAmountExclTax + e.FeeAmount;
                        s.TotalOperatingExpenses += expCost;
                        s.InputTaxPaid += e.TaxAmount;
                        if (e.IsRcm) s.RcmTaxPayable += e.TaxAmount;
                        s.TotalPayables += bal;
                        if (isInter) s.InputIgst += e.TaxAmount;
                        else { s.InputCgst += e.TaxAmount / 2m; s.InputSgst += e.TaxAmount / 2m; }
                        s.TotalCashOutflow += paid + e.FeeAmount;

                        string cat = string.IsNullOrWhiteSpace(e.Category) ? "General" : e.Category.Trim();
                        if (!s.ExpensesByCategory.ContainsKey(cat))
                        {
                            s.ExpensesByCategory[cat] = 0m;
                        }
                        s.ExpensesByCategory[cat] += expCost;

                        s.MonthlySeries[monthKey][1] += expCost;
                        s.MonthlySeries[monthKey][2] -= expCost;
                    }
                }
            }

            s.TotalRevenue = Round2(s.NetSalesRevenue + s.OtherIncome);
            s.GrossProfit = Round2(s.NetSalesRevenue - s.TotalCogs);
            s.GrossMarginPercent = s.NetSalesRevenue > 0m ? Round2((s.GrossProfit / s.NetSalesRevenue) * 100m) : 0m;

            s.NetOperatingProfit = Round2(s.GrossProfit + s.OtherIncome - s.TotalPaymentFees - s.TotalOperatingExpenses);
            s.NetProfitMarginPercent = s.TotalRevenue > 0m ? Round2((s.NetOperatingProfit / s.TotalRevenue) * 100m) : 0m;

            s.NetTaxLiability = Round2(s.OutputTaxCollected + s.RcmTaxPayable - s.InputTaxPaid);
            s.NetCashFlow = Round2(s.TotalCashInflow - s.TotalCashOutflow);

            s.GrossSalesAtList = Round2(s.GrossSalesAtList);
            s.TotalDiscountsGiven = Round2(s.TotalDiscountsGiven);
            s.NetSalesRevenue = Round2(s.NetSalesRevenue);
            s.OtherIncome = Round2(s.OtherIncome);
            s.TotalCogs = Round2(s.TotalCogs);
            s.TotalPaymentFees = Round2(s.TotalPaymentFees);
            s.TotalOperatingExpenses = Round2(s.TotalOperatingExpenses);
            s.OutputTaxCollected = Round2(s.OutputTaxCollected);
            s.InputTaxPaid = Round2(s.InputTaxPaid);
            s.RcmTaxPayable = Round2(s.RcmTaxPayable);
            s.OutputCgst = Round2(s.OutputCgst);
            s.OutputSgst = Round2(s.OutputSgst);
            s.OutputIgst = Round2(s.OutputIgst);
            s.InputCgst = Round2(s.InputCgst);
            s.InputSgst = Round2(s.InputSgst);
            s.InputIgst = Round2(s.InputIgst);
            s.TotalReceivables = Round2(s.TotalReceivables);
            s.TotalPayables = Round2(s.TotalPayables);
            s.TotalPurchases = Round2(s.TotalPurchases);
            s.TotalCashInflow = Round2(s.TotalCashInflow);
            s.TotalCashOutflow = Round2(s.TotalCashOutflow);
            s.InventoryCostValuation = Round2(s.InventoryCostValuation);
            s.InventoryRetailValuation = Round2(s.InventoryRetailValuation);

            return s;
        }

        private static decimal ComputeSlabTax(decimal income, decimal[] limits, decimal[] rates)
        {
            decimal tax = 0m;
            decimal prev = 0m;
            for (int i = 0; i < limits.Length; i++)
            {
                if (income <= prev) break;
                decimal slice = Math.Min(income, limits[i]) - prev;
                tax += slice * rates[i];
                prev = limits[i];
            }
            return tax;
        }

        public static IndianTaxResult CalculateIndianCompanyTax(IndianTaxInput inp)
        {
            IndianTaxResult res = new IndianTaxResult();
            string entity = string.IsNullOrEmpty(inp.EntityType) ? "sec115baa" : inp.EntityType;
            decimal turnover = Math.Max(0m, inp.AnnualTurnover);
            decimal digitalPct = Clamp(inp.DigitalReceiptsPercent, 0m, 100m);
            decimal bookProfit = inp.BookProfit;
            decimal depShield = Math.Max(0m, inp.DepreciationShield);
            decimal sec80JJAA = Math.Max(0m, inp.Sec80JJAA);

            bool presEligible = false;
            decimal presProfit = bookProfit;
            string presNote = "Presumptive Sec 44AD/44ADA applies to Proprietorships & Firms (not Companies).";

            if (entity == "prop_new_115bac" || entity == "prop_old" || entity == "llp_firm")
            {
                if (inp.PresumptiveScheme == "44ada")
                {
                    decimal limit = digitalPct >= 95m ? 7500000m : 5000000m;
                    presEligible = (entity != "llp_firm") && turnover <= limit;
                    presProfit = Round2(turnover * 0.50m);
                    presNote = presEligible ? "Sec 44ADA: 50% of gross professional receipts" : "Not eligible u/s 44ADA.";
                }
                else
                {
                    decimal limit = digitalPct >= 95m ? 30000000m : 20000000m;
                    presEligible = (entity != "llp_firm") && turnover <= limit;
                    decimal digRev = turnover * (digitalPct / 100m);
                    decimal cashRev = turnover - digRev;
                    presProfit = Round2(digRev * 0.06m + cashRev * 0.08m);
                    presNote = presEligible ? "Sec 44AD: 6% digital + 8% cash presumptive profit" : "Turnover exceeds Sec 44AD limit or LLP selected.";
                }
            }

            decimal baseInc = (inp.UsePresumptive && presEligible) ? presProfit : Math.Max(0m, bookProfit - depShield);
            decimal deductions = 0m;
            if (entity == "prop_old")
            {
                deductions += Math.Min(150000m, Math.Max(0m, inp.Sec80C))
                    + Math.Min(100000m, Math.Max(0m, inp.Sec80D))
                    + Math.Min(50000m, Math.Max(0m, inp.Sec80CCD1B))
                    + Math.Min(200000m, Math.Max(0m, inp.Sec24B));
            }
            if (entity == "sec115baa" || entity == "sec115bab" || entity == "domestic_25" || entity == "domestic_30" || entity == "llp_firm")
            {
                deductions += sec80JJAA;
            }
            if (inp.IsStartup80IAC && (entity == "domestic_25" || entity == "domestic_30" || entity == "llp_firm"))
            {
                deductions = baseInc;
            }

            decimal taxable = Math.Max(0m, Round2(baseInc - deductions));
            decimal baseTax = 0m;
            decimal surcharge = 0m;
            decimal rebate = 0m;
            string title = "";

            if (entity == "sec115baa")
            {
                title = "Domestic Co. - Sec 115BAA (22% + 10% Sur + 4% Cess)";
                baseTax = taxable * 0.22m;
                surcharge = baseTax * 0.10m;
            }
            else if (entity == "sec115bab")
            {
                title = "New Mfg Co. - Sec 115BAB (15% + 10% Sur + 4% Cess)";
                baseTax = taxable * 0.15m;
                surcharge = baseTax * 0.10m;
            }
            else if (entity == "domestic_25")
            {
                title = "Domestic Co. <= ₹400 Cr (25% + Surcharge + 4% Cess)";
                baseTax = taxable * 0.25m;
                decimal sr = taxable > 100000000m ? 0.12m : (taxable > 10000000m ? 0.07m : 0m);
                surcharge = baseTax * sr;
            }
            else if (entity == "domestic_30")
            {
                title = "Domestic Co. Standard (30% + Surcharge + 4% Cess)";
                baseTax = taxable * 0.30m;
                decimal sr = taxable > 100000000m ? 0.12m : (taxable > 10000000m ? 0.07m : 0m);
                surcharge = baseTax * sr;
            }
            else if (entity == "llp_firm")
            {
                title = "Partnership Firm / LLP (30% + Surcharge > ₹1 Cr + 4% Cess)";
                baseTax = taxable * 0.30m;
                surcharge = taxable > 10000000m ? baseTax * 0.12m : 0m;
            }
            else if (entity == "prop_new_115bac")
            {
                title = "Proprietor - New Regime Sec 115BAC (0 tax <= ₹12L)";
                baseTax = ComputeSlabTax(taxable,
                    new decimal[] { 400000m, 800000m, 1200000m, 1600000m, 2000000m, 2400000m, decimal.MaxValue },
                    new decimal[] { 0m, 0.05m, 0.10m, 0.15m, 0.20m, 0.25m, 0.30m });
                if (taxable <= 1200000m) rebate = Math.Min(baseTax, 60000m);
                decimal afterRebate = Math.Max(0m, baseTax - rebate);
                decimal sr = taxable > 20000000m ? 0.25m : (taxable > 10000000m ? 0.15m : (taxable > 5000000m ? 0.10m : 0m));
                surcharge = afterRebate * sr;
            }
            else
            {
                title = "Proprietor - Old Regime (80C / 80D / 24b)";
                baseTax = ComputeSlabTax(taxable,
                    new decimal[] { 250000m, 500000m, 1000000m, decimal.MaxValue },
                    new decimal[] { 0m, 0.05m, 0.20m, 0.30m });
                if (taxable <= 500000m) rebate = Math.Min(baseTax, 12500m);
                decimal afterRebate = Math.Max(0m, baseTax - rebate);
                decimal sr = taxable > 50000000m ? 0.37m : (taxable > 20000000m ? 0.25m : (taxable > 10000000m ? 0.15m : (taxable > 5000000m ? 0.10m : 0m)));
                surcharge = afterRebate * sr;
            }

            decimal taxBeforeCess = Math.Max(0m, baseTax - rebate + surcharge);
            decimal cess = taxBeforeCess * 0.04m;
            decimal totalTax = Round2(taxBeforeCess + cess);

            decimal rawTax = totalTax + Round2((deductions + depShield) * 0.208m);
            if (entity == "sec115baa") rawTax = Math.Max(0m, bookProfit) * 0.25168m;
            else if (entity == "sec115bab") rawTax = Math.Max(0m, bookProfit) * 0.1716m;
            else if (entity == "domestic_25") rawTax = Math.Max(0m, bookProfit) * 0.26m;
            else if (entity == "domestic_30" || entity == "llp_firm") rawTax = Math.Max(0m, bookProfit) * 0.312m;

            res.RegimeTitle = title;
            res.BaseIncome = Round2(baseInc);
            res.DeductionsApplied = Round2(deductions);
            res.TaxableIncome = taxable;
            res.BaseTax = Round2(baseTax);
            res.Rebate87A = Round2(rebate);
            res.Surcharge = Round2(surcharge);
            res.Cess = Round2(cess);
            res.TotalTax = totalTax;
            res.EffectiveRatePercent = baseInc > 0m ? Round2((totalTax / baseInc) * 100m) : 0m;
            res.EstimatedTaxSaved = Math.Max(0m, Round2(rawTax - totalTax));
            res.PresumptiveEligible = presEligible;
            res.PresumptiveProfit = presProfit;
            res.PresumptiveNote = presNote;
            return res;
        }

        public static void SplitTax(decimal amount, decimal taxRatePercent, bool isInclusive, out decimal netAmount, out decimal taxAmount, out decimal grossAmount)
        {
            decimal amt = Math.Max(0m, amount);
            decimal rate = Math.Max(0m, taxRatePercent) / 100m;
            if (isInclusive)
            {
                grossAmount = Round2(amt);
                decimal netRaw = (1m + rate) > 0m ? amt / (1m + rate) : amt;
                netAmount = Round2(netRaw);
                taxAmount = Round2(grossAmount - netAmount);
            }
            else
            {
                netAmount = Round2(amt);
                taxAmount = Round2(amt * rate);
                grossAmount = Round2(netAmount + taxAmount);
            }
        }

        public static LoanResult CalculateLoan(decimal principal, decimal annualRatePercent, int months)
        {
            LoanResult res = new LoanResult();
            res.Principal = Math.Max(0m, principal);
            res.AnnualRatePercent = Math.Max(0m, annualRatePercent);
            res.Months = months < 1 ? 1 : months;

            if (res.Principal <= 0m)
            {
                return res;
            }

            double P = (double)res.Principal;
            double r = ((double)res.AnnualRatePercent / 100.0) / 12.0;
            int n = res.Months;

            decimal emi;
            if (r <= 0.0)
            {
                emi = Round2(res.Principal / n);
            }
            else
            {
                double factor = Math.Pow(1.0 + r, n);
                double rawEmi = P * r * factor / (factor - 1.0);
                emi = Round2((decimal)rawEmi);
            }

            res.MonthlyEmi = emi;
            decimal balance = res.Principal;
            decimal totalInterest = 0m;
            decimal totalPaid = 0m;
            decimal monthlyRate = res.AnnualRatePercent / 100m / 12m;

            for (int m = 1; m <= n; m++)
            {
                decimal interest = Round2(balance * monthlyRate);
                decimal principalPaid;
                decimal actualEmi = emi;

                if (m == n)
                {
                    principalPaid = balance;
                    actualEmi = principalPaid + interest;
                }
                else
                {
                    principalPaid = emi - interest;
                    if (principalPaid > balance)
                    {
                        principalPaid = balance;
                        actualEmi = principalPaid + interest;
                    }
                }

                balance -= principalPaid;
                if (balance < 0m) balance = 0m;

                totalInterest += interest;
                totalPaid += actualEmi;

                LoanScheduleRow row = new LoanScheduleRow();
                row.Month = m;
                row.Emi = Round2(actualEmi);
                row.PrincipalPaid = Round2(principalPaid);
                row.InterestPaid = Round2(interest);
                row.RemainingBalance = Round2(balance);
                res.Schedule.Add(row);
            }

            res.TotalInterest = Round2(totalInterest);
            res.TotalPayment = Round2(totalPaid);
            return res;
        }

        public static List<DepreciationRow> CalculateDepreciation(decimal assetCost, decimal salvageValue, int usefulLifeYears, DepreciationMethod method)
        {
            List<DepreciationRow> rows = new List<DepreciationRow>();
            decimal cost = Math.Max(0m, assetCost);
            decimal salvage = Clamp(salvageValue, 0m, cost);
            int years = usefulLifeYears < 1 ? 1 : (usefulLifeYears > 50 ? 50 : usefulLifeYears);

            decimal bookValue = cost;
            decimal accum = 0m;

            if (method == DepreciationMethod.StraightLine)
            {
                decimal annualDep = (cost - salvage) / years;
                for (int y = 1; y <= years; y++)
                {
                    decimal dep = y == years ? (bookValue - salvage) : Round2(annualDep);
                    if (dep < 0m) dep = 0m;
                    decimal opening = bookValue;
                    bookValue -= dep;
                    accum += dep;

                    DepreciationRow r = new DepreciationRow();
                    r.Year = y;
                    r.OpeningValue = Round2(opening);
                    r.DepreciationExpense = Round2(dep);
                    r.AccumulatedDepreciation = Round2(accum);
                    r.ClosingBookValue = Round2(bookValue);
                    rows.Add(r);
                }
            }
            else // Reducing Balance (Double Declining capped at salvage)
            {
                double rate = 1.0 / years;
                if (salvage > 0m && cost > 0m)
                {
                    rate = 1.0 - Math.Pow((double)(salvage / cost), 1.0 / years);
                }
                else
                {
                    rate = Math.Min(0.6, 2.0 / years); // Double declining if salvage is 0
                }
                decimal decRate = (decimal)rate;

                for (int y = 1; y <= years; y++)
                {
                    decimal opening = bookValue;
                    decimal dep = y == years ? (bookValue - salvage) : Round2(opening * decRate);
                    if (bookValue - dep < salvage)
                    {
                        dep = bookValue - salvage;
                    }
                    if (dep < 0m) dep = 0m;
                    bookValue -= dep;
                    accum += dep;

                    DepreciationRow r = new DepreciationRow();
                    r.Year = y;
                    r.OpeningValue = Round2(opening);
                    r.DepreciationExpense = Round2(dep);
                    r.AccumulatedDepreciation = Round2(accum);
                    r.ClosingBookValue = Round2(bookValue);
                    rows.Add(r);
                }
            }

            return rows;
        }
    }
}
