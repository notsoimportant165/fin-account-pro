using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace FinAccountPro
{
    public static class Theme
    {
        public static readonly Color SidebarBg = Color.FromArgb(15, 23, 42);        // Slate 900
        public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);     // Slate 800
        public static readonly Color SidebarActive = Color.FromArgb(37, 99, 235);   // Blue 600
        public static readonly Color PageBg = Color.FromArgb(241, 245, 249);        // Slate 100
        public static readonly Color CardBg = Color.White;
        public static readonly Color CardBorder = Color.FromArgb(203, 213, 225);    // Slate 300
        public static readonly Color HeaderBg = Color.White;

        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);      // Slate 900
        public static readonly Color TextSecondary = Color.FromArgb(71, 85, 105);   // Slate 600
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);     // Slate 500

        public static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);      // Blue 600
        public static readonly Color AccentGreen = Color.FromArgb(5, 150, 105);     // Emerald 600
        public static readonly Color AccentRed = Color.FromArgb(220, 38, 38);       // Red 600
        public static readonly Color AccentAmber = Color.FromArgb(217, 119, 6);     // Amber 600
        public static readonly Color AccentPurple = Color.FromArgb(124, 58, 237);   // Violet 600
        public static readonly Color SoftBlue = Color.FromArgb(239, 246, 255);
        public static readonly Color SoftGreen = Color.FromArgb(236, 253, 245);
        public static readonly Color SoftRed = Color.FromArgb(254, 242, 242);
        public static readonly Color SoftAmber = Color.FromArgb(255, 251, 235);

        public static readonly Font FontTitle = new Font("Segoe UI", 15f, FontStyle.Bold);
        public static readonly Font FontSection = new Font("Segoe UI", 11f, FontStyle.Bold);
        public static readonly Font FontLabel = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        public static readonly Font FontLabelBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        public static readonly Font FontKpiValue = new Font("Segoe UI", 16f, FontStyle.Bold);
        public static readonly Font FontMono = new Font("Consolas", 9.5f, FontStyle.Regular);

        public static string FormatMoney(decimal amount, string currencySymbol)
        {
            string sym = string.IsNullOrEmpty(currencySymbol) ? "₹" : currencySymbol;
            CultureInfo ci = sym == "₹" ? CultureInfo.GetCultureInfo("en-IN") : CultureInfo.InvariantCulture;
            if (amount < 0m)
            {
                return "-" + sym + Math.Abs(amount).ToString("N2", ci);
            }
            return sym + amount.ToString("N2", ci);
        }

        public static string FormatPct(decimal pct)
        {
            return pct.ToString("N2", CultureInfo.InvariantCulture) + "%";
        }

        public static Panel CreateCard(string title)
        {
            Panel p = new DoubleBufferedPanel();
            p.BackColor = CardBg;
            p.Padding = new Padding(14);
            p.Paint += delegate(object sender, PaintEventArgs e)
            {
                Rectangle r = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                using (Pen pen = new Pen(CardBorder, 1))
                {
                    e.Graphics.DrawRectangle(pen, r);
                }
            };

            if (!string.IsNullOrEmpty(title))
            {
                Label lbl = new Label();
                lbl.Text = title;
                lbl.Font = FontSection;
                lbl.ForeColor = TextPrimary;
                lbl.Dock = DockStyle.Top;
                lbl.Height = 28;
                p.Controls.Add(lbl);
            }
            return p;
        }

        public static Button CreatePrimaryButton(string text, int width)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Width = width;
            btn.Height = 32;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = AccentBlue;
            btn.ForeColor = Color.White;
            btn.Font = FontLabelBold;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        public static Button CreateSecondaryButton(string text, int width)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Width = width;
            btn.Height = 32;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = CardBorder;
            btn.FlatAppearance.BorderSize = 1;
            btn.BackColor = Color.White;
            btn.ForeColor = TextPrimary;
            btn.Font = FontLabel;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        public static Button CreateDangerButton(string text, int width)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Width = width;
            btn.Height = 32;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = AccentRed;
            btn.ForeColor = Color.White;
            btn.Font = FontLabelBold;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        public static void StyleGrid(DataGridView grid)
        {
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.GridColor = Color.FromArgb(226, 232, 240);
            grid.EnableHeadersVisualStyles = false;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.ReadOnly = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.RowTemplate.Height = 30;
            grid.ColumnHeadersHeight = 34;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
            grid.ColumnHeadersDefaultCellStyle.Font = FontLabelBold;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.ForeColor = TextPrimary;
            grid.DefaultCellStyle.Font = FontLabel;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            grid.DefaultCellStyle.SelectionForeColor = TextPrimary;
            grid.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);

            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        }

        public static decimal ParseDecimal(string text, decimal fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            string cleaned = text.Trim().Replace(",", "");
            decimal val;
            if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out val))
            {
                return val;
            }
            if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.CurrentCulture, out val))
            {
                return val;
            }
            return fallback;
        }
    }

    public class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    public class KpiCard : DoubleBufferedPanel
    {
        private Label _lblTitle;
        private Label _lblValue;
        private Label _lblSub;
        private Color _stripeColor;

        public KpiCard(string title, Color stripeColor)
        {
            _stripeColor = stripeColor;
            BackColor = Color.White;
            Padding = new Padding(14, 10, 12, 10);
            Height = 92;

            _lblTitle = new Label
            {
                Text = title,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Dock = DockStyle.Top,
                Height = 18
            };

            _lblValue = new Label
            {
                Text = "$0.00",
                Font = Theme.FontKpiValue,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Top,
                Height = 32
            };

            _lblSub = new Label
            {
                Text = "",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Fill
            };

            Controls.Add(_lblSub);
            Controls.Add(_lblValue);
            Controls.Add(_lblTitle);
        }

        public void SetData(string valueText, string subText, Color valueColor)
        {
            _lblValue.Text = valueText;
            _lblValue.ForeColor = valueColor;
            _lblSub.Text = subText;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen borderPen = new Pen(Theme.CardBorder, 1))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
            using (SolidBrush stripe = new SolidBrush(_stripeColor))
            {
                e.Graphics.FillRectangle(stripe, 0, 0, 4, Height);
            }
        }
    }
}
