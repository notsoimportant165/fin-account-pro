using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace FinAccountPro
{
    public static class DataStorage
    {
        private static readonly string FileName = "finaccount_data.json";

        public static string GetDefaultDataPath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string portablePath = Path.Combine(baseDir, FileName);
            try
            {
                string testFile = Path.Combine(baseDir, ".write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(testFile, "ok");
                File.Delete(testFile);
                return portablePath;
            }
            catch
            {
                string appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "FinAccountPro");
                if (!Directory.Exists(appData))
                {
                    Directory.CreateDirectory(appData);
                }
                return Path.Combine(appData, FileName);
            }
        }

        public static AppDataStore Load(string path)
        {
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = 50 * 1024 * 1024;
                    AppDataStore store = ser.Deserialize<AppDataStore>(json);
                    if (store != null)
                    {
                        if (store.Settings == null) store.Settings = new CompanySettings();
                        if (store.Parties == null) store.Parties = new List<PartyItem>();
                        if (store.Products == null) store.Products = new List<ProductItem>();
                        if (store.Ledger == null) store.Ledger = new List<LedgerEntry>();
                        // Convert UTC DateTimes from JSON back to local dates cleanly
                        for (int i = 0; i < store.Ledger.Count; i++)
                        {
                            if (store.Ledger[i].Date.Kind == DateTimeKind.Utc)
                            {
                                store.Ledger[i].Date = store.Ledger[i].Date.ToLocalTime().Date;
                            }
                        }
                        return store;
                    }
                }
                catch
                {
                    // Fall back to sample store if file is unreadable
                }
            }

            AppDataStore sample = CreateSampleData();
            Save(path, sample);
            return sample;
        }

        public static void Save(string path, AppDataStore store)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 50 * 1024 * 1024;
            string json = ser.Serialize(store);
            string tmpPath = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
            File.WriteAllText(tmpPath, json, Encoding.UTF8);
            if (File.Exists(path))
            {
                File.Replace(tmpPath, path, null);
            }
            else
            {
                File.Move(tmpPath, path);
            }

            try
            {
                if (!string.IsNullOrEmpty(dir))
                {
                    string bkpDir = Path.Combine(dir, "backups");
                    if (!Directory.Exists(bkpDir)) Directory.CreateDirectory(bkpDir);
                    string daily = Path.Combine(bkpDir, "auto_daily_" + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".json");
                    if (!File.Exists(daily))
                    {
                        ExportBackupJson(daily, store);
                    }
                }
            }
            catch
            {
                // Ignore auto-backup errors on read-only paths
            }
        }

        public class BackupEnvelope
        {
            public string backupVersion { get; set; }
            public string createdAt { get; set; }
            public string appName { get; set; }
            public AppDataStore data { get; set; }
        }

        public static void ExportBackupJson(string filePath, AppDataStore store)
        {
            BackupEnvelope env = new BackupEnvelope
            {
                backupVersion = "3.0-india",
                createdAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                appName = "FinAccount Pro India",
                data = store
            };
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 50 * 1024 * 1024;
            File.WriteAllText(filePath, ser.Serialize(env), Encoding.UTF8);
        }

        public static AppDataStore ImportBackupJson(string filePath)
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 50 * 1024 * 1024;
            BackupEnvelope env = ser.Deserialize<BackupEnvelope>(json);
            AppDataStore store = (env != null && env.data != null) ? env.data : ser.Deserialize<AppDataStore>(json);
            if (store == null || store.Products == null || store.Ledger == null)
            {
                throw new InvalidOperationException("Invalid backup JSON file.");
            }
            if (store.Settings == null) store.Settings = new CompanySettings();
            if (store.Parties == null) store.Parties = new List<PartyItem>();
            for (int i = 0; i < store.Ledger.Count; i++)
            {
                if (store.Ledger[i].Date.Kind == DateTimeKind.Utc)
                {
                    store.Ledger[i].Date = store.Ledger[i].Date.ToLocalTime().Date;
                }
            }
            return store;
        }

        public static AppDataStore CreateSampleData()
        {
            AppDataStore store = new AppDataStore();
            store.Settings = new CompanySettings
            {
                CompanyName = "BharatTech Distributors Pvt. Ltd.",
                CurrencySymbol = "₹",
                DefaultTaxRate = 18.0m,
                TaxName = "GST (CGST+SGST / IGST)",
                MonthlyFixedOverhead = 65000.00m,
                Gstin = "27AABCU9603R1ZM",
                StateName = "Maharashtra (27)",
                EntityType = "sec115baa",
                GstScheme = "regular",
                UpiId = "bharattech@icici"
            };

            ProductItem p1 = new ProductItem
            {
                Sku = "HSN-8471-M",
                HsnSac = "84716060",
                Name = "Wireless Ergonomic Mouse",
                Category = "IT Peripherals",
                UnitCost = 650.00m,
                LandingCost = 45.00m,
                ListPrice = 1499.00m,
                DefaultDiscountPercent = 10.0m,
                TaxRatePercent = 18.0m,
                FeePercent = 2.0m,
                StockQty = 140,
                ReorderLevel = 25,
                Notes = "GST 18% Slab | HSN 84716060"
            };

            ProductItem p2 = new ProductItem
            {
                Sku = "HSN-8471-K",
                HsnSac = "84716040",
                Name = "Mechanical Keyboard Pro",
                Category = "IT Peripherals",
                UnitCost = 1850.00m,
                LandingCost = 110.00m,
                ListPrice = 4499.00m,
                DefaultDiscountPercent = 15.0m,
                TaxRatePercent = 18.0m,
                FeePercent = 2.0m,
                StockQty = 65,
                ReorderLevel = 15,
                Notes = "GST 18% Slab | HSN 84716040"
            };

            ProductItem p3 = new ProductItem
            {
                Sku = "HSN-4202-B",
                HsnSac = "42021290",
                Name = "Laptop Executive Backpack",
                Category = "Accessories",
                UnitCost = 780.00m,
                LandingCost = 60.00m,
                ListPrice = 1999.00m,
                DefaultDiscountPercent = 5.0m,
                TaxRatePercent = 12.0m,
                FeePercent = 2.0m,
                StockQty = 18,
                ReorderLevel = 20,
                Notes = "GST 12% Slab | Low Stock"
            };

            ProductItem p4 = new ProductItem
            {
                Sku = "HSN-4901-L",
                HsnSac = "49011010",
                Name = "GST Accounting Ledger Pack",
                Category = "Stationery",
                UnitCost = 190.00m,
                LandingCost = 15.00m,
                ListPrice = 499.00m,
                DefaultDiscountPercent = 0.0m,
                TaxRatePercent = 5.0m,
                FeePercent = 1.5m,
                StockQty = 210,
                ReorderLevel = 30,
                Notes = "GST 5% Slab | High Margin"
            };

            store.Parties.Add(new PartyItem { Name = "Reliance Digital Store (MH)", PartyType = "Customer", Gstin = "27AAACR5055K1Z8", StateCode = "27", StateName = "Maharashtra (27)", Phone = "+91 98201 11223", CreditDays = 30 });
            store.Parties.Add(new PartyItem { Name = "Infosys Procurement (KA)", PartyType = "Customer", Gstin = "29AAACI4798L1Z2", StateCode = "29", StateName = "Karnataka (29)", Phone = "+91 80411 22334", CreditDays = 30 });
            store.Parties.Add(new PartyItem { Name = "MicroPack Udyam (MSME)", PartyType = "Vendor", Gstin = "27AABFM1122C1Z9", StateCode = "27", StateName = "Maharashtra (27)", IsMsme = true, MsmeCategory = "Micro", CreditDays = 45 });

            store.Products.Add(p1);
            store.Products.Add(p2);
            store.Products.Add(p3);
            store.Products.Add(p4);

            DateTime today = DateTime.Today;
            DateTime lastMonth = today.AddMonths(-1);
            DateTime twoMonthsAgo = today.AddMonths(-2);

            AddSampleSale(store, twoMonthsAgo.AddDays(-3), "GST-1001", "Reliance Digital Store (MH)", p1, 45, 10m, 2.0m, "intra", "27AAACR5055K1Z8");
            AddSampleSale(store, twoMonthsAgo.AddDays(-1), "GST-1002", "Infosys Procurement (KA)", p2, 20, 15m, 2.0m, "inter", "29AAACI4798L1Z2");
            AddSampleExpense(store, twoMonthsAgo, "EXP-201", "BKC Commercial Towers", "Rent", "Office & Godown Rent (18% GST ITC)", 35000m, 18m);

            AddSampleSale(store, lastMonth.AddDays(-4), "GST-1003", "TechMahindra Retail (MH)", p2, 28, 10m, 2.0m, "intra", "27AAACT2727Q1ZW");
            AddSampleSale(store, lastMonth.AddDays(-2), "GST-1004", "Delhi Traders (DL)", p3, 35, 5m, 2.0m, "inter", "");
            AddSampleSale(store, lastMonth, "GST-1005", "Kalyani Stationers (MH)", p4, 60, 0m, 1.5m, "intra", "");
            AddSampleExpense(store, lastMonth, "EXP-202", "BKC Commercial Towers", "Rent", "Office & Godown Rent (18% GST ITC)", 35000m, 18m);
            AddSampleExpense(store, lastMonth.AddDays(1), "EXP-203", "Razorpay & Digital Ads", "Marketing", "UPI/Performance Ads (18% GST ITC)", 18000m, 18m);

            AddSamplePurchase(store, today.AddDays(-8), "PO-801", "Noida Electronics Hub (UP)", p1, 80, 695.00m, 18m);
            AddSampleSale(store, today.AddDays(-5), "GST-1006", "Zoho Corp Supply (TN)", p1, 32, 10m, 2.0m, "inter", "33AAACZ1234F1Z1");
            AddSampleSale(store, today.AddDays(-2), "GST-1007", "Pune IT Mart (MH)", p2, 18, 15m, 2.0m, "intra", "");
            AddSampleExpense(store, today.AddDays(-1), "EXP-204", "BKC Commercial Towers", "Rent", "Office & Godown Rent (18% GST ITC)", 35000m, 18m);
            AddSampleExpense(store, today, "EXP-205", "JioFiber & Zoho Books", "Software & Utilities", "Broadband & Cloud ERP (18% GST ITC)", 8500m, 18m);

            return store;
        }

        private static void AddSampleSale(AppDataStore store, DateTime date, string refNo, string customer, ProductItem p, decimal qty, decimal discPct, decimal feePct, string supplyType, string buyerGstin)
        {
            LedgerEntry e = new LedgerEntry
            {
                Date = date,
                EntryType = LedgerEntryType.Sale,
                ReferenceNo = refNo,
                PartyName = customer,
                CustomerGstin = buyerGstin,
                Category = p.Category,
                Description = p.Name,
                ProductSku = p.Sku,
                HsnSac = p.HsnSac,
                GstSupplyType = supplyType,
                Quantity = qty,
                UnitCostPrice = p.TotalCostPrice,
                UnitListPrice = p.ListPrice,
                DiscountPercent = discPct,
                TaxRatePercent = p.TaxRatePercent,
                TaxInclusive = false
            };
            AccountingEngine.ComputeLedgerEntry(e);
            e.FeeAmount = AccountingEngine.Round2(e.TotalAmount * (feePct / 100m));
            AccountingEngine.ComputeLedgerEntry(e);
            store.Ledger.Add(e);
        }

        private static void AddSamplePurchase(AppDataStore store, DateTime date, string refNo, string supplier, ProductItem p, decimal qty, decimal unitCost, decimal taxPct)
        {
            LedgerEntry e = new LedgerEntry
            {
                Date = date,
                EntryType = LedgerEntryType.Purchase,
                ReferenceNo = refNo,
                PartyName = supplier,
                Category = "Inventory Restock",
                Description = "Restock: " + p.Name,
                ProductSku = p.Sku,
                Quantity = qty,
                UnitCostPrice = unitCost,
                UnitListPrice = 0m,
                DiscountPercent = 0m,
                TaxRatePercent = taxPct,
                TaxInclusive = false
            };
            AccountingEngine.ComputeLedgerEntry(e);
            store.Ledger.Add(e);
        }

        private static void AddSampleExpense(AppDataStore store, DateTime date, string refNo, string vendor, string category, string desc, decimal amount, decimal taxPct)
        {
            LedgerEntry e = new LedgerEntry
            {
                Date = date,
                EntryType = LedgerEntryType.Expense,
                ReferenceNo = refNo,
                PartyName = vendor,
                Category = category,
                Description = desc,
                ProductSku = "",
                Quantity = 1m,
                UnitCostPrice = amount,
                UnitListPrice = 0m,
                DiscountPercent = 0m,
                TaxRatePercent = taxPct,
                TaxInclusive = false
            };
            AccountingEngine.ComputeLedgerEntry(e);
            store.Ledger.Add(e);
        }

        public static string EscapeCsv(string val)
        {
            if (val == null) return "";
            if (val.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
            {
                return "\"" + val.Replace("\"", "\"\"") + "\"";
            }
            return val;
        }

        public static void ExportLedgerCsv(string filePath, List<LedgerEntry> entries)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Date,Type,Reference,Party,Category,SKU,Description,Qty,UnitCost,UnitListPrice,DiscountPct,GrossAmount,DiscountAmount,NetExclTax,TaxPct,TaxAmount,TotalInvoice,COGS,Fees,NetProfit");
            for (int i = 0; i < entries.Count; i++)
            {
                LedgerEntry e = entries[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3},{4},{5},{6},{7:F2},{8:F2},{9:F2},{10:F2},{11:F2},{12:F2},{13:F2},{14:F2},{15:F2},{16:F2},{17:F2},{18:F2},{19:F2}",
                    e.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    e.EntryType.ToString(),
                    EscapeCsv(e.ReferenceNo),
                    EscapeCsv(e.PartyName),
                    EscapeCsv(e.Category),
                    EscapeCsv(e.ProductSku),
                    EscapeCsv(e.Description),
                    e.Quantity,
                    e.UnitCostPrice,
                    e.UnitListPrice,
                    e.DiscountPercent,
                    e.GrossAmount,
                    e.DiscountAmount,
                    e.NetAmountExclTax,
                    e.TaxRatePercent,
                    e.TaxAmount,
                    e.TotalAmount,
                    e.CogsAmount,
                    e.FeeAmount,
                    e.ProfitAmount));
            }
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        public static void ExportProductsCsv(string filePath, List<ProductItem> products)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("SKU,Name,Category,UnitCost,LandingCost,TotalCost,ListPrice,DefaultDiscountPct,TaxRatePct,FeePct,StockQty,ReorderLevel,CostValuation");
            for (int i = 0; i < products.Count; i++)
            {
                ProductItem p = products[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1},{2},{3:F2},{4:F2},{5:F2},{6:F2},{7:F2},{8:F2},{9:F2},{10},{11},{12:F2}",
                    EscapeCsv(p.Sku),
                    EscapeCsv(p.Name),
                    EscapeCsv(p.Category),
                    p.UnitCost,
                    p.LandingCost,
                    p.TotalCostPrice,
                    p.ListPrice,
                    p.DefaultDiscountPercent,
                    p.TaxRatePercent,
                    p.FeePercent,
                    p.StockQty,
                    p.ReorderLevel,
                    p.StockQty * p.TotalCostPrice));
            }
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        public static void ExportFinancialReportHtml(string filePath, CompanySettings settings, FinancialSummary summary, string periodLabel)
        {
            string cur = settings.CurrencySymbol;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'>");
            sb.AppendLine("<title>Profit & Loss Statement - " + System.Net.WebUtility.HtmlEncode(settings.CompanyName) + "</title>");
            sb.AppendLine("<style>body{font-family:'Segoe UI',Arial,sans-serif;margin:40px;color:#1e293b;background:#f8fafc;}");
            sb.AppendLine(".card{background:#fff;border:1px solid #cbd5e1;border-radius:8px;padding:28px;max-width:860px;margin:auto;box-shadow:0 2px 6px rgba(0,0,0,0.05);}");
            sb.AppendLine("h1{margin:0 0 4px 0;color:#0f172a;} .sub{color:#64748b;margin-bottom:24px;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;margin-top:14px;} th,td{padding:10px 12px;border-bottom:1px solid #e2e8f0;text-align:left;}");
            sb.AppendLine("th{background:#f1f5f9;font-weight:600;} td.num{text-align:right;font-variant-numeric:tabular-nums;}");
            sb.AppendLine(".total{font-weight:700;background:#f8fafc;border-top:2px solid #94a3b8;} .pos{color:#059669;} .neg{color:#dc2626;}");
            sb.AppendLine("</style></head><body><div class='card'>");
            sb.AppendLine("<h1>" + System.Net.WebUtility.HtmlEncode(settings.CompanyName) + "</h1>");
            sb.AppendLine("<div class='sub'>Income Statement & Financial Summary (" + System.Net.WebUtility.HtmlEncode(periodLabel) + ") &bull; Generated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "</div>");
            sb.AppendLine("<table><tr><th>Line Item</th><th style='text-align:right'>Amount (" + System.Net.WebUtility.HtmlEncode(cur) + ")</th></tr>");
            AppendHtmlRow(sb, "Gross Sales (at List Price)", cur, summary.GrossSalesAtList, "");
            AppendHtmlRow(sb, "Less: Sales Discounts Given", cur, -summary.TotalDiscountsGiven, "neg");
            AppendHtmlRow(sb, "Net Sales Revenue (Excl. Tax)", cur, summary.NetSalesRevenue, "total");
            AppendHtmlRow(sb, "Less: Cost of Goods Sold (COGS)", cur, -summary.TotalCogs, "neg");
            AppendHtmlRow(sb, string.Format("Gross Profit ({0:F2}% Gross Margin)", summary.GrossMarginPercent), cur, summary.GrossProfit, "total pos");
            AppendHtmlRow(sb, "Other Income", cur, summary.OtherIncome, "");
            AppendHtmlRow(sb, "Less: Payment / Marketplace Fees", cur, -summary.TotalPaymentFees, "neg");
            AppendHtmlRow(sb, "Less: Operating Expenses", cur, -summary.TotalOperatingExpenses, "neg");
            AppendHtmlRow(sb, string.Format("Net Operating Profit ({0:F2}% Net Margin)", summary.NetProfitMarginPercent), cur, summary.NetOperatingProfit, summary.NetOperatingProfit >= 0 ? "total pos" : "total neg");
            sb.AppendLine("</table>");

            sb.AppendLine("<h3 style='margin-top:28px;'>Tax, Cash Flow & Inventory Valuation</h3><table>");
            AppendHtmlRow(sb, "Output Tax Collected (Sales)", cur, summary.OutputTaxCollected, "");
            AppendHtmlRow(sb, "Input Tax Paid (Purchases & Expenses)", cur, summary.InputTaxPaid, "");
            AppendHtmlRow(sb, "Net Tax Payable / (Credit)", cur, summary.NetTaxLiability, "total");
            AppendHtmlRow(sb, "Net Operating Cash Flow (Inflows - Outflows)", cur, summary.NetCashFlow, summary.NetCashFlow >= 0 ? "pos" : "neg");
            AppendHtmlRow(sb, "Current Inventory Asset Value (at Cost)", cur, summary.InventoryCostValuation, "");
            AppendHtmlRow(sb, "Current Inventory Retail Potential", cur, summary.InventoryRetailValuation, "");
            sb.AppendLine("</table></div></body></html>");
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        private static void AppendHtmlRow(StringBuilder sb, string label, string cur, decimal value, string cssClass)
        {
            string formatted = (value < 0 ? "-" : "") + cur + Math.Abs(value).ToString("N2", CultureInfo.InvariantCulture);
            sb.AppendLine(string.Format("<tr class='{0}'><td>{1}</td><td class='num'>{2}</td></tr>",
                cssClass, System.Net.WebUtility.HtmlEncode(label), formatted));
        }
    }
}
