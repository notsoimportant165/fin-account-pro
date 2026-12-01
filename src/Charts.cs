using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace FinAccountPro
{
    public class StackedBreakdownBar : DoubleBufferedPanel
    {
        private PricingResult _res;
        private string _currency = "$";

        public StackedBreakdownBar()
        {
            BackColor = Color.White;
            Height = 104;
        }

        public void SetResult(PricingResult res, string currency)
        {
            _res = res;
            _currency = string.IsNullOrEmpty(currency) ? "$" : currency;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (Pen borderPen = new Pen(Theme.CardBorder, 1))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }

            using (SolidBrush titleBrush = new SolidBrush(Theme.TextPrimary))
            {
                g.DrawString("Price & Profit Composition Breakdown (Per Unit)", Theme.FontLabelBold, titleBrush, 12, 8);
            }

            if (_res == null || !_res.IsValid || _res.FinalInvoicePrice <= 0m)
            {
                using (SolidBrush muted = new SolidBrush(Theme.TextMuted))
                {
                    g.DrawString("Enter valid pricing parameters to visualize breakdown.", Theme.FontLabel, muted, 12, 40);
                }
                return;
            }

            decimal cost = Math.Max(0m, _res.LandedCost);
            decimal overheadFees = Math.Max(0m, (_res.TotalUnitCostWithOverhead - _res.LandedCost) + _res.PaymentFeeAmount);
            decimal tax = Math.Max(0m, _res.TaxAmount);
            decimal profit = Math.Max(0m, _res.NetProfit);
            decimal totalBar = cost + overheadFees + tax + profit;
            if (totalBar <= 0m) totalBar = 1m;

            int barX = 12;
            int barY = 34;
            int barW = Math.Max(100, Width - 24);
            int barH = 26;

            decimal[] vals = new decimal[] { cost, overheadFees, tax, profit };
            Color[] colors = new Color[]
            {
                Color.FromArgb(51, 65, 85),     // Slate 700 - Landed Cost
                Color.FromArgb(217, 119, 6),    // Amber 600 - Overhead & Fees
                Color.FromArgb(124, 58, 237),   // Violet 600 - Tax
                Color.FromArgb(5, 150, 105)     // Emerald 600 - Net Profit
            };
            string[] names = new string[] { "Landed Cost", "Overhead & Fees", "Tax", "Net Profit" };

            int curX = barX;
            for (int i = 0; i < vals.Length; i++)
            {
                int segW = (i == vals.Length - 1)
                    ? (barX + barW) - curX
                    : (int)Math.Round((double)(vals[i] / totalBar) * barW);
                if (vals[i] <= 0m) segW = 0;
                if (segW > 0)
                {
                    using (SolidBrush br = new SolidBrush(colors[i]))
                    {
                        g.FillRectangle(br, curX, barY, segW, barH);
                    }
                    if (segW > 46)
                    {
                        decimal pct = (vals[i] / totalBar) * 100m;
                        using (SolidBrush wb = new SolidBrush(Color.White))
                        {
                            StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                            g.DrawString(pct.ToString("F0", CultureInfo.InvariantCulture) + "%", Theme.FontSmall, wb, new RectangleF(curX, barY, segW, barH), sf);
                        }
                    }
                    curX += segW;
                }
            }

            if (_res.NetProfit < 0m)
            {
                using (SolidBrush warnBrush = new SolidBrush(Theme.AccentRed))
                {
                    g.DrawString("LOSS PER UNIT: " + Theme.FormatMoney(_res.NetProfit, _currency), Theme.FontLabelBold, warnBrush, barX, barY + barH + 10);
                }
                return;
            }

            // Legend
            int lx = barX;
            int ly = barY + barH + 10;
            for (int i = 0; i < names.Length; i++)
            {
                using (SolidBrush br = new SolidBrush(colors[i]))
                {
                    g.FillRectangle(br, lx, ly + 3, 10, 10);
                }
                string labelText = string.Format("{0}: {1}", names[i], Theme.FormatMoney(vals[i], _currency));
                using (SolidBrush tb = new SolidBrush(Theme.TextSecondary))
                {
                    g.DrawString(labelText, Theme.FontSmall, tb, lx + 14, ly);
                }
                SizeF sz = g.MeasureString(labelText, Theme.FontSmall);
                lx += (int)sz.Width + 28;
            }
        }
    }

    public class BreakEvenChartPanel : DoubleBufferedPanel
    {
        private BreakEvenInput _input;
        private BreakEvenResult _result;
        private string _currency = "$";

        public BreakEvenChartPanel()
        {
            BackColor = Color.White;
        }

        public void SetData(BreakEvenInput input, BreakEvenResult result, string currency)
        {
            _input = input;
            _result = result;
            _currency = string.IsNullOrEmpty(currency) ? "$" : currency;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (Pen borderPen = new Pen(Theme.CardBorder, 1))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }

            using (SolidBrush tb = new SolidBrush(Theme.TextPrimary))
            {
                g.DrawString("Break-Even Cost vs. Revenue Curve", Theme.FontSection, tb, 14, 10);
            }

            if (_input == null || _result == null) return;

            int padLeft = 72;
            int padRight = 24;
            int padTop = 44;
            int padBottom = 42;
            int plotW = Math.Max(80, Width - padLeft - padRight);
            int plotH = Math.Max(80, Height - padTop - padBottom);

            decimal maxUnits = Math.Max(_input.ProjectedUnits * 1.25m, _result.IsViable ? _result.BreakEvenUnits * 1.8m : 100m);
            if (maxUnits < 10m) maxUnits = 10m;

            decimal effPrice = _result.EffectiveSellingPrice;
            decimal maxRev = maxUnits * effPrice;
            decimal maxCost = _input.FixedCosts + (_input.VariableCostPerUnit * maxUnits);
            decimal maxY = Math.Max(maxRev, maxCost);
            if (maxY <= 0m) maxY = 100m;

            // Gridlines
            using (Pen gridPen = new Pen(Color.FromArgb(226, 232, 240), 1))
            using (SolidBrush axisBrush = new SolidBrush(Theme.TextMuted))
            {
                for (int i = 0; i <= 4; i++)
                {
                    float y = padTop + plotH - (plotH * i / 4f);
                    g.DrawLine(gridPen, padLeft, y, padLeft + plotW, y);
                    decimal val = maxY * i / 4m;
                    StringFormat sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                    g.DrawString(FormatCompact(val, _currency), Theme.FontSmall, axisBrush, padLeft - 6, y, sf);
                }

                for (int i = 0; i <= 4; i++)
                {
                    float x = padLeft + (plotW * i / 4f);
                    g.DrawLine(gridPen, x, padTop, x, padTop + plotH);
                    decimal u = maxUnits * i / 4m;
                    StringFormat sf = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString(u.ToString("N0", CultureInfo.InvariantCulture) + " u", Theme.FontSmall, axisBrush, x, padTop + plotH + 6, sf);
                }
            }

            // Fixed Cost dashed line
            float fixedY = padTop + plotH - (float)(_input.FixedCosts / maxY) * plotH;
            using (Pen dashPen = new Pen(Theme.TextMuted, 1.5f) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(dashPen, padLeft, fixedY, padLeft + plotW, fixedY);
            }

            // Total Cost Line
            float costEndY = padTop + plotH - (float)(maxCost / maxY) * plotH;
            using (Pen costPen = new Pen(Theme.AccentRed, 2.5f))
            {
                g.DrawLine(costPen, padLeft, fixedY, padLeft + plotW, costEndY);
            }

            // Total Revenue Line
            float revStartY = padTop + plotH;
            float revEndY = padTop + plotH - (float)(maxRev / maxY) * plotH;
            using (Pen revPen = new Pen(Theme.AccentGreen, 2.5f))
            {
                g.DrawLine(revPen, padLeft, revStartY, padLeft + plotW, revEndY);
            }

            // Break-Even Point marker
            if (_result.IsViable && _result.BreakEvenUnits <= maxUnits)
            {
                float beX = padLeft + (float)(_result.BreakEvenUnits / maxUnits) * plotW;
                float beY = padTop + plotH - (float)(_result.BreakEvenRevenue / maxY) * plotH;
                using (Pen dropPen = new Pen(Theme.AccentBlue, 1.2f) { DashStyle = DashStyle.Dot })
                {
                    g.DrawLine(dropPen, beX, beY, beX, padTop + plotH);
                }
                using (SolidBrush dotBrush = new SolidBrush(Theme.AccentBlue))
                {
                    g.FillEllipse(dotBrush, beX - 5, beY - 5, 10, 10);
                }
                string beLabel = string.Format("BE: {0:N0} u ({1})", _result.BreakEvenUnits, Theme.FormatMoney(_result.BreakEvenRevenue, _currency));
                using (SolidBrush lblBg = new SolidBrush(Color.FromArgb(239, 246, 255)))
                using (SolidBrush lblText = new SolidBrush(Theme.AccentBlue))
                {
                    float tx = Math.Min(beX + 8, padLeft + plotW - 140);
                    float ty = Math.Max(padTop + 4, beY - 22);
                    g.FillRectangle(lblBg, tx - 2, ty - 2, 145, 18);
                    g.DrawString(beLabel, Theme.FontSmall, lblText, tx, ty);
                }
            }

            // Legend top-right
            int lx = Width - 250;
            int ly = 13;
            DrawLegendItem(g, lx, ly, Theme.AccentGreen, "Revenue");
            DrawLegendItem(g, lx + 78, ly, Theme.AccentRed, "Total Cost");
            DrawLegendItem(g, lx + 160, ly, Theme.TextMuted, "Fixed Cost");
        }

        private void DrawLegendItem(Graphics g, int x, int y, Color c, string label)
        {
            using (Pen p = new Pen(c, 2.5f))
            {
                g.DrawLine(p, x, y + 7, x + 14, y + 7);
            }
            using (SolidBrush b = new SolidBrush(Theme.TextSecondary))
            {
                g.DrawString(label, Theme.FontSmall, b, x + 18, y);
            }
        }

        private string FormatCompact(decimal val, string cur)
        {
            if (val >= 1000000m) return cur + (val / 1000000m).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            if (val >= 1000m) return cur + (val / 1000m).ToString("0.#", CultureInfo.InvariantCulture) + "k";
            return cur + val.ToString("0", CultureInfo.InvariantCulture);
        }
    }

    public class MonthlyBarChartPanel : DoubleBufferedPanel
    {
        private SortedDictionary<string, decimal[]> _series = new SortedDictionary<string, decimal[]>();
        private string _currency = "$";

        public MonthlyBarChartPanel()
        {
            BackColor = Color.White;
        }

        public void SetData(Dictionary<string, decimal[]> series, string currency)
        {
            _series = new SortedDictionary<string, decimal[]>();
            if (series != null)
            {
                foreach (KeyValuePair<string, decimal[]> kv in series)
                {
                    _series[kv.Key] = kv.Value;
                }
            }
            _currency = string.IsNullOrEmpty(currency) ? "$" : currency;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (Pen borderPen = new Pen(Theme.CardBorder, 1))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }

            using (SolidBrush tb = new SolidBrush(Theme.TextPrimary))
            {
                g.DrawString("Monthly Revenue, Costs & Net Profit", Theme.FontSection, tb, 14, 10);
            }

            // Legend
            int lx = Math.Max(260, Width - 270);
            DrawBoxLegend(g, lx, 12, Theme.AccentBlue, "Revenue");
            DrawBoxLegend(g, lx + 78, 12, Theme.AccentAmber, "COGS+Exp");
            DrawBoxLegend(g, lx + 166, 12, Theme.AccentGreen, "Net Profit");

            if (_series.Count == 0)
            {
                using (SolidBrush muted = new SolidBrush(Theme.TextMuted))
                {
                    g.DrawString("No ledger transactions recorded for the selected period.", Theme.FontLabel, muted, 16, 54);
                }
                return;
            }

            int padLeft = 68;
            int padRight = 20;
            int padTop = 44;
            int padBottom = 36;
            int plotW = Math.Max(80, Width - padLeft - padRight);
            int plotH = Math.Max(80, Height - padTop - padBottom);

            decimal maxVal = 100m;
            decimal minVal = 0m;
            foreach (KeyValuePair<string, decimal[]> kv in _series)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (kv.Value[i] > maxVal) maxVal = kv.Value[i];
                    if (kv.Value[i] < minVal) minVal = kv.Value[i];
                }
            }
            decimal span = maxVal - minVal;
            if (span <= 0m) span = 100m;

            float zeroY = padTop + (float)(maxVal / span) * plotH;

            using (Pen gridPen = new Pen(Color.FromArgb(226, 232, 240), 1))
            using (SolidBrush axisBrush = new SolidBrush(Theme.TextMuted))
            {
                for (int i = 0; i <= 4; i++)
                {
                    decimal v = minVal + (span * i / 4m);
                    float y = padTop + plotH - (plotH * i / 4f);
                    g.DrawLine(gridPen, padLeft, y, padLeft + plotW, y);
                    StringFormat sf = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                    g.DrawString(FormatCompact(v, _currency), Theme.FontSmall, axisBrush, padLeft - 6, y, sf);
                }
            }

            using (Pen zeroPen = new Pen(Theme.TextSecondary, 1.2f))
            {
                g.DrawLine(zeroPen, padLeft, zeroY, padLeft + plotW, zeroY);
            }

            int count = _series.Count;
            float groupW = (float)plotW / count;
            float barW = Math.Min(24f, Math.Max(8f, (groupW - 16f) / 3f));
            int idx = 0;

            foreach (KeyValuePair<string, decimal[]> kv in _series)
            {
                float centerX = padLeft + (idx * groupW) + (groupW / 2f);
                float startX = centerX - (1.5f * barW);

                Color[] cols = new Color[]
                {
                    Theme.AccentBlue,
                    Theme.AccentAmber,
                    kv.Value[2] >= 0m ? Theme.AccentGreen : Theme.AccentRed
                };

                for (int b = 0; b < 3; b++)
                {
                    decimal val = kv.Value[b];
                    float h = (float)(Math.Abs(val) / span) * plotH;
                    float y = val >= 0m ? zeroY - h : zeroY;
                    using (SolidBrush br = new SolidBrush(cols[b]))
                    {
                        g.FillRectangle(br, startX + (b * barW), y, barW - 2f, Math.Max(1f, h));
                    }
                }

                using (SolidBrush tb = new SolidBrush(Theme.TextSecondary))
                {
                    StringFormat sf = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString(kv.Key, Theme.FontSmall, tb, centerX, padTop + plotH + 8, sf);
                }
                idx++;
            }
        }

        private void DrawBoxLegend(Graphics g, int x, int y, Color c, string label)
        {
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillRectangle(b, x, y + 3, 10, 10);
            }
            using (SolidBrush tb = new SolidBrush(Theme.TextSecondary))
            {
                g.DrawString(label, Theme.FontSmall, tb, x + 14, y);
            }
        }

        private string FormatCompact(decimal val, string cur)
        {
            string sign = val < 0m ? "-" : "";
            decimal abs = Math.Abs(val);
            if (abs >= 1000000m) return sign + cur + (abs / 1000000m).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            if (abs >= 1000m) return sign + cur + (abs / 1000m).ToString("0.#", CultureInfo.InvariantCulture) + "k";
            return sign + cur + abs.ToString("0", CultureInfo.InvariantCulture);
        }
    }
}
