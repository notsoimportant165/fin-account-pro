using System;
using System.Collections.Generic;

namespace FinAccountPro
{
    public enum PricingSolveMode
    {
        FromListPrice = 0,
        FromTargetGrossMargin = 1,
        FromTargetNetMargin = 2,
        FromTargetMarkup = 3,
        FromTargetNetProfit = 4
    }

    public enum DiscountMode
    {
        Percentage = 0,
        FlatAmount = 1
    }

    public enum TaxPricingMode
    {
        TaxExclusive = 0,
        TaxInclusive = 1
    }

    public enum LedgerEntryType
    {
        Sale = 0,
        Purchase = 1,
        Expense = 2,
        OtherIncome = 3,
        Quote = 4,
        CreditNote = 5,
        DebitNote = 6
    }

    public enum DepreciationMethod
    {
        StraightLine = 0,
        ReducingBalance = 1
    }

    public class PricingInput
    {
        public PricingSolveMode SolveMode { get; set; }
        public decimal UnitCost { get; set; }
        public decimal FreightPerUnit { get; set; }
        public decimal OtherLandingCost { get; set; }
        public decimal UnitOverhead { get; set; }

        public decimal ListPrice { get; set; }
        public decimal TargetPercentOrAmount { get; set; }

        public DiscountMode DiscountMode { get; set; }
        public decimal PrimaryDiscountValue { get; set; }
        public decimal SecondaryCashDiscountPercent { get; set; }

        public TaxPricingMode TaxMode { get; set; }
        public decimal TaxRatePercent { get; set; }
        public string TaxLabel { get; set; }

        public decimal PaymentFeePercent { get; set; }
        public decimal PaymentFeeFlat { get; set; }
        public int Quantity { get; set; }

        public PricingInput()
        {
            SolveMode = PricingSolveMode.FromListPrice;
            DiscountMode = DiscountMode.Percentage;
            TaxMode = TaxPricingMode.TaxExclusive;
            TaxLabel = "GST/VAT";
            Quantity = 1;
        }
    }

    public class PricingResult
    {
        public bool IsValid { get; set; }
        public string ValidationMessage { get; set; }

        public decimal LandedCost { get; set; }
        public decimal TotalUnitCostWithOverhead { get; set; }
        public decimal ListPrice { get; set; }

        public decimal PrimaryDiscountAmount { get; set; }
        public decimal SecondaryDiscountAmount { get; set; }
        public decimal TotalDiscountAmount { get; set; }
        public decimal EffectiveDiscountPercent { get; set; }

        public decimal DiscountedPrice { get; set; }
        public decimal NetSellingPriceExclTax { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal FinalInvoicePrice { get; set; }

        public decimal PaymentFeeAmount { get; set; }
        public decimal GrossProfit { get; set; }
        public decimal GrossMarginPercent { get; set; }
        public decimal MarkupPercent { get; set; }

        public decimal NetProfit { get; set; }
        public decimal NetMarginPercent { get; set; }
        public decimal RoiOnCostPercent { get; set; }

        // Batch / Quantity totals
        public int Quantity { get; set; }
        public decimal BatchRevenueExclTax { get; set; }
        public decimal BatchCost { get; set; }
        public decimal BatchDiscount { get; set; }
        public decimal BatchTax { get; set; }
        public decimal BatchFees { get; set; }
        public decimal BatchInvoiceTotal { get; set; }
        public decimal BatchNetProfit { get; set; }
    }

    public class BreakEvenInput
    {
        public decimal FixedCosts { get; set; }
        public decimal VariableCostPerUnit { get; set; }
        public decimal ListPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal ProjectedUnits { get; set; }
    }

    public class BreakEvenResult
    {
        public bool IsViable { get; set; }
        public string Message { get; set; }
        public decimal EffectiveSellingPrice { get; set; }
        public decimal ContributionMarginPerUnit { get; set; }
        public decimal ContributionMarginRatioPercent { get; set; }
        public decimal BreakEvenUnits { get; set; }
        public decimal BreakEvenRevenue { get; set; }
        public decimal ProjectedRevenue { get; set; }
        public decimal ProjectedTotalCost { get; set; }
        public decimal ProjectedNetProfit { get; set; }
        public decimal MarginOfSafetyUnits { get; set; }
        public decimal MarginOfSafetyPercent { get; set; }
        public List<DiscountImpactRow> SensitivityRows { get; set; }

        public BreakEvenResult()
        {
            SensitivityRows = new List<DiscountImpactRow>();
        }
    }

    public class DiscountImpactRow
    {
        public decimal DiscountPercent { get; set; }
        public decimal EffectivePrice { get; set; }
        public decimal ProfitPerUnit { get; set; }
        public decimal GrossMarginPercent { get; set; }
        public decimal BreakEvenUnits { get; set; }
        public decimal VolumeChangeNeededPercent { get; set; }
    }

    public class ProductItem
    {
        public string Id { get; set; }
        public string Sku { get; set; }
        public string HsnSac { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public decimal UnitCost { get; set; }
        public decimal LandingCost { get; set; }
        public decimal ListPrice { get; set; }
        public decimal DefaultDiscountPercent { get; set; }
        public decimal TaxRatePercent { get; set; }
        public decimal FeePercent { get; set; }
        public int StockQty { get; set; }
        public int ReorderLevel { get; set; }
        public string Notes { get; set; }

        public ProductItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Sku = "";
            HsnSac = "";
            Name = "";
            Category = "General";
            Notes = "";
        }

        public decimal TotalCostPrice
        {
            get { return UnitCost + LandingCost; }
        }
    }

    public class LedgerEntry
    {
        public string Id { get; set; }
        public DateTime Date { get; set; }
        public LedgerEntryType EntryType { get; set; }
        public string ReferenceNo { get; set; }
        public string PartyName { get; set; }
        public string CustomerGstin { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public string ProductSku { get; set; }
        public string HsnSac { get; set; }
        public string GstSupplyType { get; set; }

        public decimal Quantity { get; set; }
        public decimal UnitCostPrice { get; set; }
        public decimal UnitListPrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxRatePercent { get; set; }
        public bool TaxInclusive { get; set; }
        public decimal FeeAmount { get; set; }

        public string PaymentStatus { get; set; }
        public decimal? PaidAmount { get; set; }
        public decimal BalanceDue { get; set; }
        public string PaymentMode { get; set; }
        public bool IsRcm { get; set; }
        public bool IsMsmeVendor { get; set; }
        public int MsmeMaxDays { get; set; }
        public string ConvertedInvoiceId { get; set; }

        // Computed & stored snapshot values
        public decimal GrossAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal NetAmountExclTax { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal CogsAmount { get; set; }
        public decimal ProfitAmount { get; set; }

        public LedgerEntry()
        {
            Id = Guid.NewGuid().ToString("N");
            Date = DateTime.Today;
            ReferenceNo = "";
            PartyName = "";
            CustomerGstin = "";
            Category = "Sales";
            Description = "";
            ProductSku = "";
            HsnSac = "";
            GstSupplyType = "intra";
            PaymentStatus = "Paid";
            PaymentMode = "UPI";
            MsmeMaxDays = 45;
            Quantity = 1;
        }
    }

    public class FinancialSummary
    {
        public int SaleCount { get; set; }
        public int PurchaseCount { get; set; }
        public int ExpenseCount { get; set; }

        public decimal GrossSalesAtList { get; set; }
        public decimal TotalDiscountsGiven { get; set; }
        public decimal NetSalesRevenue { get; set; }
        public decimal OtherIncome { get; set; }
        public decimal TotalRevenue { get; set; }

        public decimal TotalCogs { get; set; }
        public decimal GrossProfit { get; set; }
        public decimal GrossMarginPercent { get; set; }

        public decimal TotalPaymentFees { get; set; }
        public decimal TotalOperatingExpenses { get; set; }
        public decimal NetOperatingProfit { get; set; }
        public decimal NetProfitMarginPercent { get; set; }

        public decimal OutputTaxCollected { get; set; }
        public decimal InputTaxPaid { get; set; }
        public decimal RcmTaxPayable { get; set; }
        public decimal NetTaxLiability { get; set; }

        public decimal OutputCgst { get; set; }
        public decimal OutputSgst { get; set; }
        public decimal OutputIgst { get; set; }
        public decimal InputCgst { get; set; }
        public decimal InputSgst { get; set; }
        public decimal InputIgst { get; set; }

        public decimal TotalReceivables { get; set; }
        public decimal TotalPayables { get; set; }

        public decimal TotalPurchases { get; set; }
        public decimal TotalCashInflow { get; set; }
        public decimal TotalCashOutflow { get; set; }
        public decimal NetCashFlow { get; set; }

        public decimal InventoryCostValuation { get; set; }
        public decimal InventoryRetailValuation { get; set; }
        public int LowStockCount { get; set; }

        public Dictionary<string, decimal> ExpensesByCategory { get; set; }
        public Dictionary<string, decimal[]> MonthlySeries { get; set; } // [0]=Revenue, [1]=Cost+Exp, [2]=NetProfit

        public FinancialSummary()
        {
            ExpensesByCategory = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            MonthlySeries = new Dictionary<string, decimal[]>();
        }
    }

    public class IndianTaxInput
    {
        public string EntityType { get; set; }
        public decimal AnnualTurnover { get; set; }
        public decimal BookProfit { get; set; }
        public decimal DigitalReceiptsPercent { get; set; }
        public decimal DepreciationShield { get; set; }
        public decimal Sec80JJAA { get; set; }
        public bool UsePresumptive { get; set; }
        public string PresumptiveScheme { get; set; }
        public bool IsStartup80IAC { get; set; }
        public decimal Sec80C { get; set; }
        public decimal Sec80D { get; set; }
        public decimal Sec80CCD1B { get; set; }
        public decimal Sec24B { get; set; }

        public IndianTaxInput()
        {
            EntityType = "sec115baa";
            DigitalReceiptsPercent = 95m;
            PresumptiveScheme = "44ad";
        }
    }

    public class IndianTaxResult
    {
        public string RegimeTitle { get; set; }
        public decimal BaseIncome { get; set; }
        public decimal DeductionsApplied { get; set; }
        public decimal TaxableIncome { get; set; }
        public decimal BaseTax { get; set; }
        public decimal Rebate87A { get; set; }
        public decimal Surcharge { get; set; }
        public decimal Cess { get; set; }
        public decimal TotalTax { get; set; }
        public decimal EffectiveRatePercent { get; set; }
        public decimal EstimatedTaxSaved { get; set; }
        public bool PresumptiveEligible { get; set; }
        public decimal PresumptiveProfit { get; set; }
        public string PresumptiveNote { get; set; }
    }

    public class LoanResult
    {
        public decimal Principal { get; set; }
        public decimal AnnualRatePercent { get; set; }
        public int Months { get; set; }
        public decimal MonthlyEmi { get; set; }
        public decimal TotalPayment { get; set; }
        public decimal TotalInterest { get; set; }
        public List<LoanScheduleRow> Schedule { get; set; }

        public LoanResult()
        {
            Schedule = new List<LoanScheduleRow>();
        }
    }

    public class LoanScheduleRow
    {
        public int Month { get; set; }
        public decimal Emi { get; set; }
        public decimal PrincipalPaid { get; set; }
        public decimal InterestPaid { get; set; }
        public decimal RemainingBalance { get; set; }
    }

    public class DepreciationRow
    {
        public int Year { get; set; }
        public decimal OpeningValue { get; set; }
        public decimal DepreciationExpense { get; set; }
        public decimal AccumulatedDepreciation { get; set; }
        public decimal ClosingBookValue { get; set; }
    }

    public class CompanySettings
    {
        public string CompanyName { get; set; }
        public string CurrencySymbol { get; set; }
        public decimal DefaultTaxRate { get; set; }
        public string TaxName { get; set; }
        public decimal MonthlyFixedOverhead { get; set; }
        public string Gstin { get; set; }
        public string StateName { get; set; }
        public string EntityType { get; set; }
        public string GstScheme { get; set; }
        public string UpiId { get; set; }

        public CompanySettings()
        {
            CompanyName = "BharatTech Distributors Pvt. Ltd.";
            CurrencySymbol = "₹";
            DefaultTaxRate = 18.0m;
            TaxName = "GST (CGST+SGST / IGST)";
            MonthlyFixedOverhead = 65000.0m;
            Gstin = "27AABCU9603R1ZM";
            StateName = "Maharashtra (27)";
            EntityType = "sec115baa";
            GstScheme = "regular";
            UpiId = "bharattech@icici";
        }
    }

    public class PartyItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string PartyType { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string Gstin { get; set; }
        public string StateCode { get; set; }
        public string StateName { get; set; }
        public bool IsMsme { get; set; }
        public string MsmeCategory { get; set; }
        public string UdyamNo { get; set; }
        public int CreditDays { get; set; }
        public string Address { get; set; }

        public PartyItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "";
            PartyType = "Customer";
            Phone = "";
            Email = "";
            Gstin = "";
            StateCode = "";
            StateName = "";
            MsmeCategory = "";
            UdyamNo = "";
            CreditDays = 30;
            Address = "";
        }
    }

    public class AppDataStore
    {
        public CompanySettings Settings { get; set; }
        public List<PartyItem> Parties { get; set; }
        public List<ProductItem> Products { get; set; }
        public List<LedgerEntry> Ledger { get; set; }

        public AppDataStore()
        {
            Settings = new CompanySettings();
            Parties = new List<PartyItem>();
            Products = new List<ProductItem>();
            Ledger = new List<LedgerEntry>();
        }
    }
}
