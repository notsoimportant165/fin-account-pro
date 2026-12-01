using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace FinAccountPro
{
    public class MainForm : Form
    {
        private AppDataStore _store;
        private string _dataPath;

        private Panel _sidebar;
        private Panel _header;
        private Panel _contentHost;
        private Label _lblPageTitle;
        private Label _lblCompanyBadge;
        private Label _lblSaveStatus;
        private List<Button> _navButtons = new List<Button>();
        private List<Panel> _pages = new List<Panel>();
        private int _activePageIndex = 0;

        // Page 0: Dashboard & P&L
        private ComboBox _cmbDashPeriod;
        private KpiCard _kpiDashRev, _kpiDashGross, _kpiDashNet, _kpiDashCash;
        private MonthlyBarChartPanel _dashChart;
        private DataGridView _gridExpenseBreak;
        private DataGridView _gridPnl;

        // Page 1: Pricing & Margin Calculator
        private ComboBox _cmbSolveMode, _cmbDiscMode, _cmbTaxMode, _cmbCalcProduct;
        private TextBox _txtUnitCost, _txtFreight, _txtOtherLand, _txtUnitOverhead;
        private TextBox _txtListOrTarget, _txtDisc1, _txtDisc2, _txtTaxRate, _txtFeePct, _txtFeeFlat, _txtBatchQty;
        private Label _lblListOrTarget, _lblDisc1, _lblCalcError;
        private KpiCard _kpiCalcNetProfit, _kpiCalcGrossMargin, _kpiCalcNetMargin, _kpiCalcFinalPrice;
        private StackedBreakdownBar _calcBreakdownBar;
        private DataGridView _gridCalcBreakdown;
        private PricingResult _lastPricingResult;
        private bool _suppressCalcEvents = false;

        // Page 2: Break-Even
        private TextBox _txtBeFixed, _txtBeVarCost, _txtBeListPrice, _txtBeDiscPct, _txtBeProjUnits;
        private KpiCard _kpiBeUnits, _kpiBeRev, _kpiBeContrib, _kpiBeProjProfit;
        private BreakEvenChartPanel _beChart;
        private DataGridView _gridBeSensitivity;

        // Page 3: Ledger
        private ComboBox _cmbLedgerTypeFilter;
        private TextBox _txtLedgerSearch;
        private Label _lblLedgerSummary;
        private DataGridView _gridLedger;

        // Page 4: Products
        private TextBox _txtProdSearch;
        private Label _lblProdSummary;
        private DataGridView _gridProducts;

        // Page 5: Tax, Loans & Ratios
        private TextBox _txtToolTaxAmt, _txtToolTaxRate;
        private ComboBox _cmbToolTaxMode;
        private Label _lblToolTaxResult;
        private TextBox _txtLoanPrincipal, _txtLoanRate, _txtLoanMonths;
        private Label _lblLoanSummary;
        private DataGridView _gridLoanSchedule;
        private TextBox _txtDepCost, _txtDepSalvage, _txtDepYears;
        private ComboBox _cmbDepMethod;
        private DataGridView _gridDepSchedule;
        private DataGridView _gridRatios;

        // Page 6: India Tax & GST ITC
        private ComboBox _cmbItEntity, _cmbItPresumptive;
        private TextBox _txtItTurnover, _txtItProfit, _txtItDigital, _txtItDepShield, _txtIt80Jjaa, _txtIt80C, _txtIt80D;
        private CheckBox _chkIt80Iac;
        private Label _lblItResult, _lblGstRegister;

        // Page 7: Customers & Vendors (Party Master)
        private DataGridView _gridParties;
        private Label _lblPartySummary;

        public MainForm()
        {
            _dataPath = DataStorage.GetDefaultDataPath();
            _store = DataStorage.Load(_dataPath);
            if (_store.Parties == null) _store.Parties = new List<PartyItem>();

            Text = "FinAccount Pro India - Financial, GST & Tax Suite (x64)";
            Size = new Size(1340, 840);
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.PageBg;
            Font = Theme.FontLabel;

            BuildShell();
            BuildDashboardPage();
            BuildPricingPage();
            BuildBreakEvenPage();
            BuildLedgerPage();
            BuildProductsPage();
            BuildToolkitPage();
            BuildIndiaTaxPage();
            BuildPartiesPage();

            SwitchPage(0);
            RefreshAllViews();
        }

        private string Cur()
        {
            return _store.Settings != null ? _store.Settings.CurrencySymbol : "₹";
        }

        private void PersistData()
        {
            try
            {
                DataStorage.Save(_dataPath, _store);
                _lblSaveStatus.Text = "Saved: " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception ex)
            {
                _lblSaveStatus.Text = "Save error: " + ex.Message;
            }
        }

        private void BuildShell()
        {
            _sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 225,
                BackColor = Theme.SidebarBg
            };
            Controls.Add(_sidebar);

            Panel brand = new Panel { Dock = DockStyle.Top, Height = 74, Padding = new Padding(16, 14, 12, 8) };
            Label lblBrand = new Label
            {
                Text = "FinAccount Pro",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.White,
                Dock = DockStyle.Top,
                Height = 28
            };
            Label lblSub = new Label
            {
                Text = "Accounting & Margin Suite",
                Font = Theme.FontSmall,
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Top,
                Height = 18
            };
            brand.Controls.Add(lblSub);
            brand.Controls.Add(lblBrand);
            _sidebar.Controls.Add(brand);

            string[] navNames = new string[]
            {
                "Dashboard & P&L",
                "Pricing & Margin Calc",
                "Break-Even & Impact",
                "Sales & Expense Ledger",
                "Products & Inventory",
                "Tax, Loans & Ratios",
                "India Tax & GST ITC",
                "Customers & Vendors"
            };

            Panel navPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 10, 8) };
            _sidebar.Controls.Add(navPanel);
            _sidebar.Controls.SetChildIndex(navPanel, 0);

            int ny = 8;
            for (int i = 0; i < navNames.Length; i++)
            {
                int pageIdx = i;
                Button btn = new Button
                {
                    Text = "  " + navNames[i],
                    Left = 10,
                    Top = ny,
                    Width = 205,
                    Height = 40,
                    FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = Theme.FontLabelBold,
                    ForeColor = Color.FromArgb(203, 213, 225),
                    BackColor = Theme.SidebarBg,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = Theme.SidebarHover;
                btn.Click += delegate { SwitchPage(pageIdx); };
                navPanel.Controls.Add(btn);
                _navButtons.Add(btn);
                ny += 46;
            }

            Panel sideFooter = new Panel { Dock = DockStyle.Bottom, Height = 96, Padding = new Padding(12) };
            _lblSaveStatus = new Label
            {
                Text = "Ready (Portable JSON)",
                Font = Theme.FontSmall,
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Bottom,
                Height = 20
            };
            Button btnSettings = new Button
            {
                Text = "Company & Currency",
                Dock = DockStyle.Top,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.SidebarHover,
                ForeColor = Color.White,
                Font = Theme.FontSmall,
                Cursor = Cursors.Hand
            };
            btnSettings.FlatAppearance.BorderSize = 0;
            btnSettings.Click += delegate { OpenSettings(); };

            sideFooter.Controls.Add(_lblSaveStatus);
            sideFooter.Controls.Add(btnSettings);
            _sidebar.Controls.Add(sideFooter);

            // Right main container
            Panel mainArea = new Panel { Dock = DockStyle.Fill, BackColor = Theme.PageBg };
            Controls.Add(mainArea);
            Controls.SetChildIndex(mainArea, 0);

            _header = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Theme.HeaderBg, Padding = new Padding(20, 10, 20, 10) };
            _header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.CardBorder, 1))
                {
                    e.Graphics.DrawLine(p, 0, _header.Height - 1, _header.Width, _header.Height - 1);
                }
            };

            _lblPageTitle = new Label
            {
                Text = "Dashboard",
                Font = Theme.FontTitle,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Left,
                Width = 440,
                TextAlign = ContentAlignment.MiddleLeft
            };

            FlowLayoutPanel headerRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 745,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 2, 0, 0)
            };

            Button btnReset = Theme.CreateSecondaryButton("Empty Ledger", 95);
            btnReset.Click += delegate { ResetToEmpty(); };

            Button btnSample = Theme.CreateSecondaryButton("Indian Sample", 102);
            btnSample.Click += delegate { ReloadSampleData(); };

            Button btnRestore = Theme.CreateSecondaryButton("Restore", 74);
            btnRestore.Click += delegate { RestoreBackupFromDialog(); };

            Button btnBackup = Theme.CreatePrimaryButton("Backup", 74);
            btnBackup.Click += delegate { ExportBackupToDialog(); };

            Button btnReload = Theme.CreateSecondaryButton("Reload Sync", 86);
            btnReload.Click += delegate { ReloadFromDisk(); };

            Button btnWebUi = Theme.CreateSecondaryButton("Web UI", 74);
            btnWebUi.Click += delegate
            {
                Program.LaunchWebUi(true);
            };

            _lblCompanyBadge = new Label
            {
                Text = "",
                Font = Theme.FontLabelBold,
                ForeColor = Theme.AccentBlue,
                AutoSize = false,
                Width = 215,
                Height = 30,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 10, 0)
            };

            headerRight.Controls.Add(btnReset);
            headerRight.Controls.Add(btnSample);
            headerRight.Controls.Add(btnRestore);
            headerRight.Controls.Add(btnBackup);
            headerRight.Controls.Add(btnReload);
            headerRight.Controls.Add(btnWebUi);
            headerRight.Controls.Add(_lblCompanyBadge);

            _header.Controls.Add(headerRight);
            _header.Controls.Add(_lblPageTitle);
            mainArea.Controls.Add(_header);

            _contentHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = Theme.PageBg };
            mainArea.Controls.Add(_contentHost);
            mainArea.Controls.SetChildIndex(_contentHost, 0);
        }

        private Panel CreatePagePanel()
        {
            Panel p = new DoubleBufferedPanel { Dock = DockStyle.Fill, Visible = false, BackColor = Theme.PageBg };
            _contentHost.Controls.Add(p);
            _pages.Add(p);
            return p;
        }

        private void SwitchPage(int idx)
        {
            _activePageIndex = idx;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = (i == idx);
                _navButtons[i].BackColor = (i == idx) ? Theme.SidebarActive : Theme.SidebarBg;
                _navButtons[i].ForeColor = (i == idx) ? Color.White : Color.FromArgb(203, 213, 225);
            }
            string[] titles = new string[]
            {
                "Executive Dashboard & Profit / Loss Statement",
                "Pricing, Profit Margin & Discount Calculator",
                "Break-Even Point & Discount Sensitivity",
                "Sales, Purchase & Expense Ledger",
                "Products & Inventory Valuation",
                "Tax Splitter, Loan EMI, Depreciation & Ratios",
                "India Corporate / Proprietor Tax, Benefits & GST ITC",
                "Customers & Vendors (Party Master)"
            };
            _lblPageTitle.Text = titles[idx];
            if (idx == 0) RefreshDashboard();
            if (idx == 5) RefreshRatios();
            if (idx == 6) RecalcIndiaTax();
            if (idx == 7) RefreshPartiesGrid();
        }

        // ==================== PAGE 0: DASHBOARD & P&L ====================
        private void BuildDashboardPage()
        {
            Panel page = CreatePagePanel();

            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 42 };
            Label lblPer = new Label { Text = "Reporting Period:", Left = 0, Top = 10, Width = 115, Font = Theme.FontLabelBold };
            _cmbDashPeriod = new ComboBox { Left = 118, Top = 6, Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbDashPeriod.Items.AddRange(new object[] { "All Time", "This Month", "Last Month", "Last 90 Days", "This Year" });
            _cmbDashPeriod.SelectedIndex = 0;
            _cmbDashPeriod.SelectedIndexChanged += delegate { RefreshDashboard(); };

            Button btnNewTx = Theme.CreatePrimaryButton("+ New Transaction", 150);
            btnNewTx.Left = 306;
            btnNewTx.Top = 4;
            btnNewTx.Click += delegate { OpenAddLedgerDialog(null); };

            Button btnExportHtml = Theme.CreateSecondaryButton("Export P&L Report (HTML)", 180);
            btnExportHtml.Left = 466;
            btnExportHtml.Top = 4;
            btnExportHtml.Click += delegate { ExportPnlHtml(); };

            toolbar.Controls.Add(lblPer);
            toolbar.Controls.Add(_cmbDashPeriod);
            toolbar.Controls.Add(btnNewTx);
            toolbar.Controls.Add(btnExportHtml);

            TableLayoutPanel kpiRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 102,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(0, 4, 0, 6)
            };
            for (int i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            _kpiDashRev = new KpiCard("NET SALES REVENUE", Theme.AccentBlue) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
            _kpiDashGross = new KpiCard("GROSS PROFIT & MARGIN", Theme.AccentGreen) { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 0) };
            _kpiDashNet = new KpiCard("NET OPERATING PROFIT", Theme.AccentPurple) { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 4, 0) };
            _kpiDashCash = new KpiCard("NET CASH FLOW & TAX", Theme.AccentAmber) { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
            kpiRow.Controls.Add(_kpiDashRev, 0, 0);
            kpiRow.Controls.Add(_kpiDashGross, 1, 0);
            kpiRow.Controls.Add(_kpiDashNet, 2, 0);
            kpiRow.Controls.Add(_kpiDashCash, 3, 0);

            TableLayoutPanel midSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 255,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, 4, 0, 6)
            };
            midSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            midSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));

            _dashChart = new MonthlyBarChartPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
            Panel expCard = Theme.CreateCard("Operating Expenses by Category");
            expCard.Dock = DockStyle.Fill;
            expCard.Margin = new Padding(4, 0, 0, 0);
            _gridExpenseBreak = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridExpenseBreak);
            _gridExpenseBreak.Columns.Add("Category", "Category");
            _gridExpenseBreak.Columns.Add("Amount", "Amount");
            _gridExpenseBreak.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            expCard.Controls.Add(_gridExpenseBreak);
            expCard.Controls.SetChildIndex(_gridExpenseBreak, 0);

            midSplit.Controls.Add(_dashChart, 0, 0);
            midSplit.Controls.Add(expCard, 1, 0);

            Panel pnlCard = Theme.CreateCard("Income Statement (Profit & Loss) & Balance Snapshot");
            pnlCard.Dock = DockStyle.Fill;
            _gridPnl = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridPnl);
            _gridPnl.Columns.Add("LineItem", "Financial Statement Line Item");
            _gridPnl.Columns.Add("Amount", "Amount");
            _gridPnl.Columns.Add("Notes", "Ratio / Detail");
            _gridPnl.Columns[0].FillWeight = 48;
            _gridPnl.Columns[1].FillWeight = 22;
            _gridPnl.Columns[2].FillWeight = 30;
            _gridPnl.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            pnlCard.Controls.Add(_gridPnl);
            pnlCard.Controls.SetChildIndex(_gridPnl, 0);

            page.Controls.Add(pnlCard);
            page.Controls.Add(midSplit);
            page.Controls.Add(kpiRow);
            page.Controls.Add(toolbar);
        }

        private void GetPeriodRange(int idx, out DateTime? start, out DateTime? end)
        {
            DateTime today = DateTime.Today;
            start = null;
            end = null;
            if (idx == 1)
            {
                start = new DateTime(today.Year, today.Month, 1);
                end = today;
            }
            else if (idx == 2)
            {
                DateTime firstThis = new DateTime(today.Year, today.Month, 1);
                start = firstThis.AddMonths(-1);
                end = firstThis.AddDays(-1);
            }
            else if (idx == 3)
            {
                start = today.AddDays(-90);
                end = today;
            }
            else if (idx == 4)
            {
                start = new DateTime(today.Year, 1, 1);
                end = today;
            }
        }

        private void RefreshDashboard()
        {
            DateTime? start, end;
            GetPeriodRange(_cmbDashPeriod.SelectedIndex, out start, out end);
            FinancialSummary s = AccountingEngine.Summarize(_store, start, end);
            string cur = Cur();

            _kpiDashRev.SetData(
                Theme.FormatMoney(s.NetSalesRevenue, cur),
                string.Format("{0} sales | Discounts: {1}", s.SaleCount, Theme.FormatMoney(s.TotalDiscountsGiven, cur)),
                Theme.AccentBlue);

            _kpiDashGross.SetData(
                Theme.FormatMoney(s.GrossProfit, cur),
                string.Format("Gross Margin: {0} | COGS: {1}", Theme.FormatPct(s.GrossMarginPercent), Theme.FormatMoney(s.TotalCogs, cur)),
                s.GrossProfit >= 0m ? Theme.AccentGreen : Theme.AccentRed);

            _kpiDashNet.SetData(
                Theme.FormatMoney(s.NetOperatingProfit, cur),
                string.Format("Net Margin: {0} | OpEx: {1}", Theme.FormatPct(s.NetProfitMarginPercent), Theme.FormatMoney(s.TotalOperatingExpenses, cur)),
                s.NetOperatingProfit >= 0m ? Theme.AccentGreen : Theme.AccentRed);

            _kpiDashCash.SetData(
                Theme.FormatMoney(s.NetCashFlow, cur),
                string.Format("Net Tax Liability: {0} | Low Stock: {1}", Theme.FormatMoney(s.NetTaxLiability, cur), s.LowStockCount),
                s.NetCashFlow >= 0m ? Theme.TextPrimary : Theme.AccentRed);

            _dashChart.SetData(s.MonthlySeries, cur);

            _gridExpenseBreak.Rows.Clear();
            foreach (KeyValuePair<string, decimal> kv in s.ExpensesByCategory)
            {
                _gridExpenseBreak.Rows.Add(kv.Key, Theme.FormatMoney(kv.Value, cur));
            }
            if (_gridExpenseBreak.Rows.Count == 0)
            {
                _gridExpenseBreak.Rows.Add("No expenses in period", Theme.FormatMoney(0m, cur));
            }

            _gridPnl.Rows.Clear();
            AddPnlRow("Gross Sales (at List Price)", Theme.FormatMoney(s.GrossSalesAtList, cur), string.Format("{0} sale invoices", s.SaleCount), false);
            AddPnlRow("Less: Sales Discounts Given", Theme.FormatMoney(-s.TotalDiscountsGiven, cur),
                s.GrossSalesAtList > 0m ? Theme.FormatPct((s.TotalDiscountsGiven / s.GrossSalesAtList) * 100m) + " avg discount" : "-", false);
            AddPnlRow("Net Sales Revenue (Excl. Tax)", Theme.FormatMoney(s.NetSalesRevenue, cur), "100.00% revenue base", true);
            AddPnlRow("Less: Cost of Goods Sold (COGS)", Theme.FormatMoney(-s.TotalCogs, cur),
                s.NetSalesRevenue > 0m ? Theme.FormatPct((s.TotalCogs / s.NetSalesRevenue) * 100m) + " of net sales" : "-", false);
            AddPnlRow("Gross Profit", Theme.FormatMoney(s.GrossProfit, cur), Theme.FormatPct(s.GrossMarginPercent) + " Gross Margin", true);
            AddPnlRow("Add: Other Income", Theme.FormatMoney(s.OtherIncome, cur), "Non-inventory income", false);
            AddPnlRow("Less: Payment / Marketplace Fees", Theme.FormatMoney(-s.TotalPaymentFees, cur), "Transaction & gateway fees", false);
            AddPnlRow("Less: Operating Expenses", Theme.FormatMoney(-s.TotalOperatingExpenses, cur), string.Format("{0} expense entries", s.ExpenseCount), false);
            AddPnlRow("Net Operating Profit (EBIT)", Theme.FormatMoney(s.NetOperatingProfit, cur), Theme.FormatPct(s.NetProfitMarginPercent) + " Net Margin", true);
            AddPnlRow("Receivables / Payables", Theme.FormatMoney(s.TotalReceivables, cur), "Payables: " + Theme.FormatMoney(s.TotalPayables, cur), false);
            AddPnlRow("Output GST + RCM - Input Tax Credit (ITC)", Theme.FormatMoney(s.NetTaxLiability, cur),
                string.Format("Out: {0} (CGST {1}/SGST {2}/IGST {3}) | ITC: {4}",
                    Theme.FormatMoney(s.OutputTaxCollected, cur), Theme.FormatMoney(s.OutputCgst, cur),
                    Theme.FormatMoney(s.OutputSgst, cur), Theme.FormatMoney(s.OutputIgst, cur),
                    Theme.FormatMoney(s.InputTaxPaid, cur)), false);
            AddPnlRow("Inventory Asset Value (at Landed Cost)", Theme.FormatMoney(s.InventoryCostValuation, cur),
                "Retail Potential: " + Theme.FormatMoney(s.InventoryRetailValuation, cur), false);
        }

        private void AddPnlRow(string item, string amount, string note, bool bold)
        {
            int idx = _gridPnl.Rows.Add(item, amount, note);
            if (bold)
            {
                _gridPnl.Rows[idx].DefaultCellStyle.Font = Theme.FontLabelBold;
                _gridPnl.Rows[idx].DefaultCellStyle.BackColor = Theme.SoftBlue;
            }
        }

        // ==================== PAGE 1: PRICING & MARGIN CALCULATOR ====================
        private void BuildPricingPage()
        {
            Panel page = CreatePagePanel();

            TableLayoutPanel split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            page.Controls.Add(split);

            Panel leftCard = Theme.CreateCard("Pricing, Cost & Discount Inputs");
            leftCard.Dock = DockStyle.Fill;
            leftCard.Margin = new Padding(0, 0, 10, 0);
            split.Controls.Add(leftCard, 0, 0);

            Panel form = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            leftCard.Controls.Add(form);
            leftCard.Controls.SetChildIndex(form, 0);

            int y = 6;
            _cmbCalcProduct = new ComboBox { Left = 175, Top = y, Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbCalcProduct.SelectedIndexChanged += delegate { LoadSelectedProductIntoCalculator(); };
            AddFormRow(form, ref y, "Load Product SKU:", _cmbCalcProduct);

            _cmbSolveMode = new ComboBox { Left = 175, Top = y, Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbSolveMode.Items.AddRange(new object[]
            {
                "From List Price (Forward)",
                "Target Gross Margin %",
                "Target Net Margin %",
                "Target Markup % on Cost",
                "Target Net Profit / Unit"
            });
            _cmbSolveMode.SelectedIndex = 0;
            _cmbSolveMode.SelectedIndexChanged += delegate { OnSolveModeChanged(); RecalculatePricing(); };
            AddFormRow(form, ref y, "Calculation Mode:", _cmbSolveMode);

            _txtUnitCost = AddCalcNumRow(form, ref y, "Unit Cost Price:", "25.00");
            _txtFreight = AddCalcNumRow(form, ref y, "Shipping / Freight / Unit:", "2.50");
            _txtOtherLand = AddCalcNumRow(form, ref y, "Customs / Other Landing:", "0.50");
            _txtUnitOverhead = AddCalcNumRow(form, ref y, "Packaging / Unit Overhead:", "1.00");

            _lblListOrTarget = new Label { Text = "List / MRP Price:", Left = 4, Top = y + 4, Width = 168, Font = Theme.FontLabelBold, ForeColor = Theme.AccentBlue };
            _txtListOrTarget = new TextBox { Left = 175, Top = y, Width = 210, Text = "69.99", Font = Theme.FontLabelBold };
            _txtListOrTarget.TextChanged += delegate { RecalculatePricing(); };
            form.Controls.Add(_lblListOrTarget);
            form.Controls.Add(_txtListOrTarget);
            y += 32;

            _cmbDiscMode = new ComboBox { Left = 175, Top = y, Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbDiscMode.Items.AddRange(new object[] { "Percentage Discount (%)", "Flat Discount Amount" });
            _cmbDiscMode.SelectedIndex = 0;
            _cmbDiscMode.SelectedIndexChanged += delegate { OnDiscountModeChanged(); RecalculatePricing(); };
            AddFormRow(form, ref y, "Discount Type:", _cmbDiscMode);

            _lblDisc1 = new Label { Text = "Primary Discount (%):", Left = 4, Top = y + 4, Width = 168 };
            _txtDisc1 = new TextBox { Left = 175, Top = y, Width = 210, Text = "10" };
            _txtDisc1.TextChanged += delegate { RecalculatePricing(); };
            form.Controls.Add(_lblDisc1);
            form.Controls.Add(_txtDisc1);
            y += 32;

            _txtDisc2 = AddCalcNumRow(form, ref y, "Cash / Stacked Disc (%):", "0");

            _cmbTaxMode = new ComboBox { Left = 175, Top = y, Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbTaxMode.Items.AddRange(new object[] { "Tax-Exclusive (Add Tax)", "Tax-Inclusive (Extract Tax)" });
            _cmbTaxMode.SelectedIndex = 0;
            _cmbTaxMode.SelectedIndexChanged += delegate { RecalculatePricing(); };
            AddFormRow(form, ref y, "Tax Mode (GST/VAT):", _cmbTaxMode);

            _txtTaxRate = AddCalcNumRow(form, ref y, "Tax Rate (%):", "10");
            _txtFeePct = AddCalcNumRow(form, ref y, "Gateway / Platform Fee (%):", "2.9");
            _txtFeeFlat = AddCalcNumRow(form, ref y, "Fixed Fee / Order:", "0.30");
            _txtBatchQty = AddCalcNumRow(form, ref y, "Batch / Order Quantity:", "10");

            _lblCalcError = new Label { Left = 4, Top = y, Width = 385, Height = 32, ForeColor = Theme.AccentRed, Font = Theme.FontLabelBold, Text = "" };
            form.Controls.Add(_lblCalcError);
            y += 34;

            Button btnPostSale = Theme.CreatePrimaryButton("Post Sale to Ledger", 185);
            btnPostSale.Left = 4;
            btnPostSale.Top = y;
            btnPostSale.Click += delegate { PostCalculatorAsSale(); };

            Button btnSaveProd = Theme.CreateSecondaryButton("Save as Product", 185);
            btnSaveProd.Left = 198;
            btnSaveProd.Top = y;
            btnSaveProd.Click += delegate { SaveCalculatorAsProduct(); };

            y += 38;
            Button btnToBreakEven = Theme.CreateSecondaryButton("Analyze in Break-Even & Discount Sensitivity", 379);
            btnToBreakEven.Left = 4;
            btnToBreakEven.Top = y;
            btnToBreakEven.Click += delegate { SendCalculatorToBreakEven(); };

            form.Controls.Add(btnPostSale);
            form.Controls.Add(btnSaveProd);
            form.Controls.Add(btnToBreakEven);

            // Right Results Column
            Panel rightPanel = new Panel { Dock = DockStyle.Fill };
            split.Controls.Add(rightPanel, 1, 0);

            TableLayoutPanel kpiRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 98, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 0, 0, 6) };
            for (int i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            _kpiCalcNetProfit = new KpiCard("NET PROFIT / UNIT", Theme.AccentGreen) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };
            _kpiCalcGrossMargin = new KpiCard("GROSS MARGIN & MARKUP", Theme.AccentBlue) { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
            _kpiCalcNetMargin = new KpiCard("NET MARGIN & ROI", Theme.AccentPurple) { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
            _kpiCalcFinalPrice = new KpiCard("FINAL INVOICE PRICE", Theme.AccentAmber) { Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 0) };
            kpiRow.Controls.Add(_kpiCalcNetProfit, 0, 0);
            kpiRow.Controls.Add(_kpiCalcGrossMargin, 1, 0);
            kpiRow.Controls.Add(_kpiCalcNetMargin, 2, 0);
            kpiRow.Controls.Add(_kpiCalcFinalPrice, 3, 0);

            _calcBreakdownBar = new StackedBreakdownBar { Dock = DockStyle.Top };

            Panel tableCard = Theme.CreateCard("Complete Pricing, Margin, Discount & Tax Breakdown");
            tableCard.Dock = DockStyle.Fill;
            tableCard.Padding = new Padding(14, 10, 14, 14);
            _gridCalcBreakdown = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridCalcBreakdown);
            _gridCalcBreakdown.Columns.Add("Metric", "Accounting Metric");
            _gridCalcBreakdown.Columns.Add("PerUnit", "Per Unit");
            _gridCalcBreakdown.Columns.Add("Batch", "Batch Total");
            _gridCalcBreakdown.Columns.Add("Formula", "Explanation / Formula");
            _gridCalcBreakdown.Columns[0].FillWeight = 34;
            _gridCalcBreakdown.Columns[1].FillWeight = 18;
            _gridCalcBreakdown.Columns[2].FillWeight = 18;
            _gridCalcBreakdown.Columns[3].FillWeight = 30;
            _gridCalcBreakdown.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _gridCalcBreakdown.Columns[2].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            tableCard.Controls.Add(_gridCalcBreakdown);
            tableCard.Controls.SetChildIndex(_gridCalcBreakdown, 0);

            Panel spacer = new Panel { Dock = DockStyle.Top, Height = 8 };

            rightPanel.Controls.Add(tableCard);
            rightPanel.Controls.Add(spacer);
            rightPanel.Controls.Add(_calcBreakdownBar);
            rightPanel.Controls.Add(kpiRow);
        }

        private TextBox AddCalcNumRow(Panel parent, ref int y, string label, string defVal)
        {
            TextBox tb = new TextBox { Left = 175, Top = y, Width = 210, Text = defVal };
            tb.TextChanged += delegate { RecalculatePricing(); };
            AddFormRow(parent, ref y, label, tb);
            return tb;
        }

        private void AddFormRow(Panel parent, ref int y, string label, Control ctrl)
        {
            Label lbl = new Label { Text = label, Left = 4, Top = y + 4, Width = 168 };
            parent.Controls.Add(lbl);
            parent.Controls.Add(ctrl);
            y += 32;
        }

        private void OnSolveModeChanged()
        {
            int idx = _cmbSolveMode.SelectedIndex;
            if (idx == 0) _lblListOrTarget.Text = "List / MRP Price:";
            else if (idx == 1) _lblListOrTarget.Text = "Target Gross Margin (%):";
            else if (idx == 2) _lblListOrTarget.Text = "Target Net Margin (%):";
            else if (idx == 3) _lblListOrTarget.Text = "Target Markup on Cost (%):";
            else _lblListOrTarget.Text = "Target Net Profit / Unit:";

            if (!_suppressCalcEvents)
            {
                _suppressCalcEvents = true;
                if (idx == 1) _txtListOrTarget.Text = "45";
                else if (idx == 2) _txtListOrTarget.Text = "30";
                else if (idx == 3) _txtListOrTarget.Text = "100";
                else if (idx == 4) _txtListOrTarget.Text = "25.00";
                else if (_lastPricingResult != null && _lastPricingResult.IsValid && _lastPricingResult.ListPrice > 0m)
                {
                    _txtListOrTarget.Text = _lastPricingResult.ListPrice.ToString("0.00", CultureInfo.InvariantCulture);
                }
                _suppressCalcEvents = false;
            }
        }

        private void OnDiscountModeChanged()
        {
            bool isPct = _cmbDiscMode.SelectedIndex == 0;
            _lblDisc1.Text = isPct ? "Primary Discount (%):" : "Flat Discount Amount:";
            _txtDisc2.Enabled = isPct;
        }

        private PricingInput ReadPricingInput()
        {
            PricingInput pi = new PricingInput();
            pi.SolveMode = (PricingSolveMode)Math.Max(0, _cmbSolveMode.SelectedIndex);
            pi.UnitCost = Math.Max(0m, Theme.ParseDecimal(_txtUnitCost.Text, 0m));
            pi.FreightPerUnit = Math.Max(0m, Theme.ParseDecimal(_txtFreight.Text, 0m));
            pi.OtherLandingCost = Math.Max(0m, Theme.ParseDecimal(_txtOtherLand.Text, 0m));
            pi.UnitOverhead = Math.Max(0m, Theme.ParseDecimal(_txtUnitOverhead.Text, 0m));

            decimal listOrTarget = Theme.ParseDecimal(_txtListOrTarget.Text, 0m);
            pi.ListPrice = listOrTarget;
            pi.TargetPercentOrAmount = listOrTarget;

            pi.DiscountMode = (DiscountMode)Math.Max(0, _cmbDiscMode.SelectedIndex);
            pi.PrimaryDiscountValue = Math.Max(0m, Theme.ParseDecimal(_txtDisc1.Text, 0m));
            pi.SecondaryCashDiscountPercent = Math.Max(0m, Theme.ParseDecimal(_txtDisc2.Text, 0m));

            pi.TaxMode = (TaxPricingMode)Math.Max(0, _cmbTaxMode.SelectedIndex);
            pi.TaxRatePercent = Math.Max(0m, Theme.ParseDecimal(_txtTaxRate.Text, 0m));
            pi.PaymentFeePercent = Math.Max(0m, Theme.ParseDecimal(_txtFeePct.Text, 0m));
            pi.PaymentFeeFlat = Math.Max(0m, Theme.ParseDecimal(_txtFeeFlat.Text, 0m));
            pi.Quantity = Math.Max(1, (int)Theme.ParseDecimal(_txtBatchQty.Text, 1m));
            return pi;
        }

        private void RecalculatePricing()
        {
            if (_suppressCalcEvents || _gridCalcBreakdown == null) return;
            PricingInput pi = ReadPricingInput();
            PricingResult r = AccountingEngine.CalculatePricing(pi);
            _lastPricingResult = r;
            string cur = Cur();

            if (!r.IsValid)
            {
                _lblCalcError.Text = r.ValidationMessage;
                _calcBreakdownBar.SetResult(r, cur);
                return;
            }
            _lblCalcError.Text = "";

            _kpiCalcNetProfit.SetData(
                Theme.FormatMoney(r.NetProfit, cur),
                string.Format("Batch ({0} u): {1}", r.Quantity, Theme.FormatMoney(r.BatchNetProfit, cur)),
                r.NetProfit >= 0m ? Theme.AccentGreen : Theme.AccentRed);

            _kpiCalcGrossMargin.SetData(
                Theme.FormatPct(r.GrossMarginPercent),
                string.Format("Markup: {0} | Gross: {1}", Theme.FormatPct(r.MarkupPercent), Theme.FormatMoney(r.GrossProfit, cur)),
                r.GrossMarginPercent >= 0m ? Theme.AccentBlue : Theme.AccentRed);

            _kpiCalcNetMargin.SetData(
                Theme.FormatPct(r.NetMarginPercent),
                string.Format("ROI on Cost: {0}", Theme.FormatPct(r.RoiOnCostPercent)),
                r.NetMarginPercent >= 0m ? Theme.AccentPurple : Theme.AccentRed);

            _kpiCalcFinalPrice.SetData(
                Theme.FormatMoney(r.FinalInvoicePrice, cur),
                string.Format("Net Excl Tax: {0} | Disc: {1}", Theme.FormatMoney(r.NetSellingPriceExclTax, cur), Theme.FormatPct(r.EffectiveDiscountPercent)),
                Theme.TextPrimary);

            _calcBreakdownBar.SetResult(r, cur);

            _gridCalcBreakdown.Rows.Clear();
            AddCalcRow("Landed Cost Price", Theme.FormatMoney(r.LandedCost, cur), Theme.FormatMoney(r.LandedCost * r.Quantity, cur), "Unit Cost + Freight + Customs", false);
            AddCalcRow("Total Unit Cost (incl. Overhead)", Theme.FormatMoney(r.TotalUnitCostWithOverhead, cur), Theme.FormatMoney(r.BatchCost, cur), "Landed Cost + Packaging/Overhead", false);
            AddCalcRow("List / Marked Price (MRP)", Theme.FormatMoney(r.ListPrice, cur), Theme.FormatMoney(r.ListPrice * r.Quantity, cur), pi.SolveMode == PricingSolveMode.FromListPrice ? "Input List Price" : "Solved Required List Price", true);
            AddCalcRow("Primary Discount", Theme.FormatMoney(-r.PrimaryDiscountAmount, cur), Theme.FormatMoney(-r.PrimaryDiscountAmount * r.Quantity, cur), pi.DiscountMode == DiscountMode.Percentage ? pi.PrimaryDiscountValue + "% off List" : "Flat Discount", false);
            if (r.SecondaryDiscountAmount > 0m)
            {
                AddCalcRow("Cash / Secondary Discount", Theme.FormatMoney(-r.SecondaryDiscountAmount, cur), Theme.FormatMoney(-r.SecondaryDiscountAmount * r.Quantity, cur), pi.SecondaryCashDiscountPercent + "% stacked on remainder", false);
            }
            AddCalcRow("Total Discount Given", Theme.FormatMoney(-r.TotalDiscountAmount, cur), Theme.FormatMoney(-r.BatchDiscount, cur), "Effective Discount: " + Theme.FormatPct(r.EffectiveDiscountPercent), false);
            AddCalcRow("Net Selling Price (Excl. Tax)", Theme.FormatMoney(r.NetSellingPriceExclTax, cur), Theme.FormatMoney(r.BatchRevenueExclTax, cur), "Recognized Sales Revenue", true);
            AddCalcRow("Tax / GST / VAT (" + pi.TaxRatePercent.ToString("0.##") + "%)", Theme.FormatMoney(r.TaxAmount, cur), Theme.FormatMoney(r.BatchTax, cur), pi.TaxMode == TaxPricingMode.TaxExclusive ? "Added on Net Price" : "Extracted from Discounted Price", false);
            AddCalcRow("Final Invoice Price (Tax-Incl.)", Theme.FormatMoney(r.FinalInvoicePrice, cur), Theme.FormatMoney(r.BatchInvoiceTotal, cur), "Total Payable by Customer", true);
            AddCalcRow("Payment / Marketplace Fees", Theme.FormatMoney(-r.PaymentFeeAmount, cur), Theme.FormatMoney(-r.BatchFees, cur), string.Format("{0}% of Invoice + {1}", pi.PaymentFeePercent, Theme.FormatMoney(pi.PaymentFeeFlat, cur)), false);
            AddCalcRow("Gross Profit (Revenue - Landed Cost)", Theme.FormatMoney(r.GrossProfit, cur), Theme.FormatMoney(r.GrossProfit * r.Quantity, cur), string.Format("Gross Margin: {0} | Markup: {1}", Theme.FormatPct(r.GrossMarginPercent), Theme.FormatPct(r.MarkupPercent)), true);
            AddCalcRow("Net Profit (After Overhead & Fees)", Theme.FormatMoney(r.NetProfit, cur), Theme.FormatMoney(r.BatchNetProfit, cur), string.Format("Net Margin: {0} | ROI: {1}", Theme.FormatPct(r.NetMarginPercent), Theme.FormatPct(r.RoiOnCostPercent)), true);
        }

        private void AddCalcRow(string metric, string unit, string batch, string formula, bool highlight)
        {
            int idx = _gridCalcBreakdown.Rows.Add(metric, unit, batch, formula);
            if (highlight)
            {
                _gridCalcBreakdown.Rows[idx].DefaultCellStyle.Font = Theme.FontLabelBold;
                _gridCalcBreakdown.Rows[idx].DefaultCellStyle.BackColor = Theme.SoftBlue;
            }
        }

        private void RefreshCalculatorProductDropdown()
        {
            _suppressCalcEvents = true;
            _cmbCalcProduct.Items.Clear();
            _cmbCalcProduct.Items.Add("-- Manual Entry --");
            for (int i = 0; i < _store.Products.Count; i++)
            {
                _cmbCalcProduct.Items.Add(_store.Products[i].Sku + " - " + _store.Products[i].Name);
            }
            _cmbCalcProduct.SelectedIndex = 0;
            _suppressCalcEvents = false;
        }

        private void LoadSelectedProductIntoCalculator()
        {
            if (_suppressCalcEvents) return;
            int idx = _cmbCalcProduct.SelectedIndex;
            if (idx <= 0 || idx - 1 >= _store.Products.Count) return;
            LoadProductIntoCalculator(_store.Products[idx - 1]);
        }

        private void LoadProductIntoCalculator(ProductItem p)
        {
            _suppressCalcEvents = true;
            _cmbSolveMode.SelectedIndex = 0;
            OnSolveModeChanged();
            _txtUnitCost.Text = p.UnitCost.ToString("0.00", CultureInfo.InvariantCulture);
            _txtFreight.Text = p.LandingCost.ToString("0.00", CultureInfo.InvariantCulture);
            _txtOtherLand.Text = "0.00";
            _txtUnitOverhead.Text = "0.00";
            _txtListOrTarget.Text = p.ListPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _cmbDiscMode.SelectedIndex = 0;
            OnDiscountModeChanged();
            _txtDisc1.Text = p.DefaultDiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtDisc2.Text = "0";
            _txtTaxRate.Text = p.TaxRatePercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtFeePct.Text = p.FeePercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtFeeFlat.Text = "0.00";
            _suppressCalcEvents = false;
            RecalculatePricing();
        }

        private void PostCalculatorAsSale()
        {
            if (_lastPricingResult == null || !_lastPricingResult.IsValid) return;
            PricingInput pi = ReadPricingInput();
            PricingResult r = _lastPricingResult;

            LedgerEntry e = new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.Sale,
                ReferenceNo = "INV-" + (_store.Ledger.Count + 1001),
                PartyName = "Walk-in / Customer",
                Category = "Sales",
                Description = _cmbCalcProduct.SelectedIndex > 0 ? _cmbCalcProduct.Text : "Calculated Product Sale",
                ProductSku = (_cmbCalcProduct.SelectedIndex > 0 && _cmbCalcProduct.SelectedIndex - 1 < _store.Products.Count)
                    ? _store.Products[_cmbCalcProduct.SelectedIndex - 1].Sku : "",
                Quantity = r.Quantity,
                UnitCostPrice = r.TotalUnitCostWithOverhead,
                UnitListPrice = r.ListPrice,
                DiscountPercent = r.EffectiveDiscountPercent,
                TaxRatePercent = pi.TaxRatePercent,
                TaxInclusive = (pi.TaxMode == TaxPricingMode.TaxInclusive),
                FeeAmount = r.BatchFees
            };
            OpenAddLedgerDialog(e);
        }

        private void SaveCalculatorAsProduct()
        {
            if (_lastPricingResult == null || !_lastPricingResult.IsValid) return;
            PricingInput pi = ReadPricingInput();
            PricingResult r = _lastPricingResult;
            ProductItem p = new ProductItem
            {
                Sku = "SKU-" + (_store.Products.Count + 1001),
                Name = "New Priced Product",
                Category = "General",
                UnitCost = pi.UnitCost,
                LandingCost = pi.FreightPerUnit + pi.OtherLandingCost + pi.UnitOverhead,
                ListPrice = r.ListPrice,
                DefaultDiscountPercent = r.EffectiveDiscountPercent,
                TaxRatePercent = pi.TaxRatePercent,
                FeePercent = pi.PaymentFeePercent,
                StockQty = pi.Quantity,
                ReorderLevel = 10
            };
            using (ProductDialog dlg = new ProductDialog(p, _store.Settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _store.Products.Add(dlg.Product);
                    PersistData();
                    RefreshAllViews();
                    MessageBox.Show("Product saved to catalog.", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void SendCalculatorToBreakEven()
        {
            if (_lastPricingResult == null || !_lastPricingResult.IsValid) return;
            _txtBeFixed.Text = _store.Settings.MonthlyFixedOverhead.ToString("0.00", CultureInfo.InvariantCulture);
            _txtBeVarCost.Text = (_lastPricingResult.TotalUnitCostWithOverhead + _lastPricingResult.PaymentFeeAmount).ToString("0.00", CultureInfo.InvariantCulture);
            _txtBeListPrice.Text = _lastPricingResult.ListPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _txtBeDiscPct.Text = _lastPricingResult.EffectiveDiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);
            RecalculateBreakEven();
            SwitchPage(2);
        }

        // ==================== PAGE 2: BREAK-EVEN & SENSITIVITY ====================
        private void BuildBreakEvenPage()
        {
            Panel page = CreatePagePanel();

            Panel inputCard = Theme.CreateCard("Break-Even & Cost-Volume-Profit Inputs");
            inputCard.Dock = DockStyle.Top;
            inputCard.Height = 88;
            Panel row = new Panel { Dock = DockStyle.Fill };
            inputCard.Controls.Add(row);
            inputCard.Controls.SetChildIndex(row, 0);

            int x = 4;
            _txtBeFixed = AddInlineInput(row, ref x, "Monthly Fixed Costs:", _store.Settings.MonthlyFixedOverhead.ToString("0.00", CultureInfo.InvariantCulture), 110);
            _txtBeVarCost = AddInlineInput(row, ref x, "Variable Cost/Unit:", "28.00", 95);
            _txtBeListPrice = AddInlineInput(row, ref x, "List Price/Unit:", "69.99", 95);
            _txtBeDiscPct = AddInlineInput(row, ref x, "Discount (%):", "10", 75);
            _txtBeProjUnits = AddInlineInput(row, ref x, "Projected Units/Mo:", "150", 85);

            TableLayoutPanel kpiRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 100, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 6, 0, 6) };
            for (int i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            _kpiBeUnits = new KpiCard("BREAK-EVEN UNITS", Theme.AccentBlue) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 0) };
            _kpiBeRev = new KpiCard("BREAK-EVEN REVENUE", Theme.AccentAmber) { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
            _kpiBeContrib = new KpiCard("CONTRIBUTION MARGIN", Theme.AccentPurple) { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
            _kpiBeProjProfit = new KpiCard("PROJECTED PROFIT", Theme.AccentGreen) { Dock = DockStyle.Fill, Margin = new Padding(6, 0, 0, 0) };
            kpiRow.Controls.Add(_kpiBeUnits, 0, 0);
            kpiRow.Controls.Add(_kpiBeRev, 1, 0);
            kpiRow.Controls.Add(_kpiBeContrib, 2, 0);
            kpiRow.Controls.Add(_kpiBeProjProfit, 3, 0);

            TableLayoutPanel split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));

            _beChart = new BreakEvenChartPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };

            Panel matrixCard = Theme.CreateCard("Discount Impact Matrix (How Discounts Affect Margin & Required Volume)");
            matrixCard.Dock = DockStyle.Fill;
            matrixCard.Margin = new Padding(4, 0, 0, 0);
            _gridBeSensitivity = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridBeSensitivity);
            _gridBeSensitivity.Columns.Add("Disc", "Discount %");
            _gridBeSensitivity.Columns.Add("EffPrice", "Net Price");
            _gridBeSensitivity.Columns.Add("ProfitUnit", "Contrib/Unit");
            _gridBeSensitivity.Columns.Add("Margin", "Margin %");
            _gridBeSensitivity.Columns.Add("BeUnits", "BE Units");
            _gridBeSensitivity.Columns.Add("VolNeeded", "Vol Needed for Same Profit");
            for (int c = 0; c < 6; c++) _gridBeSensitivity.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            matrixCard.Controls.Add(_gridBeSensitivity);
            matrixCard.Controls.SetChildIndex(_gridBeSensitivity, 0);

            split.Controls.Add(_beChart, 0, 0);
            split.Controls.Add(matrixCard, 1, 0);

            page.Controls.Add(split);
            page.Controls.Add(kpiRow);
            page.Controls.Add(inputCard);

            RecalculateBreakEven();
        }

        private TextBox AddInlineInput(Panel parent, ref int x, string label, string val, int width)
        {
            Label lbl = new Label { Text = label, Left = x, Top = 0, Width = width + 20, Font = Theme.FontSmall, ForeColor = Theme.TextSecondary };
            TextBox tb = new TextBox { Left = x, Top = 18, Width = width, Text = val };
            tb.TextChanged += delegate { RecalculateBreakEven(); };
            parent.Controls.Add(lbl);
            parent.Controls.Add(tb);
            x += width + 24;
            return tb;
        }

        private void RecalculateBreakEven()
        {
            if (_gridBeSensitivity == null) return;
            BreakEvenInput inp = new BreakEvenInput
            {
                FixedCosts = Math.Max(0m, Theme.ParseDecimal(_txtBeFixed.Text, 0m)),
                VariableCostPerUnit = Math.Max(0m, Theme.ParseDecimal(_txtBeVarCost.Text, 0m)),
                ListPrice = Math.Max(0m, Theme.ParseDecimal(_txtBeListPrice.Text, 0m)),
                DiscountPercent = AccountingEngine.Clamp(Theme.ParseDecimal(_txtBeDiscPct.Text, 0m), 0m, 100m),
                ProjectedUnits = Math.Max(0m, Theme.ParseDecimal(_txtBeProjUnits.Text, 0m))
            };

            BreakEvenResult res = AccountingEngine.CalculateBreakEven(inp);
            string cur = Cur();

            if (res.IsViable)
            {
                _kpiBeUnits.SetData(res.BreakEvenUnits.ToString("N1", CultureInfo.InvariantCulture) + " units",
                    "Safety Margin: " + Theme.FormatPct(res.MarginOfSafetyPercent), Theme.AccentBlue);
                _kpiBeRev.SetData(Theme.FormatMoney(res.BreakEvenRevenue, cur),
                    "Effective Price: " + Theme.FormatMoney(res.EffectiveSellingPrice, cur), Theme.TextPrimary);
            }
            else
            {
                _kpiBeUnits.SetData("Not Viable", "Price <= Variable Cost", Theme.AccentRed);
                _kpiBeRev.SetData("N/A", res.Message, Theme.AccentRed);
            }

            _kpiBeContrib.SetData(Theme.FormatMoney(res.ContributionMarginPerUnit, cur),
                "CM Ratio: " + Theme.FormatPct(res.ContributionMarginRatioPercent),
                res.ContributionMarginPerUnit > 0m ? Theme.AccentPurple : Theme.AccentRed);

            _kpiBeProjProfit.SetData(Theme.FormatMoney(res.ProjectedNetProfit, cur),
                "Proj. Revenue: " + Theme.FormatMoney(res.ProjectedRevenue, cur),
                res.ProjectedNetProfit >= 0m ? Theme.AccentGreen : Theme.AccentRed);

            _beChart.SetData(inp, res, cur);

            _gridBeSensitivity.Rows.Clear();
            for (int i = 0; i < res.SensitivityRows.Count; i++)
            {
                DiscountImpactRow r = res.SensitivityRows[i];
                string beStr = r.BreakEvenUnits >= 0m ? r.BreakEvenUnits.ToString("N0", CultureInfo.InvariantCulture) : "Never";
                string volStr = r.DiscountPercent == 0m ? "Baseline (0%)"
                    : (r.VolumeChangeNeededPercent == -9999m ? "Impossible (Loss)" : "+" + r.VolumeChangeNeededPercent.ToString("N1", CultureInfo.InvariantCulture) + "%");
                int rowIdx = _gridBeSensitivity.Rows.Add(
                    r.DiscountPercent.ToString("0") + "%",
                    Theme.FormatMoney(r.EffectivePrice, cur),
                    Theme.FormatMoney(r.ProfitPerUnit, cur),
                    Theme.FormatPct(r.GrossMarginPercent),
                    beStr,
                    volStr);
                if (r.ProfitPerUnit <= 0m)
                {
                    _gridBeSensitivity.Rows[rowIdx].DefaultCellStyle.ForeColor = Theme.AccentRed;
                }
            }
        }

        // ==================== PAGE 3: SALES & EXPENSE LEDGER ====================
        private void BuildLedgerPage()
        {
            Panel page = CreatePagePanel();

            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 44 };
            Button btnAdd = Theme.CreatePrimaryButton("+ New Transaction", 145);
            btnAdd.Left = 0; btnAdd.Top = 5;
            btnAdd.Click += delegate { OpenAddLedgerDialog(null); };

            Button btnEdit = Theme.CreateSecondaryButton("Edit", 75);
            btnEdit.Left = 154; btnEdit.Top = 5;
            btnEdit.Click += delegate { EditSelectedLedger(); };

            Button btnDel = Theme.CreateDangerButton("Delete", 80);
            btnDel.Left = 238; btnDel.Top = 5;
            btnDel.Click += delegate { DeleteSelectedLedger(); };

            Label lblType = new Label { Text = "Type:", Left = 336, Top = 11, Width = 42 };
            _cmbLedgerTypeFilter = new ComboBox { Left = 380, Top = 7, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbLedgerTypeFilter.Items.AddRange(new object[] { "All Types", "Sale", "Purchase", "Expense", "OtherIncome", "Quote", "CreditNote", "DebitNote" });
            _cmbLedgerTypeFilter.SelectedIndex = 0;
            _cmbLedgerTypeFilter.SelectedIndexChanged += delegate { RefreshLedgerGrid(); };

            Label lblSearch = new Label { Text = "Search:", Left = 514, Top = 11, Width = 54 };
            _txtLedgerSearch = new TextBox { Left = 570, Top = 7, Width = 190 };
            _txtLedgerSearch.TextChanged += delegate { RefreshLedgerGrid(); };

            Button btnExport = Theme.CreateSecondaryButton("Export CSV", 105);
            btnExport.Left = 775; btnExport.Top = 5;
            btnExport.Click += delegate { ExportLedgerCsv(); };

            toolbar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, lblType, _cmbLedgerTypeFilter, lblSearch, _txtLedgerSearch, btnExport });

            _lblLedgerSummary = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                Font = Theme.FontLabelBold,
                ForeColor = Theme.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            Panel card = Theme.CreateCard(null);
            card.Dock = DockStyle.Fill;
            _gridLedger = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridLedger);
            _gridLedger.Columns.Add("Id", "Id");
            _gridLedger.Columns["Id"].Visible = false;
            _gridLedger.Columns.Add("Date", "Date");
            _gridLedger.Columns.Add("Type", "Type");
            _gridLedger.Columns.Add("Ref", "Ref #");
            _gridLedger.Columns.Add("Party", "Customer / Vendor");
            _gridLedger.Columns.Add("Desc", "Description");
            _gridLedger.Columns.Add("Qty", "Qty");
            _gridLedger.Columns.Add("Net", "Net Excl. Tax");
            _gridLedger.Columns.Add("Disc", "Discount");
            _gridLedger.Columns.Add("Tax", "Tax");
            _gridLedger.Columns.Add("Total", "Invoice Total");
            _gridLedger.Columns.Add("Cogs", "COGS");
            _gridLedger.Columns.Add("Profit", "Net Profit/Impact");

            _gridLedger.Columns["Date"].FillWeight = 11;
            _gridLedger.Columns["Type"].FillWeight = 9;
            _gridLedger.Columns["Ref"].FillWeight = 10;
            _gridLedger.Columns["Party"].FillWeight = 14;
            _gridLedger.Columns["Desc"].FillWeight = 18;
            _gridLedger.Columns["Qty"].FillWeight = 6;
            for (int c = 6; c <= 12; c++) _gridLedger.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _gridLedger.DoubleClick += delegate { EditSelectedLedger(); };

            card.Controls.Add(_gridLedger);
            page.Controls.Add(card);
            page.Controls.Add(_lblLedgerSummary);
            page.Controls.Add(toolbar);
        }

        private void RefreshLedgerGrid()
        {
            if (_gridLedger == null) return;
            _gridLedger.Rows.Clear();

            string filterType = _cmbLedgerTypeFilter.SelectedIndex > 0 ? _cmbLedgerTypeFilter.SelectedItem.ToString() : "";
            string q = (_txtLedgerSearch.Text ?? "").Trim().ToLowerInvariant();
            string cur = Cur();

            List<LedgerEntry> sorted = new List<LedgerEntry>(_store.Ledger);
            sorted.Sort(delegate(LedgerEntry a, LedgerEntry b) { return b.Date.CompareTo(a.Date); });

            int count = 0;
            decimal sumNetSales = 0m;
            decimal sumOutflow = 0m;
            decimal sumProfit = 0m;

            for (int i = 0; i < sorted.Count; i++)
            {
                LedgerEntry e = sorted[i];
                if (!string.IsNullOrEmpty(filterType) && !string.Equals(e.EntryType.ToString(), filterType, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(q))
                {
                    string hay = (e.ReferenceNo + " " + e.PartyName + " " + e.Category + " " + e.Description + " " + e.ProductSku).ToLowerInvariant();
                    if (!hay.Contains(q)) continue;
                }

                count++;
                if (e.EntryType == LedgerEntryType.Sale || e.EntryType == LedgerEntryType.OtherIncome)
                    sumNetSales += e.NetAmountExclTax;
                else
                    sumOutflow += e.TotalAmount;
                sumProfit += e.ProfitAmount;

                int r = _gridLedger.Rows.Add(
                    e.Id,
                    e.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    e.EntryType.ToString(),
                    e.ReferenceNo,
                    e.PartyName,
                    e.Description,
                    e.Quantity.ToString("0.##", CultureInfo.InvariantCulture),
                    Theme.FormatMoney(e.NetAmountExclTax, cur),
                    Theme.FormatMoney(e.DiscountAmount, cur),
                    Theme.FormatMoney(e.TaxAmount, cur),
                    Theme.FormatMoney(e.TotalAmount, cur),
                    Theme.FormatMoney(e.CogsAmount, cur),
                    Theme.FormatMoney(e.ProfitAmount, cur));

                if (e.ProfitAmount > 0m) _gridLedger.Rows[r].Cells["Profit"].Style.ForeColor = Theme.AccentGreen;
                else if (e.ProfitAmount < 0m) _gridLedger.Rows[r].Cells["Profit"].Style.ForeColor = Theme.AccentRed;
            }

            _lblLedgerSummary.Text = string.Format(
                "Showing {0} entries   |   Net Sales/Income: {1}   |   Purchases/Expenses: {2}   |   Net Profit Impact: {3}",
                count, Theme.FormatMoney(sumNetSales, cur), Theme.FormatMoney(sumOutflow, cur), Theme.FormatMoney(sumProfit, cur));
        }

        private void OpenAddLedgerDialog(LedgerEntry prefill)
        {
            using (LedgerEntryDialog dlg = new LedgerEntryDialog(prefill, _store.Products, _store.Parties, _store.Settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _store.Ledger.Add(dlg.Entry);
                    if (dlg.UpdateInventoryStock && dlg.Entry.EntryType != LedgerEntryType.Quote)
                    {
                        AdjustStock(dlg.Entry.ProductSku, dlg.Entry.EntryType, (int)Math.Round(dlg.Entry.Quantity));
                    }
                    PersistData();
                    RefreshAllViews();
                }
            }
        }

        private void EditSelectedLedger()
        {
            if (_gridLedger.SelectedRows.Count == 0) return;
            string id = _gridLedger.SelectedRows[0].Cells["Id"].Value.ToString();
            LedgerEntry found = null;
            int idx = -1;
            for (int i = 0; i < _store.Ledger.Count; i++)
            {
                if (_store.Ledger[i].Id == id) { found = _store.Ledger[i]; idx = i; break; }
            }
            if (found == null) return;
            using (LedgerEntryDialog dlg = new LedgerEntryDialog(found, _store.Products, _store.Parties, _store.Settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _store.Ledger[idx] = dlg.Entry;
                    PersistData();
                    RefreshAllViews();
                }
            }
        }

        private void DeleteSelectedLedger()
        {
            if (_gridLedger.SelectedRows.Count == 0) return;
            string id = _gridLedger.SelectedRows[0].Cells["Id"].Value.ToString();
            if (MessageBox.Show("Delete selected transaction?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            for (int i = 0; i < _store.Ledger.Count; i++)
            {
                if (_store.Ledger[i].Id == id) { _store.Ledger.RemoveAt(i); break; }
            }
            PersistData();
            RefreshAllViews();
        }

        private void AdjustStock(string sku, LedgerEntryType type, int qty)
        {
            for (int i = 0; i < _store.Products.Count; i++)
            {
                if (string.Equals(_store.Products[i].Sku, sku, StringComparison.OrdinalIgnoreCase))
                {
                    if (type == LedgerEntryType.Sale || type == LedgerEntryType.DebitNote)
                    {
                        _store.Products[i].StockQty = Math.Max(0, _store.Products[i].StockQty - qty);
                    }
                    else if (type == LedgerEntryType.Purchase || type == LedgerEntryType.CreditNote)
                    {
                        _store.Products[i].StockQty += qty;
                    }
                    break;
                }
            }
        }

        // ==================== PAGE 4: PRODUCTS & INVENTORY ====================
        private void BuildProductsPage()
        {
            Panel page = CreatePagePanel();

            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 44 };
            Button btnAdd = Theme.CreatePrimaryButton("+ Add Product", 125);
            btnAdd.Left = 0; btnAdd.Top = 5;
            btnAdd.Click += delegate { AddProduct(); };

            Button btnEdit = Theme.CreateSecondaryButton("Edit", 70);
            btnEdit.Left = 133; btnEdit.Top = 5;
            btnEdit.Click += delegate { EditSelectedProduct(); };

            Button btnDel = Theme.CreateDangerButton("Delete", 75);
            btnDel.Left = 211; btnDel.Top = 5;
            btnDel.Click += delegate { DeleteSelectedProduct(); };

            Button btnCalc = Theme.CreateSecondaryButton("Load in Calculator", 145);
            btnCalc.Left = 296; btnCalc.Top = 5;
            btnCalc.Click += delegate
            {
                ProductItem p = GetSelectedProduct();
                if (p != null) { LoadProductIntoCalculator(p); SwitchPage(1); }
            };

            Button btnQuickSale = Theme.CreateSecondaryButton("Quick Sale", 105);
            btnQuickSale.Left = 450; btnQuickSale.Top = 5;
            btnQuickSale.Click += delegate
            {
                ProductItem p = GetSelectedProduct();
                if (p != null)
                {
                    LedgerEntry e = new LedgerEntry
                    {
                        Date = DateTime.Today,
                        EntryType = LedgerEntryType.Sale,
                        ReferenceNo = "INV-" + (_store.Ledger.Count + 1001),
                        Category = p.Category,
                        Description = p.Name,
                        ProductSku = p.Sku,
                        Quantity = 1m,
                        UnitCostPrice = p.TotalCostPrice,
                        UnitListPrice = p.ListPrice,
                        DiscountPercent = p.DefaultDiscountPercent,
                        TaxRatePercent = p.TaxRatePercent
                    };
                    OpenAddLedgerDialog(e);
                }
            };

            _txtProdSearch = new TextBox { Left = 570, Top = 7, Width = 175 };
            _txtProdSearch.TextChanged += delegate { RefreshProductsGrid(); };

            Button btnExport = Theme.CreateSecondaryButton("Export CSV", 100);
            btnExport.Left = 758; btnExport.Top = 5;
            btnExport.Click += delegate { ExportProductsCsv(); };

            toolbar.Controls.AddRange(new Control[] { btnAdd, btnEdit, btnDel, btnCalc, btnQuickSale, _txtProdSearch, btnExport });

            _lblProdSummary = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                Font = Theme.FontLabelBold,
                ForeColor = Theme.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft
            };

            Panel card = Theme.CreateCard(null);
            card.Dock = DockStyle.Fill;
            _gridProducts = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridProducts);
            _gridProducts.Columns.Add("Id", "Id");
            _gridProducts.Columns["Id"].Visible = false;
            _gridProducts.Columns.Add("Sku", "SKU");
            _gridProducts.Columns.Add("Name", "Product Name");
            _gridProducts.Columns.Add("Category", "Category");
            _gridProducts.Columns.Add("Cost", "Landed Cost");
            _gridProducts.Columns.Add("List", "List Price");
            _gridProducts.Columns.Add("Disc", "Disc %");
            _gridProducts.Columns.Add("NetSell", "Net Sell");
            _gridProducts.Columns.Add("Margin", "Gross Margin");
            _gridProducts.Columns.Add("Markup", "Markup %");
            _gridProducts.Columns.Add("Stock", "Stock");
            _gridProducts.Columns.Add("Val", "Stock Value");

            _gridProducts.Columns["Name"].FillWeight = 20;
            for (int c = 4; c <= 11; c++) _gridProducts.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _gridProducts.DoubleClick += delegate { EditSelectedProduct(); };

            card.Controls.Add(_gridProducts);
            page.Controls.Add(card);
            page.Controls.Add(_lblProdSummary);
            page.Controls.Add(toolbar);
        }

        private void RefreshProductsGrid()
        {
            if (_gridProducts == null) return;
            _gridProducts.Rows.Clear();
            string q = (_txtProdSearch.Text ?? "").Trim().ToLowerInvariant();
            string cur = Cur();

            int totalSkus = 0;
            int totalUnits = 0;
            decimal totalCostVal = 0m;
            decimal totalRetailVal = 0m;
            int lowStock = 0;

            for (int i = 0; i < _store.Products.Count; i++)
            {
                ProductItem p = _store.Products[i];
                if (!string.IsNullOrEmpty(q))
                {
                    string hay = (p.Sku + " " + p.Name + " " + p.Category).ToLowerInvariant();
                    if (!hay.Contains(q)) continue;
                }

                PricingResult pr = AccountingEngine.CalculatePricing(new PricingInput
                {
                    SolveMode = PricingSolveMode.FromListPrice,
                    UnitCost = p.UnitCost,
                    FreightPerUnit = p.LandingCost,
                    ListPrice = p.ListPrice,
                    DiscountMode = DiscountMode.Percentage,
                    PrimaryDiscountValue = p.DefaultDiscountPercent,
                    TaxRatePercent = p.TaxRatePercent,
                    PaymentFeePercent = p.FeePercent
                });

                decimal stockVal = p.StockQty * p.TotalCostPrice;
                totalSkus++;
                totalUnits += p.StockQty;
                totalCostVal += stockVal;
                totalRetailVal += p.StockQty * pr.NetSellingPriceExclTax;
                if (p.StockQty <= p.ReorderLevel) lowStock++;

                int r = _gridProducts.Rows.Add(
                    p.Id,
                    p.Sku,
                    p.Name,
                    p.Category,
                    Theme.FormatMoney(p.TotalCostPrice, cur),
                    Theme.FormatMoney(p.ListPrice, cur),
                    p.DefaultDiscountPercent.ToString("0.##") + "%",
                    Theme.FormatMoney(pr.NetSellingPriceExclTax, cur),
                    Theme.FormatPct(pr.GrossMarginPercent),
                    Theme.FormatPct(pr.MarkupPercent),
                    p.StockQty.ToString(),
                    Theme.FormatMoney(stockVal, cur));

                if (p.StockQty <= p.ReorderLevel)
                {
                    _gridProducts.Rows[r].Cells["Stock"].Style.BackColor = Theme.SoftRed;
                    _gridProducts.Rows[r].Cells["Stock"].Style.ForeColor = Theme.AccentRed;
                    _gridProducts.Rows[r].Cells["Stock"].Style.Font = Theme.FontLabelBold;
                }
            }

            _lblProdSummary.Text = string.Format(
                "SKUs: {0}   |   Units in Stock: {1}   |   Inventory Cost Value: {2}   |   Net Retail Potential: {3}   |   Low Stock Items: {4}",
                totalSkus, totalUnits, Theme.FormatMoney(totalCostVal, cur), Theme.FormatMoney(totalRetailVal, cur), lowStock);
        }

        private ProductItem GetSelectedProduct()
        {
            if (_gridProducts.SelectedRows.Count == 0) return null;
            string id = _gridProducts.SelectedRows[0].Cells["Id"].Value.ToString();
            for (int i = 0; i < _store.Products.Count; i++)
            {
                if (_store.Products[i].Id == id) return _store.Products[i];
            }
            return null;
        }

        private void AddProduct()
        {
            using (ProductDialog dlg = new ProductDialog(null, _store.Settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _store.Products.Add(dlg.Product);
                    PersistData();
                    RefreshAllViews();
                }
            }
        }

        private void EditSelectedProduct()
        {
            ProductItem p = GetSelectedProduct();
            if (p == null) return;
            int idx = _store.Products.IndexOf(p);
            using (ProductDialog dlg = new ProductDialog(p, _store.Settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _store.Products[idx] = dlg.Product;
                    PersistData();
                    RefreshAllViews();
                }
            }
        }

        private void DeleteSelectedProduct()
        {
            ProductItem p = GetSelectedProduct();
            if (p == null) return;
            if (MessageBox.Show("Delete product " + p.Name + "?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _store.Products.Remove(p);
            PersistData();
            RefreshAllViews();
        }

        // ==================== PAGE 5: TAX, LOANS & RATIOS ====================
        private void BuildToolkitPage()
        {
            Panel page = CreatePagePanel();

            TableLayoutPanel grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            page.Controls.Add(grid);

            // Col 0: Tax Splitter + Ratios
            Panel col0 = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
            grid.Controls.Add(col0, 0, 0);

            Panel taxCard = Theme.CreateCard("Tax / GST / VAT Inclusive-Exclusive");
            taxCard.Dock = DockStyle.Top;
            taxCard.Height = 250;
            Panel tp = new Panel { Dock = DockStyle.Fill };
            taxCard.Controls.Add(tp);
            taxCard.Controls.SetChildIndex(tp, 0);

            int y = 4;
            _txtToolTaxAmt = new TextBox { Left = 130, Top = y, Width = 165, Text = "1000.00" };
            _txtToolTaxAmt.TextChanged += delegate { RecalcToolkitTax(); };
            AddFormRowSmall(tp, ref y, "Amount:", _txtToolTaxAmt);

            _txtToolTaxRate = new TextBox { Left = 130, Top = y, Width = 165, Text = "18" };
            _txtToolTaxRate.TextChanged += delegate { RecalcToolkitTax(); };
            AddFormRowSmall(tp, ref y, "Tax Rate (%):", _txtToolTaxRate);

            _cmbToolTaxMode = new ComboBox { Left = 130, Top = y, Width = 165, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbToolTaxMode.Items.AddRange(new object[] { "Tax-Exclusive (Add)", "Tax-Inclusive (Extract)" });
            _cmbToolTaxMode.SelectedIndex = 1;
            _cmbToolTaxMode.SelectedIndexChanged += delegate { RecalcToolkitTax(); };
            AddFormRowSmall(tp, ref y, "Calculation:", _cmbToolTaxMode);

            _lblToolTaxResult = new Label { Left = 4, Top = y + 6, Width = 310, Height = 96, Font = Theme.FontMono };
            tp.Controls.Add(_lblToolTaxResult);

            Panel ratioCard = Theme.CreateCard("Live Business Financial Ratios");
            ratioCard.Dock = DockStyle.Fill;
            _gridRatios = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridRatios);
            _gridRatios.Columns.Add("Ratio", "Financial Ratio");
            _gridRatios.Columns.Add("Val", "Value");
            _gridRatios.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            ratioCard.Controls.Add(_gridRatios);
            ratioCard.Controls.SetChildIndex(_gridRatios, 0);

            col0.Controls.Add(ratioCard);
            col0.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            col0.Controls.Add(taxCard);

            // Col 1: Loan / EMI
            Panel loanCard = Theme.CreateCard("Business Loan & EMI Amortization");
            loanCard.Dock = DockStyle.Fill;
            loanCard.Margin = new Padding(4, 0, 4, 0);
            grid.Controls.Add(loanCard, 1, 0);

            Panel loanTop = new Panel { Dock = DockStyle.Top, Height = 158 };
            int ly = 4;
            _txtLoanPrincipal = new TextBox { Left = 140, Top = ly, Width = 165, Text = "25000" };
            _txtLoanPrincipal.TextChanged += delegate { RecalcLoan(); };
            AddFormRowSmall(loanTop, ref ly, "Loan Principal:", _txtLoanPrincipal);

            _txtLoanRate = new TextBox { Left = 140, Top = ly, Width = 165, Text = "8.5" };
            _txtLoanRate.TextChanged += delegate { RecalcLoan(); };
            AddFormRowSmall(loanTop, ref ly, "Annual Rate (%):", _txtLoanRate);

            _txtLoanMonths = new TextBox { Left = 140, Top = ly, Width = 165, Text = "24" };
            _txtLoanMonths.TextChanged += delegate { RecalcLoan(); };
            AddFormRowSmall(loanTop, ref ly, "Tenure (Months):", _txtLoanMonths);

            _lblLoanSummary = new Label { Left = 4, Top = ly + 4, Width = 340, Height = 46, Font = Theme.FontLabelBold, ForeColor = Theme.AccentBlue };
            loanTop.Controls.Add(_lblLoanSummary);

            _gridLoanSchedule = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridLoanSchedule);
            _gridLoanSchedule.Columns.Add("Mo", "Mo");
            _gridLoanSchedule.Columns.Add("Emi", "EMI");
            _gridLoanSchedule.Columns.Add("Prin", "Principal");
            _gridLoanSchedule.Columns.Add("Int", "Interest");
            _gridLoanSchedule.Columns.Add("Bal", "Balance");
            _gridLoanSchedule.Columns[0].FillWeight = 12;
            for (int c = 1; c <= 4; c++) _gridLoanSchedule.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            loanCard.Controls.Add(_gridLoanSchedule);
            loanCard.Controls.Add(loanTop);
            loanCard.Controls.SetChildIndex(_gridLoanSchedule, 0);

            // Col 2: Depreciation
            Panel depCard = Theme.CreateCard("Asset Depreciation Schedule");
            depCard.Dock = DockStyle.Fill;
            depCard.Margin = new Padding(8, 0, 0, 0);
            grid.Controls.Add(depCard, 2, 0);

            Panel depTop = new Panel { Dock = DockStyle.Top, Height = 140 };
            int dy = 4;
            _txtDepCost = new TextBox { Left = 140, Top = dy, Width = 165, Text = "15000" };
            _txtDepCost.TextChanged += delegate { RecalcDep(); };
            AddFormRowSmall(depTop, ref dy, "Asset Cost:", _txtDepCost);

            _txtDepSalvage = new TextBox { Left = 140, Top = dy, Width = 165, Text = "1500" };
            _txtDepSalvage.TextChanged += delegate { RecalcDep(); };
            AddFormRowSmall(depTop, ref dy, "Salvage Value:", _txtDepSalvage);

            _txtDepYears = new TextBox { Left = 140, Top = dy, Width = 165, Text = "5" };
            _txtDepYears.TextChanged += delegate { RecalcDep(); };
            AddFormRowSmall(depTop, ref dy, "Useful Life (Yrs):", _txtDepYears);

            _cmbDepMethod = new ComboBox { Left = 140, Top = dy, Width = 165, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbDepMethod.Items.AddRange(new object[] { "Straight-Line", "Reducing Balance" });
            _cmbDepMethod.SelectedIndex = 0;
            _cmbDepMethod.SelectedIndexChanged += delegate { RecalcDep(); };
            AddFormRowSmall(depTop, ref dy, "Method:", _cmbDepMethod);

            _gridDepSchedule = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridDepSchedule);
            _gridDepSchedule.Columns.Add("Yr", "Yr");
            _gridDepSchedule.Columns.Add("Open", "Opening");
            _gridDepSchedule.Columns.Add("Dep", "Depr.");
            _gridDepSchedule.Columns.Add("Accum", "Accum.");
            _gridDepSchedule.Columns.Add("Close", "Closing");
            _gridDepSchedule.Columns[0].FillWeight = 12;
            for (int c = 1; c <= 4; c++) _gridDepSchedule.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;

            depCard.Controls.Add(_gridDepSchedule);
            depCard.Controls.Add(depTop);
            depCard.Controls.SetChildIndex(_gridDepSchedule, 0);

            RecalcToolkitTax();
            RecalcLoan();
            RecalcDep();
            RefreshRatios();
        }

        private void AddFormRowSmall(Panel parent, ref int y, string label, Control ctrl)
        {
            Label lbl = new Label { Text = label, Left = 4, Top = y + 4, Width = 132 };
            parent.Controls.Add(lbl);
            parent.Controls.Add(ctrl);
            y += 30;
        }

        private void RecalcToolkitTax()
        {
            if (_lblToolTaxResult == null) return;
            decimal amt = Math.Max(0m, Theme.ParseDecimal(_txtToolTaxAmt.Text, 0m));
            decimal rate = Math.Max(0m, Theme.ParseDecimal(_txtToolTaxRate.Text, 0m));
            bool inc = _cmbToolTaxMode.SelectedIndex == 1;
            decimal net, tax, gross;
            AccountingEngine.SplitTax(amt, rate, inc, out net, out tax, out gross);
            string cur = Cur();
            _lblToolTaxResult.Text = string.Format(
                "Pre-Tax (Net):   {0}\r\n" +
                "Total Tax ({1:0.##}%): {2}\r\n" +
                "Split (50% / 50%): {3} + {3}\r\n" +
                "Gross Total:     {4}",
                Theme.FormatMoney(net, cur), rate, Theme.FormatMoney(tax, cur),
                Theme.FormatMoney(AccountingEngine.Round2(tax / 2m), cur), Theme.FormatMoney(gross, cur));
        }

        private void RecalcLoan()
        {
            if (_gridLoanSchedule == null) return;
            decimal p = Math.Max(0m, Theme.ParseDecimal(_txtLoanPrincipal.Text, 0m));
            decimal r = Math.Max(0m, Theme.ParseDecimal(_txtLoanRate.Text, 0m));
            int m = Math.Max(1, Math.Min(360, (int)Theme.ParseDecimal(_txtLoanMonths.Text, 12m)));
            LoanResult res = AccountingEngine.CalculateLoan(p, r, m);
            string cur = Cur();

            _lblLoanSummary.Text = string.Format("Monthly EMI: {0}   |   Total Interest: {1}\r\nTotal Payable: {2}",
                Theme.FormatMoney(res.MonthlyEmi, cur), Theme.FormatMoney(res.TotalInterest, cur), Theme.FormatMoney(res.TotalPayment, cur));

            _gridLoanSchedule.Rows.Clear();
            for (int i = 0; i < res.Schedule.Count; i++)
            {
                LoanScheduleRow row = res.Schedule[i];
                _gridLoanSchedule.Rows.Add(row.Month, Theme.FormatMoney(row.Emi, cur),
                    Theme.FormatMoney(row.PrincipalPaid, cur), Theme.FormatMoney(row.InterestPaid, cur),
                    Theme.FormatMoney(row.RemainingBalance, cur));
            }
        }

        private void RecalcDep()
        {
            if (_gridDepSchedule == null) return;
            decimal cost = Math.Max(0m, Theme.ParseDecimal(_txtDepCost.Text, 0m));
            decimal salv = Math.Max(0m, Theme.ParseDecimal(_txtDepSalvage.Text, 0m));
            int yrs = Math.Max(1, Math.Min(50, (int)Theme.ParseDecimal(_txtDepYears.Text, 5m)));
            DepreciationMethod method = _cmbDepMethod.SelectedIndex == 0 ? DepreciationMethod.StraightLine : DepreciationMethod.ReducingBalance;
            List<DepreciationRow> rows = AccountingEngine.CalculateDepreciation(cost, salv, yrs, method);
            string cur = Cur();

            _gridDepSchedule.Rows.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                DepreciationRow r = rows[i];
                _gridDepSchedule.Rows.Add(r.Year, Theme.FormatMoney(r.OpeningValue, cur),
                    Theme.FormatMoney(r.DepreciationExpense, cur), Theme.FormatMoney(r.AccumulatedDepreciation, cur),
                    Theme.FormatMoney(r.ClosingBookValue, cur));
            }
        }

        private void RefreshRatios()
        {
            if (_gridRatios == null) return;
            FinancialSummary s = AccountingEngine.Summarize(_store, null, null);
            string cur = Cur();
            decimal avgDisc = s.GrossSalesAtList > 0m ? (s.TotalDiscountsGiven / s.GrossSalesAtList) * 100m : 0m;
            decimal opexRatio = s.TotalRevenue > 0m ? (s.TotalOperatingExpenses / s.TotalRevenue) * 100m : 0m;
            decimal feeRatio = s.TotalRevenue > 0m ? (s.TotalPaymentFees / s.TotalRevenue) * 100m : 0m;
            decimal invTurn = s.InventoryCostValuation > 0m ? (s.TotalCogs / s.InventoryCostValuation) : 0m;

            _gridRatios.Rows.Clear();
            _gridRatios.Rows.Add("Gross Profit Margin", Theme.FormatPct(s.GrossMarginPercent));
            _gridRatios.Rows.Add("Net Operating Margin", Theme.FormatPct(s.NetProfitMarginPercent));
            _gridRatios.Rows.Add("Average Sales Discount", Theme.FormatPct(avgDisc));
            _gridRatios.Rows.Add("Operating Expense Ratio", Theme.FormatPct(opexRatio));
            _gridRatios.Rows.Add("Payment Fee Burden", Theme.FormatPct(feeRatio));
            _gridRatios.Rows.Add("Inventory Turnover (COGS/Inv)", invTurn.ToString("N2", CultureInfo.InvariantCulture) + "x");
            _gridRatios.Rows.Add("Potential Inventory Markup", s.InventoryCostValuation > 0m
                ? Theme.FormatPct(((s.InventoryRetailValuation - s.InventoryCostValuation) / s.InventoryCostValuation) * 100m) : "0.00%");
            _gridRatios.Rows.Add("Net Tax Liability", Theme.FormatMoney(s.NetTaxLiability, cur));
        }

        // ==================== PAGE 6: INDIA TAX & GST ITC ====================
        private void BuildIndiaTaxPage()
        {
            Panel page = CreatePagePanel();
            TableLayoutPanel split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            page.Controls.Add(split);

            Panel leftCard = Theme.CreateCard("India Income Tax & Benefits Planner (FY 2025-26)");
            leftCard.Dock = DockStyle.Fill;
            leftCard.Margin = new Padding(0, 0, 8, 0);
            Panel form = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            leftCard.Controls.Add(form);
            leftCard.Controls.SetChildIndex(form, 0);
            split.Controls.Add(leftCard, 0, 0);

            int y = 8;
            _cmbItEntity = new ComboBox { Left = 200, Top = y, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbItEntity.Items.AddRange(new object[] { "sec115baa", "sec115bab", "domestic_25", "domestic_30", "llp_firm", "prop_new_115bac", "prop_old" });
            _cmbItEntity.SelectedIndex = 0;
            _cmbItEntity.SelectedIndexChanged += delegate { RecalcIndiaTax(); };
            form.Controls.Add(new Label { Text = "Entity Regime:", Left = 6, Top = y + 4, Width = 190 });
            form.Controls.Add(_cmbItEntity);
            y += 32;

            _txtItTurnover = AddItNum(form, ref y, "Annual Turnover (INR):", "4500000");
            _txtItProfit = AddItNum(form, ref y, "Net Book Profit (INR):", "1250000");
            _txtItDigital = AddItNum(form, ref y, "Digital Receipts (% for 44AD):", "95");
            _txtItDepShield = AddItNum(form, ref y, "Sec 32 Addl. Depr. Shield:", "85000");
            _txtIt80Jjaa = AddItNum(form, ref y, "Sec 80JJAA Staff Deduction:", "90000");

            _cmbItPresumptive = new ComboBox { Left = 200, Top = y, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbItPresumptive.Items.AddRange(new object[] { "none", "44ad", "44ada" });
            _cmbItPresumptive.SelectedIndex = 0;
            _cmbItPresumptive.SelectedIndexChanged += delegate { RecalcIndiaTax(); };
            form.Controls.Add(new Label { Text = "Presumptive (44AD/44ADA):", Left = 6, Top = y + 4, Width = 190 });
            form.Controls.Add(_cmbItPresumptive);
            y += 32;

            _txtIt80C = AddItNum(form, ref y, "Sec 80C (Old Regime max 1.5L):", "150000");
            _txtIt80D = AddItNum(form, ref y, "Sec 80D Health (Old max 1L):", "25000");

            _chkIt80Iac = new CheckBox { Text = "DPIIT Startup Tax Holiday (Sec 80-IAC)", Left = 200, Top = y, Width = 280 };
            _chkIt80Iac.CheckedChanged += delegate { RecalcIndiaTax(); };
            form.Controls.Add(_chkIt80Iac);
            y += 30;

            Button btnSync = Theme.CreatePrimaryButton("Sync Turnover & Profit from Ledger", 260);
            btnSync.Left = 200;
            btnSync.Top = y;
            btnSync.Click += delegate
            {
                FinancialSummary sum = AccountingEngine.Summarize(_store, null, null);
                _txtItTurnover.Text = Math.Round(sum.NetSalesRevenue).ToString("0", CultureInfo.InvariantCulture);
                _txtItProfit.Text = Math.Max(0m, Math.Round(sum.NetOperatingProfit)).ToString("0", CultureInfo.InvariantCulture);
                RecalcIndiaTax();
            };
            form.Controls.Add(btnSync);

            Panel rightPanel = new Panel { Dock = DockStyle.Fill };
            split.Controls.Add(rightPanel, 1, 0);

            Panel taxOutCard = Theme.CreateCard("Computed Income Tax & Tax Savings");
            taxOutCard.Dock = DockStyle.Top;
            taxOutCard.Height = 260;
            _lblItResult = new Label { Dock = DockStyle.Fill, Font = Theme.FontMono, ForeColor = Theme.TextPrimary };
            taxOutCard.Controls.Add(_lblItResult);
            taxOutCard.Controls.SetChildIndex(_lblItResult, 0);

            Panel gstCard = Theme.CreateCard("GST ITC Register (CGST / SGST / IGST / RCM)");
            gstCard.Dock = DockStyle.Fill;
            _lblGstRegister = new Label { Dock = DockStyle.Fill, Font = Theme.FontMono, ForeColor = Theme.TextPrimary };
            gstCard.Controls.Add(_lblGstRegister);
            gstCard.Controls.SetChildIndex(_lblGstRegister, 0);

            rightPanel.Controls.Add(gstCard);
            rightPanel.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            rightPanel.Controls.Add(taxOutCard);
        }

        private TextBox AddItNum(Panel parent, ref int y, string label, string val)
        {
            parent.Controls.Add(new Label { Text = label, Left = 6, Top = y + 4, Width = 190 });
            TextBox tb = new TextBox { Left = 200, Top = y, Width = 280, Text = val };
            tb.TextChanged += delegate { RecalcIndiaTax(); };
            parent.Controls.Add(tb);
            y += 32;
            return tb;
        }

        private void RecalcIndiaTax()
        {
            if (_lblItResult == null) return;
            IndianTaxInput inp = new IndianTaxInput
            {
                EntityType = _cmbItEntity.SelectedItem != null ? _cmbItEntity.SelectedItem.ToString() : "sec115baa",
                AnnualTurnover = Math.Max(0m, Theme.ParseDecimal(_txtItTurnover.Text, 0m)),
                BookProfit = Theme.ParseDecimal(_txtItProfit.Text, 0m),
                DigitalReceiptsPercent = Math.Max(0m, Theme.ParseDecimal(_txtItDigital.Text, 95m)),
                DepreciationShield = Math.Max(0m, Theme.ParseDecimal(_txtItDepShield.Text, 0m)),
                Sec80JJAA = Math.Max(0m, Theme.ParseDecimal(_txtIt80Jjaa.Text, 0m)),
                UsePresumptive = _cmbItPresumptive.SelectedIndex > 0,
                PresumptiveScheme = _cmbItPresumptive.SelectedIndex == 2 ? "44ada" : "44ad",
                IsStartup80IAC = _chkIt80Iac.Checked,
                Sec80C = Math.Max(0m, Theme.ParseDecimal(_txtIt80C.Text, 0m)),
                Sec80D = Math.Max(0m, Theme.ParseDecimal(_txtIt80D.Text, 0m))
            };
            IndianTaxResult r = AccountingEngine.CalculateIndianCompanyTax(inp);
            string cur = Cur();
            _lblItResult.Text = string.Format(
                "{0}\r\n----------------------------------------------------\r\n" +
                "Base Income:        {1,-15}  Deductions: {2}\r\n" +
                "Net Taxable Income: {3,-15}  Base Tax:   {4}\r\n" +
                "Sec 87A Rebate:     {5,-15}  Surcharge:  {6}\r\n" +
                "4% Health&Ed Cess:  {7,-15}  Effective:  {8}\r\n" +
                "TOTAL TAX PAYABLE:  {9,-15}  Tax Saved:  {10}\r\n\r\n" +
                "{11} (Presumptive: {12})",
                r.RegimeTitle,
                Theme.FormatMoney(r.BaseIncome, cur), Theme.FormatMoney(r.DeductionsApplied, cur),
                Theme.FormatMoney(r.TaxableIncome, cur), Theme.FormatMoney(r.BaseTax, cur),
                Theme.FormatMoney(r.Rebate87A, cur), Theme.FormatMoney(r.Surcharge, cur),
                Theme.FormatMoney(r.Cess, cur), Theme.FormatPct(r.EffectiveRatePercent),
                Theme.FormatMoney(r.TotalTax, cur), Theme.FormatMoney(r.EstimatedTaxSaved, cur),
                r.PresumptiveNote, Theme.FormatMoney(r.PresumptiveProfit, cur));

            FinancialSummary s = AccountingEngine.Summarize(_store, null, null);
            _lblGstRegister.Text = string.Format(
                "GSTIN: {0}   |   State: {1}\r\n----------------------------------------------------\r\n" +
                "Output GST Collected:  {2}\r\n" +
                "  CGST: {3}  |  SGST: {4}  |  IGST: {5}\r\n" +
                "Reverse Charge (RCM):  {6}\r\n" +
                "Input Tax Credit (ITC):{7}\r\n" +
                "  CGST: {8}  |  SGST: {9}  |  IGST: {10}\r\n" +
                "----------------------------------------------------\r\n" +
                "NET GST PAYABLE (GSTR-3B): {11}\r\n" +
                "Open Receivables: {12}   |   Open Payables: {13}",
                _store.Settings.Gstin ?? "-", _store.Settings.StateName ?? "-",
                Theme.FormatMoney(s.OutputTaxCollected, cur),
                Theme.FormatMoney(s.OutputCgst, cur), Theme.FormatMoney(s.OutputSgst, cur), Theme.FormatMoney(s.OutputIgst, cur),
                Theme.FormatMoney(s.RcmTaxPayable, cur),
                Theme.FormatMoney(s.InputTaxPaid, cur),
                Theme.FormatMoney(s.InputCgst, cur), Theme.FormatMoney(s.InputSgst, cur), Theme.FormatMoney(s.InputIgst, cur),
                Theme.FormatMoney(s.NetTaxLiability, cur),
                Theme.FormatMoney(s.TotalReceivables, cur), Theme.FormatMoney(s.TotalPayables, cur));
        }

        // ==================== PAGE 7: CUSTOMERS & VENDORS ====================
        private void BuildPartiesPage()
        {
            Panel page = CreatePagePanel();

            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 44 };
            Button btnAdd = Theme.CreatePrimaryButton("+ Add Party", 115);
            btnAdd.Left = 0; btnAdd.Top = 5;
            btnAdd.Click += delegate { AddParty(); };

            Button btnEdit = Theme.CreateSecondaryButton("Edit", 70);
            btnEdit.Left = 123; btnEdit.Top = 5;
            btnEdit.Click += delegate { EditSelectedParty(); };

            Button btnDel = Theme.CreateDangerButton("Delete", 75);
            btnDel.Left = 201; btnDel.Top = 5;
            btnDel.Click += delegate { DeleteSelectedParty(); };

            _lblPartySummary = new Label
            {
                Left = 290, Top = 11, Width = 680, Height = 24,
                Font = Theme.FontLabelBold, ForeColor = Theme.TextSecondary,
                Text = "0 Parties"
            };

            toolbar.Controls.Add(btnAdd);
            toolbar.Controls.Add(btnEdit);
            toolbar.Controls.Add(btnDel);
            toolbar.Controls.Add(_lblPartySummary);

            _gridParties = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(_gridParties);
            _gridParties.Columns.Add("Id", "Id");
            _gridParties.Columns["Id"].Visible = false;
            _gridParties.Columns.Add("PartyType", "Type");
            _gridParties.Columns.Add("Name", "Party Name");
            _gridParties.Columns.Add("Gstin", "GSTIN");
            _gridParties.Columns.Add("State", "State");
            _gridParties.Columns.Add("Phone", "Phone");
            _gridParties.Columns.Add("Balance", "Outstanding");
            _gridParties.Columns["Balance"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _gridParties.CellDoubleClick += delegate { EditSelectedParty(); };

            Panel gridCard = Theme.CreateCard(null);
            gridCard.Dock = DockStyle.Fill;
            gridCard.Padding = new Padding(12);
            gridCard.Controls.Add(_gridParties);

            page.Controls.Add(gridCard);
            page.Controls.Add(toolbar);
        }

        private void RefreshPartiesGrid()
        {
            if (_gridParties == null) return;
            if (_store.Parties == null) _store.Parties = new List<PartyItem>();
            _gridParties.Rows.Clear();
            string cur = Cur();
            decimal totalReceivable = 0m;
            decimal totalPayable = 0m;

            for (int i = 0; i < _store.Parties.Count; i++)
            {
                PartyItem p = _store.Parties[i];
                decimal outstanding = 0m;
                for (int j = 0; j < _store.Ledger.Count; j++)
                {
                    LedgerEntry e = _store.Ledger[j];
                    if (e.EntryType == LedgerEntryType.Quote) continue;
                    bool match = !string.IsNullOrEmpty(e.PartyName) && string.Equals(e.PartyName.Trim(), (p.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                    if (!match) continue;
                    decimal paid = e.PaidAmount.HasValue ? e.PaidAmount.Value : e.TotalAmount;
                    decimal bal = Math.Max(0m, Math.Round(e.TotalAmount - paid, 2));
                    if (bal <= 0m) continue;
                    if (e.EntryType == LedgerEntryType.Sale || e.EntryType == LedgerEntryType.OtherIncome)
                    {
                        outstanding += bal;
                        totalReceivable += bal;
                    }
                    else if (e.EntryType == LedgerEntryType.Purchase || e.EntryType == LedgerEntryType.Expense)
                    {
                        outstanding -= bal;
                        totalPayable += bal;
                    }
                }
                string balText = outstanding == 0m
                    ? Theme.FormatMoney(0m, cur)
                    : (outstanding > 0m ? Theme.FormatMoney(outstanding, cur) + " (Dr)" : Theme.FormatMoney(Math.Abs(outstanding), cur) + " (Cr)");
                string stateLabel = string.IsNullOrEmpty(p.StateCode) ? (p.StateName ?? "") : (p.StateCode + " - " + (p.StateName ?? ""));
                _gridParties.Rows.Add(p.Id, p.PartyType ?? "Customer", p.Name ?? "", p.Gstin ?? "", stateLabel, p.Phone ?? "", balText);
            }
            _lblPartySummary.Text = string.Format("{0} Parties | Receivable: {1} | Payable: {2}",
                _store.Parties.Count, Theme.FormatMoney(totalReceivable, cur), Theme.FormatMoney(totalPayable, cur));
        }

        private void AddParty()
        {
            using (PartyDialog dlg = new PartyDialog(null))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    if (_store.Parties == null) _store.Parties = new List<PartyItem>();
                    _store.Parties.Add(dlg.Party);
                    PersistData();
                    RefreshAllViews();
                }
            }
        }

        private void EditSelectedParty()
        {
            if (_gridParties == null || _gridParties.SelectedRows.Count == 0) return;
            string id = _gridParties.SelectedRows[0].Cells["Id"].Value.ToString();
            for (int i = 0; i < _store.Parties.Count; i++)
            {
                if (_store.Parties[i].Id == id)
                {
                    using (PartyDialog dlg = new PartyDialog(_store.Parties[i]))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                        {
                            _store.Parties[i] = dlg.Party;
                            PersistData();
                            RefreshAllViews();
                        }
                    }
                    break;
                }
            }
        }

        private void DeleteSelectedParty()
        {
            if (_gridParties == null || _gridParties.SelectedRows.Count == 0) return;
            string id = _gridParties.SelectedRows[0].Cells["Id"].Value.ToString();
            if (MessageBox.Show("Delete selected customer/vendor?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            for (int i = 0; i < _store.Parties.Count; i++)
            {
                if (_store.Parties[i].Id == id) { _store.Parties.RemoveAt(i); break; }
            }
            PersistData();
            RefreshAllViews();
        }

        private void ReloadFromDisk()
        {
            _store = DataStorage.Load(_dataPath);
            if (_store.Parties == null) _store.Parties = new List<PartyItem>();
            RefreshAllViews();
            _lblSaveStatus.Text = "Synced " + DateTime.Now.ToString("HH:mm:ss");
        }

        // ==================== SHARED REFRESH & ACTIONS ====================
        private void RefreshAllViews()
        {
            _lblCompanyBadge.Text = string.Format("{0} ({1})", _store.Settings.CompanyName, Cur());
            RefreshDashboard();
            RefreshCalculatorProductDropdown();
            RecalculatePricing();
            RecalculateBreakEven();
            RefreshLedgerGrid();
            RefreshProductsGrid();
            RefreshPartiesGrid();
            RecalcToolkitTax();
            RecalcLoan();
            RecalcDep();
            RefreshRatios();
            RecalcIndiaTax();
        }

        private void ExportBackupToDialog()
        {
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "Backup JSON (*.json)|*.json", FileName = "FinAccountPro_Backup_" + DateTime.Today.ToString("yyyyMMdd") + ".json" })
            {
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    DataStorage.ExportBackupJson(sfd.FileName, _store);
                    MessageBox.Show("Full backup saved to " + sfd.FileName, "Backup Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void RestoreBackupFromDialog()
        {
            using (OpenFileDialog ofd = new OpenFileDialog { Filter = "Backup JSON (*.json)|*.json" })
            {
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    if (MessageBox.Show("Restore data from selected backup? Current data will be backed up automatically first.", "Confirm Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    try
                    {
                        string preDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups");
                        if (!Directory.Exists(preDir)) Directory.CreateDirectory(preDir);
                        DataStorage.ExportBackupJson(Path.Combine(preDir, "pre_restore_exe_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json"), _store);
                        _store = DataStorage.ImportBackupJson(ofd.FileName);
                        PersistData();
                        RefreshAllViews();
                        MessageBox.Show("Backup restored successfully!", "Restored", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Restore failed: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void OpenSettings()
        {
            using (SettingsDialog dlg = new SettingsDialog(_store.Settings))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _store.Settings = dlg.Settings;
                    PersistData();
                    RefreshAllViews();
                }
            }
        }

        private void ResetToEmpty()
        {
            if (MessageBox.Show("Clear all ledger entries and products to start a clean company ledger?", "Empty Ledger", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _store.Products.Clear();
            _store.Ledger.Clear();
            PersistData();
            RefreshAllViews();
        }

        private void ReloadSampleData()
        {
            if (MessageBox.Show("Replace current data with sample retail & accounting dataset?", "Load Sample Data", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _store = DataStorage.CreateSampleData();
            PersistData();
            RefreshAllViews();
        }

        private void ExportLedgerCsv()
        {
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "CSV Files (*.csv)|*.csv", FileName = "FinAccount_Ledger_" + DateTime.Today.ToString("yyyyMMdd") + ".csv" })
            {
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    DataStorage.ExportLedgerCsv(sfd.FileName, _store.Ledger);
                    MessageBox.Show("Ledger exported to " + sfd.FileName, "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void ExportProductsCsv()
        {
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "CSV Files (*.csv)|*.csv", FileName = "FinAccount_Products_" + DateTime.Today.ToString("yyyyMMdd") + ".csv" })
            {
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    DataStorage.ExportProductsCsv(sfd.FileName, _store.Products);
                    MessageBox.Show("Products exported to " + sfd.FileName, "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void ExportPnlHtml()
        {
            DateTime? start, end;
            GetPeriodRange(_cmbDashPeriod.SelectedIndex, out start, out end);
            FinancialSummary s = AccountingEngine.Summarize(_store, start, end);
            using (SaveFileDialog sfd = new SaveFileDialog { Filter = "HTML Report (*.html)|*.html", FileName = "FinAccount_PnL_" + DateTime.Today.ToString("yyyyMMdd") + ".html" })
            {
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    DataStorage.ExportFinancialReportHtml(sfd.FileName, _store.Settings, s, _cmbDashPeriod.SelectedItem.ToString());
                    MessageBox.Show("P&L report saved to " + sfd.FileName, "Report Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }
    }
}
