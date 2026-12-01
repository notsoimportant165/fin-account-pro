'use strict';

const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const http = require('http');
const engine = require('./engine');
const qr = require('./qr');
const { createAppServer } = require('./server');

// 1. Forward pricing with stacked discounts + Indian Intra-State GST (18% = 9% CGST + 9% SGST)
const r1 = engine.calculatePricing({
  solveMode: 0, unitCost: 650, freightPerUnit: 50, otherLandingCost: 0, unitOverhead: 0,
  listPrice: 1000, discountMode: 0, primaryDiscountValue: 10, secondaryCashDiscountPercent: 0,
  taxMode: 0, taxRatePercent: 18, cessRatePercent: 0, gstSupplyType: 'intra',
  paymentFeePercent: 2, paymentFeeFlat: 0, quantity: 5
});
assert.strictEqual(r1.isValid, true);
assert.strictEqual(r1.netSellingPriceExclTax, 900);
assert.strictEqual(r1.cgstAmount, 81);
assert.strictEqual(r1.sgstAmount, 81);
assert.strictEqual(r1.igstAmount, 0);
assert.strictEqual(r1.finalInvoicePrice, 1062);

// 2. Inter-state IGST + Cess
const rInter = engine.calculatePricing({
  solveMode: 0, unitCost: 500, listPrice: 1000, taxMode: 0, taxRatePercent: 28, cessRatePercent: 12, gstSupplyType: 'inter'
});
assert.strictEqual(rInter.igstAmount, 280);
assert.strictEqual(rInter.cessAmount, 120);
assert.strictEqual(rInter.finalInvoicePrice, 1400);

// 3. Reverse target net margin
const r2 = engine.calculatePricing({
  solveMode: 2, unitCost: 400, unitOverhead: 50, targetPercentOrAmount: 30,
  discountMode: 0, primaryDiscountValue: 10, taxMode: 0, taxRatePercent: 18, paymentFeePercent: 2.0, paymentFeeFlat: 0
});
assert.strictEqual(r2.isValid, true);
assert(Math.abs(r2.netMarginPercent - 30) <= 0.05);

// 4. Marketplace Channels & 3-Tier Pricing
const channels = engine.calculateChannelMargins({ landedCost: 700, sellingPriceInclGst: 1180, gstRatePercent: 18 });
assert.strictEqual(channels.length, 5);
const amz = channels.find((c) => c.channelKey === 'amazon');
assert(amz && amz.gstOnFeesItc > 0 && amz.tcsAndTdsWithheld > 0);
const tiers = engine.calculateThreeTierPricing({ unitCost: 500, listPrice: 1000, primaryDiscountValue: 15, taxRatePercent: 18 });
assert.strictEqual(tiers.length, 3);

// 5. FIFO Costing & Multi-line Mixed GST Invoice
const prod = { UnitCost: 100, LandingCost: 0, StockBatches: [{ DateIso: '2026-10-01', QtyRemaining: 5, UnitCost: 100 }, { DateIso: '2026-11-01', QtyRemaining: 10, UnitCost: 120 }] };
const fifo = engine.consumeFifoCost(prod, 7); // 5*100 + 2*120 = 740
assert.strictEqual(fifo.totalCogs, 740);
assert.strictEqual(prod.StockBatches[0].QtyRemaining, 8);

const multiInv = engine.computeLedgerEntry({
  EntryType: 0,
  TaxInclusive: false,
  PaidAmount: 1000,
  Items: [
    { ProductSku: 'A', HsnSac: '8471', Quantity: 2, UnitCostPrice: 100, UnitListPrice: 500, DiscountPercent: 0, TaxRatePercent: 18 },
    { ProductSku: 'B', HsnSac: '4901', Quantity: 1, UnitCostPrice: 50, UnitListPrice: 200, DiscountPercent: 0, TaxRatePercent: 5 }
  ]
});
assert.strictEqual(multiInv.NetAmountExclTax, 1200);
assert.strictEqual(multiInv.TaxAmount, 190); // 180 + 10
assert.strictEqual(multiInv.TotalAmount, 1390);
assert.strictEqual(multiInv.PaymentStatus, 'Partial');
assert.strictEqual(multiInv.BalanceDue, 390);

// 6. Indian Corporate Tax Sec 115BAA & Sec 115BAC
const corpTax = engine.calculateIndianCompanyTax({ entityType: 'sec115baa', annualTurnover: 5000000, bookProfit: 1000000 });
assert.strictEqual(corpTax.totalTax, 251680);
assert.strictEqual(corpTax.advanceTaxSchedule[0].cumulativeAmount, 37752);

const propNew = engine.calculateIndianCompanyTax({ entityType: 'prop_new_115bac', annualTurnover: 3000000, bookProfit: 1200000 });
assert.strictEqual(propNew.totalTax, 0);

// 7. Bank CSV Reconcile & Indian Words
const recon = engine.reconcileBankCsv('Date,Description,Credit,Debit\n2026-11-28,UPI/Buyer,1390,0', [Object.assign({ ReferenceNo: 'INV-1', PartyName: 'Test' }, multiInv)]);
assert.strictEqual(recon[0].matched, true);
assert.strictEqual(engine.amountToIndianWords(125000), 'One Lakh Twenty Five Thousand Rupees Only');

// 8. Offline Scannable UPI QR Code SVG
const upiSvg = qr.generateQrSvg('upi://pay?pa=finaccount@okhdfcbank&pn=Sharma&am=1180.00&cu=INR', 160);
assert(upiSvg.startsWith('<svg ') && upiSvg.includes('<path d="') && upiSvg.includes('viewBox="0 0 '));
const qrMat = qr.generateQrMatrix('https://finaccount.in/inv/1');
assert(qrMat.size >= 21 && qrMat.matrix.length === qrMat.size);

// 9. GSTIN Validation, Auto CGST/IGST Detection, Quotes, Credit/Debit Notes & Party Aging
const gstValid = engine.validateGstin('27AABCU9603R1ZP');
assert.strictEqual(gstValid.valid, true);
assert.strictEqual(gstValid.stateCode, '27');
assert.strictEqual(gstValid.stateName, 'Maharashtra');
assert.strictEqual(engine.validateGstin('BADGSTIN').valid, false);
assert.strictEqual(engine.detectGstSupplyType('27', '27'), 'intra');
assert.strictEqual(engine.detectGstSupplyType('27', '29'), 'inter');

const nowDay = new Date().toISOString().slice(0, 10);
const old45 = new Date(Date.now() - 45 * 86400000).toISOString().slice(0, 10);
const s1 = engine.computeLedgerEntry({
  Id: 's1', Date: old45, DateIso: old45, EntryType: 0, ReferenceNo: 'INV-1',
  PartyId: 'p1', PartyName: 'Alpha Retail', CustomerGstin: '29AABCA1234F1Z5',
  ProductSku: 'SKU-FAST', Quantity: 10, UnitCostPrice: 100, UnitListPrice: 300,
  TaxRatePercent: 18, GstSupplyType: 'inter', PaidAmount: 540
});
const q1 = engine.computeLedgerEntry({
  Id: 'q1', Date: nowDay, DateIso: nowDay, EntryType: 4, ReferenceNo: 'QT-1',
  PartyName: 'Alpha Retail', Quantity: 1, UnitCostPrice: 500, UnitListPrice: 1000,
  TaxRatePercent: 18, PaymentStatus: 'Quote'
});
const cn1 = engine.computeLedgerEntry({
  Id: 'cn1', Date: nowDay, DateIso: nowDay, EntryType: 5, ReferenceNo: 'CN-1',
  PartyName: 'Alpha Retail', Quantity: 1, UnitCostPrice: 100, UnitListPrice: 300,
  TaxRatePercent: 18, GstSupplyType: 'inter'
});
const phaseStore = {
  Settings: { CurrencySymbol: '₹', StateCode: '27' },
  Parties: [
    { Id: 'p1', PartyType: 'Customer', Name: 'Alpha Retail', Gstin: '29AABCA1234F1Z5', StateCode: '29', StateName: 'Karnataka', OpeningBalance: 0 }
  ],
  Products: [
    { Sku: 'SKU-FAST', Name: 'Fast Item', Category: 'Electronics', UnitCost: 100, LandingCost: 0, ListPrice: 300, StockQty: 2, ReorderLevel: 5, TaxRatePercent: 18 }
  ],
  Ledger: [s1, q1, cn1]
};
const pSum = engine.summarize(phaseStore);
// Sale: 3000 - CN 300 = 2700 net revenue; Quote excluded! Output Tax: 540 - 54 = 486
assert.strictEqual(pSum.netSalesRevenue, 2700);
assert.strictEqual(pSum.saleCount, 1);
assert.strictEqual(pSum.outputTaxCollected, 486);
const partySummary = engine.summarizeParties(phaseStore);
assert.strictEqual(partySummary[0].Aging31to60, 3000); // 3540 total - 540 paid
const forecast = engine.calculateForecast(phaseStore);
assert.strictEqual(forecast.length, 3);
assert.strictEqual(forecast[0].horizonDays, 30);
assert(forecast[0].gstDueOutflow >= 0);
const pInsights = engine.calculateProductInsights(phaseStore);
assert.strictEqual(pInsights.length, 1);
assert(pInsights[0].RecommendedReorderQty > 0);

// 10. End-to-End HTTP API Integration Tests on Ephemeral Port
function reqJson(port, method, urlPath, body) {
  return new Promise((resolve, reject) => {
    const data = body !== undefined ? JSON.stringify(body) : null;
    const req = http.request({
      hostname: '127.0.0.1',
      port,
      path: urlPath,
      method,
      headers: data ? { 'Content-Type': 'application/json', 'Content-Length': Buffer.byteLength(data) } : {}
    }, (res) => {
      let buf = '';
      res.on('data', (c) => { buf += c; });
      res.on('end', () => {
        const ct = res.headers['content-type'] || '';
        resolve({ status: res.statusCode, headers: res.headers, body: ct.includes('application/json') ? JSON.parse(buf) : buf });
      });
    });
    req.on('error', reject);
    if (data) req.write(data);
    req.end();
  });
}

(async () => {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'finacct-v4-'));
  const tmpFile = path.join(tmpDir, 'finaccount_data.json');
  const appSrv = createAppServer(tmpFile);
  await new Promise((resolve) => appSrv.listen(0, '127.0.0.1', resolve));
  const port = appSrv.address().port;
  try {
    const st = await reqJson(port, 'GET', '/api/state');
    assert.strictEqual(st.status, 200);
    assert(Array.isArray(st.body.parties) && st.body.parties.length >= 1);

    // Create Party
    const pRes = await reqJson(port, 'POST', '/api/parties', { PartyType: 'Customer', Name: 'Beta Works', Gstin: '29AABCB1111C1Z5', StateCode: '29', StateName: 'Karnataka' });
    assert.strictEqual(pRes.status, 200);
    const createdParty = pRes.body.parties.find((p) => p.Name === 'Beta Works');
    assert(createdParty && createdParty.Id);

    // Create Quotation then Convert to Tax Invoice
    const qRes = await reqJson(port, 'POST', '/api/ledger', {
      EntryType: 4, PartyId: createdParty.Id, PartyName: 'Beta Works', CustomerGstin: '29AABCB1111C1Z5',
      GstSupplyType: 'inter', Description: 'Enterprise Pack', Quantity: 2, UnitCostPrice: 500, UnitListPrice: 1200, TaxRatePercent: 18
    });
    assert.strictEqual(qRes.status, 200);
    const createdQuote = qRes.body.ledger.find((l) => l.Description === 'Enterprise Pack' && Number(l.EntryType) === 4);
    assert(createdQuote && createdQuote.Id);

    const convRes = await reqJson(port, 'POST', `/api/ledger/${createdQuote.Id}/convert`, {});
    assert.strictEqual(convRes.status, 200);
    const convertedInv = convRes.body.ledger.find((l) => l.Description === 'Enterprise Pack' && Number(l.EntryType) === 0);
    assert(convertedInv && convertedInv.Id);

    // Print Invoice HTML with UPI QR SVG
    const invHtml = await reqJson(port, 'GET', `/api/invoice/${convertedInv.Id}.html`);
    assert.strictEqual(invHtml.status, 200);
    assert(invHtml.body.includes('<svg ') && invHtml.body.includes('upi://pay?'));

    // Recurring Expense Post-Due
    const recAdd = await reqJson(port, 'POST', '/api/recurring', { Name: 'Cloud Hosting', Category: 'Rent & Utilities', Amount: 2500, DayOfMonth: 1, Active: true });
    assert.strictEqual(recAdd.status, 200);
    const recPost = await reqJson(port, 'POST', '/api/recurring/post-due', {});
    assert.strictEqual(recPost.status, 200);
    assert(recPost.body.posted >= 1);

    // Encrypted Backup & Restore Roundtrip
    const enc = await reqJson(port, 'POST', '/api/backup/encrypted', { passphrase: 'testpass123' });
    assert.strictEqual(enc.status, 200);
    assert(enc.body.ciphertext && enc.body.iv && enc.body.tag);
    const dec = await reqJson(port, 'POST', '/api/restore/encrypted', { passphrase: 'testpass123', envelope: enc.body });
    assert.strictEqual(dec.status, 200);
    assert(Array.isArray(dec.body.ledger) && dec.body.ledger.length >= 1);

    console.log('All v4 Phase 1-5 unit & HTTP integration tests passed!');
  } finally {
    await new Promise((resolve) => appSrv.close(resolve));
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
})().catch((err) => {
  console.error(err);
  process.exit(1);
});
