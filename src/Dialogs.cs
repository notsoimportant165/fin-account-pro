using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace FinAccountPro
{
    public class LedgerEntryDialog : Form
    {
        public LedgerEntry Entry { get; private set; }
        public bool UpdateInventoryStock { get; private set; }

        private List<ProductItem> _products;
        private List<PartyItem> _parties;
        private CompanySettings _settings;
        private string _currency;
        private bool _isEdit;

        private DateTimePicker _dtpDate;
        private ComboBox _cmbType;
        private ComboBox _cmbSavedParty;
        private TextBox _txtRef;
        private TextBox _txtParty;
        private TextBox _txtBuyerGstin;
        private ComboBox _cmbSupply;
        private ComboBox _cmbCategory;
        private ComboBox _cmbProduct;
        private TextBox _txtHsn;
        private TextBox _txtDesc;
        private TextBox _txtQty;
        private TextBox _txtCost;
        private TextBox _txtListPrice;
        private TextBox _txtDiscPct;
        private TextBox _txtTaxPct;
        private TextBox _txtFee;
        private ComboBox _cmbPayStatus;
        private TextBox _txtPaidAmt;
        private CheckBox _chkTaxInc;
        private CheckBox _chkUpdateStock;
        private CheckBox _chkRcm;
        private CheckBox _chkMsme;
        private Label _lblPreview;

        public LedgerEntryDialog(LedgerEntry existing, List<ProductItem> products, CompanySettings settings)
            : this(existing, products, null, settings)
        {
        }

        public LedgerEntryDialog(LedgerEntry existing, List<ProductItem> products, List<PartyItem> parties, CompanySettings settings)
        {
            _products = products ?? new List<ProductItem>();
            _parties = parties ?? new List<PartyItem>();
            _settings = settings;
            _currency = settings != null ? settings.CurrencySymbol : "₹";
            _isEdit = existing != null;

            Entry = existing != null ? CloneEntry(existing) : new LedgerEntry
            {
                Date = DateTime.Today,
                EntryType = LedgerEntryType.Sale,
                TaxRatePercent = settings != null ? settings.DefaultTaxRate : 18m,
                Quantity = 1m,
                GstSupplyType = "intra",
                PaymentStatus = "Paid"
            };

            Text = _isEdit ? "Edit GST Ledger Transaction" : "New GST Ledger Transaction";
            Size = new Size(660, 720);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.PageBg;
            Font = Theme.FontLabel;

            BuildUi();
            LoadEntryToForm();
            UpdatePreview();
        }

        private LedgerEntry CloneEntry(LedgerEntry s)
        {
            return new LedgerEntry
            {
                Id = s.Id,
                Date = s.Date,
                EntryType = s.EntryType,
                ReferenceNo = s.ReferenceNo,
                PartyName = s.PartyName,
                CustomerGstin = s.CustomerGstin,
                Category = s.Category,
                Description = s.Description,
                ProductSku = s.ProductSku,
                HsnSac = s.HsnSac,
                GstSupplyType = s.GstSupplyType,
                Quantity = s.Quantity,
                UnitCostPrice = s.UnitCostPrice,
                UnitListPrice = s.UnitListPrice,
                DiscountPercent = s.DiscountPercent,
                TaxRatePercent = s.TaxRatePercent,
                TaxInclusive = s.TaxInclusive,
                FeeAmount = s.FeeAmount,
                PaymentStatus = s.PaymentStatus,
                PaidAmount = s.PaidAmount,
                PaymentMode = s.PaymentMode,
                IsRcm = s.IsRcm,
                IsMsmeVendor = s.IsMsmeVendor,
                MsmeMaxDays = s.MsmeMaxDays
            };
        }

        private void BuildUi()
        {
            Panel form = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18), AutoScroll = true };
            Controls.Add(form);

            int y = 12;
            int lw = 140;
            int fw = 155;

            _dtpDate = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = fw };
            _cmbType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = fw };
            _cmbType.Items.AddRange(new object[] { "Sale", "Purchase", "Expense", "OtherIncome", "Quote", "CreditNote", "DebitNote" });
            _cmbType.SelectedIndexChanged += delegate { OnTypeChanged(); UpdatePreview(); };
            AddPairRow(form, ref y, "Date:", _dtpDate, "Document Type:", _cmbType, lw, fw);

            _cmbSavedParty = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 445 };
            _cmbSavedParty.Items.Add("-- Manual / Walk-In Party --");
            for (int i = 0; i < _parties.Count; i++)
            {
                _cmbSavedParty.Items.Add(_parties[i].Name + " (" + _parties[i].PartyType + ")");
            }
            _cmbSavedParty.SelectedIndex = 0;
            _cmbSavedParty.SelectedIndexChanged += delegate { OnSavedPartySelected(); };
            form.Controls.Add(new Label { Text = "Saved Party:", Left = 18, Top = y + 4, Width = lw });
            _cmbSavedParty.Left = 18 + lw;
            _cmbSavedParty.Top = y;
            form.Controls.Add(_cmbSavedParty);
            y += 33;

            _txtRef = new TextBox { Width = fw };
            _txtParty = new TextBox { Width = fw };
            AddPairRow(form, ref y, "Invoice / Ref #:", _txtRef, "Customer / Vendor:", _txtParty, lw, fw);

            _txtBuyerGstin = new TextBox { Width = fw };
            _cmbSupply = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = fw };
            _cmbSupply.Items.AddRange(new object[] { "Intra-State (CGST+SGST)", "Inter-State (IGST)" });
            _cmbSupply.SelectedIndexChanged += delegate { UpdatePreview(); };
            AddPairRow(form, ref y, "Party GSTIN:", _txtBuyerGstin, "GST Supply Type:", _cmbSupply, lw, fw);

            _cmbCategory = new ComboBox { Width = fw };
            _cmbCategory.Items.AddRange(new object[] { "Sales", "IT Peripherals", "Accessories", "Stationery", "Inventory Restock", "Rent", "Payroll", "Marketing", "Software & Utilities", "Freight & RCM", "Misc" });

            _cmbProduct = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = fw };
            _cmbProduct.Items.Add("-- Custom / None --");
            for (int i = 0; i < _products.Count; i++)
            {
                _cmbProduct.Items.Add(_products[i].Sku + " - " + _products[i].Name);
            }
            _cmbProduct.SelectedIndexChanged += delegate { OnProductSelected(); };
            AddPairRow(form, ref y, "Category:", _cmbCategory, "Product SKU:", _cmbProduct, lw, fw);

            _txtHsn = new TextBox { Width = fw };
            _txtQty = CreateNumericBox(fw);
            AddPairRow(form, ref y, "HSN / SAC Code:", _txtHsn, "Quantity:", _txtQty, lw, fw);

            Label lblDesc = new Label { Text = "Description:", Left = 18, Top = y + 4, Width = lw };
            _txtDesc = new TextBox { Left = 18 + lw, Top = y, Width = 445 };
            form.Controls.Add(lblDesc);
            form.Controls.Add(_txtDesc);
            y += 34;

            _txtCost = CreateNumericBox(fw);
            _txtListPrice = CreateNumericBox(fw);
            AddPairRow(form, ref y, "Unit Cost Price:", _txtCost, "Unit MRP / List:", _txtListPrice, lw, fw);

            _txtDiscPct = CreateNumericBox(fw);
            _txtTaxPct = CreateNumericBox(fw);
            AddPairRow(form, ref y, "Discount (%):", _txtDiscPct, "GST Rate (%):", _txtTaxPct, lw, fw);

            _txtFee = CreateNumericBox(fw);
            _cmbPayStatus = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = fw };
            _cmbPayStatus.Items.AddRange(new object[] { "Paid", "Partial", "Unpaid" });
            _cmbPayStatus.SelectedIndexChanged += delegate { UpdatePreview(); };
            AddPairRow(form, ref y, "Gateway/Other Fee:", _txtFee, "Payment Status:", _cmbPayStatus, lw, fw);

            _txtPaidAmt = CreateNumericBox(fw);
            _chkTaxInc = new CheckBox { Text = "GST-Inclusive Price", Width = fw };
            _chkTaxInc.CheckedChanged += delegate { UpdatePreview(); };
            AddPairRow(form, ref y, "Paid Amount:", _txtPaidAmt, "Tax Mode:", _chkTaxInc, lw, fw);

            _chkUpdateStock = new CheckBox { Text = "Adjust Product Stock Qty", Left = 18 + lw, Top = y, Width = 185, Checked = !_isEdit, Enabled = !_isEdit };
            _chkRcm = new CheckBox { Text = "RCM Liability", Left = 18 + lw + 195, Top = y, Width = 115 };
            _chkMsme = new CheckBox { Text = "MSME (43B(h))", Left = 18 + lw + 320, Top = y, Width = 130 };
            form.Controls.Add(_chkUpdateStock);
            form.Controls.Add(_chkRcm);
            form.Controls.Add(_chkMsme);
            y += 30;

            Panel previewCard = Theme.CreateCard("Live GST & Profit Calculation");
            previewCard.Left = 18;
            previewCard.Top = y;
            previewCard.Width = 595;
            previewCard.Height = 142;
            _lblPreview = new Label
            {
                Dock = DockStyle.Fill,
                Font = Theme.FontMono,
                ForeColor = Theme.TextPrimary
            };
            previewCard.Controls.Add(_lblPreview);
            previewCard.Controls.SetChildIndex(_lblPreview, 0);
            form.Controls.Add(previewCard);
            y += 154;

            Button btnSave = Theme.CreatePrimaryButton("Save Transaction", 150);
            btnSave.Left = 350;
            btnSave.Top = y;
            btnSave.Click += delegate { SaveAndClose(); };

            Button btnCancel = Theme.CreateSecondaryButton("Cancel", 100);
            btnCancel.Left = 512;
            btnCancel.Top = y;
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            form.Controls.Add(btnSave);
            form.Controls.Add(btnCancel);
        }

        private TextBox CreateNumericBox(int width)
        {
            TextBox tb = new TextBox { Width = width };
            tb.TextChanged += delegate { UpdatePreview(); };
            return tb;
        }

        private void AddPairRow(Panel parent, ref int y, string l1, Control c1, string l2, Control c2, int lw, int fw)
        {
            Label lbl1 = new Label { Text = l1, Left = 18, Top = y + 4, Width = lw };
            c1.Left = 18 + lw;
            c1.Top = y;

            Label lbl2 = new Label { Text = l2, Left = 18 + lw + fw + 16, Top = y + 4, Width = 120 };
            c2.Left = 18 + lw + fw + 136;
            c2.Top = y;

            parent.Controls.Add(lbl1);
            parent.Controls.Add(c1);
            parent.Controls.Add(lbl2);
            parent.Controls.Add(c2);
            y += 33;
        }

        private void LoadEntryToForm()
        {
            _dtpDate.Value = Entry.Date < _dtpDate.MinDate ? DateTime.Today : Entry.Date;
            _cmbType.SelectedIndex = (int)Entry.EntryType;
            _txtRef.Text = Entry.ReferenceNo;
            _txtParty.Text = Entry.PartyName;
            _txtBuyerGstin.Text = Entry.CustomerGstin ?? "";
            _cmbSupply.SelectedIndex = string.Equals(Entry.GstSupplyType, "inter", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            _cmbCategory.Text = Entry.Category;
            _txtHsn.Text = Entry.HsnSac ?? "";
            _txtDesc.Text = Entry.Description;
            _txtQty.Text = Entry.Quantity.ToString("0.##", CultureInfo.InvariantCulture);
            _txtCost.Text = Entry.UnitCostPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _txtListPrice.Text = Entry.UnitListPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _txtDiscPct.Text = Entry.DiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtTaxPct.Text = Entry.TaxRatePercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtFee.Text = Entry.FeeAmount.ToString("0.00", CultureInfo.InvariantCulture);
            _cmbPayStatus.SelectedItem = string.IsNullOrEmpty(Entry.PaymentStatus) ? "Paid" : Entry.PaymentStatus;
            if (_cmbPayStatus.SelectedIndex < 0) _cmbPayStatus.SelectedIndex = 0;
            _txtPaidAmt.Text = (Entry.PaidAmount.HasValue ? Entry.PaidAmount.Value : Entry.TotalAmount).ToString("0.00", CultureInfo.InvariantCulture);
            _chkTaxInc.Checked = Entry.TaxInclusive;
            _chkRcm.Checked = Entry.IsRcm;
            _chkMsme.Checked = Entry.IsMsmeVendor;

            if (!string.IsNullOrEmpty(Entry.ProductSku))
            {
                for (int i = 0; i < _products.Count; i++)
                {
                    if (string.Equals(_products[i].Sku, Entry.ProductSku, StringComparison.OrdinalIgnoreCase))
                    {
                        _cmbProduct.SelectedIndex = i + 1;
                        return;
                    }
                }
            }
            _cmbProduct.SelectedIndex = 0;
        }

        private void OnSavedPartySelected()
        {
            int idx = _cmbSavedParty.SelectedIndex;
            if (idx <= 0 || idx - 1 >= _parties.Count) return;
            PartyItem pt = _parties[idx - 1];
            _txtParty.Text = pt.Name;
            _txtBuyerGstin.Text = pt.Gstin ?? "";
            _chkMsme.Checked = pt.IsMsme;
            string compCode = ExtractStatePrefix(_settings != null ? (_settings.Gstin ?? _settings.StateName) : "");
            string partyCode = ExtractStatePrefix(!string.IsNullOrEmpty(pt.Gstin) ? pt.Gstin : (pt.StateCode ?? pt.StateName));
            if (!string.IsNullOrEmpty(compCode) && !string.IsNullOrEmpty(partyCode))
            {
                _cmbSupply.SelectedIndex = compCode == partyCode ? 0 : 1;
            }
            UpdatePreview();
        }

        private string ExtractStatePrefix(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            for (int i = 0; i < s.Length - 1; i++)
            {
                if (char.IsDigit(s[i]) && char.IsDigit(s[i + 1])) return s.Substring(i, 2);
            }
            return "";
        }

        private void OnTypeChanged()
        {
            LedgerEntryType t = (LedgerEntryType)_cmbType.SelectedIndex;
            _txtListPrice.Enabled = (t == LedgerEntryType.Sale || t == LedgerEntryType.OtherIncome || t == LedgerEntryType.Quote || t == LedgerEntryType.CreditNote);
            _txtCost.Enabled = (t != LedgerEntryType.OtherIncome && t != LedgerEntryType.Quote);
            if (t == LedgerEntryType.Expense && string.IsNullOrWhiteSpace(_cmbCategory.Text))
            {
                _cmbCategory.Text = "Rent";
            }
        }

        private void OnProductSelected()
        {
            int idx = _cmbProduct.SelectedIndex;
            if (idx <= 0 || idx - 1 >= _products.Count) return;
            ProductItem p = _products[idx - 1];
            _txtDesc.Text = p.Name;
            _cmbCategory.Text = p.Category;
            _txtHsn.Text = p.HsnSac ?? "";
            _txtCost.Text = p.TotalCostPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _txtListPrice.Text = p.ListPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _txtDiscPct.Text = p.DefaultDiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtTaxPct.Text = p.TaxRatePercent.ToString("0.##", CultureInfo.InvariantCulture);
            UpdatePreview();
        }

        private LedgerEntry ReadFormEntry()
        {
            LedgerEntry e = CloneEntry(Entry);
            e.Date = _dtpDate.Value.Date;
            e.EntryType = (LedgerEntryType)Math.Max(0, _cmbType.SelectedIndex);
            e.ReferenceNo = _txtRef.Text.Trim();
            e.PartyName = _txtParty.Text.Trim();
            e.CustomerGstin = _txtBuyerGstin.Text.Trim().ToUpperInvariant();
            e.GstSupplyType = _cmbSupply.SelectedIndex == 1 ? "inter" : "intra";
            e.Category = _cmbCategory.Text.Trim();
            e.HsnSac = _txtHsn.Text.Trim();
            e.Description = _txtDesc.Text.Trim();

            int pIdx = _cmbProduct.SelectedIndex;
            e.ProductSku = (pIdx > 0 && pIdx - 1 < _products.Count) ? _products[pIdx - 1].Sku : "";

            e.Quantity = Math.Max(0m, Theme.ParseDecimal(_txtQty.Text, 1m));
            e.UnitCostPrice = Math.Max(0m, Theme.ParseDecimal(_txtCost.Text, 0m));
            e.UnitListPrice = Math.Max(0m, Theme.ParseDecimal(_txtListPrice.Text, 0m));
            e.DiscountPercent = AccountingEngine.Clamp(Theme.ParseDecimal(_txtDiscPct.Text, 0m), 0m, 100m);
            e.TaxRatePercent = Math.Max(0m, Theme.ParseDecimal(_txtTaxPct.Text, 0m));
            e.FeeAmount = Math.Max(0m, Theme.ParseDecimal(_txtFee.Text, 0m));
            e.TaxInclusive = _chkTaxInc.Checked;
            e.IsRcm = _chkRcm.Checked;
            e.IsMsmeVendor = _chkMsme.Checked;

            string st = _cmbPayStatus.SelectedItem != null ? _cmbPayStatus.SelectedItem.ToString() : "Paid";
            e.PaymentStatus = st;
            if (st == "Paid") e.PaidAmount = null;
            else if (st == "Unpaid") e.PaidAmount = 0m;
            else e.PaidAmount = Math.Max(0m, Theme.ParseDecimal(_txtPaidAmt.Text, 0m));

            AccountingEngine.ComputeLedgerEntry(e);
            return e;
        }

        private void UpdatePreview()
        {
            if (_lblPreview == null) return;
            LedgerEntry e = ReadFormEntry();
            decimal margin = e.NetAmountExclTax > 0m ? (e.ProfitAmount / e.NetAmountExclTax) * 100m : 0m;
            string gstSplit = e.GstSupplyType == "inter"
                ? "IGST " + Theme.FormatMoney(e.TaxAmount, _currency)
                : string.Format("CGST {0} + SGST {0}", Theme.FormatMoney(AccountingEngine.Round2(e.TaxAmount / 2m), _currency));

            _lblPreview.Text = string.Format(
                "Taxable (Excl GST): {0,-14}  Discount:   {1}\r\n" +
                "GST ({2:0.##}%):      {3,-14}  ({4})\r\n" +
                "Total Invoice:      {5,-14}  Balance:    {6}\r\n" +
                "Net Profit/Impact:  {7,-14}  Margin:     {8}",
                Theme.FormatMoney(e.NetAmountExclTax, _currency),
                Theme.FormatMoney(e.DiscountAmount, _currency),
                e.TaxRatePercent,
                Theme.FormatMoney(e.TaxAmount, _currency),
                gstSplit,
                Theme.FormatMoney(e.TotalAmount, _currency),
                Theme.FormatMoney(e.BalanceDue, _currency),
                Theme.FormatMoney(e.ProfitAmount, _currency),
                Theme.FormatPct(margin));
        }

        private void SaveAndClose()
        {
            Entry = ReadFormEntry();
            UpdateInventoryStock = !_isEdit && _chkUpdateStock.Checked && !string.IsNullOrEmpty(Entry.ProductSku);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public class ProductDialog : Form
    {
        public ProductItem Product { get; private set; }
        private string _currency;

        private TextBox _txtSku;
        private TextBox _txtHsn;
        private TextBox _txtName;
        private TextBox _txtCategory;
        private TextBox _txtUnitCost;
        private TextBox _txtLanding;
        private TextBox _txtListPrice;
        private TextBox _txtDiscount;
        private ComboBox _cmbTax;
        private TextBox _txtFee;
        private TextBox _txtStock;
        private TextBox _txtReorder;
        private TextBox _txtNotes;
        private Label _lblCalc;

        public ProductDialog(ProductItem existing, CompanySettings settings)
        {
            _currency = settings != null ? settings.CurrencySymbol : "₹";
            Product = existing != null ? CloneProduct(existing) : new ProductItem
            {
                TaxRatePercent = settings != null ? settings.DefaultTaxRate : 18m
            };

            Text = existing != null ? "Edit Product SKU / HSN" : "Add New Product SKU / HSN";
            Size = new Size(560, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.PageBg;
            Font = Theme.FontLabel;

            BuildUi();
            LoadFields();
            UpdateCalc();
        }

        private ProductItem CloneProduct(ProductItem p)
        {
            return new ProductItem
            {
                Id = p.Id,
                Sku = p.Sku,
                HsnSac = p.HsnSac,
                Name = p.Name,
                Category = p.Category,
                UnitCost = p.UnitCost,
                LandingCost = p.LandingCost,
                ListPrice = p.ListPrice,
                DefaultDiscountPercent = p.DefaultDiscountPercent,
                TaxRatePercent = p.TaxRatePercent,
                FeePercent = p.FeePercent,
                StockQty = p.StockQty,
                ReorderLevel = p.ReorderLevel,
                Notes = p.Notes
            };
        }

        private void BuildUi()
        {
            Panel p = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18) };
            Controls.Add(p);
            int y = 14;

            _txtSku = new TextBox { Width = 140 };
            _txtHsn = new TextBox { Width = 140 };
            AddRow(p, ref y, "SKU Code:", _txtSku, "HSN / SAC:", _txtHsn);

            Label lblName = new Label { Text = "Product Name:", Left = 16, Top = y + 4, Width = 110 };
            _txtName = new TextBox { Left = 128, Top = y, Width = 390 };
            p.Controls.Add(lblName);
            p.Controls.Add(_txtName);
            y += 34;

            _txtCategory = new TextBox { Width = 140 };
            _txtFee = CreateNum();
            AddRow(p, ref y, "Category:", _txtCategory, "Gateway Fee (%):", _txtFee);

            _txtUnitCost = CreateNum();
            _txtLanding = CreateNum();
            AddRow(p, ref y, "Unit Cost:", _txtUnitCost, "Landing/Freight:", _txtLanding);

            _txtListPrice = CreateNum();
            _txtDiscount = CreateNum();
            AddRow(p, ref y, "MRP / List Price:", _txtListPrice, "Default Disc (%):", _txtDiscount);

            _cmbTax = new ComboBox { Width = 140 };
            _cmbTax.Items.AddRange(new object[] { "0", "0.25", "3", "5", "12", "18", "28" });
            _cmbTax.TextChanged += delegate { UpdateCalc(); };
            _txtStock = CreateNum();
            AddRow(p, ref y, "GST Slab (%):", _cmbTax, "Stock Qty:", _txtStock);

            _txtReorder = CreateNum();
            _txtNotes = new TextBox { Width = 140 };
            AddRow(p, ref y, "Reorder Level:", _txtReorder, "Notes:", _txtNotes);

            Panel card = Theme.CreateCard("Unit Economics Preview");
            card.Left = 16;
            card.Top = y;
            card.Width = 502;
            card.Height = 96;
            _lblCalc = new Label { Dock = DockStyle.Fill, Font = Theme.FontMono };
            card.Controls.Add(_lblCalc);
            card.Controls.SetChildIndex(_lblCalc, 0);
            p.Controls.Add(card);
            y += 110;

            Button btnSave = Theme.CreatePrimaryButton("Save Product", 130);
            btnSave.Left = 278;
            btnSave.Top = y;
            btnSave.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(_txtName.Text))
                {
                    MessageBox.Show("Please enter a product name.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ReadFields();
                DialogResult = DialogResult.OK;
                Close();
            };

            Button btnCancel = Theme.CreateSecondaryButton("Cancel", 100);
            btnCancel.Left = 418;
            btnCancel.Top = y;
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            p.Controls.Add(btnSave);
            p.Controls.Add(btnCancel);
        }

        private TextBox CreateNum()
        {
            TextBox tb = new TextBox { Width = 140 };
            tb.TextChanged += delegate { UpdateCalc(); };
            return tb;
        }

        private void AddRow(Panel parent, ref int y, string l1, Control c1, string l2, Control c2)
        {
            Label lbl1 = new Label { Text = l1, Left = 16, Top = y + 4, Width = 110 };
            c1.Left = 128;
            c1.Top = y;
            Label lbl2 = new Label { Text = l2, Left = 282, Top = y + 4, Width = 100 };
            c2.Left = 382;
            c2.Top = y;
            parent.Controls.Add(lbl1);
            parent.Controls.Add(c1);
            parent.Controls.Add(lbl2);
            parent.Controls.Add(c2);
            y += 34;
        }

        private void LoadFields()
        {
            _txtSku.Text = Product.Sku;
            _txtHsn.Text = Product.HsnSac ?? "";
            _txtName.Text = Product.Name;
            _txtCategory.Text = Product.Category;
            _txtUnitCost.Text = Product.UnitCost.ToString("0.00", CultureInfo.InvariantCulture);
            _txtLanding.Text = Product.LandingCost.ToString("0.00", CultureInfo.InvariantCulture);
            _txtListPrice.Text = Product.ListPrice.ToString("0.00", CultureInfo.InvariantCulture);
            _txtDiscount.Text = Product.DefaultDiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);
            _cmbTax.Text = Product.TaxRatePercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtFee.Text = Product.FeePercent.ToString("0.##", CultureInfo.InvariantCulture);
            _txtStock.Text = Product.StockQty.ToString(CultureInfo.InvariantCulture);
            _txtReorder.Text = Product.ReorderLevel.ToString(CultureInfo.InvariantCulture);
            _txtNotes.Text = Product.Notes;
        }

        private void ReadFields()
        {
            Product.Sku = _txtSku.Text.Trim();
            Product.HsnSac = _txtHsn.Text.Trim();
            Product.Name = _txtName.Text.Trim();
            Product.Category = _txtCategory.Text.Trim();
            Product.UnitCost = Math.Max(0m, Theme.ParseDecimal(_txtUnitCost.Text, 0m));
            Product.LandingCost = Math.Max(0m, Theme.ParseDecimal(_txtLanding.Text, 0m));
            Product.ListPrice = Math.Max(0m, Theme.ParseDecimal(_txtListPrice.Text, 0m));
            Product.DefaultDiscountPercent = AccountingEngine.Clamp(Theme.ParseDecimal(_txtDiscount.Text, 0m), 0m, 100m);
            Product.TaxRatePercent = Math.Max(0m, Theme.ParseDecimal(_cmbTax.Text, 0m));
            Product.FeePercent = Math.Max(0m, Theme.ParseDecimal(_txtFee.Text, 0m));
            Product.StockQty = (int)Math.Max(0m, Theme.ParseDecimal(_txtStock.Text, 0m));
            Product.ReorderLevel = (int)Math.Max(0m, Theme.ParseDecimal(_txtReorder.Text, 0m));
            Product.Notes = _txtNotes.Text.Trim();
        }

        private void UpdateCalc()
        {
            if (_lblCalc == null) return;
            PricingInput pi = new PricingInput
            {
                SolveMode = PricingSolveMode.FromListPrice,
                UnitCost = Math.Max(0m, Theme.ParseDecimal(_txtUnitCost.Text, 0m)),
                FreightPerUnit = Math.Max(0m, Theme.ParseDecimal(_txtLanding.Text, 0m)),
                ListPrice = Math.Max(0m, Theme.ParseDecimal(_txtListPrice.Text, 0m)),
                DiscountMode = DiscountMode.Percentage,
                PrimaryDiscountValue = Math.Max(0m, Theme.ParseDecimal(_txtDiscount.Text, 0m)),
                TaxRatePercent = Math.Max(0m, Theme.ParseDecimal(_cmbTax.Text, 0m)),
                PaymentFeePercent = Math.Max(0m, Theme.ParseDecimal(_txtFee.Text, 0m))
            };
            PricingResult r = AccountingEngine.CalculatePricing(pi);
            _lblCalc.Text = string.Format(
                "Landed Cost: {0,-12}  Taxable:  {1,-12}  Invoice: {2}\r\n" +
                "Gross Margin:{3,-12}  Markup:   {4,-12}  Net Profit: {5}",
                Theme.FormatMoney(r.LandedCost, _currency),
                Theme.FormatMoney(r.NetSellingPriceExclTax, _currency),
                Theme.FormatMoney(r.FinalInvoicePrice, _currency),
                Theme.FormatPct(r.GrossMarginPercent),
                Theme.FormatPct(r.MarkupPercent),
                Theme.FormatMoney(r.NetProfit, _currency));
        }
    }

    public class SettingsDialog : Form
    {
        public CompanySettings Settings { get; private set; }
        private TextBox _txtCompany;
        private TextBox _txtGstin;
        private TextBox _txtState;
        private TextBox _txtUpi;
        private ComboBox _cmbCurrency;
        private ComboBox _cmbTaxRate;
        private ComboBox _cmbEntity;
        private TextBox _txtOverhead;

        public SettingsDialog(CompanySettings current)
        {
            Settings = new CompanySettings
            {
                CompanyName = current.CompanyName,
                Gstin = current.Gstin ?? "",
                StateName = current.StateName ?? "Maharashtra (27)",
                UpiId = current.UpiId ?? "",
                CurrencySymbol = current.CurrencySymbol ?? "₹",
                DefaultTaxRate = current.DefaultTaxRate,
                TaxName = current.TaxName ?? "GST",
                EntityType = current.EntityType ?? "sec115baa",
                GstScheme = current.GstScheme ?? "regular",
                MonthlyFixedOverhead = current.MonthlyFixedOverhead
            };

            Text = "Company, GSTIN & India Tax Settings";
            Size = new Size(490, 420);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.PageBg;
            Font = Theme.FontLabel;

            int y = 18;
            _txtCompany = AddSetRow("Company Name:", Settings.CompanyName, ref y, 250);
            _txtGstin = AddSetRow("GSTIN (15-char):", Settings.Gstin, ref y, 250);
            _txtState = AddSetRow("Home State & Code:", Settings.StateName, ref y, 250);
            _txtUpi = AddSetRow("Business UPI ID:", Settings.UpiId, ref y, 250);

            _cmbCurrency = new ComboBox { Left = 185, Top = y, Width = 140 };
            _cmbCurrency.Items.AddRange(new object[] { "₹", "$", "€", "£", "¥" });
            _cmbCurrency.Text = Settings.CurrencySymbol;
            Controls.Add(new Label { Text = "Currency Symbol:", Left = 20, Top = y + 4, Width = 155 });
            Controls.Add(_cmbCurrency);
            y += 36;

            _cmbTaxRate = new ComboBox { Left = 185, Top = y, Width = 140 };
            _cmbTaxRate.Items.AddRange(new object[] { "0", "5", "12", "18", "28" });
            _cmbTaxRate.Text = Settings.DefaultTaxRate.ToString("0.##", CultureInfo.InvariantCulture);
            Controls.Add(new Label { Text = "Default GST Slab (%):", Left = 20, Top = y + 4, Width = 155 });
            Controls.Add(_cmbTaxRate);
            y += 36;

            _cmbEntity = new ComboBox { Left = 185, Top = y, Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbEntity.Items.AddRange(new object[] { "sec115baa", "sec115bab", "domestic_25", "llp_firm", "prop_new_115bac", "prop_old" });
            _cmbEntity.SelectedItem = Settings.EntityType;
            if (_cmbEntity.SelectedIndex < 0) _cmbEntity.SelectedIndex = 0;
            Controls.Add(new Label { Text = "India Tax Regime:", Left = 20, Top = y + 4, Width = 155 });
            Controls.Add(_cmbEntity);
            y += 36;

            _txtOverhead = AddSetRow("Monthly Overhead:", Settings.MonthlyFixedOverhead.ToString("0.00", CultureInfo.InvariantCulture), ref y, 140);

            y += 8;
            Button btnOk = Theme.CreatePrimaryButton("Save Settings", 125);
            btnOk.Left = 185;
            btnOk.Top = y;
            btnOk.Click += delegate
            {
                Settings.CompanyName = string.IsNullOrWhiteSpace(_txtCompany.Text) ? "My Business" : _txtCompany.Text.Trim();
                Settings.Gstin = _txtGstin.Text.Trim().ToUpperInvariant();
                Settings.StateName = _txtState.Text.Trim();
                Settings.UpiId = _txtUpi.Text.Trim();
                Settings.CurrencySymbol = string.IsNullOrWhiteSpace(_cmbCurrency.Text) ? "₹" : _cmbCurrency.Text.Trim();
                Settings.DefaultTaxRate = Math.Max(0m, Theme.ParseDecimal(_cmbTaxRate.Text, 18m));
                Settings.EntityType = _cmbEntity.SelectedItem != null ? _cmbEntity.SelectedItem.ToString() : "sec115baa";
                Settings.MonthlyFixedOverhead = Math.Max(0m, Theme.ParseDecimal(_txtOverhead.Text, 0m));
                DialogResult = DialogResult.OK;
                Close();
            };

            Button btnCancel = Theme.CreateSecondaryButton("Cancel", 95);
            btnCancel.Left = 320;
            btnCancel.Top = y;
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(btnOk);
            Controls.Add(btnCancel);
        }

        private TextBox AddSetRow(string label, string val, ref int y, int w)
        {
            Controls.Add(new Label { Text = label, Left = 20, Top = y + 4, Width = 155 });
            TextBox tb = new TextBox { Left = 185, Top = y, Width = w, Text = val };
            Controls.Add(tb);
            y += 36;
            return tb;
        }
    }

    public class PartyDialog : Form
    {
        public PartyItem Party { get; private set; }
        private TextBox _txtName, _txtGstin, _txtStateCode, _txtPhone, _txtEmail, _txtUdyam, _txtCredit, _txtAddr;
        private ComboBox _cmbType, _cmbMsmeCat;
        private CheckBox _chkMsme;

        public PartyDialog(PartyItem existing)
        {
            Party = existing != null ? new PartyItem
            {
                Id = existing.Id, Name = existing.Name, PartyType = existing.PartyType, Phone = existing.Phone,
                Email = existing.Email, Gstin = existing.Gstin, StateCode = existing.StateCode, StateName = existing.StateName,
                IsMsme = existing.IsMsme, MsmeCategory = existing.MsmeCategory, UdyamNo = existing.UdyamNo,
                CreditDays = existing.CreditDays, Address = existing.Address
            } : new PartyItem();

            Text = existing != null ? "Edit Customer / Vendor" : "Add Customer / Vendor";
            Size = new Size(490, 460);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Theme.PageBg;
            Font = Theme.FontLabel;

            int y = 16;
            _txtName = AddRow("Legal / Trade Name:", Party.Name, ref y, 260);
            _cmbType = new ComboBox { Left = 175, Top = y, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbType.Items.AddRange(new object[] { "Customer", "Vendor", "Both" });
            _cmbType.SelectedItem = string.IsNullOrEmpty(Party.PartyType) ? "Customer" : Party.PartyType;
            if (_cmbType.SelectedIndex < 0) _cmbType.SelectedIndex = 0;
            Controls.Add(new Label { Text = "Party Type:", Left = 20, Top = y + 4, Width = 145 });
            Controls.Add(_cmbType);
            y += 34;

            _txtGstin = AddRow("GSTIN (15-char):", Party.Gstin, ref y, 260);
            _txtStateCode = AddRow("State Code (e.g. 27):", Party.StateCode, ref y, 100);
            _txtPhone = AddRow("Phone / WhatsApp:", Party.Phone, ref y, 260);
            _txtEmail = AddRow("Email:", Party.Email, ref y, 260);

            _chkMsme = new CheckBox { Text = "Udyam Registered MSME", Left = 175, Top = y, Width = 220, Checked = Party.IsMsme };
            Controls.Add(_chkMsme);
            y += 30;

            _cmbMsmeCat = new ComboBox { Left = 175, Top = y, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbMsmeCat.Items.AddRange(new object[] { "", "Micro", "Small", "Medium" });
            _cmbMsmeCat.SelectedItem = Party.MsmeCategory ?? "";
            Controls.Add(new Label { Text = "MSME Category:", Left = 20, Top = y + 4, Width = 145 });
            Controls.Add(_cmbMsmeCat);
            y += 34;

            _txtUdyam = AddRow("Udyam Reg No.:", Party.UdyamNo, ref y, 260);
            _txtCredit = AddRow("Credit Days:", Party.CreditDays.ToString(CultureInfo.InvariantCulture), ref y, 100);
            _txtAddr = AddRow("Address:", Party.Address, ref y, 260);

            Button btnOk = Theme.CreatePrimaryButton("Save Party", 120);
            btnOk.Left = 175; btnOk.Top = y + 6;
            btnOk.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(_txtName.Text)) { MessageBox.Show("Enter Party Name."); return; }
                Party.Name = _txtName.Text.Trim();
                Party.PartyType = _cmbType.SelectedItem.ToString();
                Party.Gstin = _txtGstin.Text.Trim().ToUpperInvariant();
                Party.StateCode = _txtStateCode.Text.Trim();
                if (string.IsNullOrEmpty(Party.StateCode) && Party.Gstin.Length >= 2) Party.StateCode = Party.Gstin.Substring(0, 2);
                Party.Phone = _txtPhone.Text.Trim();
                Party.Email = _txtEmail.Text.Trim();
                Party.IsMsme = _chkMsme.Checked;
                Party.MsmeCategory = _cmbMsmeCat.SelectedItem != null ? _cmbMsmeCat.SelectedItem.ToString() : "";
                Party.UdyamNo = _txtUdyam.Text.Trim().ToUpperInvariant();
                Party.CreditDays = Math.Max(0, (int)Theme.ParseDecimal(_txtCredit.Text, 30m));
                Party.Address = _txtAddr.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };

            Button btnCancel = Theme.CreateSecondaryButton("Cancel", 95);
            btnCancel.Left = 305; btnCancel.Top = y + 6;
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
        }

        private TextBox AddRow(string label, string val, ref int y, int w)
        {
            Controls.Add(new Label { Text = label, Left = 20, Top = y + 4, Width = 145 });
            TextBox tb = new TextBox { Left = 175, Top = y, Width = w, Text = val ?? "" };
            Controls.Add(tb);
            y += 34;
            return tb;
        }
    }
}
