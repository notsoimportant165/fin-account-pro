'use strict';

let state = { settings: { CurrencySymbol: '₹', CompanyName: 'Loading...' }, products: [], productInsights: [], parties: [], partySummaries: [], recurringExpenses: [], ledger: [], summary: {}, forecast: [], backups: [], auditLog: [], authEnabled: false };
let lastPricingResult = null;
let editingLedgerId = null;
let editingProductId = null;
let editingPartyId = null;
let txLines = [];
let activeCamStream = null;
let monthlyHitBoxes = [];
let lastBeChartData = null;

const PAGE_TITLES = {
  dashboard: 'Executive Dashboard, Forecast & P&L',
  pricing: 'Pricing, Channels & Indian GST Calculator',
  indiatax: 'India Tax, GSTR-1/3B & Sec 43B(h)',
  breakeven: 'Break-Even Point & Discount Sensitivity',
  ledger: 'Invoices, Quotes, Credit Notes & Bank Sync',
  parties: 'Customers, Vendors & Party Aging',
  products: 'Products, FIFO Batches & Insights',
  backup: 'Recurring, Loans, Security & Backup'
};

function cur() {
  return (state.settings && state.settings.CurrencySymbol) ? state.settings.CurrencySymbol : '₹';
}

function fmtMoney(v) {
  const n = Number(v) || 0;
  const s = cur();
  const locale = s === '₹' ? 'en-IN' : 'en-US';
  const abs = Math.abs(n).toLocaleString(locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  return n < 0 ? `-${s}${abs}` : `${s}${abs}`;
}

function fmtPct(v) {
  return `${(Number(v) || 0).toFixed(2)}%`;
}

function esc(str) {
  return String(str == null ? '' : str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function showToast(msg) {
  const t = document.getElementById('toast');
  t.textContent = msg;
  t.classList.add('show');
  clearTimeout(window.__toastTimer);
  window.__toastTimer = setTimeout(() => t.classList.remove('show'), 2800);
}

async function api(url, opts) {
  const res = await fetch(url, Object.assign({ headers: { 'Content-Type': 'application/json' } }, opts || {}));
  if (res.status === 401) {
    document.getElementById('auth-overlay').classList.add('open');
    throw new Error('Authentication required');
  }
  if (!res.ok) throw new Error(await res.text());
  return res.json();
}

function applyTheme(theme) {
  const isLight = theme === 'light';
  document.documentElement.setAttribute('data-theme', isLight ? 'light' : 'dark');
  document.getElementById('btn-theme-toggle').textContent = isLight ? '🌙 Aurora Dark' : '☀️ Daylight';
  localStorage.setItem('finacct_theme', isLight ? 'light' : 'dark');
  drawMonthlyChart();
  if (lastBeChartData) drawBreakEvenChart(lastBeChartData.inp, lastBeChartData.res);
}

function closeMobileDrawer() {
  document.getElementById('sidebar').classList.remove('open');
  document.getElementById('sidebar-backdrop').classList.remove('open');
}

function switchPage(page) {
  document.querySelectorAll('.nav-btn').forEach((b) => b.classList.toggle('active', b.dataset.page === page));
  document.querySelectorAll('.mb-btn').forEach((b) => b.classList.toggle('active', b.dataset.page === page));
  document.querySelectorAll('.page').forEach((p) => p.classList.toggle('active', p.id === `page-${page}`));
  document.getElementById('page-title').textContent = PAGE_TITLES[page] || '';
  closeMobileDrawer();
  if (page === 'dashboard') drawMonthlyChart();
  if (page === 'breakeven') recalcBreakEven();
  if (page === 'indiatax') recalcIndiaTax();
  if (page === 'backup') renderRatios();
}

function closeModal(id) {
  document.getElementById(id).classList.remove('open');
}

async function checkAuthAndBoot() {
  try {
    const auth = await fetch('/api/auth/status').then((r) => r.json());
    if (auth.authEnabled && !auth.authenticated) {
      document.getElementById('auth-overlay').classList.add('open');
      return;
    }
    document.getElementById('auth-overlay').classList.remove('open');
    await refreshState();
  } catch (err) {
    console.error(err);
  }
}

async function refreshState() {
  const period = document.getElementById('dash-period').value || 'all';
  document.getElementById('link-export-pnl').href = `/api/export/pnl.html?period=${encodeURIComponent(period)}`;
  document.getElementById('link-export-gstr').href = `/api/export/gstr.json?period=${encodeURIComponent(period)}`;

  state = await api(`/api/state?period=${encodeURIComponent(period)}`);
  const gstinTag = state.settings.Gstin ? ` • ${state.settings.Gstin}` : '';
  document.getElementById('company-badge').textContent = `${state.settings.CompanyName} (${cur()})${gstinTag}`;
  if (state.settings.EntityType) document.getElementById('it-entity').value = state.settings.EntityType;

  document.getElementById('btn-lock-now').style.display = state.authEnabled ? 'inline-flex' : 'none';
  document.getElementById('sec-status-msg').textContent = state.authEnabled
    ? 'Passcode Lock: ENABLED (Protected)'
    : 'Passcode Lock: Disabled (Open)';

  renderDashboard();
  populateSelects();
  renderLedger();
  renderParties();
  renderProducts();
  renderRecurring();
  renderBackups();
  renderAuditLog();
  renderRatios();
  recalcPricing();
  recalcBreakEven();
  recalcIndiaTax();
  recalcTds();
  recalcToolTax();
  recalcLoan();
  recalcDep();
}

// ==================== DASHBOARD & FORECAST ====================
function renderDashboard() {
  const s = state.summary || {};
  const alerts = [];
  const overdueMsme = (s.msmeAlerts || []).filter((a) => a.isOverdue);
  if (overdueMsme.length > 0) {
    alerts.push(`<div class="alert-box">⚠️ <strong>Sec 43B(h) MSME Alert:</strong> ${overdueMsme.length} Micro/Small vendor bill(s) overdue beyond ${overdueMsme[0].maxDays} days (e.g. ${esc(overdueMsme[0].vendor)} • ${fmtMoney(overdueMsme[0].balanceDue)}). Settle before Mar 31!</div>`);
  }
  const curMonth = new Date().toISOString().slice(0, 7);
  const dueRec = (state.recurringExpenses || []).filter((r) => r.LastPostedMonth !== curMonth);
  if (dueRec.length > 0) {
    alerts.push(`<div class="alert-box info" style="display:flex;justify-content:space-between;align-items:center;gap:10px;flex-wrap:wrap;"><span>🔄 <strong>${dueRec.length} Recurring Monthly Expense(s)</strong> are due for ${curMonth}.</span><button class="btn btn-primary btn-sm" onclick="postDueRecurring()">Post Due Now</button></div>`);
  }
  document.getElementById('dash-alerts').innerHTML = alerts.join('');

  // Guided Empty State
  const emptyEl = document.getElementById('dash-empty-guide');
  if ((state.ledger || []).length === 0 && (state.products || []).length === 0) {
    emptyEl.innerHTML = `<div class="card empty-card">
      <h4>Welcome to FinAccount Pro India 👋</h4>
      <p>Start your clean GST &amp; Accounting ledger in 3 quick steps:</p>
      <div class="toolbar" style="justify-content:center;margin-top:12px;margin-bottom:0;">
        <button class="btn" onclick="document.getElementById('btn-open-settings').click()">1. Set GSTIN &amp; UPI</button>
        <button class="btn" onclick="switchPage('parties')">2. Add Customer / Vendor</button>
        <button class="btn btn-primary" onclick="openNewTxModal()">3. Create First GST Bill</button>
      </div>
    </div>`;
  } else {
    emptyEl.innerHTML = '';
  }

  document.getElementById('kpi-dash-rev').textContent = fmtMoney(s.netSalesRevenue);
  document.getElementById('kpi-dash-rev-sub').textContent = `${s.saleCount || 0} invoices • Discounts: ${fmtMoney(s.totalDiscountsGiven)}`;

  const gpEl = document.getElementById('kpi-dash-gross');
  gpEl.textContent = fmtMoney(s.netOperatingProfit);
  gpEl.style.color = (s.netOperatingProfit || 0) >= 0 ? 'var(--green)' : 'var(--red)';
  document.getElementById('kpi-dash-gross-sub').textContent = `Gross: ${fmtMoney(s.grossProfit)} (${fmtPct(s.grossMarginPercent)}) • Net: ${fmtPct(s.netProfitMarginPercent)}`;

  document.getElementById('kpi-dash-net').textContent = fmtMoney(s.totalReceivables);
  document.getElementById('kpi-dash-net-sub').textContent = `Receivables • Payables: ${fmtMoney(s.totalPayables)}`;

  document.getElementById('kpi-dash-cash').textContent = fmtMoney(s.netTaxLiability);
  document.getElementById('kpi-dash-cash-sub').textContent = `Cash Flow: ${fmtMoney(s.netCashFlow)} • ITC: ${fmtMoney(s.inputTaxPaid)}`;

  document.getElementById('tbody-forecast').innerHTML = (state.forecast || []).map((f) =>
    `<tr><td><strong>${f.horizonDays} Days</strong></td><td class="num pos">${fmtMoney(f.expectedReceivables)}</td><td class="num neg">${fmtMoney(f.expectedPayables + f.gstDueOutflow)}</td><td class="num ${f.projectedClosingCash >= 0 ? 'pos' : 'neg'}"><strong>${fmtMoney(f.projectedClosingCash)}</strong></td></tr>`
  ).join('');

  const expTb = document.getElementById('tbody-expense-break');
  const expEntries = Object.entries(s.expensesByCategory || {});
  expTb.innerHTML = expEntries.length
    ? expEntries.map(([k, v]) => `<tr><td>${esc(k)}</td><td class="num">${fmtMoney(v)}</td></tr>`).join('')
    : `<tr><td colspan="2" style="color:var(--text-muted)">No expenses in selected period</td></tr>`;

  const avgDisc = s.grossSalesAtList > 0 ? fmtPct((s.totalDiscountsGiven / s.grossSalesAtList) * 100) + ' avg discount' : '-';
  const cogsPct = s.netSalesRevenue > 0 ? fmtPct((s.totalCogs / s.netSalesRevenue) * 100) + ' of net sales' : '-';
  const pnlRows = [
    ['Gross Sales (at MRP / List Price)', fmtMoney(s.grossSalesAtList), `${s.saleCount || 0} GST invoices`, false],
    ['Less: Trade / Cash Discounts Given', fmtMoney(-(s.totalDiscountsGiven || 0)), avgDisc, false],
    ['Net Taxable Sales Revenue (Excl. GST)', fmtMoney(s.netSalesRevenue), '100.00% revenue base', true],
    ['Less: Cost of Goods Sold (FIFO COGS)', fmtMoney(-(s.totalCogs || 0)), cogsPct, false],
    ['Gross Profit', fmtMoney(s.grossProfit), `${fmtPct(s.grossMarginPercent)} Gross Margin`, true],
    ['Add: Other Income', fmtMoney(s.otherIncome), 'Non-inventory income', false],
    ['Less: UPI / Razorpay / Gateway Fees', fmtMoney(-(s.totalPaymentFees || 0)), 'Payment processing charges', false],
    ['Less: Operating Expenses', fmtMoney(-(s.totalOperatingExpenses || 0)), `${s.expenseCount || 0} expense entries`, false],
    ['Net Operating Profit (EBITDA / PBT)', fmtMoney(s.netOperatingProfit), `${fmtPct(s.netProfitMarginPercent)} Net Margin`, true],
    ['Output GST Collected + RCM Liability', fmtMoney((s.outputTaxCollected || 0) + (s.rcmTaxPayable || 0)), `Out: ${fmtMoney(s.outputTaxCollected)} | RCM: ${fmtMoney(s.rcmTaxPayable)}`, false],
    ['Input GST Credit (ITC)', fmtMoney(s.inputTaxPaid), `CGST: ${fmtMoney(s.inputCgst)} | SGST: ${fmtMoney(s.inputSgst)} | IGST: ${fmtMoney(s.inputIgst)}`, false],
    ['Net GST Payable / (ITC Carry-Forward)', fmtMoney(s.netTaxLiability), s.netTaxLiability > 0 ? 'Payable in GSTR-3B' : 'Excess ITC Credit', true],
    ['Closing Stock Valuation (FIFO Cost)', fmtMoney(s.inventoryCostValuation), `Retail Potential: ${fmtMoney(s.inventoryRetailValuation)}`, false]
  ];
  document.getElementById('tbody-pnl').innerHTML = pnlRows.map(([item, amt, note, hl]) =>
    `<tr class="${hl ? 'row-highlight' : ''}"><td>${esc(item)}</td><td class="num">${amt}</td><td>${esc(note)}</td></tr>`
  ).join('');

  drawMonthlyChart();
}

function drawMonthlyChart() {
  const canvas = document.getElementById('canvas-monthly');
  if (!canvas) return;
  const dpr = window.devicePixelRatio || 1;
  const w = canvas.parentElement.clientWidth - 4;
  const h = 230;
  if (w < 100) return;
  canvas.width = w * dpr;
  canvas.height = h * dpr;
  canvas.style.height = h + 'px';
  const ctx = canvas.getContext('2d');
  ctx.scale(dpr, dpr);
  ctx.clearRect(0, 0, w, h);
  monthlyHitBoxes = [];

  const isLight = document.documentElement.getAttribute('data-theme') === 'light';
  const axisCol = isLight ? '#475569' : '#94a3b8';
  const gridCol = isLight ? 'rgba(15,23,42,0.09)' : 'rgba(255,255,255,0.1)';

  const series = (state.summary && state.summary.monthlySeries) || {};
  const keys = Object.keys(series).sort();
  if (!keys.length) {
    ctx.fillStyle = axisCol;
    ctx.font = '13px Segoe UI';
    ctx.fillText('No ledger transactions recorded for the selected period.', 12, 40);
    return;
  }

  let maxVal = 100, minVal = 0;
  for (const k of keys) {
    for (let i = 0; i < 3; i++) {
      maxVal = Math.max(maxVal, series[k][i]);
      minVal = Math.min(minVal, series[k][i]);
    }
  }
  const span = Math.max(100, maxVal - minVal);
  const padL = 62, padR = 14, padT = 26, padB = 30;
  const pw = w - padL - padR;
  const ph = h - padT - padB;
  const zeroY = padT + (maxVal / span) * ph;

  ctx.strokeStyle = gridCol;
  ctx.fillStyle = axisCol;
  ctx.font = '11px Segoe UI';
  ctx.textAlign = 'right';
  for (let i = 0; i <= 4; i++) {
    const v = minVal + (span * i) / 4;
    const y = padT + ph - (ph * i) / 4;
    ctx.beginPath(); ctx.moveTo(padL, y); ctx.lineTo(padL + pw, y); ctx.stroke();
    ctx.fillText(compactNum(v), padL - 6, y + 4);
  }
  ctx.strokeStyle = isLight ? 'rgba(15,23,42,0.28)' : 'rgba(255,255,255,0.28)';
  ctx.beginPath(); ctx.moveTo(padL, zeroY); ctx.lineTo(padL + pw, zeroY); ctx.stroke();

  const groupW = pw / keys.length;
  const barW = Math.min(26, Math.max(8, (groupW - 16) / 3));
  keys.forEach((k, idx) => {
    const cx = padL + idx * groupW + groupW / 2;
    const sx = cx - 1.5 * barW;
    const cols = ['#38bdf8', '#fbbf24', series[k][2] >= 0 ? '#34d399' : '#fb7185'];
    for (let b = 0; b < 3; b++) {
      const val = series[k][b];
      const bh = Math.max(2, (Math.abs(val) / span) * ph);
      const y = val >= 0 ? zeroY - bh : zeroY;
      ctx.fillStyle = cols[b];
      ctx.fillRect(sx + b * barW, y, barW - 2, bh);
    }
    monthlyHitBoxes.push({ x1: padL + idx * groupW, x2: padL + (idx + 1) * groupW, month: k, vals: series[k] });
    ctx.fillStyle = axisCol;
    ctx.textAlign = 'center';
    ctx.fillText(k, cx, padT + ph + 18);
  });

  const leg = [['#38bdf8', 'Revenue'], ['#fbbf24', 'COGS+Exp'], ['#34d399', 'Net Profit']];
  let lx = padL;
  ctx.textAlign = 'left';
  leg.forEach(([c, lbl]) => {
    ctx.fillStyle = c; ctx.fillRect(lx, 6, 10, 10);
    ctx.fillStyle = axisCol; ctx.fillText(lbl, lx + 14, 15);
    lx += 82;
  });
}

function compactNum(v) {
  const s = v < 0 ? '-' : '';
  const a = Math.abs(v);
  if (cur() === '₹') {
    if (a >= 1e7) return `${s}₹${(a / 1e7).toFixed(1)}Cr`;
    if (a >= 1e5) return `${s}₹${(a / 1e5).toFixed(1)}L`;
    if (a >= 1e3) return `${s}₹${(a / 1e3).toFixed(0)}k`;
    return `${s}₹${a.toFixed(0)}`;
  }
  if (a >= 1e6) return `${s}${cur()}${(a / 1e6).toFixed(1)}M`;
  if (a >= 1e3) return `${s}${cur()}${(a / 1e3).toFixed(1)}k`;
  return `${s}${cur()}${a.toFixed(0)}`;
}

// ==================== PRICING, CHANNELS & TIERS ====================
function populateSelects() {
  const calcSel = document.getElementById('calc-product');
  const prevCalc = calcSel.value;
  calcSel.innerHTML = `<option value="">-- Manual Entry --</option>` +
    state.products.map((p) => `<option value="${esc(p.Id)}">${esc(p.Sku)} • ${esc(p.Name)} (GST ${p.TaxRatePercent}%)</option>`).join('');
  if (prevCalc) calcSel.value = prevCalc;

  const ptSel = document.getElementById('tx-party-select');
  ptSel.innerHTML = `<option value="">-- Manual / Walk-In Party --</option>` +
    (state.parties || []).map((p) => `<option value="${esc(p.Id)}">${esc(p.Name)} (${esc(p.PartyType)}${p.StateCode ? ' • St:' + p.StateCode : ''})</option>`).join('');
}

function syncGstChipHighlight(val) {
  document.querySelectorAll('#gst-slab-chips .chip').forEach((c) => {
    c.classList.toggle('active', Number(c.dataset.gst) === Number(val));
  });
}

function readPricingInput() {
  const solveMode = Number(document.getElementById('calc-solve-mode').value);
  const targetOrList = Number(document.getElementById('calc-list-target').value) || 0;
  return {
    solveMode,
    unitCost: Number(document.getElementById('calc-unit-cost').value) || 0,
    freightPerUnit: Number(document.getElementById('calc-freight').value) || 0,
    otherLandingCost: Number(document.getElementById('calc-other-land').value) || 0,
    unitOverhead: Number(document.getElementById('calc-overhead').value) || 0,
    listPrice: targetOrList,
    targetPercentOrAmount: targetOrList,
    discountMode: Number(document.getElementById('calc-disc-mode').value),
    primaryDiscountValue: Number(document.getElementById('calc-disc1').value) || 0,
    secondaryCashDiscountPercent: Number(document.getElementById('calc-disc2').value) || 0,
    taxMode: Number(document.getElementById('calc-tax-mode').value),
    taxRatePercent: Number(document.getElementById('calc-tax-rate').value) || 0,
    cessRatePercent: Number(document.getElementById('calc-cess-rate').value) || 0,
    gstSupplyType: document.getElementById('calc-supply-type').value || 'intra',
    paymentFeePercent: Number(document.getElementById('calc-fee-pct').value) || 0,
    paymentFeeFlat: Number(document.getElementById('calc-fee-flat').value) || 0,
    quantity: Math.max(1, Number(document.getElementById('calc-qty').value) || 1)
  };
}

async function recalcPricing() {
  const pi = readPricingInput();
  const r = await api('/api/pricing', { method: 'POST', body: JSON.stringify(pi) });
  lastPricingResult = r;
  const errEl = document.getElementById('calc-error');
  if (!r.isValid) { errEl.textContent = r.validationMessage || 'Invalid parameters'; return; }
  errEl.textContent = '';

  const pEl = document.getElementById('kpi-calc-profit');
  pEl.textContent = fmtMoney(r.netProfit);
  pEl.style.color = r.netProfit >= 0 ? 'var(--green)' : 'var(--red)';
  document.getElementById('kpi-calc-profit-sub').textContent = `Batch (${r.quantity} u): ${fmtMoney(r.batchNetProfit)}`;
  document.getElementById('kpi-calc-gross').textContent = fmtPct(r.grossMarginPercent);
  document.getElementById('kpi-calc-gross-sub').textContent = `Markup: ${fmtPct(r.markupPercent)} • Gross: ${fmtMoney(r.grossProfit)}`;
  document.getElementById('kpi-calc-netm').textContent = fmtPct(r.netMarginPercent);
  document.getElementById('kpi-calc-netm-sub').textContent = `ROI on Cost: ${fmtPct(r.roiOnCostPercent)}`;
  document.getElementById('kpi-calc-final').textContent = fmtMoney(r.finalInvoicePrice);
  document.getElementById('kpi-calc-final-sub').textContent = `Taxable: ${fmtMoney(r.netSellingPriceExclTax)} • Disc: ${fmtPct(r.effectiveDiscountPercent)}`;

  const segs = [
    ['Landed Cost', Math.max(0, r.landedCost), '#475569'],
    ['Overhead & Fees', Math.max(0, (r.totalUnitCostWithOverhead - r.landedCost) + r.paymentFeeAmount), '#d97706'],
    ['GST + Cess', Math.max(0, r.taxAmount), '#7c3aed'],
    ['Net Profit', Math.max(0, r.netProfit), '#059669']
  ];
  const tot = segs.reduce((a, b) => a + b[1], 0) || 1;
  document.getElementById('comp-bar').innerHTML = segs.map(([, val, col]) => {
    const pct = (val / tot) * 100;
    return pct > 0 ? `<div class="comp-seg" style="width:${pct.toFixed(2)}%;background:${col};">${pct >= 9 ? pct.toFixed(0) + '%' : ''}</div>` : '';
  }).join('');
  document.getElementById('comp-legend').innerHTML = segs.map(([name, val, col]) =>
    `<span><span class="legend-dot" style="background:${col};"></span>${name}: <strong>${fmtMoney(val)}</strong></span>`
  ).join('') + (r.netProfit < 0 ? `<span class="neg">Loss/unit: ${fmtMoney(r.netProfit)}</span>` : '');

  const gstDetail = pi.gstSupplyType === 'intra'
    ? `CGST (${(pi.taxRatePercent / 2).toFixed(2)}%): ${fmtMoney(r.cgstAmount)} + SGST: ${fmtMoney(r.sgstAmount)}`
    : `IGST (${pi.taxRatePercent}%): ${fmtMoney(r.igstAmount)}`;

  const rows = [
    ['Landed Cost Price', fmtMoney(r.landedCost), fmtMoney(r.landedCost * r.quantity), 'Unit Cost + Freight + Customs', false],
    ['Total Unit Cost (incl. Overhead)', fmtMoney(r.totalUnitCostWithOverhead), fmtMoney(r.batchCost), 'Landed Cost + Packing/Overhead', false],
    ['MRP / List Price', fmtMoney(r.listPrice), fmtMoney(r.listPrice * r.quantity), pi.solveMode === 0 ? 'Input MRP' : 'Solved Required MRP', true],
    ['Total Discount Given', fmtMoney(-r.totalDiscountAmount), fmtMoney(-r.batchDiscount), `Effective Discount: ${fmtPct(r.effectiveDiscountPercent)}`, false],
    ['Taxable Value (Excl. GST)', fmtMoney(r.netSellingPriceExclTax), fmtMoney(r.batchRevenueExclTax), 'Net Revenue recognized in P&L', true],
    [`Total GST (${pi.taxRatePercent}%)${pi.cessRatePercent > 0 ? ' + Cess ' + pi.cessRatePercent + '%' : ''}`, fmtMoney(r.taxAmount), fmtMoney(r.batchTax), gstDetail + (r.cessAmount > 0 ? ` + Cess ${fmtMoney(r.cessAmount)}` : ''), false],
    ['Final GST Invoice Value', fmtMoney(r.finalInvoicePrice), fmtMoney(r.batchInvoiceTotal), 'Total Payable by Buyer', true],
    ['UPI / Gateway / Marketplace Fee', fmtMoney(-r.paymentFeeAmount), fmtMoney(-r.batchFees), `${pi.paymentFeePercent}% + ${fmtMoney(pi.paymentFeeFlat)}`, false],
    ['Gross Profit', fmtMoney(r.grossProfit), fmtMoney(r.grossProfit * r.quantity), `Gross Margin: ${fmtPct(r.grossMarginPercent)} • Markup: ${fmtPct(r.markupPercent)}`, true],
    ['Net Profit (After Overhead & Fees)', fmtMoney(r.netProfit), fmtMoney(r.batchNetProfit), `Net Margin: ${fmtPct(r.netMarginPercent)} • ROI: ${fmtPct(r.roiOnCostPercent)}`, true]
  ];
  document.getElementById('tbody-calc-breakdown').innerHTML = rows.map(([m, u, b, f, hl]) =>
    `<tr class="${hl ? 'row-highlight' : ''}"><td>${esc(m)}</td><td class="num">${u}</td><td class="num">${b}</td><td>${esc(f)}</td></tr>`
  ).join('');

  const tierInput = Object.assign({}, pi, { listPrice: r.listPrice });
  const tiers = await api('/api/pricing/tiers', { method: 'POST', body: JSON.stringify(tierInput) });
  document.getElementById('tbody-tier-compare').innerHTML = tiers.map((t) =>
    `<tr><td>${esc(t.tierName)}</td><td class="num">${fmtMoney(t.netSelling)}</td><td class="num">${fmtMoney(t.finalInvoice)}</td><td class="num">${fmtPct(t.grossMarginPct)}</td><td class="num ${t.netProfit >= 0 ? 'pos' : 'neg'}">${fmtMoney(t.netProfit)}</td><td class="num">${fmtPct(t.netMarginPct)}</td></tr>`
  ).join('');

  const channels = await api('/api/pricing/channels', {
    method: 'POST',
    body: JSON.stringify({ landedCost: r.totalUnitCostWithOverhead, sellingPriceInclGst: r.finalInvoicePrice, gstRatePercent: pi.taxRatePercent })
  });
  document.getElementById('tbody-channel-compare').innerHTML = channels.map((c) =>
    `<tr><td><strong>${esc(c.channelName)}</strong></td><td class="num">${fmtMoney(c.platformFeesExclGst)}</td><td class="num">${fmtMoney(c.gstOnFeesItc)}</td><td class="num">${fmtMoney(c.tcsAndTdsWithheld)}</td><td class="num">${fmtMoney(c.netBankPayout)}</td><td class="num ${c.netProfit >= 0 ? 'pos' : 'neg'}">${fmtMoney(c.netProfit)}</td><td class="num">${fmtPct(c.netMarginPercent)}</td></tr>`
  ).join('');
}

function loadProductIntoCalc(p) {
  document.getElementById('calc-solve-mode').value = '0';
  document.getElementById('lbl-calc-target').textContent = 'MRP / List Price';
  document.getElementById('calc-unit-cost').value = p.UnitCost;
  document.getElementById('calc-freight').value = p.LandingCost;
  document.getElementById('calc-other-land').value = 0;
  document.getElementById('calc-overhead').value = 0;
  document.getElementById('calc-list-target').value = p.ListPrice;
  document.getElementById('calc-disc-mode').value = '0';
  document.getElementById('calc-disc1').value = p.DefaultDiscountPercent;
  document.getElementById('calc-disc2').value = 0;
  document.getElementById('calc-tax-rate').value = p.TaxRatePercent;
  syncGstChipHighlight(p.TaxRatePercent);
  document.getElementById('calc-fee-pct').value = p.FeePercent;
  document.getElementById('calc-fee-flat').value = 0;
  recalcPricing();
}

// ==================== INDIA TAX, GSTR-1/3B & MSME 43B(h) ====================
async function recalcIndiaTax() {
  const entityType = document.getElementById('it-entity').value;
  document.getElementById('it-old-regime-fields').style.display = entityType === 'prop_old' ? 'grid' : 'none';
  const presSel = document.getElementById('it-presumptive').value;

  const payload = {
    entityType,
    annualTurnover: Number(document.getElementById('it-turnover').value) || 0,
    bookProfit: Number(document.getElementById('it-profit').value) || 0,
    digitalReceiptsPercent: Number(document.getElementById('it-digital-pct').value) || 0,
    depreciationShield: Number(document.getElementById('it-dep-shield').value) || 0,
    sec80JJAA: Number(document.getElementById('it-80jjaa').value) || 0,
    usePresumptive: presSel !== 'none',
    presumptiveScheme: presSel === '44ada' ? '44ada' : '44ad',
    isStartup80IAC: document.getElementById('it-80iac').checked,
    sec80C: Number(document.getElementById('it-80c').value) || 0,
    sec80D: Number(document.getElementById('it-80d').value) || 0,
    sec80CCD1B: Number(document.getElementById('it-nps').value) || 0,
    sec24B: Number(document.getElementById('it-24b').value) || 0
  };

  const res = await api('/api/india-tax', { method: 'POST', body: JSON.stringify(payload) });
  document.getElementById('kpi-it-tax').textContent = fmtMoney(res.totalTax);
  document.getElementById('kpi-it-tax-sub').textContent = `Effective Rate: ${fmtPct(res.effectiveRatePercent)} (incl. 4% Cess)`;
  document.getElementById('kpi-it-saved').textContent = fmtMoney(res.estimatedTaxSaved);
  document.getElementById('kpi-it-saved-sub').textContent = `Deductions Applied: ${fmtMoney(res.deductionsApplied)}`;

  const s = state.summary || {};
  document.getElementById('kpi-gst-out').textContent = fmtMoney((s.outputTaxCollected || 0) + (s.rcmTaxPayable || 0));
  document.getElementById('kpi-gst-out-sub').textContent = `CGST ${fmtMoney(s.outputCgst)} + SGST ${fmtMoney(s.outputSgst)} + IGST ${fmtMoney(s.outputIgst)}`;
  document.getElementById('kpi-gst-itc').textContent = fmtMoney(s.inputTaxPaid);
  document.getElementById('kpi-gst-itc-sub').textContent = `Net GST Payable: ${fmtMoney(s.netTaxLiability)}`;

  document.getElementById('it-breakdown').textContent =
    `${res.regimeTitle}\n` +
    `----------------------------------------------------------\n` +
    `Base Business Income:        ${fmtMoney(res.baseIncome)}\n` +
    `Less Eligible Deductions:    ${fmtMoney(-res.deductionsApplied)}\n` +
    `Net Taxable Income:          ${fmtMoney(res.taxableIncome)}\n` +
    `Slab / Corporate Base Tax:   ${fmtMoney(res.baseTax)}\n` +
    `Less Sec 87A Rebate:         ${fmtMoney(-res.rebate87A)}\n` +
    `Add Surcharge:               ${fmtMoney(res.surcharge)}\n` +
    `Add 4% Health & Ed. Cess:    ${fmtMoney(res.cess)}\n` +
    `TOTAL INCOME TAX PAYABLE:    ${fmtMoney(res.totalTax)} (${fmtPct(res.effectiveRatePercent)})`;

  document.getElementById('tbody-adv-tax').innerHTML = (res.advanceTaxSchedule || []).map((a) =>
    `<tr><td>${esc(a.dueDate)}</td><td class="num">${a.cumulativePct}%</td><td class="num">${fmtMoney(a.cumulativeAmount)}</td></tr>`
  ).join('');

  const benefitsHtml = [
    `<div class="benefit-card"><h4>Sec 44AD / 44ADA Presumptive Comparison</h4><p>${esc(res.presumptiveNote)}<br>Presumptive Profit: <strong>${fmtMoney(res.presumptiveProfit)}</strong> vs Book Profit: <strong>${fmtMoney(res.bookProfit)}</strong></p></div>`,
    `<div class="benefit-card"><h4>Sec 32 Depreciation &amp; Sec 80JJAA Shield</h4><p>IT Act WDV depreciation &amp; 30% additional new-hire wage deduction directly reduce taxable profit.</p></div>`,
    `<div class="benefit-card"><h4>GSTR-1 Buckets &amp; RCM</h4><p>B2B Invoices: <strong>${(s.gstr1 && s.gstr1.b2b.length) || 0}</strong> • B2CS: <strong>${(s.gstr1 && s.gstr1.b2cs.length) || 0}</strong> • RCM Tax: <strong>${fmtMoney(s.rcmTaxPayable)}</strong></p></div>`
  ];
  res.notes.forEach((n) => benefitsHtml.push(`<div class="benefit-card"><h4>Regime Highlight</h4><p>${esc(n)}</p></div>`));
  document.getElementById('it-benefits-list').innerHTML = benefitsHtml.join('');

  const slabs = Object.entries(s.gstBySlab || {}).sort((a, b) => parseFloat(a[0]) - parseFloat(b[0]));
  document.getElementById('tbody-gst-slabs').innerHTML = slabs.length
    ? slabs.map(([slab, d]) => {
        const net = (d.outputGst || 0) - (d.inputItc || 0);
        return `<tr><td><strong>GST ${esc(slab)}</strong></td><td class="num">${fmtMoney(d.taxableSales)}</td><td class="num">${fmtMoney(d.outputGst)}</td><td class="num">${fmtMoney(d.inputItc)}</td><td class="num ${net > 0 ? 'neg' : 'pos'}">${fmtMoney(net)}</td></tr>`;
      }).join('')
    : `<tr><td colspan="5" style="color:var(--text-muted)">No GST transactions recorded</td></tr>`;

  const hsnList = Object.values((s.gstr1 && s.gstr1.hsnSummary) || {});
  document.getElementById('tbody-hsn-summary').innerHTML = hsnList.length
    ? hsnList.map((h) => `<tr><td><strong>${esc(h.hsn)}</strong></td><td class="num">${h.qty}</td><td class="num">${fmtMoney(h.taxableValue)}</td><td class="num">${fmtMoney(h.taxAmount)}</td><td class="num">${fmtMoney(h.totalValue)}</td></tr>`).join('')
    : `<tr><td colspan="5" style="color:var(--text-muted)">No HSN sales data</td></tr>`;

  const msme = s.msmeAlerts || [];
  document.getElementById('tbody-msme-aging').innerHTML = msme.length
    ? msme.map((m) => `<tr><td>${esc(m.ref)}</td><td>${esc(m.vendor)}</td><td class="num">${fmtMoney(m.balanceDue)}</td><td class="num">${m.ageDays}d / ${m.maxDays}d</td><td><span class="pill ${m.isOverdue ? 'pill-unpaid' : 'pill-partial'}">${m.isOverdue ? 'OVERDUE' : m.daysLeft + 'd left'}</span></td></tr>`).join('')
    : `<tr><td colspan="5" style="color:var(--text-muted)">No unpaid MSME vendor bills</td></tr>`;
}

function recalcTds() {
  const amt = Math.max(0, Number(document.getElementById('tds-amount').value) || 0);
  const rate = Math.max(0, Number(document.getElementById('tds-rate').value) || 0);
  const tds = amt * (rate / 100);
  document.getElementById('tds-result').textContent = `TDS: ${fmtMoney(tds)} | Net Pay: ${fmtMoney(amt - tds)}`;
}

// ==================== BREAK-EVEN ====================
async function recalcBreakEven() {
  const inp = {
    fixedCosts: Number(document.getElementById('be-fixed').value) || 0,
    variableCostPerUnit: Number(document.getElementById('be-var').value) || 0,
    listPrice: Number(document.getElementById('be-list').value) || 0,
    discountPercent: Number(document.getElementById('be-disc').value) || 0,
    projectedUnits: Number(document.getElementById('be-proj').value) || 0
  };
  const r = await api('/api/breakeven', { method: 'POST', body: JSON.stringify(inp) });
  lastBeChartData = { inp, res: r };

  document.getElementById('kpi-be-units').textContent = r.isViable ? `${r.breakEvenUnits.toFixed(1)} u` : 'Not Viable';
  document.getElementById('kpi-be-units-sub').textContent = r.isViable ? `Safety Margin: ${fmtPct(r.marginOfSafetyPercent)}` : 'Price <= Var Cost';
  document.getElementById('kpi-be-rev').textContent = r.isViable ? fmtMoney(r.breakEvenRevenue) : 'N/A';
  document.getElementById('kpi-be-rev-sub').textContent = `Effective Price: ${fmtMoney(r.effectiveSellingPrice)}`;
  document.getElementById('kpi-be-cm').textContent = fmtMoney(r.contributionMarginPerUnit);
  document.getElementById('kpi-be-cm-sub').textContent = `CM Ratio: ${fmtPct(r.contributionMarginRatioPercent)}`;
  const pp = document.getElementById('kpi-be-profit');
  pp.textContent = fmtMoney(r.projectedNetProfit);
  pp.style.color = r.projectedNetProfit >= 0 ? 'var(--green)' : 'var(--red)';
  document.getElementById('kpi-be-profit-sub').textContent = `Proj. Revenue: ${fmtMoney(r.projectedRevenue)}`;

  document.getElementById('tbody-be-sensitivity').innerHTML = r.sensitivityRows.map((row) => {
    const beStr = row.breakEvenUnits >= 0 ? row.breakEvenUnits.toFixed(0) : 'Never';
    const volStr = row.discountPercent === 0 ? 'Baseline'
      : (row.volumeChangeNeededPercent === -9999 ? 'Impossible' : `+${row.volumeChangeNeededPercent.toFixed(1)}%`);
    return `<tr class="${row.profitPerUnit <= 0 ? 'neg' : ''}"><td class="num">${row.discountPercent}%</td><td class="num">${fmtMoney(row.effectivePrice)}</td><td class="num">${fmtMoney(row.profitPerUnit)}</td><td class="num">${fmtPct(row.grossMarginPercent)}</td><td class="num">${beStr}</td><td class="num">${volStr}</td></tr>`;
  }).join('');

  drawBreakEvenChart(inp, r);
}

function drawBreakEvenChart(inp, res) {
  const canvas = document.getElementById('canvas-breakeven');
  if (!canvas) return;
  const dpr = window.devicePixelRatio || 1;
  const w = canvas.parentElement.clientWidth - 4;
  const h = 290;
  if (w < 100) return;
  canvas.width = w * dpr;
  canvas.height = h * dpr;
  canvas.style.height = h + 'px';
  const ctx = canvas.getContext('2d');
  ctx.scale(dpr, dpr);
  ctx.clearRect(0, 0, w, h);

  const isLight = document.documentElement.getAttribute('data-theme') === 'light';
  const axisCol = isLight ? '#475569' : '#94a3b8';
  const gridCol = isLight ? 'rgba(15,23,42,0.09)' : 'rgba(255,255,255,0.1)';

  const maxU = Math.max(inp.projectedUnits * 1.25, res.isViable ? res.breakEvenUnits * 1.8 : 100, 10);
  const maxRev = maxU * res.effectiveSellingPrice;
  const maxCost = inp.fixedCosts + inp.variableCostPerUnit * maxU;
  const maxY = Math.max(maxRev, maxCost, 100);

  const padL = 64, padR = 18, padT = 28, padB = 34;
  const pw = w - padL - padR;
  const ph = h - padT - padB;
  lastBeChartData.geom = { padL, padT, pw, ph, maxU, maxY };

  ctx.strokeStyle = gridCol;
  ctx.fillStyle = axisCol;
  ctx.font = '11px Segoe UI';
  for (let i = 0; i <= 4; i++) {
    const y = padT + ph - (ph * i) / 4;
    ctx.beginPath(); ctx.moveTo(padL, y); ctx.lineTo(padL + pw, y); ctx.stroke();
    ctx.textAlign = 'right';
    ctx.fillText(compactNum((maxY * i) / 4), padL - 6, y + 4);

    const x = padL + (pw * i) / 4;
    ctx.beginPath(); ctx.moveTo(x, padT); ctx.lineTo(x, padT + ph); ctx.stroke();
    ctx.textAlign = 'center';
    ctx.fillText(`${Math.round((maxU * i) / 4)} u`, x, padT + ph + 18);
  }

  const fixedY = padT + ph - (inp.fixedCosts / maxY) * ph;
  ctx.save(); ctx.setLineDash([5, 4]); ctx.strokeStyle = axisCol; ctx.lineWidth = 1.5;
  ctx.beginPath(); ctx.moveTo(padL, fixedY); ctx.lineTo(padL + pw, fixedY); ctx.stroke(); ctx.restore();

  ctx.strokeStyle = '#fb7185'; ctx.lineWidth = 2.5;
  ctx.beginPath(); ctx.moveTo(padL, fixedY); ctx.lineTo(padL + pw, padT + ph - (maxCost / maxY) * ph); ctx.stroke();

  ctx.strokeStyle = '#34d399';
  ctx.beginPath(); ctx.moveTo(padL, padT + ph); ctx.lineTo(padL + pw, padT + ph - (maxRev / maxY) * ph); ctx.stroke();

  if (res.isViable && res.breakEvenUnits <= maxU) {
    const bx = padL + (res.breakEvenUnits / maxU) * pw;
    const by = padT + ph - (res.breakEvenRevenue / maxY) * ph;
    ctx.fillStyle = '#38bdf8';
    ctx.beginPath(); ctx.arc(bx, by, 5.5, 0, Math.PI * 2); ctx.fill();
    ctx.font = 'bold 11px Segoe UI'; ctx.textAlign = 'left';
    ctx.fillText(`BE: ${res.breakEvenUnits.toFixed(0)} u (${fmtMoney(res.breakEvenRevenue)})`, Math.min(bx + 8, padL + pw - 165), Math.max(padT + 14, by - 10));
  }
}

// ==================== LEDGER, QUOTES, CREDIT NOTES & BANK SYNC ====================
function renderLedger() {
  const tf = document.getElementById('ledger-type-filter').value;
  const sf = document.getElementById('ledger-status-filter').value;
  const q = (document.getElementById('ledger-search').value || '').trim().toLowerCase();
  const types = ['Sale', 'Purchase', 'Expense', 'OtherIncome', 'Quote', 'CreditNote', 'DebitNote'];
  const pills = ['pill-sale', 'pill-purchase', 'pill-expense', 'pill-income', 'pill-partial', 'pill-unpaid', 'pill-partial'];

  const list = [...state.ledger].sort((a, b) => (b.DateIso || '').localeCompare(a.DateIso || '')).filter((e) => {
    if (tf !== '' && String(e.EntryType) !== tf) return false;
    const st = e.PaymentStatus || 'Paid';
    if (sf !== '' && st !== sf) return false;
    if (q) {
      const hay = `${e.ReferenceNo} ${e.PartyName} ${e.CustomerGstin || ''} ${e.Category} ${e.Description} ${e.ProductSku} ${e.HsnSac || ''}`.toLowerCase();
      if (!hay.includes(q)) return false;
    }
    return true;
  });

  let sumIn = 0, sumOut = 0, sumBal = 0;
  list.forEach((e) => {
    if (e.EntryType === 0 || e.EntryType === 3) sumIn += Number(e.NetAmountExclTax) || 0;
    else if (e.EntryType === 1 || e.EntryType === 2) sumOut += Number(e.TotalAmount) || 0;
    sumBal += Number(e.BalanceDue) || 0;
  });
  document.getElementById('ledger-summary').textContent =
    `Showing ${list.length} documents • Net Sales/Income: ${fmtMoney(sumIn)} • Purchases/Expenses: ${fmtMoney(sumOut)} • Open Balance: ${fmtMoney(sumBal)}`;

  document.getElementById('tbody-ledger').innerHTML = list.map((e) => {
    const pCls = e.ProfitAmount > 0 ? 'pos' : (e.ProfitAmount < 0 ? 'neg' : '');
    const st = e.PaymentStatus || 'Paid';
    const stPill = st === 'Paid' ? 'pill-paid' : (st === 'Partial' || st === 'Open Quote' ? 'pill-partial' : 'pill-unpaid');
    const bal = Number(e.BalanceDue) || 0;
    const isQuoteOpen = Number(e.EntryType) === 4 && !e.ConvertedInvoiceId;
    const waText = encodeURIComponent(`Hello ${e.PartyName}, reminder for Invoice ${e.ReferenceNo} (${fmtMoney(e.TotalAmount)}). Balance due: ${fmtMoney(bal)}.${state.settings.UpiId ? ' Pay via UPI: ' + state.settings.UpiId : ''}`);
    return `<tr>
      <td>${esc(e.DateIso)}</td>
      <td><span class="pill ${pills[e.EntryType] || 'pill-sale'}">${types[e.EntryType] || 'Sale'}</span>${e.IsRcm ? ' <small>(RCM)</small>' : ''}</td>
      <td>${esc(e.ReferenceNo)}</td>
      <td>${esc(e.PartyName)}${e.CustomerGstin ? `<br><small style="color:var(--text-muted)">${esc(e.CustomerGstin)}</small>` : ''}</td>
      <td>${esc(e.Description)}${e.Items && e.Items.length > 1 ? ` <small>(${e.Items.length} items)</small>` : ''}</td>
      <td><span class="pill ${stPill}">${esc(st)}</span></td>
      <td class="num">${fmtMoney(e.NetAmountExclTax)}</td>
      <td class="num">${fmtMoney(e.TaxAmount)}</td>
      <td class="num">${fmtMoney(e.TotalAmount)}</td>
      <td class="num ${bal > 0 ? 'neg' : ''}">${fmtMoney(bal)}</td>
      <td class="num ${pCls}">${fmtMoney(e.ProfitAmount)}</td>
      <td style="white-space:nowrap;">
        ${isQuoteOpen ? `<button class="btn btn-sm btn-primary" onclick="convertQuote('${esc(e.Id)}')">To Invoice</button>` : ''}
        ${bal > 0 ? `<button class="btn btn-sm btn-emerald" onclick="recordPayment('${esc(e.Id)}', ${bal})">Pay</button>` : ''}
        ${bal > 0 && e.EntryType === 0 ? `<a href="https://wa.me/?text=${waText}" target="_blank" class="btn btn-sm">WA</a>` : ''}
        ${(e.EntryType === 0 || e.EntryType === 4 || e.EntryType === 5) ? `<a href="/api/invoice/${esc(e.Id)}.html" target="_blank" class="btn btn-sm">PDF/QR</a>` : ''}
        <button class="btn btn-sm" onclick="openEditTx('${esc(e.Id)}')">Edit</button>
        <button class="btn btn-sm btn-danger" onclick="deleteTx('${esc(e.Id)}')">Del</button>
      </td>
    </tr>`;
  }).join('');

  // Mobile card view
  document.getElementById('cards-ledger').innerHTML = list.length ? list.map((e) => {
    const st = e.PaymentStatus || 'Paid';
    const stPill = st === 'Paid' ? 'pill-paid' : (st === 'Partial' || st === 'Open Quote' ? 'pill-partial' : 'pill-unpaid');
    const bal = Number(e.BalanceDue) || 0;
    const isQuoteOpen = Number(e.EntryType) === 4 && !e.ConvertedInvoiceId;
    return `<div class="m-card">
      <div class="m-card-top"><strong>${esc(e.ReferenceNo)} • ${esc(e.PartyName)}</strong><span class="pill ${stPill}">${esc(st)}</span></div>
      <div class="m-card-meta">${esc(e.DateIso)} • ${types[e.EntryType] || 'Sale'} • ${esc(e.Description)}</div>
      <div style="display:flex;justify-content:space-between;margin-bottom:8px;">
        <span>Total: <strong>${fmtMoney(e.TotalAmount)}</strong> (GST ${fmtMoney(e.TaxAmount)})</span>
        <span>${bal > 0 ? `<strong class="neg">Due ${fmtMoney(bal)}</strong>` : ''}</span>
      </div>
      <div class="m-card-actions">
        ${isQuoteOpen ? `<button class="btn btn-sm btn-primary" onclick="convertQuote('${esc(e.Id)}')">Convert Invoice</button>` : ''}
        ${bal > 0 ? `<button class="btn btn-sm btn-emerald" onclick="recordPayment('${esc(e.Id)}', ${bal})">Pay</button>` : ''}
        ${(e.EntryType === 0 || e.EntryType === 4 || e.EntryType === 5) ? `<a href="/api/invoice/${esc(e.Id)}.html" target="_blank" class="btn btn-sm">PDF/QR</a>` : ''}
        <button class="btn btn-sm" onclick="openEditTx('${esc(e.Id)}')">Edit</button>
        <button class="btn btn-sm btn-danger" onclick="deleteTx('${esc(e.Id)}')">Del</button>
      </div>
    </div>`;
  }).join('') : `<div class="empty-card"><h4>No matching documents</h4><p>Click + New Invoice / Quote to add one.</p></div>`;
}

window.convertQuote = async (id) => {
  if (!confirm('Convert this Quotation into a Tax Invoice and deduct FIFO stock?')) return;
  await api(`/api/ledger/${encodeURIComponent(id)}/convert`, { method: 'POST' });
  showToast('Quote converted to GST Tax Invoice!');
  refreshState();
};

window.recordPayment = async (id, balDue) => {
  const amtStr = prompt(`Enter payment amount (Balance Due: ${fmtMoney(balDue)}):`, String(balDue));
  if (amtStr == null) return;
  const amount = Number(amtStr) || 0;
  if (amount <= 0) return;
  await api(`/api/ledger/${encodeURIComponent(id)}/payment`, {
    method: 'POST',
    body: JSON.stringify({ amount, paymentMode: 'UPI', period: document.getElementById('dash-period').value })
  });
  showToast(`Recorded payment of ${fmtMoney(amount)}`);
  refreshState();
};

function renderTxLines() {
  const container = document.getElementById('tx-lines-container');
  const prodOpts = `<option value="">-- Custom Item --</option>` +
    state.products.map((p) => `<option value="${esc(p.Sku)}">${esc(p.Sku)} • ${esc(p.Name)}</option>`).join('');

  container.innerHTML = txLines.map((ln, i) => `
    <div class="line-item-row" data-idx="${i}">
      <select class="ln-prod">${prodOpts}</select>
      <input type="number" class="ln-qty" step="1" min="0" value="${ln.Quantity}" title="Qty" placeholder="Qty" />
      <input type="number" class="ln-cost" step="0.01" value="${ln.UnitCostPrice}" title="Cost" placeholder="Cost" />
      <input type="number" class="ln-list" step="0.01" value="${ln.UnitListPrice}" title="MRP/Rate" placeholder="Rate" />
      <input type="number" class="ln-disc" step="0.1" value="${ln.DiscountPercent}" title="Disc %" placeholder="Disc%" />
      <select class="ln-tax">${[0, 0.25, 3, 5, 12, 18, 28].map((r) => `<option value="${r}" ${Number(ln.TaxRatePercent) === r ? 'selected' : ''}>${r}%</option>`).join('')}</select>
      <button type="button" class="btn btn-sm btn-danger ln-del" ${txLines.length <= 1 ? 'disabled' : ''}>✕</button>
    </div>
  `).join('');

  container.querySelectorAll('.line-item-row').forEach((row) => {
    const idx = Number(row.dataset.idx);
    const prodSel = row.querySelector('.ln-prod');
    prodSel.value = txLines[idx].ProductSku || '';
    prodSel.addEventListener('change', () => {
      const p = state.products.find((x) => x.Sku === prodSel.value);
      if (p) {
        txLines[idx].ProductSku = p.Sku;
        txLines[idx].HsnSac = p.HsnSac || '';
        txLines[idx].Description = p.Name;
        txLines[idx].UnitCostPrice = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
        txLines[idx].UnitListPrice = p.ListPrice;
        txLines[idx].DiscountPercent = p.DefaultDiscountPercent;
        txLines[idx].TaxRatePercent = p.TaxRatePercent;
        if (idx === 0 && !document.getElementById('tx-desc').value) document.getElementById('tx-desc').value = p.Name;
        renderTxLines();
        updateTxPreview();
      }
    });
    const bindNum = (sel, field) => row.querySelector(sel).addEventListener('input', (e) => {
      txLines[idx][field] = Number(e.target.value) || 0;
      updateTxPreview();
    });
    bindNum('.ln-qty', 'Quantity');
    bindNum('.ln-cost', 'UnitCostPrice');
    bindNum('.ln-list', 'UnitListPrice');
    bindNum('.ln-disc', 'DiscountPercent');
    row.querySelector('.ln-tax').addEventListener('change', (e) => {
      txLines[idx].TaxRatePercent = Number(e.target.value) || 0;
      updateTxPreview();
    });
    row.querySelector('.ln-del').addEventListener('click', () => {
      if (txLines.length > 1) { txLines.splice(idx, 1); renderTxLines(); updateTxPreview(); }
    });
  });
}

function openNewTxModal(prefill) {
  editingLedgerId = null;
  document.getElementById('modal-ledger-title').textContent = 'New GST Invoice / Document';
  document.getElementById('tx-date').value = (prefill && prefill.DateIso) || new Date().toISOString().slice(0, 10);
  document.getElementById('tx-type').value = String(prefill && prefill.EntryType != null ? prefill.EntryType : 0);
  document.getElementById('tx-party-select').value = '';
  document.getElementById('tx-ref').value = (prefill && prefill.ReferenceNo) || `GST-${1001 + state.ledger.length}`;
  document.getElementById('tx-party').value = (prefill && prefill.PartyName) || '';
  document.getElementById('tx-gstin').value = (prefill && prefill.CustomerGstin) || '';
  document.getElementById('tx-cat').value = (prefill && prefill.Category) || 'Sales';
  document.getElementById('tx-supply').value = (prefill && prefill.GstSupplyType) || 'intra';
  document.getElementById('tx-desc').value = (prefill && prefill.Description) || '';
  document.getElementById('tx-fee').value = (prefill && prefill.FeeAmount) || 0;
  document.getElementById('tx-pay-mode').value = 'UPI';
  document.getElementById('tx-pay-status').value = 'Paid';
  document.getElementById('tx-tax-inc').checked = Boolean(prefill && prefill.TaxInclusive);
  document.getElementById('tx-adj-stock').checked = true;
  document.getElementById('tx-adj-stock').disabled = false;
  document.getElementById('tx-is-rcm').checked = false;
  document.getElementById('tx-is-msme').checked = false;

  txLines = [{
    ProductSku: (prefill && prefill.ProductSku) || '',
    HsnSac: (prefill && prefill.HsnSac) || '',
    Description: (prefill && prefill.Description) || 'Item 1',
    Quantity: (prefill && prefill.Quantity) || 1,
    UnitCostPrice: (prefill && prefill.UnitCostPrice) || 0,
    UnitListPrice: (prefill && prefill.UnitListPrice) || 0,
    DiscountPercent: (prefill && prefill.DiscountPercent) || 0,
    TaxRatePercent: (prefill && prefill.TaxRatePercent != null) ? prefill.TaxRatePercent : (state.settings.DefaultTaxRate || 18)
  }];
  renderTxLines();
  updateTxPreview();
  document.getElementById('modal-ledger').classList.add('open');
}

window.openEditTx = (id) => {
  const e = state.ledger.find((x) => x.Id === id);
  if (!e) return;
  editingLedgerId = id;
  document.getElementById('modal-ledger-title').textContent = 'Edit Ledger Document';
  document.getElementById('tx-date').value = e.DateIso;
  document.getElementById('tx-type').value = String(e.EntryType);
  document.getElementById('tx-party-select').value = '';
  document.getElementById('tx-ref').value = e.ReferenceNo;
  document.getElementById('tx-party').value = e.PartyName;
  document.getElementById('tx-gstin').value = e.CustomerGstin || '';
  document.getElementById('tx-cat').value = e.Category;
  document.getElementById('tx-supply').value = e.GstSupplyType || 'intra';
  document.getElementById('tx-desc').value = e.Description;
  document.getElementById('tx-fee').value = e.FeeAmount;
  document.getElementById('tx-pay-mode').value = e.PaymentMode || 'UPI';
  document.getElementById('tx-pay-status').value = e.PaymentStatus || 'Paid';
  document.getElementById('tx-paid-amt').value = e.PaidAmount != null ? e.PaidAmount : e.TotalAmount;
  document.getElementById('tx-tax-inc').checked = Boolean(e.TaxInclusive);
  document.getElementById('tx-adj-stock').checked = false;
  document.getElementById('tx-adj-stock').disabled = true;
  document.getElementById('tx-is-rcm').checked = Boolean(e.IsRcm);
  document.getElementById('tx-is-msme').checked = Boolean(e.IsMsmeVendor);

  txLines = (Array.isArray(e.Items) && e.Items.length > 0)
    ? e.Items.map((it) => Object.assign({}, it))
    : [{
        ProductSku: e.ProductSku || '',
        HsnSac: e.HsnSac || '',
        Description: e.Description || '',
        Quantity: e.Quantity,
        UnitCostPrice: e.UnitCostPrice,
        UnitListPrice: e.UnitListPrice,
        DiscountPercent: e.DiscountPercent,
        TaxRatePercent: e.TaxRatePercent
      }];
  renderTxLines();
  updateTxPreview();
  document.getElementById('modal-ledger').classList.add('open');
};

function updateTxPreview() {
  const type = Number(document.getElementById('tx-type').value);
  const fee = Math.max(0, Number(document.getElementById('tx-fee').value) || 0);
  const inc = document.getElementById('tx-tax-inc').checked;
  const supply = document.getElementById('tx-supply').value;
  const isSalesSide = (type === 0 || type === 3 || type === 4 || type === 5);

  let gross = 0, disc = 0, net = 0, tax = 0, total = 0, cogs = 0;
  for (const ln of txLines) {
    const q = Math.max(0, Number(ln.Quantity) || 0);
    const dFrac = Math.min(100, Math.max(0, Number(ln.DiscountPercent) || 0)) / 100;
    const tFact = 1 + Math.max(0, Number(ln.TaxRatePercent) || 0) / 100;
    const base = isSalesSide ? Math.max(0, Number(ln.UnitListPrice) || 0) : Math.max(0, Number(ln.UnitCostPrice) || 0);
    const g = q * base;
    const d = g * dFrac;
    const a = g - d;
    const tot = inc ? a : a * tFact;
    const n = inc ? (tFact > 0 ? tot / tFact : tot) : a;
    gross += g; disc += d; net += n; tax += (tot - n); total += tot;
    if (type === 0 || type === 5) cogs += q * Math.max(0, Number(ln.UnitCostPrice) || 0);
  }
  const stSel = document.getElementById('tx-pay-status').value;
  if (stSel === 'Paid') document.getElementById('tx-paid-amt').value = total.toFixed(2);
  else if (stSel === 'Unpaid') document.getElementById('tx-paid-amt').value = '0';

  const profit = type === 0 ? (net - cogs - fee) : (type === 5 ? -(net - cogs) : (type === 2 ? -(net + fee) : (type === 3 ? net - fee : 0)));
  const gstSplit = supply === 'intra'
    ? `CGST ${fmtMoney(tax / 2)} + SGST ${fmtMoney(tax / 2)}`
    : `IGST ${fmtMoney(tax)}`;

  document.getElementById('tx-preview').textContent =
    `Lines: ${txLines.length}   Gross: ${fmtMoney(gross)}   Discount: ${fmtMoney(disc)}   Taxable: ${fmtMoney(net)}\n` +
    `GST: ${fmtMoney(tax)} (${gstSplit})   Total: ${fmtMoney(total)}\n` +
    `COGS: ${fmtMoney(cogs)}   Net Profit/Impact: ${fmtMoney(profit)}`;
}

window.deleteTx = async (id) => {
  if (!confirm('Delete this ledger document?')) return;
  const period = document.getElementById('dash-period').value || 'all';
  await api(`/api/ledger/${encodeURIComponent(id)}?period=${encodeURIComponent(period)}`, { method: 'DELETE' });
  showToast('Document deleted');
  refreshState();
};

// ==================== PARTIES MASTER ====================
function renderParties() {
  const q = (document.getElementById('party-search').value || '').trim().toLowerCase();
  const list = (state.partySummaries || []).filter((p) => !q || `${p.Name} ${p.Gstin} ${p.Phone}`.toLowerCase().includes(q));
  let totRec = 0, totPay = 0;
  list.forEach((p) => { totRec += p.ReceivableBalance; totPay += p.PayableBalance; });
  document.getElementById('party-summary').textContent =
    `Parties: ${list.length} • Total Receivables: ${fmtMoney(totRec)} • Total Payables: ${fmtMoney(totPay)}`;

  document.getElementById('tbody-parties').innerHTML = list.map((p) => `<tr>
    <td><strong>${esc(p.Name)}</strong>${p.Phone ? `<br><small style="color:var(--text-muted)">${esc(p.Phone)}</small>` : ''}</td>
    <td>${esc(p.PartyType || 'Ledger')}</td>
    <td>${esc(p.Gstin || 'Unregistered')}${p.StateCode ? ` (St ${esc(p.StateCode)})` : ''}</td>
    <td>${p.IsMsme ? '<span class="pill pill-partial">MSME</span>' : '-'}</td>
    <td class="num">${fmtMoney(p.TotalSales + p.TotalPurchases)}</td>
    <td class="num ${p.ReceivableBalance > 0 ? 'pos' : ''}">${fmtMoney(p.ReceivableBalance)}</td>
    <td class="num ${p.PayableBalance > 0 ? 'neg' : ''}">${fmtMoney(p.PayableBalance)}</td>
    <td class="num">${fmtMoney(p.Aging0to30)}</td>
    <td class="num">${fmtMoney(p.Aging31to60)}</td>
    <td class="num">${fmtMoney(p.Aging60Plus)}</td>
    <td style="white-space:nowrap;">
      <button class="btn btn-sm" onclick="openPartyStatement('${esc(p.Name)}')">Statement</button>
      ${p.Id ? `<button class="btn btn-sm" onclick="openEditParty('${esc(p.Id)}')">Edit</button><button class="btn btn-sm btn-danger" onclick="deleteParty('${esc(p.Id)}')">Del</button>` : ''}
    </td>
  </tr>`).join('');

  document.getElementById('cards-parties').innerHTML = list.length ? list.map((p) => `<div class="m-card">
    <div class="m-card-top"><strong>${esc(p.Name)}</strong><span class="pill pill-purchase">${esc(p.PartyType || 'Party')}</span></div>
    <div class="m-card-meta">GSTIN: ${esc(p.Gstin || 'Unregistered')} ${p.IsMsme ? '• MSME' : ''}</div>
    <div style="display:flex;justify-content:space-between;margin-bottom:8px;">
      <span>Recv: <strong class="pos">${fmtMoney(p.ReceivableBalance)}</strong></span>
      <span>Pay: <strong class="neg">${fmtMoney(p.PayableBalance)}</strong></span>
    </div>
    <div class="m-card-actions">
      <button class="btn btn-sm" onclick="openPartyStatement('${esc(p.Name)}')">Statement</button>
      ${p.Id ? `<button class="btn btn-sm" onclick="openEditParty('${esc(p.Id)}')">Edit</button><button class="btn btn-sm btn-danger" onclick="deleteParty('${esc(p.Id)}')">Del</button>` : ''}
    </div>
  </div>`).join('') : `<div class="empty-card"><h4>No parties added yet</h4><p>Add customers &amp; vendors to auto-detect CGST/SGST vs IGST.</p></div>`;
}

window.openPartyStatement = (name) => {
  const types = ['Sale', 'Purchase', 'Expense', 'OtherIncome', 'Quote', 'CreditNote', 'DebitNote'];
  const txs = state.ledger.filter((e) => (e.PartyName || '').toLowerCase() === name.toLowerCase());
  document.getElementById('stmt-title').textContent = `Ledger Statement — ${name}`;
  const bal = txs.reduce((a, e) => a + (Number(e.BalanceDue) || 0), 0);
  document.getElementById('stmt-summary').textContent = `${txs.length} transaction(s) • Total Open Balance: ${fmtMoney(bal)}`;
  document.getElementById('tbody-stmt').innerHTML = txs.map((e) =>
    `<tr><td>${esc(e.DateIso)}</td><td>${types[e.EntryType] || 'Sale'}</td><td>${esc(e.ReferenceNo)}</td><td>${esc(e.PaymentStatus || 'Paid')}</td><td class="num">${fmtMoney(e.TotalAmount)}</td><td class="num">${fmtMoney(e.BalanceDue || 0)}</td></tr>`
  ).join('');
  document.getElementById('modal-stmt-wrap').classList.add('open');
};

window.openEditParty = (id) => {
  const p = state.parties.find((x) => x.Id === id);
  if (!p) return;
  editingPartyId = id;
  document.getElementById('modal-party-title').textContent = 'Edit Customer / Vendor';
  document.getElementById('pt-name').value = p.Name;
  document.getElementById('pt-type').value = p.PartyType || 'Customer';
  document.getElementById('pt-gstin').value = p.Gstin || '';
  document.getElementById('pt-statecode').value = p.StateCode || '';
  document.getElementById('pt-phone').value = p.Phone || '';
  document.getElementById('pt-email').value = p.Email || '';
  document.getElementById('pt-msme').checked = Boolean(p.IsMsme);
  document.getElementById('pt-msme-cat').value = p.MsmeCategory || '';
  document.getElementById('pt-udyam').value = p.UdyamNo || '';
  document.getElementById('pt-credit').value = p.CreditDays || 30;
  document.getElementById('pt-addr').value = p.Address || '';
  document.getElementById('modal-party').classList.add('open');
};

window.deleteParty = async (id) => {
  if (!confirm('Delete this party from master?')) return;
  await api(`/api/parties/${encodeURIComponent(id)}`, { method: 'DELETE' });
  showToast('Party deleted');
  refreshState();
};

// ==================== PRODUCTS, FIFO & INSIGHTS ====================
function renderProducts() {
  const q = (document.getElementById('prod-search').value || '').trim().toLowerCase();
  const list = state.products.filter((p) => !q || `${p.Sku} ${p.HsnSac || ''} ${p.Name} ${p.Category}`.toLowerCase().includes(q));
  const insMap = new Map((state.productInsights || []).map((i) => [i.Id, i]));

  let units = 0, costVal = 0, retVal = 0, low = 0;
  const rowsHtml = list.map((p) => {
    const tc = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
    const netSell = (Number(p.ListPrice) || 0) * (1 - (Number(p.DefaultDiscountPercent) || 0) / 100);
    const gp = netSell - tc;
    const gm = netSell > 0 ? (gp / netSell) * 100 : 0;
    const sv = (Number(p.StockQty) || 0) * tc;
    units += Number(p.StockQty) || 0;
    costVal += sv;
    retVal += (Number(p.StockQty) || 0) * netSell;
    const isLow = (Number(p.StockQty) || 0) <= (Number(p.ReorderLevel) || 0);
    if (isLow) low++;
    const ins = insMap.get(p.Id) || {};

    return `<tr>
      <td><strong>${esc(p.Sku)}</strong></td>
      <td>${esc(p.HsnSac || '-')}</td>
      <td>${esc(p.Name)}</td>
      <td class="num">${fmtMoney(tc)}</td>
      <td class="num">${fmtMoney(p.ListPrice)}</td>
      <td class="num">${Number(p.TaxRatePercent)}%</td>
      <td class="num ${gm >= 0 ? 'pos' : 'neg'}">${fmtPct(gm)}</td>
      <td><span class="pill pill-purchase">${esc(ins.Quadrant || 'Active')}</span></td>
      <td class="num ${isLow ? 'neg' : ''}">${p.StockQty}${isLow ? ' (Low)' : ''}</td>
      <td class="num">${fmtMoney(sv)}</td>
      <td style="white-space:nowrap;">
        <button class="btn btn-sm" onclick="calcFromProd('${esc(p.Id)}')">Calc</button>
        <button class="btn btn-sm" onclick="quickSaleProd('${esc(p.Id)}')">Sale</button>
        <button class="btn btn-sm" onclick="openEditProduct('${esc(p.Id)}')">Edit</button>
        <button class="btn btn-sm btn-danger" onclick="deleteProduct('${esc(p.Id)}')">Del</button>
      </td>
    </tr>`;
  }).join('');

  document.getElementById('prod-summary').textContent =
    `SKUs: ${list.length} • Stock Units: ${units} • Inventory Cost Value: ${fmtMoney(costVal)} • Net Retail Potential: ${fmtMoney(retVal)} • Low Stock: ${low}`;
  document.getElementById('tbody-products').innerHTML = rowsHtml;

  document.getElementById('cards-products').innerHTML = list.length ? list.map((p) => {
    const tc = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
    const isLow = (Number(p.StockQty) || 0) <= (Number(p.ReorderLevel) || 0);
    return `<div class="m-card">
      <div class="m-card-top"><strong>${esc(p.Name)}</strong><span class="pill ${isLow ? 'pill-unpaid' : 'pill-paid'}">${p.StockQty} in stock</span></div>
      <div class="m-card-meta">${esc(p.Sku)} • HSN ${esc(p.HsnSac || '-')} • GST ${p.TaxRatePercent}%</div>
      <div style="display:flex;justify-content:space-between;margin-bottom:8px;">
        <span>Cost: <strong>${fmtMoney(tc)}</strong></span>
        <span>MRP: <strong>${fmtMoney(p.ListPrice)}</strong></span>
      </div>
      <div class="m-card-actions">
        <button class="btn btn-sm" onclick="calcFromProd('${esc(p.Id)}')">Calc</button>
        <button class="btn btn-sm btn-primary" onclick="quickSaleProd('${esc(p.Id)}')">Quick Sale</button>
        <button class="btn btn-sm" onclick="openEditProduct('${esc(p.Id)}')">Edit</button>
      </div>
    </div>`;
  }).join('') : `<div class="empty-card"><h4>No products in catalog</h4><p>Add your first SKU to track FIFO cost &amp; margins.</p></div>`;
}

window.calcFromProd = (id) => {
  const p = state.products.find((x) => x.Id === id);
  if (!p) return;
  loadProductIntoCalc(p);
  switchPage('pricing');
};

window.quickSaleProd = (id) => {
  const p = state.products.find((x) => x.Id === id);
  if (!p) return;
  openNewTxModal({
    EntryType: 0, Category: p.Category, Description: p.Name, ProductSku: p.Sku, HsnSac: p.HsnSac,
    Quantity: 1, UnitCostPrice: (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0),
    UnitListPrice: p.ListPrice, DiscountPercent: p.DefaultDiscountPercent, TaxRatePercent: p.TaxRatePercent
  });
};

window.openEditProduct = (id) => {
  const p = state.products.find((x) => x.Id === id);
  if (!p) return;
  editingProductId = id;
  document.getElementById('modal-product-title').textContent = 'Edit Product SKU';
  document.getElementById('prod-sku').value = p.Sku;
  document.getElementById('prod-hsn').value = p.HsnSac || '';
  document.getElementById('prod-cat').value = p.Category;
  document.getElementById('prod-name').value = p.Name;
  document.getElementById('prod-ucost').value = p.UnitCost;
  document.getElementById('prod-lcost').value = p.LandingCost;
  document.getElementById('prod-list').value = p.ListPrice;
  document.getElementById('prod-disc').value = p.DefaultDiscountPercent;
  document.getElementById('prod-tax').value = String(p.TaxRatePercent);
  document.getElementById('prod-fee').value = p.FeePercent;
  document.getElementById('prod-stock').value = p.StockQty;
  document.getElementById('prod-reorder').value = p.ReorderLevel;
  document.getElementById('prod-notes').value = p.Notes || '';
  updateProductPreview();
  document.getElementById('modal-product').classList.add('open');
};

window.deleteProduct = async (id) => {
  if (!confirm('Delete this product SKU?')) return;
  await api(`/api/products/${encodeURIComponent(id)}`, { method: 'DELETE' });
  showToast('Product deleted');
  refreshState();
};

function updateProductPreview() {
  const uc = Number(document.getElementById('prod-ucost').value) || 0;
  const lc = Number(document.getElementById('prod-lcost').value) || 0;
  const lp = Number(document.getElementById('prod-list').value) || 0;
  const disc = Number(document.getElementById('prod-disc').value) || 0;
  const tc = uc + lc;
  const net = lp * (1 - Math.min(100, Math.max(0, disc)) / 100);
  const gp = net - tc;
  const gm = net > 0 ? (gp / net) * 100 : 0;
  const mk = tc > 0 ? (gp / tc) * 100 : 0;
  document.getElementById('prod-preview').textContent =
    `Landed Cost: ${fmtMoney(tc)}   Net Sell: ${fmtMoney(net)}   Gross Profit: ${fmtMoney(gp)}\nGross Margin: ${fmtPct(gm)}   Markup on Cost: ${fmtPct(mk)}`;
}

function lookupScanCode(code) {
  const q = String(code || '').trim().toLowerCase();
  const resEl = document.getElementById('scan-result');
  if (!q) { resEl.textContent = 'Type or scan a SKU/HSN code...'; return; }
  const p = state.products.find((x) => x.Sku.toLowerCase().includes(q) || (x.HsnSac || '').toLowerCase().includes(q) || x.Name.toLowerCase().includes(q));
  if (!p) { resEl.textContent = `No product matched "${code}".`; return; }
  const tc = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
  const net = (Number(p.ListPrice) || 0) * (1 - (Number(p.DefaultDiscountPercent) || 0) / 100);
  const gm = net > 0 ? ((net - tc) / net) * 100 : 0;
  resEl.textContent =
    `SKU: ${p.Sku}  |  HSN: ${p.HsnSac || '-'}\nProduct: ${p.Name}\n` +
    `Landed Cost: ${fmtMoney(tc)}  |  MRP: ${fmtMoney(p.ListPrice)} (Disc ${p.DefaultDiscountPercent}%)\n` +
    `GST Slab: ${p.TaxRatePercent}%  |  Gross Margin: ${fmtPct(gm)}  |  Stock: ${p.StockQty} units`;
}

window.stopScanAndClose = () => {
  if (activeCamStream) { activeCamStream.getTracks().forEach((t) => t.stop()); activeCamStream = null; }
  document.getElementById('scan-video').style.display = 'none';
  closeModal('modal-scan');
};

// ==================== RECURRING, BACKUP, SECURITY & TOOLKIT ====================
function renderRecurring() {
  const list = state.recurringExpenses || [];
  document.getElementById('tbody-recurring').innerHTML = list.length
    ? list.map((r) => `<tr><td><strong>${esc(r.Title)}</strong></td><td>${esc(r.PartyName)}</td><td class="num">${fmtMoney(r.Amount)}</td><td class="num">${r.TaxRatePercent}%</td><td>${esc(r.LastPostedMonth || 'Pending')}</td><td><button class="btn btn-sm btn-danger" onclick="deleteRecurring('${esc(r.Id)}')">Del</button></td></tr>`).join('')
    : `<tr><td colspan="6" style="color:var(--text-muted)">No recurring expense templates yet.</td></tr>`;
}

window.postDueRecurring = async () => {
  const res = await api('/api/recurring/post-due', { method: 'POST' });
  showToast(res.posted > 0 ? `Posted ${res.posted} recurring expense(s)` : 'All recurring expenses are up to date for this month');
  refreshState();
};

window.deleteRecurring = async (id) => {
  await api(`/api/recurring/${encodeURIComponent(id)}`, { method: 'DELETE' });
  showToast('Recurring template deleted');
  refreshState();
};

function renderBackups() {
  const list = state.backups || [];
  document.getElementById('tbody-backups').innerHTML = list.length
    ? list.map((b) => `<tr><td><code>${esc(b.fileName)}</code></td><td class="num">${(b.sizeBytes / 1024).toFixed(1)} KB</td><td>${esc(b.modifiedAt.replace('T', ' ').slice(0, 19))}</td><td><button class="btn btn-sm" onclick="restoreSnapshot('${esc(b.fileName)}')">Restore</button></td></tr>`).join('')
    : `<tr><td colspan="4" style="color:var(--text-muted)">No server snapshots yet.</td></tr>`;
}

function renderAuditLog() {
  const logs = state.auditLog || [];
  document.getElementById('tbody-audit').innerHTML = logs.length
    ? logs.map((l) => `<tr><td>${esc(l.Timestamp.replace('T', ' ').slice(0, 19))}</td><td><strong>${esc(l.Action)}</strong></td><td>${esc(l.Reference)}</td><td>${esc(l.Details)}</td></tr>`).join('')
    : `<tr><td colspan="4" style="color:var(--text-muted)">No audit entries yet.</td></tr>`;
}

window.restoreSnapshot = async (fileName) => {
  if (!confirm(`Restore data from snapshot "${fileName}"?`)) return;
  await api('/api/backups/restore', { method: 'POST', body: JSON.stringify({ fileName }) });
  showToast('Backup snapshot restored!');
  refreshState();
};

function recalcToolTax() {
  const amt = Math.max(0, Number(document.getElementById('tool-tax-amt').value) || 0);
  const rate = Math.max(0, Number(document.getElementById('tool-tax-rate').value) || 0);
  const inc = document.getElementById('tool-tax-mode').value === '1';
  const r = rate / 100;
  let net, tax, gross;
  if (inc) { gross = amt; net = (1 + r) > 0 ? amt / (1 + r) : amt; tax = gross - net; }
  else { net = amt; tax = amt * r; gross = net + tax; }
  document.getElementById('tool-tax-result').textContent =
    `Taxable Value: ${fmtMoney(net)}\nTotal GST (${rate}%): ${fmtMoney(tax)}\nCGST (${(rate / 2).toFixed(2)}%): ${fmtMoney(tax / 2)} | SGST: ${fmtMoney(tax / 2)}\nInvoice Total: ${fmtMoney(gross)}`;
}

async function recalcLoan() {
  const res = await api('/api/loan', {
    method: 'POST',
    body: JSON.stringify({
      principal: Number(document.getElementById('loan-principal').value) || 0,
      annualRatePercent: Number(document.getElementById('loan-rate').value) || 0,
      months: Number(document.getElementById('loan-months').value) || 12
    })
  });
  document.getElementById('loan-summary').textContent =
    `Monthly EMI: ${fmtMoney(res.monthlyEmi)}   |   Total Interest: ${fmtMoney(res.totalInterest)}\nTotal Payable: ${fmtMoney(res.totalPayment)}`;
  document.getElementById('tbody-loan').innerHTML = res.schedule.map((row) =>
    `<tr><td>${row.month}</td><td class="num">${fmtMoney(row.emi)}</td><td class="num">${fmtMoney(row.principalPaid)}</td><td class="num">${fmtMoney(row.interestPaid)}</td><td class="num">${fmtMoney(row.remainingBalance)}</td></tr>`
  ).join('');
}

async function recalcDep() {
  const rows = await api('/api/depreciation', {
    method: 'POST',
    body: JSON.stringify({
      assetCost: Number(document.getElementById('dep-cost').value) || 0,
      salvageValue: Number(document.getElementById('dep-salvage').value) || 0,
      usefulLifeYears: Number(document.getElementById('dep-years').value) || 5,
      method: document.getElementById('dep-method').value
    })
  });
  document.getElementById('tbody-dep').innerHTML = rows.map((r) =>
    `<tr><td>${r.year}</td><td class="num">${fmtMoney(r.openingValue)}</td><td class="num">${fmtMoney(r.depreciationExpense)}</td><td class="num">${fmtMoney(r.accumulatedDepreciation)}</td><td class="num">${fmtMoney(r.closingBookValue)}</td></tr>`
  ).join('');
}

function renderRatios() {
  const s = state.summary || {};
  const avgDisc = s.grossSalesAtList > 0 ? (s.totalDiscountsGiven / s.grossSalesAtList) * 100 : 0;
  const opexR = s.totalRevenue > 0 ? (s.totalOperatingExpenses / s.totalRevenue) * 100 : 0;
  const invT = s.inventoryCostValuation > 0 ? s.totalCogs / s.inventoryCostValuation : 0;
  const invMk = s.inventoryCostValuation > 0 ? ((s.inventoryRetailValuation - s.inventoryCostValuation) / s.inventoryCostValuation) * 100 : 0;
  const ratios = [
    ['Gross Profit Margin', fmtPct(s.grossMarginPercent)],
    ['Net Operating Margin', fmtPct(s.netProfitMarginPercent)],
    ['Average Sales Discount', fmtPct(avgDisc)],
    ['Operating Expense Ratio', fmtPct(opexR)],
    ['Inventory Turnover (COGS/Inv)', `${invT.toFixed(2)}x`],
    ['Potential Inventory Markup', fmtPct(invMk)],
    ['Net GST Liability', fmtMoney(s.netTaxLiability)]
  ];
  document.getElementById('tbody-ratios').innerHTML = ratios.map(([k, v]) =>
    `<tr><td>${esc(k)}</td><td class="num"><strong>${v}</strong></td></tr>`
  ).join('');
}

// ==================== COMMAND PALETTE ====================
const QUICK_COMMANDS = [
  { label: 'New GST Tax Invoice', hint: 'Sale', run: () => openNewTxModal({ EntryType: 0 }) },
  { label: 'New Quotation / Estimate', hint: 'Quote', run: () => openNewTxModal({ EntryType: 4, ReferenceNo: `QT-${3001 + state.ledger.length}` }) },
  { label: 'Record Expense', hint: 'Expense', run: () => openNewTxModal({ EntryType: 2, ReferenceNo: `EXP-${201 + state.ledger.length}`, Category: 'Rent' }) },
  { label: 'Issue GST Credit Note (Return)', hint: 'Return', run: () => openNewTxModal({ EntryType: 5, ReferenceNo: `CN-${101 + state.ledger.length}` }) },
  { label: 'Add Customer / Vendor', hint: 'Parties', run: () => { switchPage('parties'); document.getElementById('btn-party-add').click(); } },
  { label: 'Open Pricing & Margin Calculator', hint: 'Calc', run: () => switchPage('pricing') },
  { label: 'Open India Tax & GSTR-1/3B', hint: 'Tax', run: () => switchPage('indiatax') },
  { label: 'Open Bank CSV Reconciler', hint: 'Bank', run: () => { switchPage('ledger'); document.getElementById('modal-reconcile').classList.add('open'); } },
  { label: 'Download Full JSON Backup', hint: 'Backup', run: () => { window.location.href = '/api/backup'; } }
];

function openCommandPalette() {
  document.getElementById('cmd-search').value = '';
  renderCommands('');
  document.getElementById('modal-cmd').classList.add('open');
  setTimeout(() => document.getElementById('cmd-search').focus(), 40);
}

function renderCommands(q) {
  const f = (q || '').trim().toLowerCase();
  const items = QUICK_COMMANDS.filter((c) => !f || c.label.toLowerCase().includes(f) || c.hint.toLowerCase().includes(f));
  document.getElementById('cmd-list').innerHTML = items.map((c, i) =>
    `<button class="cmd-item" data-cidx="${i}"><span>${esc(c.label)}</span><span style="color:var(--text-muted);font-size:12px;">${esc(c.hint)}</span></button>`
  ).join('');
  document.querySelectorAll('#cmd-list .cmd-item').forEach((btn) => {
    btn.addEventListener('click', () => {
      closeModal('modal-cmd');
      items[Number(btn.dataset.cidx)].run();
    });
  });
}

// ==================== WIRE EVENTS ====================
document.addEventListener('DOMContentLoaded', () => {
  if ('serviceWorker' in navigator) navigator.serviceWorker.register('/sw.js').catch(() => {});
  applyTheme(localStorage.getItem('finacct_theme') || 'dark');

  document.getElementById('btn-theme-toggle').addEventListener('click', () => {
    const curTheme = document.documentElement.getAttribute('data-theme');
    applyTheme(curTheme === 'light' ? 'dark' : 'light');
  });

  document.getElementById('btn-open-cmd').addEventListener('click', openCommandPalette);
  document.getElementById('fab-quick').addEventListener('click', openCommandPalette);
  document.getElementById('cmd-search').addEventListener('input', (e) => renderCommands(e.target.value));
  document.addEventListener('keydown', (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); openCommandPalette(); }
    if (e.key === 'Escape') {
      ['modal-cmd', 'modal-ledger', 'modal-party', 'modal-stmt-wrap', 'modal-product', 'modal-reconcile', 'modal-settings'].forEach(closeModal);
    }
  });

  // Chart tooltips
  const mCanvas = document.getElementById('canvas-monthly');
  const mTip = document.getElementById('tip-monthly');
  mCanvas.addEventListener('mousemove', (e) => {
    const rect = mCanvas.getBoundingClientRect();
    const mx = e.clientX - rect.left;
    const hit = monthlyHitBoxes.find((b) => mx >= b.x1 && mx <= b.x2);
    if (!hit) { mTip.style.display = 'none'; return; }
    mTip.style.display = 'block';
    mTip.style.left = Math.min(mx + 10, rect.width - 170) + 'px';
    mTip.style.top = '14px';
    mTip.innerHTML = `<strong>${hit.month}</strong><br>Rev: ${fmtMoney(hit.vals[0])}<br>Cost: ${fmtMoney(hit.vals[1])}<br>Profit: ${fmtMoney(hit.vals[2])}`;
  });
  mCanvas.addEventListener('mouseleave', () => { mTip.style.display = 'none'; });

  const beCanvas = document.getElementById('canvas-breakeven');
  const beTip = document.getElementById('tip-breakeven');
  beCanvas.addEventListener('mousemove', (e) => {
    if (!lastBeChartData || !lastBeChartData.geom) return;
    const { padL, pw, maxU } = lastBeChartData.geom;
    const rect = beCanvas.getBoundingClientRect();
    const mx = e.clientX - rect.left;
    if (mx < padL || mx > padL + pw) { beTip.style.display = 'none'; return; }
    const units = ((mx - padL) / pw) * maxU;
    const rev = units * lastBeChartData.res.effectiveSellingPrice;
    const cost = lastBeChartData.inp.fixedCosts + units * lastBeChartData.inp.variableCostPerUnit;
    beTip.style.display = 'block';
    beTip.style.left = Math.min(mx + 10, rect.width - 170) + 'px';
    beTip.style.top = '18px';
    beTip.innerHTML = `<strong>${Math.round(units)} units</strong><br>Rev: ${fmtMoney(rev)}<br>Cost: ${fmtMoney(cost)}<br>Profit: ${fmtMoney(rev - cost)}`;
  });
  beCanvas.addEventListener('mouseleave', () => { beTip.style.display = 'none'; });

  document.getElementById('btn-auth-login').addEventListener('click', async () => {
    const pin = document.getElementById('auth-login-pin').value;
    try {
      await fetch('/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ passcode: pin }) })
        .then((r) => { if (!r.ok) throw new Error('Invalid passcode'); return r.json(); });
      document.getElementById('auth-login-err').textContent = '';
      document.getElementById('auth-login-pin').value = '';
      document.getElementById('auth-overlay').classList.remove('open');
      await refreshState();
    } catch (err) { document.getElementById('auth-login-err').textContent = err.message; }
  });
  document.getElementById('auth-login-pin').addEventListener('keydown', (e) => { if (e.key === 'Enter') document.getElementById('btn-auth-login').click(); });
  document.getElementById('btn-lock-now').addEventListener('click', async () => {
    await fetch('/api/auth/logout', { method: 'POST' });
    document.getElementById('auth-overlay').classList.add('open');
  });

  document.querySelectorAll('.nav-btn, .mb-btn').forEach((btn) => btn.addEventListener('click', () => switchPage(btn.dataset.page)));
  document.getElementById('btn-mobile-menu').addEventListener('click', () => {
    document.getElementById('sidebar').classList.toggle('open');
    document.getElementById('sidebar-backdrop').classList.toggle('open');
  });
  document.getElementById('sidebar-backdrop').addEventListener('click', closeMobileDrawer);

  document.getElementById('dash-period').addEventListener('change', refreshState);
  document.getElementById('btn-dash-new-tx').addEventListener('click', () => openNewTxModal());
  document.getElementById('btn-ledger-add').addEventListener('click', () => openNewTxModal());
  document.getElementById('ledger-type-filter').addEventListener('change', renderLedger);
  document.getElementById('ledger-status-filter').addEventListener('change', renderLedger);
  document.getElementById('ledger-search').addEventListener('input', renderLedger);
  document.getElementById('party-search').addEventListener('input', renderParties);
  document.getElementById('prod-search').addEventListener('input', renderProducts);

  // Party Master events (Phase 2: Auto-detect Intra/Inter-State!)
  document.getElementById('tx-party-select').addEventListener('change', (e) => {
    const p = state.parties.find((x) => x.Id === e.target.value);
    if (!p) return;
    document.getElementById('tx-party').value = p.Name;
    document.getElementById('tx-gstin').value = p.Gstin || '';
    document.getElementById('tx-is-msme').checked = Boolean(p.IsMsme);
    const compMatch = /(\d{2})/.exec(state.settings.Gstin || state.settings.StateName || '');
    const partyMatch = /(\d{2})/.exec(p.Gstin || p.StateCode || p.StateName || '');
    if (compMatch && partyMatch) {
      const supply = compMatch[1] === partyMatch[1] ? 'intra' : 'inter';
      document.getElementById('tx-supply').value = supply;
      showToast(`Auto-set ${supply === 'intra' ? 'Intra-State (CGST+SGST)' : 'Inter-State (IGST)'}`);
    }
    updateTxPreview();
  });

  document.getElementById('btn-party-add').addEventListener('click', () => {
    editingPartyId = null;
    document.getElementById('modal-party-title').textContent = 'Add Customer / Vendor';
    ['pt-name', 'pt-gstin', 'pt-statecode', 'pt-phone', 'pt-email', 'pt-udyam', 'pt-addr'].forEach((id) => { document.getElementById(id).value = ''; });
    document.getElementById('pt-type').value = 'Customer';
    document.getElementById('pt-msme').checked = false;
    document.getElementById('pt-msme-cat').value = '';
    document.getElementById('pt-credit').value = 30;
    document.getElementById('modal-party').classList.add('open');
  });

  document.getElementById('btn-save-party').addEventListener('click', async () => {
    const name = document.getElementById('pt-name').value.trim();
    if (!name) return alert('Please enter a Party Name.');
    const payload = {
      Name: name, PartyType: document.getElementById('pt-type').value,
      Gstin: document.getElementById('pt-gstin').value, StateCode: document.getElementById('pt-statecode').value,
      Phone: document.getElementById('pt-phone').value, Email: document.getElementById('pt-email').value,
      IsMsme: document.getElementById('pt-msme').checked, MsmeCategory: document.getElementById('pt-msme-cat').value,
      UdyamNo: document.getElementById('pt-udyam').value, CreditDays: Number(document.getElementById('pt-credit').value) || 30,
      Address: document.getElementById('pt-addr').value
    };
    try {
      if (editingPartyId) await api(`/api/parties/${encodeURIComponent(editingPartyId)}`, { method: 'PUT', body: JSON.stringify(payload) });
      else await api('/api/parties', { method: 'POST', body: JSON.stringify(payload) });
      closeModal('modal-party');
      showToast('Party saved');
      refreshState();
    } catch (err) { alert(err.message); }
  });

  // Pricing events
  document.querySelectorAll('#gst-slab-chips .chip').forEach((chip) => {
    chip.addEventListener('click', () => {
      document.getElementById('calc-tax-rate').value = chip.dataset.gst;
      syncGstChipHighlight(chip.dataset.gst);
      recalcPricing();
    });
  });
  document.getElementById('calc-tax-rate').addEventListener('input', (e) => { syncGstChipHighlight(e.target.value); recalcPricing(); });
  document.getElementById('calc-product').addEventListener('change', (e) => {
    const p = state.products.find((x) => x.Id === e.target.value);
    if (p) loadProductIntoCalc(p);
  });
  document.getElementById('calc-solve-mode').addEventListener('change', (e) => {
    const m = Number(e.target.value);
    const lbl = document.getElementById('lbl-calc-target');
    const inp = document.getElementById('calc-list-target');
    if (m === 0) { lbl.textContent = 'MRP / List Price (₹)'; if (lastPricingResult && lastPricingResult.isValid) inp.value = lastPricingResult.listPrice; }
    else if (m === 1) { lbl.textContent = 'Target Gross Margin (%)'; inp.value = 45; }
    else if (m === 2) { lbl.textContent = 'Target Net Margin (%)'; inp.value = 30; }
    else if (m === 3) { lbl.textContent = 'Target Markup on Cost (%)'; inp.value = 100; }
    else { lbl.textContent = 'Target Net Profit / Unit'; inp.value = 300; }
    recalcPricing();
  });
  document.getElementById('calc-disc-mode').addEventListener('change', (e) => {
    const isPct = e.target.value === '0';
    document.getElementById('lbl-calc-disc1').textContent = isPct ? 'Primary Discount (%)' : 'Flat Discount (₹)';
    document.getElementById('calc-disc2').disabled = !isPct;
    recalcPricing();
  });
  ['calc-unit-cost', 'calc-freight', 'calc-other-land', 'calc-overhead', 'calc-list-target', 'calc-disc1', 'calc-disc2', 'calc-tax-mode', 'calc-cess-rate', 'calc-supply-type', 'calc-fee-pct', 'calc-fee-flat', 'calc-qty']
    .forEach((id) => document.getElementById(id).addEventListener('input', recalcPricing));

  document.getElementById('btn-calc-post-sale').addEventListener('click', () => {
    if (!lastPricingResult || !lastPricingResult.isValid) return;
    const pi = readPricingInput();
    const selProd = state.products.find((x) => x.Id === document.getElementById('calc-product').value);
    openNewTxModal({
      EntryType: 0, Description: selProd ? selProd.Name : 'Calculated Product Sale', ProductSku: selProd ? selProd.Sku : '', HsnSac: selProd ? selProd.HsnSac : '',
      GstSupplyType: pi.gstSupplyType, Quantity: lastPricingResult.quantity, UnitCostPrice: lastPricingResult.totalUnitCostWithOverhead,
      UnitListPrice: lastPricingResult.listPrice, DiscountPercent: lastPricingResult.effectiveDiscountPercent, TaxRatePercent: pi.taxRatePercent,
      TaxInclusive: pi.taxMode === 1, FeeAmount: lastPricingResult.batchFees
    });
  });

  document.getElementById('btn-calc-save-prod').addEventListener('click', () => {
    if (!lastPricingResult || !lastPricingResult.isValid) return;
    const pi = readPricingInput();
    editingProductId = null;
    document.getElementById('modal-product-title').textContent = 'Save Calculated Product';
    document.getElementById('prod-sku').value = `HSN-${1001 + state.products.length}`;
    document.getElementById('prod-hsn').value = '84716060';
    document.getElementById('prod-cat').value = 'General';
    document.getElementById('prod-name').value = 'New Priced Product';
    document.getElementById('prod-ucost').value = pi.unitCost;
    document.getElementById('prod-lcost').value = pi.freightPerUnit + pi.otherLandingCost + pi.unitOverhead;
    document.getElementById('prod-list').value = lastPricingResult.listPrice;
    document.getElementById('prod-disc').value = lastPricingResult.effectiveDiscountPercent;
    document.getElementById('prod-tax').value = String(pi.taxRatePercent);
    document.getElementById('prod-fee').value = pi.paymentFeePercent;
    document.getElementById('prod-stock').value = pi.quantity;
    document.getElementById('prod-reorder').value = 10;
    document.getElementById('prod-notes').value = '';
    updateProductPreview();
    document.getElementById('modal-product').classList.add('open');
  });

  document.getElementById('btn-calc-to-be').addEventListener('click', () => {
    if (!lastPricingResult || !lastPricingResult.isValid) return;
    document.getElementById('be-fixed').value = state.settings.MonthlyFixedOverhead || 65000;
    document.getElementById('be-var').value = (lastPricingResult.totalUnitCostWithOverhead + lastPricingResult.paymentFeeAmount).toFixed(2);
    document.getElementById('be-list').value = lastPricingResult.listPrice.toFixed(2);
    document.getElementById('be-disc').value = lastPricingResult.effectiveDiscountPercent.toFixed(2);
    switchPage('breakeven');
  });

  ['it-entity', 'it-turnover', 'it-profit', 'it-digital-pct', 'it-dep-shield', 'it-80jjaa', 'it-presumptive', 'it-80c', 'it-80d', 'it-nps', 'it-24b', 'it-80iac']
    .forEach((id) => document.getElementById(id).addEventListener('input', recalcIndiaTax));
  document.getElementById('btn-sync-ledger-tax').addEventListener('click', () => {
    const s = state.summary || {};
    document.getElementById('it-turnover').value = Math.round(s.netSalesRevenue || 0);
    document.getElementById('it-profit').value = Math.max(0, Math.round(s.netOperatingProfit || 0));
    recalcIndiaTax();
    showToast('Synced Turnover & Profit from Ledger');
  });
  document.getElementById('tds-section').addEventListener('change', (e) => { document.getElementById('tds-rate').value = e.target.value; recalcTds(); });
  ['tds-amount', 'tds-rate'].forEach((id) => document.getElementById(id).addEventListener('input', recalcTds));
  ['be-fixed', 'be-var', 'be-list', 'be-disc', 'be-proj'].forEach((id) => document.getElementById(id).addEventListener('input', recalcBreakEven));
  ['tool-tax-amt', 'tool-tax-rate', 'tool-tax-mode'].forEach((id) => document.getElementById(id).addEventListener('input', recalcToolTax));
  ['loan-principal', 'loan-rate', 'loan-months'].forEach((id) => document.getElementById(id).addEventListener('input', recalcLoan));
  ['dep-cost', 'dep-salvage', 'dep-years', 'dep-method'].forEach((id) => document.getElementById(id).addEventListener('input', recalcDep));

  document.getElementById('btn-add-line').addEventListener('click', () => {
    txLines.push({ ProductSku: '', HsnSac: '', Description: 'Item ' + (txLines.length + 1), Quantity: 1, UnitCostPrice: 0, UnitListPrice: 0, DiscountPercent: 0, TaxRatePercent: state.settings.DefaultTaxRate || 18 });
    renderTxLines();
    updateTxPreview();
  });
  ['tx-type', 'tx-supply', 'tx-fee', 'tx-pay-status', 'tx-tax-inc'].forEach((id) => document.getElementById(id).addEventListener('input', updateTxPreview));

  document.getElementById('btn-save-tx').addEventListener('click', async () => {
    const descVal = document.getElementById('tx-desc').value.trim() || (txLines[0] && txLines[0].Description) || 'Document';
    const payload = {
      DateIso: document.getElementById('tx-date').value,
      EntryType: Number(document.getElementById('tx-type').value),
      ReferenceNo: document.getElementById('tx-ref').value,
      PartyName: document.getElementById('tx-party').value,
      CustomerGstin: document.getElementById('tx-gstin').value,
      Category: document.getElementById('tx-cat').value,
      GstSupplyType: document.getElementById('tx-supply').value,
      Description: descVal,
      ProductSku: (txLines[0] && txLines[0].ProductSku) || '',
      HsnSac: (txLines[0] && txLines[0].HsnSac) || '',
      Items: txLines,
      FeeAmount: Number(document.getElementById('tx-fee').value) || 0,
      PaymentMode: document.getElementById('tx-pay-mode').value,
      PaymentStatus: document.getElementById('tx-pay-status').value,
      PaidAmount: Number(document.getElementById('tx-paid-amt').value) || 0,
      TaxInclusive: document.getElementById('tx-tax-inc').checked,
      adjustStock: document.getElementById('tx-adj-stock').checked,
      IsRcm: document.getElementById('tx-is-rcm').checked,
      IsMsmeVendor: document.getElementById('tx-is-msme').checked,
      period: document.getElementById('dash-period').value
    };
    if (editingLedgerId) { await api(`/api/ledger/${encodeURIComponent(editingLedgerId)}`, { method: 'PUT', body: JSON.stringify(payload) }); showToast('Document updated'); }
    else { await api('/api/ledger', { method: 'POST', body: JSON.stringify(payload) }); showToast('Document saved'); }
    closeModal('modal-ledger');
    refreshState();
  });

  // Bank Reconcile (Phase 4: 1-Click Collect / Create Entry!)
  document.getElementById('btn-open-reconcile').addEventListener('click', () => document.getElementById('modal-reconcile').classList.add('open'));
  document.getElementById('input-bank-csv').addEventListener('change', (e) => {
    const f = e.target.files[0]; if (!f) return;
    const r = new FileReader(); r.onload = () => { document.getElementById('bank-csv-text').value = r.result; }; r.readAsText(f);
  });
  document.getElementById('btn-run-reconcile').addEventListener('click', async () => {
    const rows = await api('/api/reconcile', { method: 'POST', body: JSON.stringify({ csvText: document.getElementById('bank-csv-text').value }) });
    document.getElementById('tbody-reconcile').innerHTML = rows.length
      ? rows.map((r) => `<tr><td>${esc(r.date)}</td><td>${esc(r.description)}</td><td>${esc(r.direction)}</td><td class="num">${fmtMoney(r.amount)}</td><td><span class="pill ${r.matched ? 'pill-paid' : 'pill-unpaid'}">${esc(r.matchedRef)}</span></td><td>${
          (r.matched && r.matchedBalance > 0)
            ? `<button class="btn btn-sm btn-emerald" onclick="recordPayment('${esc(r.matchedId)}', ${r.matchedBalance})">Mark Paid</button>`
            : (!r.matched ? `<button class="btn btn-sm btn-primary" onclick="postBankRow('${esc(r.date)}', '${esc(r.description)}', '${r.direction}', ${r.amount})">Post Entry</button>` : 'Reconciled')
        }</td></tr>`).join('')
      : `<tr><td colspan="6">No rows parsed. Check CSV header (Date,Description,Credit,Debit).</td></tr>`;
  });

  window.postBankRow = (date, desc, dir, amt) => {
    closeModal('modal-reconcile');
    openNewTxModal({
      DateIso: /^\d{4}-\d{2}-\d{2}/.test(date) ? date.slice(0, 10) : new Date().toISOString().slice(0, 10),
      EntryType: dir === 'credit' ? 3 : 2,
      PartyName: desc,
      Description: desc,
      UnitCostPrice: dir === 'debit' ? amt : 0,
      UnitListPrice: dir === 'credit' ? amt : 0,
      TaxRatePercent: 0
    });
  };

  // Auto-Restock Low Stock PO
  document.getElementById('btn-auto-restock').addEventListener('click', async () => {
    const res = await api('/api/products/restock-po', { method: 'POST' });
    showToast(res.created ? `Created Restock PO ${res.poRef}` : 'All SKU stock levels are healthy!');
    refreshState();
  });

  // Barcode / Quick SKU Lookup
  document.getElementById('btn-scan-barcode').addEventListener('click', () => {
    document.getElementById('scan-sku-input').value = '';
    lookupScanCode('');
    document.getElementById('modal-scan').classList.add('open');
  });
  document.getElementById('scan-sku-input').addEventListener('input', (e) => lookupScanCode(e.target.value));
  document.getElementById('btn-start-cam').addEventListener('click', async () => {
    if (!('BarcodeDetector' in window) || !navigator.mediaDevices) { alert('Camera BarcodeDetector is not supported here; type SKU/HSN directly.'); return; }
    try {
      activeCamStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
      const vid = document.getElementById('scan-video'); vid.srcObject = activeCamStream; vid.style.display = 'block';
      const detector = new BarcodeDetector();
      const tick = async () => {
        if (!activeCamStream) return;
        try {
          const codes = await detector.detect(vid);
          if (codes.length > 0) { document.getElementById('scan-sku-input').value = codes[0].rawValue; lookupScanCode(codes[0].rawValue); }
        } catch {}
        if (activeCamStream) requestAnimationFrame(tick);
      };
      requestAnimationFrame(tick);
    } catch (err) { alert('Camera error: ' + err.message); }
  });

  // Product modal
  document.getElementById('btn-prod-add').addEventListener('click', () => {
    editingProductId = null;
    document.getElementById('modal-product-title').textContent = 'Add Product SKU';
    document.getElementById('prod-sku').value = `HSN-${1001 + state.products.length}`;
    document.getElementById('prod-hsn').value = '84716060';
    document.getElementById('prod-cat').value = 'General';
    document.getElementById('prod-name').value = '';
    document.getElementById('prod-ucost').value = 0;
    document.getElementById('prod-lcost').value = 0;
    document.getElementById('prod-list').value = 0;
    document.getElementById('prod-disc').value = 0;
    document.getElementById('prod-tax').value = String(state.settings.DefaultTaxRate || 18);
    document.getElementById('prod-fee').value = 2.0;
    document.getElementById('prod-stock').value = 0;
    document.getElementById('prod-reorder').value = 10;
    document.getElementById('prod-notes').value = '';
    updateProductPreview();
    document.getElementById('modal-product').classList.add('open');
  });
  ['prod-ucost', 'prod-lcost', 'prod-list', 'prod-disc'].forEach((id) => document.getElementById(id).addEventListener('input', updateProductPreview));

  document.getElementById('btn-save-prod').addEventListener('click', async () => {
    const name = document.getElementById('prod-name').value.trim();
    if (!name) return alert('Please enter a product name.');
    const payload = {
      Sku: document.getElementById('prod-sku').value, HsnSac: document.getElementById('prod-hsn').value,
      Category: document.getElementById('prod-cat').value, Name: name,
      UnitCost: Number(document.getElementById('prod-ucost').value) || 0, LandingCost: Number(document.getElementById('prod-lcost').value) || 0,
      ListPrice: Number(document.getElementById('prod-list').value) || 0, DefaultDiscountPercent: Number(document.getElementById('prod-disc').value) || 0,
      TaxRatePercent: Number(document.getElementById('prod-tax').value) || 0, FeePercent: Number(document.getElementById('prod-fee').value) || 0,
      StockQty: Number(document.getElementById('prod-stock').value) || 0, ReorderLevel: Number(document.getElementById('prod-reorder').value) || 0,
      Notes: document.getElementById('prod-notes').value
    };
    if (editingProductId) { await api(`/api/products/${encodeURIComponent(editingProductId)}`, { method: 'PUT', body: JSON.stringify(payload) }); showToast('Product updated'); }
    else { await api('/api/products', { method: 'POST', body: JSON.stringify(payload) }); showToast('Product added'); }
    closeModal('modal-product');
    refreshState();
  });

  // Recurring Expenses
  document.getElementById('btn-add-recurring').addEventListener('click', async () => {
    const Title = document.getElementById('rec-title').value.trim();
    const Amount = Number(document.getElementById('rec-amt').value) || 0;
    if (!Title || Amount <= 0) return alert('Enter title and amount.');
    await api('/api/recurring', {
      method: 'POST',
      body: JSON.stringify({ Title, PartyName: document.getElementById('rec-party').value.trim(), Amount, TaxRatePercent: Number(document.getElementById('rec-tax').value) || 0 })
    });
    document.getElementById('rec-title').value = '';
    document.getElementById('rec-amt').value = '';
    showToast('Recurring template saved');
    refreshState();
  });
  document.getElementById('btn-post-recurring').addEventListener('click', window.postDueRecurring);

  // Backups & Security
  document.getElementById('btn-create-snapshot').addEventListener('click', async () => {
    const res = await api('/api/backups/create', { method: 'POST' });
    showToast(`Snapshot created: ${res.created}`);
    refreshState();
  });
  document.getElementById('input-restore-file').addEventListener('change', (e) => {
    const file = e.target.files[0]; if (!file) return;
    const reader = new FileReader();
    reader.onload = async () => {
      try {
        const parsed = JSON.parse(reader.result);
        if (!confirm(`Restore backup from "${file.name}"?`)) return;
        await api('/api/restore', { method: 'POST', body: JSON.stringify(parsed) });
        showToast('Backup restored successfully!'); refreshState();
      } catch (err) { alert('Restore failed: ' + err.message); } finally { e.target.value = ''; }
    };
    reader.readAsText(file);
  });
  document.getElementById('btn-enc-backup').addEventListener('click', async () => {
    const pass = document.getElementById('enc-passphrase').value;
    if (pass.length < 4) return alert('Enter a passphrase (4+ chars) first.');
    const env = await api('/api/backup/encrypted', { method: 'POST', body: JSON.stringify({ passphrase: pass }) });
    const blob = new Blob([JSON.stringify(env, null, 2)], { type: 'application/json' });
    const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = `FinAccountPro_Encrypted_${new Date().toISOString().slice(0, 10)}.json`; a.click();
    showToast('Encrypted AES-256 backup downloaded'); refreshState();
  });
  document.getElementById('input-restore-enc').addEventListener('change', (e) => {
    const file = e.target.files[0]; if (!file) return;
    const pass = document.getElementById('enc-passphrase').value;
    if (pass.length < 4) { e.target.value = ''; return alert('Enter decryption passphrase first.'); }
    const reader = new FileReader();
    reader.onload = async () => {
      try {
        await api('/api/restore/encrypted', { method: 'POST', body: JSON.stringify({ envelope: JSON.parse(reader.result), passphrase: pass }) });
        showToast('Encrypted backup restored!'); refreshState();
      } catch (err) { alert('Encrypted restore failed: ' + err.message); } finally { e.target.value = ''; }
    };
    reader.readAsText(file);
  });
  document.getElementById('btn-enable-pin').addEventListener('click', async () => {
    const pin = document.getElementById('sec-new-pin').value;
    if (pin.length < 4) return alert('Passcode must be at least 4 characters.');
    await api('/api/auth/configure', { method: 'POST', body: JSON.stringify({ enable: true, passcode: pin }) });
    document.getElementById('sec-new-pin').value = '';
    showToast('Workspace passcode lock enabled!'); refreshState();
  });
  document.getElementById('btn-disable-pin').addEventListener('click', async () => {
    if (!confirm('Disable workspace passcode lock?')) return;
    await api('/api/auth/configure', { method: 'POST', body: JSON.stringify({ enable: false }) });
    showToast('Workspace passcode lock disabled'); refreshState();
  });

  // Settings
  document.getElementById('btn-open-settings').addEventListener('click', () => {
    document.getElementById('set-company').value = state.settings.CompanyName || '';
    document.getElementById('set-gstin').value = state.settings.Gstin || '';
    document.getElementById('set-state').value = state.settings.StateName || 'Maharashtra (27)';
    document.getElementById('set-upi').value = state.settings.UpiId || '';
    document.getElementById('set-bank').value = state.settings.BankDetails || '';
    document.getElementById('set-terms').value = state.settings.InvoiceTerms || '';
    document.getElementById('set-currency').value = state.settings.CurrencySymbol || '₹';
    document.getElementById('set-taxrate').value = String(state.settings.DefaultTaxRate != null ? state.settings.DefaultTaxRate : 18);
    document.getElementById('set-entity').value = state.settings.EntityType || 'sec115baa';
    document.getElementById('set-gst-scheme').value = state.settings.GstScheme || 'regular';
    document.getElementById('set-overhead').value = state.settings.MonthlyFixedOverhead || 65000;
    document.getElementById('modal-settings').classList.add('open');
  });
  document.getElementById('btn-save-settings').addEventListener('click', async () => {
    await api('/api/settings', {
      method: 'POST',
      body: JSON.stringify({
        CompanyName: document.getElementById('set-company').value,
        Gstin: document.getElementById('set-gstin').value,
        StateName: document.getElementById('set-state').value,
        UpiId: document.getElementById('set-upi').value,
        BankDetails: document.getElementById('set-bank').value,
        InvoiceTerms: document.getElementById('set-terms').value,
        CurrencySymbol: document.getElementById('set-currency').value,
        TaxName: 'GST',
        DefaultTaxRate: Number(document.getElementById('set-taxrate').value) || 0,
        EntityType: document.getElementById('set-entity').value,
        GstScheme: document.getElementById('set-gst-scheme').value,
        MonthlyFixedOverhead: Number(document.getElementById('set-overhead').value) || 0
      })
    });
    closeModal('modal-settings');
    showToast('Company, GSTIN & UPI settings saved');
    refreshState();
  });

  document.getElementById('btn-reset-data').addEventListener('click', async () => {
    if (!confirm('Clear all ledger entries, products, and parties? (A safety snapshot will be saved first.)')) return;
    await api('/api/reset', { method: 'POST' });
    showToast('Ledger emptied (safety backup created)');
    refreshState();
  });
  document.getElementById('btn-sample-data').addEventListener('click', async () => {
    if (!confirm('Load Indian INR & GST sample dataset?')) return;
    await api('/api/sample', { method: 'POST' });
    showToast('Indian GST sample dataset loaded');
    refreshState();
  });

  window.addEventListener('resize', () => {
    drawMonthlyChart();
    if (document.getElementById('page-breakeven').classList.contains('active')) recalcBreakEven();
  });

  checkAuthAndBoot();
});
