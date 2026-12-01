'use strict';

function round2(v) {
  const n = Number(v) || 0;
  return Math.round((n + Math.sign(n) * 1e-12) * 100) / 100;
}

function clamp(v, min, max) {
  if (v < min) return min;
  if (v > max) return max;
  return v;
}

function parseDotNetDate(val) {
  if (!val) return new Date().toISOString().slice(0, 10);
  if (typeof val === 'string') {
    const m = /\/Date\((-?\d+)\)\//.exec(val);
    if (m) {
      const d = new Date(Number(m[1]));
      const y = d.getFullYear();
      const mo = String(d.getMonth() + 1).padStart(2, '0');
      const da = String(d.getDate()).padStart(2, '0');
      return `${y}-${mo}-${da}`;
    }
    if (/^\d{4}-\d{2}-\d{2}/.test(val)) return val.slice(0, 10);
  }
  const d = new Date(val);
  if (!isNaN(d.getTime())) {
    const y = d.getFullYear();
    const mo = String(d.getMonth() + 1).padStart(2, '0');
    const da = String(d.getDate()).padStart(2, '0');
    return `${y}-${mo}-${da}`;
  }
  return new Date().toISOString().slice(0, 10);
}

function toDotNetDate(isoYmd) {
  const s = String(isoYmd || '').slice(0, 10);
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(s);
  let d;
  if (m) {
    d = new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]), 0, 0, 0, 0);
  } else {
    d = new Date();
    d.setHours(0, 0, 0, 0);
  }
  return `/Date(${d.getTime()})/`;
}

function calculatePricing(input) {
  const solveMode = Number(input.solveMode || 0);
  const unitCost = Math.max(0, Number(input.unitCost) || 0);
  const freight = Math.max(0, Number(input.freightPerUnit) || 0);
  const otherLanding = Math.max(0, Number(input.otherLandingCost) || 0);
  const overhead = Math.max(0, Number(input.unitOverhead) || 0);
  const quantity = Math.max(1, Math.round(Number(input.quantity) || 1));

  const landedCost = unitCost + freight + otherLanding;
  const totalCostWithOverhead = landedCost + overhead;

  const gstRatePct = Math.max(0, Number(input.taxRatePercent) || 0);
  const cessRatePct = Math.max(0, Number(input.cessRatePercent) || 0);
  const totalTaxPct = gstRatePct + cessRatePct;
  const taxRate = totalTaxPct / 100;
  const taxFactor = 1 + taxRate;
  const gstSupplyType = input.gstSupplyType || 'intra';

  const feePct = Math.max(0, Number(input.paymentFeePercent) || 0);
  const feeRate = feePct / 100;
  const flatFee = Math.max(0, Number(input.paymentFeeFlat) || 0);

  const discountMode = Number(input.discountMode || 0);
  const primDiscInput = Math.max(0, Number(input.primaryDiscountValue) || 0);
  const secDiscInput = Math.max(0, Number(input.secondaryCashDiscountPercent) || 0);
  const taxMode = Number(input.taxMode || 0);

  let d1 = 0;
  let d2 = 0;
  if (discountMode === 0) {
    d1 = clamp(primDiscInput, 0, 100) / 100;
    d2 = clamp(secDiscInput, 0, 100) / 100;
  }
  const effectiveDiscFrac = 1 - (1 - d1) * (1 - d2);

  let listPrice = 0;
  let primDiscAmt = 0;
  let secDiscAmt = 0;
  let totalDisc = 0;
  let discountedPrice = 0;

  if (solveMode === 0) {
    listPrice = Math.max(0, Number(input.listPrice) || 0);
    if (discountMode === 0) {
      primDiscAmt = listPrice * d1;
      secDiscAmt = (listPrice - primDiscAmt) * d2;
      totalDisc = primDiscAmt + secDiscAmt;
      discountedPrice = listPrice - totalDisc;
    } else {
      totalDisc = Math.min(listPrice, primDiscInput);
      primDiscAmt = totalDisc;
      secDiscAmt = 0;
      discountedPrice = listPrice - totalDisc;
    }
  } else {
    const targetVal = Number(input.targetPercentOrAmount) || 0;
    let targetNetSelling = 0;

    if (solveMode === 1) {
      const g = targetVal / 100;
      if (g >= 1) return { isValid: false, validationMessage: 'Target Gross Margin % must be strictly less than 100%.' };
      targetNetSelling = landedCost / (1 - Math.max(-10, g));
    } else if (solveMode === 2) {
      const m = targetVal / 100;
      const denom = 1 - m - feeRate * taxFactor;
      if (denom <= 0) return { isValid: false, validationMessage: 'Target Net Margin % plus effective payment fees cannot reach or exceed 100%.' };
      targetNetSelling = (totalCostWithOverhead + flatFee) / denom;
    } else if (solveMode === 3) {
      const k = targetVal / 100;
      targetNetSelling = Math.max(0, landedCost * (1 + k));
    } else if (solveMode === 4) {
      const denom = 1 - feeRate * taxFactor;
      if (denom <= 0) return { isValid: false, validationMessage: 'Effective payment fee rate cannot reach or exceed 100%.' };
      targetNetSelling = Math.max(0, (totalCostWithOverhead + flatFee + targetVal) / denom);
    }

    discountedPrice = taxMode === 0 ? targetNetSelling : targetNetSelling * taxFactor;

    if (discountMode === 0) {
      if (effectiveDiscFrac >= 1) {
        return { isValid: false, validationMessage: 'Effective discount cannot be 100% when solving for MRP / List Price.' };
      }
      listPrice = discountedPrice / (1 - effectiveDiscFrac);
      primDiscAmt = listPrice * d1;
      secDiscAmt = (listPrice - primDiscAmt) * d2;
      totalDisc = primDiscAmt + secDiscAmt;
    } else {
      totalDisc = primDiscInput;
      listPrice = discountedPrice + totalDisc;
      primDiscAmt = totalDisc;
      secDiscAmt = 0;
    }
  }

  let netSellingExclTax, finalInvoicePrice;
  if (taxMode === 0) {
    netSellingExclTax = discountedPrice;
    finalInvoicePrice = discountedPrice * taxFactor;
  } else {
    finalInvoicePrice = discountedPrice;
    netSellingExclTax = taxFactor > 0 ? discountedPrice / taxFactor : discountedPrice;
  }

  const taxAmount = finalInvoicePrice - netSellingExclTax;
  const gstAmount = netSellingExclTax * (gstRatePct / 100);
  const cessAmount = netSellingExclTax * (cessRatePct / 100);
  const cgstAmount = gstSupplyType === 'intra' ? gstAmount / 2 : 0;
  const sgstAmount = gstSupplyType === 'intra' ? gstAmount / 2 : 0;
  const igstAmount = gstSupplyType === 'inter' ? gstAmount : 0;

  const paymentFee = finalInvoicePrice > 0 ? finalInvoicePrice * feeRate + flatFee : 0;
  const grossProfit = netSellingExclTax - landedCost;
  const grossMarginPct = netSellingExclTax > 0 ? (grossProfit / netSellingExclTax) * 100 : 0;
  const markupPct = landedCost > 0 ? (grossProfit / landedCost) * 100 : 0;

  const netProfit = netSellingExclTax - totalCostWithOverhead - paymentFee;
  const netMarginPct = netSellingExclTax > 0 ? (netProfit / netSellingExclTax) * 100 : 0;
  const totalOutlay = totalCostWithOverhead + paymentFee;
  const roiPct = totalOutlay > 0 ? (netProfit / totalOutlay) * 100 : 0;
  const effDiscPct = listPrice > 0 ? (totalDisc / listPrice) * 100 : 0;

  return {
    isValid: true,
    validationMessage: 'OK',
    quantity,
    landedCost: round2(landedCost),
    totalUnitCostWithOverhead: round2(totalCostWithOverhead),
    listPrice: round2(listPrice),
    primaryDiscountAmount: round2(primDiscAmt),
    secondaryDiscountAmount: round2(secDiscAmt),
    totalDiscountAmount: round2(totalDisc),
    effectiveDiscountPercent: round2(effDiscPct),
    discountedPrice: round2(discountedPrice),
    netSellingPriceExclTax: round2(netSellingExclTax),
    taxAmount: round2(taxAmount),
    gstAmount: round2(gstAmount),
    cessAmount: round2(cessAmount),
    cgstAmount: round2(cgstAmount),
    sgstAmount: round2(sgstAmount),
    igstAmount: round2(igstAmount),
    gstSupplyType,
    finalInvoicePrice: round2(finalInvoicePrice),
    paymentFeeAmount: round2(paymentFee),
    grossProfit: round2(grossProfit),
    grossMarginPercent: round2(grossMarginPct),
    markupPercent: round2(markupPct),
    netProfit: round2(netProfit),
    netMarginPercent: round2(netMarginPct),
    roiOnCostPercent: round2(roiPct),
    batchRevenueExclTax: round2(netSellingExclTax * quantity),
    batchCost: round2(totalCostWithOverhead * quantity),
    batchDiscount: round2(totalDisc * quantity),
    batchTax: round2(taxAmount * quantity),
    batchFees: round2(paymentFee * quantity),
    batchInvoiceTotal: round2(finalInvoicePrice * quantity),
    batchNetProfit: round2(netProfit * quantity)
  };
}

// Marketplace Channel Comparison (Amazon.in, Flipkart, Meesho, Shopify+Razorpay, Direct Store)
const MARKETPLACE_PRESETS = {
  direct: { name: 'Direct / Storefront (UPI)', referralPct: 0, closingFee: 0, shippingFee: 0, gatewayPct: 0, tcsPct: 0, tds194OPct: 0 },
  razorpay: { name: 'D2C Website (Razorpay + Shiprocket)', referralPct: 0, closingFee: 0, shippingFee: 75, gatewayPct: 2.0, tcsPct: 0, tds194OPct: 0 },
  amazon: { name: 'Amazon.in (Easy Ship Standard)', referralPct: 12.0, closingFee: 35, shippingFee: 69, gatewayPct: 0, tcsPct: 0.5, tds194OPct: 0.1 },
  flipkart: { name: 'Flipkart (Seller Standard)', referralPct: 14.0, closingFee: 30, shippingFee: 65, gatewayPct: 0, tcsPct: 0.5, tds194OPct: 0.1 },
  meesho: { name: 'Meesho (0% Commission + Shipping)', referralPct: 0, closingFee: 0, shippingFee: 79, gatewayPct: 0, tcsPct: 0.5, tds194OPct: 0.1 }
};

function calculateChannelMargins(input) {
  const landedCost = Math.max(0, Number(input.landedCost) || 0);
  const sellingPriceInclGst = Math.max(0, Number(input.sellingPriceInclGst) || 0);
  const gstPct = Math.max(0, Number(input.gstRatePercent) || 0);
  const taxFactor = 1 + gstPct / 100;
  const taxableValue = taxFactor > 0 ? sellingPriceInclGst / taxFactor : sellingPriceInclGst;
  const outputGst = sellingPriceInclGst - taxableValue;

  return Object.entries(MARKETPLACE_PRESETS).map(([key, p]) => {
    const commission = sellingPriceInclGst * (p.referralPct / 100);
    const gateway = sellingPriceInclGst * (p.gatewayPct / 100);
    const basePlatformFees = commission + p.closingFee + p.shippingFee + gateway;
    const gstOnFees = basePlatformFees * 0.18; // Platform charges 18% GST (claimable as ITC)
    const tcsWithheld = taxableValue * (p.tcsPct / 100);
    const tdsWithheld = taxableValue * (p.tds194OPct / 100);

    // Accounting net profit recognizes 18% GST on platform fees as recoverable ITC, not an expense
    const netProfit = taxableValue - landedCost - basePlatformFees;
    const netMarginPct = taxableValue > 0 ? (netProfit / taxableValue) * 100 : 0;
    const netBankPayout = sellingPriceInclGst - basePlatformFees - gstOnFees - tcsWithheld - tdsWithheld;

    return {
      channelKey: key,
      channelName: p.name,
      taxableValue: round2(taxableValue),
      outputGst: round2(outputGst),
      platformFeesExclGst: round2(basePlatformFees),
      gstOnFeesItc: round2(gstOnFees),
      tcsAndTdsWithheld: round2(tcsWithheld + tdsWithheld),
      netBankPayout: round2(netBankPayout),
      netProfit: round2(netProfit),
      netMarginPercent: round2(netMarginPct)
    };
  });
}

function calculateThreeTierPricing(input) {
  const base = Object.assign({}, input, { solveMode: 0, discountMode: 0 });
  const tiers = [
    { tier: 'Direct / MRP (0% Disc)', disc: 0 },
    { tier: 'Festive / Promo (' + (Number(input.primaryDiscountValue) || 10) + '% Disc)', disc: Number(input.primaryDiscountValue) || 10 },
    { tier: 'Wholesale / B2B (25% Disc)', disc: 25 }
  ];
  return tiers.map((t) => {
    const r = calculatePricing(Object.assign({}, base, { primaryDiscountValue: t.disc, secondaryCashDiscountPercent: 0 }));
    return {
      tierName: t.tier,
      discountPct: t.disc,
      netSelling: r.netSellingPriceExclTax,
      finalInvoice: r.finalInvoicePrice,
      grossMarginPct: r.grossMarginPercent,
      netProfit: r.netProfit,
      netMarginPct: r.netMarginPercent
    };
  });
}

function calculateBreakEven(input) {
  const fixedCosts = Math.max(0, Number(input.fixedCosts) || 0);
  const varCost = Math.max(0, Number(input.variableCostPerUnit) || 0);
  const listPrice = Math.max(0, Number(input.listPrice) || 0);
  const discFrac = clamp(Number(input.discountPercent) || 0, 0, 100) / 100;
  const projUnits = Math.max(0, Number(input.projectedUnits) || 0);

  const effPrice = listPrice * (1 - discFrac);
  const contrib = effPrice - varCost;
  const contribRatio = effPrice > 0 ? (contrib / effPrice) * 100 : 0;

  const projRev = round2(effPrice * projUnits);
  const projCost = round2(fixedCosts + varCost * projUnits);
  const projProfit = round2(projRev - projCost);

  let isViable = false;
  let message = 'Not viable: Effective selling price must exceed variable cost per unit.';
  let breakEvenUnits = 0;
  let breakEvenRevenue = 0;
  let marginOfSafetyUnits = 0;
  let marginOfSafetyPercent = 0;

  if (contrib > 0) {
    isViable = true;
    message = 'Viable: Positive contribution margin.';
    const beU = fixedCosts / contrib;
    breakEvenUnits = round2(beU);
    breakEvenRevenue = round2(beU * effPrice);
    marginOfSafetyUnits = round2(projUnits - beU);
    marginOfSafetyPercent = projUnits > 0 ? round2(((projUnits - beU) / projUnits) * 100) : 0;
  }

  const baseContrib0 = listPrice - varCost;
  const steps = [0, 5, 10, 15, 20, 25, 30];
  const sensitivityRows = steps.map((dPct) => {
    const dPrice = listPrice * (1 - dPct / 100);
    const dProfit = dPrice - varCost;
    const dMargin = dPrice > 0 ? (dProfit / dPrice) * 100 : 0;
    const dBeUnits = dProfit > 0 ? round2(fixedCosts / dProfit) : -1;
    let volChange = 0;
    if (dPct === 0) volChange = 0;
    else if (dProfit <= 0) volChange = -9999;
    else if (baseContrib0 > 0) volChange = round2(((baseContrib0 / dProfit) - 1) * 100);
    return {
      discountPercent: dPct,
      effectivePrice: round2(dPrice),
      profitPerUnit: round2(dProfit),
      grossMarginPercent: round2(dMargin),
      breakEvenUnits: dBeUnits,
      volumeChangeNeededPercent: volChange
    };
  });

  return {
    isViable,
    message,
    effectiveSellingPrice: round2(effPrice),
    contributionMarginPerUnit: round2(contrib),
    contributionMarginRatioPercent: round2(contribRatio),
    breakEvenUnits,
    breakEvenRevenue,
    projectedRevenue: projRev,
    projectedTotalCost: projCost,
    projectedNetProfit: projProfit,
    marginOfSafetyUnits,
    marginOfSafetyPercent,
    sensitivityRows
  };
}

// FIFO Inventory Batch Helpers
function addFifoBatch(product, qty, unitCost, dateIso) {
  if (!Array.isArray(product.StockBatches)) product.StockBatches = [];
  if (qty <= 0) return;
  product.StockBatches.push({
    DateIso: dateIso || new Date().toISOString().slice(0, 10),
    QtyRemaining: qty,
    UnitCost: round2(unitCost)
  });
  // Update weighted average unit cost from remaining batches
  let totQ = 0;
  let totV = 0;
  for (const b of product.StockBatches) {
    if (b.QtyRemaining > 0) {
      totQ += b.QtyRemaining;
      totV += b.QtyRemaining * b.UnitCost;
    }
  }
  if (totQ > 0) {
    product.UnitCost = round2(totV / totQ);
    product.LandingCost = 0;
    product.TotalCostPrice = product.UnitCost;
  }
}

function consumeFifoCost(product, qtyNeeded) {
  if (!Array.isArray(product.StockBatches) || product.StockBatches.length === 0) {
    const fallbackUnit = (Number(product.UnitCost) || 0) + (Number(product.LandingCost) || 0);
    return { totalCogs: round2(qtyNeeded * fallbackUnit), avgUnitCost: round2(fallbackUnit) };
  }
  let rem = qtyNeeded;
  let cogs = 0;
  for (const b of product.StockBatches) {
    if (rem <= 0) break;
    if (b.QtyRemaining <= 0) continue;
    const take = Math.min(rem, b.QtyRemaining);
    b.QtyRemaining -= take;
    rem -= take;
    cogs += take * b.UnitCost;
  }
  if (rem > 0) {
    const fallbackUnit = (Number(product.UnitCost) || 0) + (Number(product.LandingCost) || 0);
    cogs += rem * fallbackUnit;
  }
  product.StockBatches = product.StockBatches.filter((b) => b.QtyRemaining > 0);
  return { totalCogs: round2(cogs), avgUnitCost: qtyNeeded > 0 ? round2(cogs / qtyNeeded) : 0 };
}

function computeLineItem(line, entryType, taxInclusive) {
  const qty = Math.max(0, Number(line.Quantity) || 0);
  const discFrac = clamp(Number(line.DiscountPercent) || 0, 0, 100) / 100;
  const taxPct = Math.max(0, Number(line.TaxRatePercent) || 0);
  const taxFactor = 1 + taxPct / 100;
  const isSalesSide = (entryType === 0 || entryType === 3 || entryType === 4 || entryType === 5);
  const baseUnit = isSalesSide ? Math.max(0, Number(line.UnitListPrice) || 0) : Math.max(0, Number(line.UnitCostPrice) || 0);
  const gross = qty * baseUnit;
  const disc = gross * discFrac;
  const afterDisc = gross - disc;
  const total = taxInclusive ? afterDisc : afterDisc * taxFactor;
  const net = taxInclusive ? (taxFactor > 0 ? total / taxFactor : total) : afterDisc;
  const tax = total - net;
  const cogs = (entryType === 0 || entryType === 5) ? qty * Math.max(0, Number(line.UnitCostPrice) || 0) : 0;

  return Object.assign({}, line, {
    Quantity: qty,
    DiscountPercent: round2(discFrac * 100),
    TaxRatePercent: taxPct,
    GrossAmount: round2(gross),
    DiscountAmount: round2(disc),
    NetAmountExclTax: round2(net),
    TaxAmount: round2(tax),
    TotalAmount: round2(total),
    CogsAmount: round2(cogs)
  });
}

function computeLedgerEntry(entry) {
  const type = Number(entry.EntryType) || 0;
  const fee = Math.max(0, Number(entry.FeeAmount) || 0);
  const isSalesSide = (type === 0 || type === 3 || type === 4 || type === 5);

  if (Array.isArray(entry.Items) && entry.Items.length > 0) {
    let gross = 0, disc = 0, net = 0, tax = 0, total = 0, cogs = 0, qtySum = 0;
    entry.Items = entry.Items.map((it) => {
      const c = computeLineItem(it, type, Boolean(entry.TaxInclusive));
      gross += c.GrossAmount;
      disc += c.DiscountAmount;
      net += c.NetAmountExclTax;
      tax += c.TaxAmount;
      total += c.TotalAmount;
      cogs += c.CogsAmount;
      qtySum += c.Quantity;
      return c;
    });
    entry.Quantity = round2(qtySum);
    entry.GrossAmount = round2(gross);
    entry.DiscountAmount = round2(disc);
    entry.NetAmountExclTax = round2(net);
    entry.TaxAmount = round2(tax);
    entry.TotalAmount = round2(total);
    entry.CogsAmount = round2(cogs);
    entry.TaxRatePercent = net > 0 ? round2((tax / net) * 100) : 0;
    if (type === 0) entry.ProfitAmount = round2(net - cogs - fee);
    else if (type === 5) entry.ProfitAmount = -round2(net - cogs);
    else if (type === 2) entry.ProfitAmount = -round2(net + fee);
    else if (type === 3) entry.ProfitAmount = round2(net - fee);
    else entry.ProfitAmount = 0;
  } else {
    const qty = Math.max(0, Number(entry.Quantity) || 0);
    const discFrac = clamp(Number(entry.DiscountPercent) || 0, 0, 100) / 100;
    const taxFactor = 1 + Math.max(0, Number(entry.TaxRatePercent) || 0) / 100;

    if (isSalesSide) {
      const gross = qty * Math.max(0, Number(entry.UnitListPrice) || 0);
      const disc = gross * discFrac;
      const afterDisc = gross - disc;
      const total = entry.TaxInclusive ? afterDisc : afterDisc * taxFactor;
      const netExclTax = entry.TaxInclusive ? (taxFactor > 0 ? total / taxFactor : total) : afterDisc;
      const tax = total - netExclTax;
      const cogs = (type === 0 || type === 5) ? qty * Math.max(0, Number(entry.UnitCostPrice) || 0) : 0;
      const profit = type === 0 ? (netExclTax - cogs - fee) : (type === 5 ? -(netExclTax - cogs) : (type === 3 ? netExclTax - fee : 0));

      entry.GrossAmount = round2(gross);
      entry.DiscountAmount = round2(disc);
      entry.NetAmountExclTax = round2(netExclTax);
      entry.TaxAmount = round2(tax);
      entry.TotalAmount = round2(total);
      entry.CogsAmount = round2(cogs);
      entry.ProfitAmount = round2(profit);
    } else {
      const gross = qty * Math.max(0, Number(entry.UnitCostPrice) || 0);
      const disc = gross * discFrac;
      const afterDisc = gross - disc;
      const total = entry.TaxInclusive ? afterDisc : afterDisc * taxFactor;
      const netExclTax = entry.TaxInclusive ? (taxFactor > 0 ? total / taxFactor : total) : afterDisc;
      const tax = total - netExclTax;

      entry.GrossAmount = round2(gross);
      entry.DiscountAmount = round2(disc);
      entry.NetAmountExclTax = round2(netExclTax);
      entry.TaxAmount = round2(tax);
      entry.TotalAmount = round2(total);
      entry.CogsAmount = 0;
      entry.ProfitAmount = type === 2 ? -round2(netExclTax + fee) : 0;
    }
  }

  // Quotes do not track unpaid receivables
  if (type === 4) {
    entry.PaymentStatus = entry.ConvertedInvoiceId ? 'Converted' : 'Open Quote';
    entry.PaidAmount = 0;
    entry.BalanceDue = 0;
    return entry;
  }

  // Payment Status & Balance tracking
  if (entry.PaidAmount == null) {
    entry.PaidAmount = entry.PaymentStatus === 'Unpaid' ? 0 : entry.TotalAmount;
  }
  entry.PaidAmount = clamp(round2(entry.PaidAmount), 0, entry.TotalAmount);
  entry.BalanceDue = round2(entry.TotalAmount - entry.PaidAmount);
  if (entry.BalanceDue <= 0.01) {
    entry.PaymentStatus = 'Paid';
    entry.BalanceDue = 0;
    entry.PaidAmount = entry.TotalAmount;
  } else if (entry.PaidAmount > 0) {
    entry.PaymentStatus = 'Partial';
  } else {
    entry.PaymentStatus = 'Unpaid';
  }
  return entry;
}

function getPeriodRange(period) {
  const now = new Date();
  const y = now.getFullYear();
  const m = now.getMonth();
  const d = now.getDate();
  const fmt = (dt) => `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
  const today = fmt(now);
  if (period === 'this_month') return { start: fmt(new Date(y, m, 1)), end: today };
  if (period === 'last_month') return { start: fmt(new Date(y, m - 1, 1)), end: fmt(new Date(y, m, 0)) };
  if (period === 'last_90') return { start: fmt(new Date(y, m, d - 90)), end: today };
  if (period === 'this_year') return { start: `${y}-01-01`, end: today };
  if (period === 'fy_india') {
    const fyStartYear = m >= 3 ? y : y - 1;
    return { start: `${fyStartYear}-04-01`, end: `${fyStartYear + 1}-03-31` };
  }
  return { start: null, end: null };
}

function daysBetween(dateA, dateB) {
  const a = new Date(dateA + 'T00:00:00Z');
  const b = new Date(dateB + 'T00:00:00Z');
  return Math.round((b - a) / 86400000);
}

function summarize(store, period) {
  const range = getPeriodRange(period || 'all');
  const todayIso = new Date().toISOString().slice(0, 10);
  const s = {
    saleCount: 0,
    purchaseCount: 0,
    expenseCount: 0,
    grossSalesAtList: 0,
    totalDiscountsGiven: 0,
    netSalesRevenue: 0,
    otherIncome: 0,
    totalRevenue: 0,
    totalCogs: 0,
    grossProfit: 0,
    grossMarginPercent: 0,
    totalPaymentFees: 0,
    totalOperatingExpenses: 0,
    netOperatingProfit: 0,
    netProfitMarginPercent: 0,
    outputTaxCollected: 0,
    inputTaxPaid: 0,
    netTaxLiability: 0,
    rcmTaxPayable: 0,
    outputCgst: 0,
    outputSgst: 0,
    outputIgst: 0,
    inputCgst: 0,
    inputSgst: 0,
    inputIgst: 0,
    totalReceivables: 0,
    totalPayables: 0,
    gstBySlab: {},
    gstr1: { b2b: [], b2cl: [], b2cs: [], hsnSummary: {} },
    msmeAlerts: [],
    totalPurchases: 0,
    totalCashInflow: 0,
    totalCashOutflow: 0,
    netCashFlow: 0,
    inventoryCostValuation: 0,
    inventoryRetailValuation: 0,
    lowStockCount: 0,
    expensesByCategory: {},
    monthlySeries: {}
  };

  for (const p of (store.Products || [])) {
    const totalCost = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
    const qty = Number(p.StockQty) || 0;
    if (qty > 0) {
      s.inventoryCostValuation += qty * totalCost;
      const effSell = (Number(p.ListPrice) || 0) * (1 - clamp(Number(p.DefaultDiscountPercent) || 0, 0, 100) / 100);
      s.inventoryRetailValuation += qty * effSell;
    }
    if (qty <= (Number(p.ReorderLevel) || 0)) s.lowStockCount++;
  }

  for (const e of (store.Ledger || [])) {
    const dateStr = parseDotNetDate(e.Date);
    if (range.start && dateStr < range.start) continue;
    if (range.end && dateStr > range.end) continue;

    const mk = dateStr.slice(0, 7);
    if (!s.monthlySeries[mk]) s.monthlySeries[mk] = [0, 0, 0];

    const type = Number(e.EntryType) || 0;
    const supply = e.GstSupplyType || 'intra';
    const taxAmt = Number(e.TaxAmount) || 0;
    const paid = e.PaidAmount != null ? Number(e.PaidAmount) : (Number(e.TotalAmount) || 0);
    const bal = Math.max(0, round2((Number(e.TotalAmount) || 0) - paid));

    const lines = (Array.isArray(e.Items) && e.Items.length > 0)
      ? e.Items
      : [{ HsnSac: e.HsnSac || '', Description: e.Description, Quantity: e.Quantity, NetAmountExclTax: e.NetAmountExclTax, TaxRatePercent: e.TaxRatePercent, TaxAmount: taxAmt, TotalAmount: e.TotalAmount }];

    if (type === 4) continue; // Quotes do not impact P&L, GST, or cash flow

    if (type === 0) {
      s.saleCount++;
      s.grossSalesAtList += Number(e.GrossAmount) || 0;
      s.totalDiscountsGiven += Number(e.DiscountAmount) || 0;
      s.netSalesRevenue += Number(e.NetAmountExclTax) || 0;
      s.totalCogs += Number(e.CogsAmount) || 0;
      s.totalPaymentFees += Number(e.FeeAmount) || 0;
      s.outputTaxCollected += taxAmt;
      s.totalReceivables += bal;
      if (supply === 'inter') s.outputIgst += taxAmt;
      else { s.outputCgst += taxAmt / 2; s.outputSgst += taxAmt / 2; }

      for (const ln of lines) {
        const slabKey = `${Number(ln.TaxRatePercent) || 0}%`;
        if (!s.gstBySlab[slabKey]) s.gstBySlab[slabKey] = { taxableSales: 0, outputGst: 0, inputItc: 0 };
        s.gstBySlab[slabKey].taxableSales = round2(s.gstBySlab[slabKey].taxableSales + (Number(ln.NetAmountExclTax) || 0));
        s.gstBySlab[slabKey].outputGst = round2(s.gstBySlab[slabKey].outputGst + (Number(ln.TaxAmount) || 0));

        const hsn = (ln.HsnSac || 'UNSPECIFIED').trim() || 'UNSPECIFIED';
        if (!s.gstr1.hsnSummary[hsn]) s.gstr1.hsnSummary[hsn] = { hsn, qty: 0, taxableValue: 0, taxAmount: 0, totalValue: 0 };
        s.gstr1.hsnSummary[hsn].qty += Number(ln.Quantity) || 0;
        s.gstr1.hsnSummary[hsn].taxableValue = round2(s.gstr1.hsnSummary[hsn].taxableValue + (Number(ln.NetAmountExclTax) || 0));
        s.gstr1.hsnSummary[hsn].taxAmount = round2(s.gstr1.hsnSummary[hsn].taxAmount + (Number(ln.TaxAmount) || 0));
        s.gstr1.hsnSummary[hsn].totalValue = round2(s.gstr1.hsnSummary[hsn].totalValue + (Number(ln.TotalAmount) || 0));
      }

      const buyerGstin = (e.CustomerGstin || '').trim().toUpperCase();
      const gRow = {
        invoiceNo: e.ReferenceNo, date: dateStr, party: e.PartyName, gstin: buyerGstin,
        supplyType: supply, taxableValue: Number(e.NetAmountExclTax) || 0, taxAmount: taxAmt, invoiceValue: Number(e.TotalAmount) || 0
      };
      if (buyerGstin.length >= 15) s.gstr1.b2b.push(gRow);
      else if (supply === 'inter' && gRow.invoiceValue > 250000) s.gstr1.b2cl.push(gRow);
      else s.gstr1.b2cs.push(gRow);

      s.totalCashInflow += paid - (Number(e.FeeAmount) || 0);
      s.monthlySeries[mk][0] += Number(e.NetAmountExclTax) || 0;
      s.monthlySeries[mk][1] += (Number(e.CogsAmount) || 0) + (Number(e.FeeAmount) || 0);
      s.monthlySeries[mk][2] += Number(e.ProfitAmount) || 0;
    } else if (type === 5) { // Credit Note (Sales Return)
      s.netSalesRevenue -= Number(e.NetAmountExclTax) || 0;
      s.totalCogs -= Number(e.CogsAmount) || 0;
      s.outputTaxCollected -= taxAmt;
      s.totalReceivables = Math.max(0, s.totalReceivables - bal);
      if (supply === 'inter') s.outputIgst -= taxAmt;
      else { s.outputCgst -= taxAmt / 2; s.outputSgst -= taxAmt / 2; }
      s.totalCashOutflow += paid;
      s.monthlySeries[mk][0] -= Number(e.NetAmountExclTax) || 0;
      s.monthlySeries[mk][1] -= Number(e.CogsAmount) || 0;
      s.monthlySeries[mk][2] += Number(e.ProfitAmount) || 0; // ProfitAmount is negative on CreditNote
    } else if (type === 6) { // Debit Note (Purchase Return)
      s.totalPurchases -= Number(e.NetAmountExclTax) || 0;
      s.inputTaxPaid -= taxAmt;
      s.totalPayables = Math.max(0, s.totalPayables - bal);
      if (supply === 'inter') s.inputIgst -= taxAmt;
      else { s.inputCgst -= taxAmt / 2; s.inputSgst -= taxAmt / 2; }
      s.totalCashInflow += paid;
    } else if (type === 3) {
      s.otherIncome += Number(e.NetAmountExclTax) || 0;
      s.totalPaymentFees += Number(e.FeeAmount) || 0;
      s.outputTaxCollected += taxAmt;
      s.totalReceivables += bal;
      if (supply === 'inter') s.outputIgst += taxAmt;
      else { s.outputCgst += taxAmt / 2; s.outputSgst += taxAmt / 2; }
      s.totalCashInflow += paid - (Number(e.FeeAmount) || 0);
      s.monthlySeries[mk][0] += Number(e.NetAmountExclTax) || 0;
      s.monthlySeries[mk][1] += Number(e.FeeAmount) || 0;
      s.monthlySeries[mk][2] += Number(e.ProfitAmount) || 0;
    } else if (type === 1 || type === 2) {
      if (type === 1) {
        s.purchaseCount++;
        s.totalPurchases += Number(e.NetAmountExclTax) || 0;
      } else {
        s.expenseCount++;
        const expCost = (Number(e.NetAmountExclTax) || 0) + (Number(e.FeeAmount) || 0);
        s.totalOperatingExpenses += expCost;
        const cat = String(e.Category || 'General').trim() || 'General';
        s.expensesByCategory[cat] = round2((s.expensesByCategory[cat] || 0) + expCost);
        s.monthlySeries[mk][1] += expCost;
        s.monthlySeries[mk][2] -= expCost;
      }

      if (e.IsRcm) {
        s.rcmTaxPayable += taxAmt;
      }
      s.inputTaxPaid += taxAmt;
      s.totalPayables += bal;
      if (supply === 'inter') s.inputIgst += taxAmt;
      else { s.inputCgst += taxAmt / 2; s.inputSgst += taxAmt / 2; }

      for (const ln of lines) {
        const slabKey = `${Number(ln.TaxRatePercent) || 0}%`;
        if (!s.gstBySlab[slabKey]) s.gstBySlab[slabKey] = { taxableSales: 0, outputGst: 0, inputItc: 0 };
        s.gstBySlab[slabKey].inputItc = round2(s.gstBySlab[slabKey].inputItc + (Number(ln.TaxAmount) || 0));
      }

      // MSME Sec 43B(h) compliance check
      if (e.IsMsmeVendor && bal > 0) {
        const maxDays = Number(e.MsmeMaxDays) || 45;
        const ageDays = daysBetween(dateStr, todayIso);
        const daysLeft = maxDays - ageDays;
        s.msmeAlerts.push({
          id: e.Id,
          ref: e.ReferenceNo,
          vendor: e.PartyName,
          date: dateStr,
          balanceDue: bal,
          maxDays,
          ageDays,
          daysLeft,
          isOverdue: daysLeft < 0
        });
      }

      s.totalCashOutflow += paid + (Number(e.FeeAmount) || 0);
    }
  }

  s.totalRevenue = round2(s.netSalesRevenue + s.otherIncome);
  s.grossProfit = round2(s.netSalesRevenue - s.totalCogs);
  s.grossMarginPercent = s.netSalesRevenue > 0 ? round2((s.grossProfit / s.netSalesRevenue) * 100) : 0;
  s.netOperatingProfit = round2(s.grossProfit + s.otherIncome - s.totalPaymentFees - s.totalOperatingExpenses);
  s.netProfitMarginPercent = s.totalRevenue > 0 ? round2((s.netOperatingProfit / s.totalRevenue) * 100) : 0;
  s.netTaxLiability = round2(s.outputTaxCollected + s.rcmTaxPayable - s.inputTaxPaid);
  s.netCashFlow = round2(s.totalCashInflow - s.totalCashOutflow);

  for (const key of [
    'grossSalesAtList', 'totalDiscountsGiven', 'netSalesRevenue', 'otherIncome',
    'totalCogs', 'totalPaymentFees', 'totalOperatingExpenses', 'outputTaxCollected',
    'inputTaxPaid', 'rcmTaxPayable', 'outputCgst', 'outputSgst', 'outputIgst', 'inputCgst', 'inputSgst', 'inputIgst',
    'totalReceivables', 'totalPayables', 'totalPurchases', 'totalCashInflow', 'totalCashOutflow',
    'inventoryCostValuation', 'inventoryRetailValuation'
  ]) {
    s[key] = round2(s[key]);
  }
  return s;
}

function computeSlabTax(income, slabs) {
  let tax = 0;
  let prev = 0;
  for (const [limit, rate] of slabs) {
    if (income <= prev) break;
    const taxableSlice = Math.min(income, limit) - prev;
    tax += taxableSlice * rate;
    prev = limit;
  }
  return tax;
}

function calculateIndianCompanyTax(input) {
  const entityType = input.entityType || 'sec115baa';
  const annualTurnover = Math.max(0, Number(input.annualTurnover) || 0);
  const digitalPct = clamp(Number(input.digitalReceiptsPercent != null ? input.digitalReceiptsPercent : 85), 0, 100);
  const bookProfit = Number(input.bookProfit) || 0;

  const depBlockAmount = Math.max(0, Number(input.depreciationShield) || 0);
  const sec80JJAA = Math.max(0, Number(input.sec80JJAA) || 0);
  const isStartup80IAC = Boolean(input.isStartup80IAC);
  const sec80C = Math.min(150000, Math.max(0, Number(input.sec80C) || 0));
  const sec80D = Math.min(100000, Math.max(0, Number(input.sec80D) || 0));
  const sec80CCD1B = Math.min(50000, Math.max(0, Number(input.sec80CCD1B) || 0));
  const sec24B = Math.min(200000, Math.max(0, Number(input.sec24B) || 0));
  const usePresumptive = Boolean(input.usePresumptive);
  const presumptiveScheme = input.presumptiveScheme || '44ad';

  let presumptiveEligible = false;
  let presumptiveProfit = bookProfit;
  let presumptiveNote = '';

  if (entityType === 'prop_new_115bac' || entityType === 'prop_old' || entityType === 'llp_firm') {
    if (presumptiveScheme === '44ad') {
      const limit = digitalPct >= 95 ? 30000000 : 20000000;
      presumptiveEligible = (entityType !== 'llp_firm') && annualTurnover <= limit;
      const digRev = annualTurnover * (digitalPct / 100);
      const cashRev = annualTurnover - digRev;
      presumptiveProfit = round2(digRev * 0.06 + cashRev * 0.08);
      presumptiveNote = presumptiveEligible
        ? `Sec 44AD: 6% on digital (${digitalPct}%) + 8% on cash receipts (Limit ${limit >= 30000000 ? '₹3 Cr' : '₹2 Cr'})`
        : (entityType === 'llp_firm' ? 'Sec 44AD is available for Resident Individuals, HUFs & Partnership Firms (not LLPs).' : 'Turnover exceeds Sec 44AD limit.');
    } else {
      const limit = digitalPct >= 95 ? 7500000 : 5000000;
      presumptiveEligible = (entityType !== 'llp_firm') && annualTurnover <= limit;
      presumptiveProfit = round2(annualTurnover * 0.50);
      presumptiveNote = presumptiveEligible
        ? `Sec 44ADA: 50% of gross professional receipts (Limit ${limit >= 7500000 ? '₹75L' : '₹50L'})`
        : 'Not eligible under Sec 44ADA for selected entity or turnover.';
    }
  } else {
    presumptiveNote = 'Presumptive Sec 44AD/44ADA applies to Proprietorships & Partnership Firms (not Companies).';
  }

  const baseIncome = (usePresumptive && presumptiveEligible) ? presumptiveProfit : Math.max(0, bookProfit - depBlockAmount);
  let deductionsApplied = 0;

  if (entityType === 'prop_old') deductionsApplied = sec80C + sec80D + sec80CCD1B + sec24B;
  if (entityType === 'sec115baa' || entityType === 'sec115bab' || entityType === 'domestic_25' || entityType === 'domestic_30' || entityType === 'llp_firm') {
    deductionsApplied += sec80JJAA;
  }
  if (isStartup80IAC && (entityType === 'domestic_25' || entityType === 'domestic_30' || entityType === 'llp_firm')) {
    deductionsApplied = baseIncome;
  }

  const taxableIncome = Math.max(0, round2(baseIncome - deductionsApplied));
  let baseTax = 0, surcharge = 0, rebate87A = 0, regimeTitle = '';
  const notes = [];

  if (entityType === 'sec115baa') {
    regimeTitle = 'Domestic Company — Sec 115BAA (22% + 10% Surcharge + 4% Cess)';
    baseTax = taxableIncome * 0.22;
    surcharge = baseTax * 0.10;
    notes.push('Exempt from Minimum Alternate Tax (MAT u/s 115JB).');
    notes.push('Sec 80JJAA employment deduction allowed.');
  } else if (entityType === 'sec115bab') {
    regimeTitle = 'New Manufacturing Company — Sec 115BAB (15% + 10% Surcharge + 4% Cess)';
    baseTax = taxableIncome * 0.15;
    surcharge = baseTax * 0.10;
    notes.push('Lowest corporate rate (17.16% effective), exempt from MAT.');
  } else if (entityType === 'domestic_25') {
    regimeTitle = 'Domestic Company (Turnover <= ₹400 Cr) — 25% Base Rate';
    baseTax = taxableIncome * 0.25;
    const surRate = taxableIncome > 100000000 ? 0.12 : (taxableIncome > 10000000 ? 0.07 : 0);
    surcharge = baseTax * surRate;
    notes.push('Eligible for Sec 80IAC Startup holiday & Sec 80JJAA.');
  } else if (entityType === 'domestic_30') {
    regimeTitle = 'Domestic Company (Standard) — 30% Base Rate';
    baseTax = taxableIncome * 0.30;
    const surRate = taxableIncome > 100000000 ? 0.12 : (taxableIncome > 10000000 ? 0.07 : 0);
    surcharge = baseTax * surRate;
  } else if (entityType === 'llp_firm') {
    regimeTitle = 'Partnership Firm / LLP — Flat 30% + Surcharge > ₹1 Cr';
    baseTax = taxableIncome * 0.30;
    surcharge = taxableIncome > 10000000 ? baseTax * 0.12 : 0;
    notes.push('Partner remuneration & interest on capital (up to 12%) deductible u/s 40(b).');
  } else if (entityType === 'prop_new_115bac') {
    regimeTitle = 'Proprietor / Individual — New Tax Regime (Sec 115BAC FY 2025-26)';
    baseTax = computeSlabTax(taxableIncome, [
      [400000, 0], [800000, 0.05], [1200000, 0.10], [1600000, 0.15], [2000000, 0.20], [2400000, 0.25], [Infinity, 0.30]
    ]);
    if (taxableIncome <= 1200000) {
      rebate87A = Math.min(baseTax, 60000);
      notes.push('Sec 87A Rebate applied: Zero tax up to ₹12,00,000 taxable income!');
    }
    const afterRebate = Math.max(0, baseTax - rebate87A);
    const surRate = taxableIncome > 20000000 ? 0.25 : (taxableIncome > 10000000 ? 0.15 : (taxableIncome > 5000000 ? 0.10 : 0));
    surcharge = afterRebate * surRate;
  } else {
    regimeTitle = 'Proprietor / Individual — Old Tax Regime (with 80C / 80D / 24b)';
    baseTax = computeSlabTax(taxableIncome, [
      [250000, 0], [500000, 0.05], [1000000, 0.20], [Infinity, 0.30]
    ]);
    if (taxableIncome <= 500000) {
      rebate87A = Math.min(baseTax, 12500);
      notes.push('Sec 87A Rebate applied (up to ₹5,00,000 taxable income).');
    }
    const afterRebate = Math.max(0, baseTax - rebate87A);
    const surRate = taxableIncome > 50000000 ? 0.37 : (taxableIncome > 20000000 ? 0.25 : (taxableIncome > 10000000 ? 0.15 : (taxableIncome > 5000000 ? 0.10 : 0)));
    surcharge = afterRebate * surRate;
  }

  const taxBeforeCess = Math.max(0, baseTax - rebate87A + surcharge);
  const cess = taxBeforeCess * 0.04;
  const totalTax = round2(taxBeforeCess + cess);
  const effectiveRate = baseIncome > 0 ? round2((totalTax / baseIncome) * 100) : 0;

  const grossTaxWithoutDeductions = (() => {
    const rawInc = Math.max(0, bookProfit);
    if (entityType === 'sec115baa') return rawInc * 0.25168;
    if (entityType === 'sec115bab') return rawInc * 0.1716;
    if (entityType === 'domestic_25') return rawInc * 0.26;
    if (entityType === 'domestic_30' || entityType === 'llp_firm') return rawInc * 0.312;
    return totalTax + round2(deductionsApplied * 0.208 + depBlockAmount * 0.208);
  })();

  const estimatedTaxSaved = Math.max(0, round2(grossTaxWithoutDeductions - totalTax));

  // Advance tax installments (applicable when tax >= ₹10,000)
  const advanceTaxSchedule = [
    { dueDate: '15 Jun', cumulativePct: 15, cumulativeAmount: round2(totalTax * 0.15) },
    { dueDate: '15 Sep', cumulativePct: 45, cumulativeAmount: round2(totalTax * 0.45) },
    { dueDate: '15 Dec', cumulativePct: 75, cumulativeAmount: round2(totalTax * 0.75) },
    { dueDate: '15 Mar', cumulativePct: 100, cumulativeAmount: round2(totalTax) }
  ];

  return {
    regimeTitle,
    annualTurnover: round2(annualTurnover),
    bookProfit: round2(bookProfit),
    baseIncome: round2(baseIncome),
    deductionsApplied: round2(deductionsApplied),
    taxableIncome,
    baseTax: round2(baseTax),
    rebate87A: round2(rebate87A),
    surcharge: round2(surcharge),
    cess: round2(cess),
    totalTax,
    effectiveRatePercent: effectiveRate,
    estimatedTaxSaved,
    presumptiveEligible,
    presumptiveProfit,
    presumptiveNote,
    notes,
    advanceTaxSchedule
  };
}

// Bank / UPI Statement CSV Reconciliation Helper
function parseCsvLine(line) {
  const out = [];
  let cur = '';
  let inQ = false;
  for (let i = 0; i < line.length; i++) {
    const ch = line[i];
    if (ch === '"') {
      if (inQ && line[i + 1] === '"') { cur += '"'; i++; }
      else inQ = !inQ;
    } else if (ch === ',' && !inQ) {
      out.push(cur.trim());
      cur = '';
    } else {
      cur += ch;
    }
  }
  out.push(cur.trim());
  return out;
}

function reconcileBankCsv(csvText, ledgerEntries) {
  const lines = String(csvText || '').split(/\r?\n/).filter((l) => l.trim().length > 0);
  if (lines.length < 2) return [];
  const header = parseCsvLine(lines[0]).map((h) => h.toLowerCase());
  const dateIdx = header.findIndex((h) => h.includes('date'));
  const descIdx = header.findIndex((h) => h.includes('desc') || h.includes('narration') || h.includes('remark') || h.includes('particular'));
  const amtIdx = header.findIndex((h) => h === 'amount' || h.includes('amt'));
  const crIdx = header.findIndex((h) => h.includes('credit') || h.includes('deposit'));
  const drIdx = header.findIndex((h) => h.includes('debit') || h.includes('withdraw'));

  const results = [];
  for (let i = 1; i < lines.length; i++) {
    const cols = parseCsvLine(lines[i]);
    const dateStr = dateIdx >= 0 ? (cols[dateIdx] || '') : '';
    const desc = descIdx >= 0 ? (cols[descIdx] || '') : cols.join(' ');
    let amount = 0;
    let direction = 'credit';

    if (amtIdx >= 0) {
      const raw = Number(String(cols[amtIdx] || '0').replace(/[^0-9.-]/g, '')) || 0;
      direction = raw >= 0 ? 'credit' : 'debit';
      amount = Math.abs(raw);
    } else {
      const cr = crIdx >= 0 ? (Number(String(cols[crIdx] || '0').replace(/[^0-9.-]/g, '')) || 0) : 0;
      const dr = drIdx >= 0 ? (Number(String(cols[drIdx] || '0').replace(/[^0-9.-]/g, '')) || 0) : 0;
      if (cr > 0) { amount = cr; direction = 'credit'; }
      else { amount = Math.abs(dr); direction = 'debit'; }
    }
    if (amount <= 0) continue;

    // Find best matching ledger entry by TotalAmount (within ₹2) and direction
    const match = (ledgerEntries || []).find((e) => {
      const isCreditType = (Number(e.EntryType) === 0 || Number(e.EntryType) === 3);
      if ((direction === 'credit') !== isCreditType) return false;
      return Math.abs((Number(e.TotalAmount) || 0) - amount) <= 2.0;
    });

    results.push({
      rowNo: i,
      date: dateStr,
      description: desc,
      direction,
      amount: round2(amount),
      matched: Boolean(match),
      matchedId: match ? match.Id : null,
      matchedStatus: match ? (match.PaymentStatus || 'Paid') : null,
      matchedBalance: match ? (Number(match.BalanceDue) || 0) : 0,
      matchedRef: match ? `${match.ReferenceNo} (${match.PartyName})` : 'Unmatched'
    });
  }
  return results;
}

// Phase 2: Indian GSTIN Validation & Party Auto-Supply Detection
const INDIAN_GST_STATES = {
  '01': 'Jammu & Kashmir', '02': 'Himachal Pradesh', '03': 'Punjab', '04': 'Chandigarh',
  '05': 'Uttarakhand', '06': 'Haryana', '07': 'Delhi', '08': 'Rajasthan', '09': 'Uttar Pradesh',
  '10': 'Bihar', '11': 'Sikkim', '12': 'Arunachal Pradesh', '13': 'Nagaland', '14': 'Manipur',
  '15': 'Mizoram', '16': 'Tripura', '17': 'Meghalaya', '18': 'Assam', '19': 'West Bengal',
  '20': 'Jharkhand', '21': 'Odisha', '22': 'Chhattisgarh', '23': 'Madhya Pradesh', '24': 'Gujarat',
  '26': 'Dadra & Nagar Haveli', '27': 'Maharashtra', '29': 'Karnataka', '30': 'Goa',
  '32': 'Kerala', '33': 'Tamil Nadu', '34': 'Puducherry', '36': 'Telangana', '37': 'Andhra Pradesh'
};

function extractStateCode(val) {
  const s = String(val || '').trim().toUpperCase();
  const mGstin = /^(\d{2})[A-Z]{5}\d{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/.exec(s);
  if (mGstin) return mGstin[1];
  const mCode = /(\d{2})/.exec(s);
  return mCode ? mCode[1] : '';
}

function validateGstin(gstin) {
  const s = String(gstin || '').trim().toUpperCase();
  if (!s) return { valid: true, stateCode: '', stateName: '', empty: true };
  const ok = /^\d{2}[A-Z]{5}\d{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/.test(s);
  const code = s.slice(0, 2);
  return {
    valid: ok && Boolean(INDIAN_GST_STATES[code]),
    stateCode: code,
    stateName: INDIAN_GST_STATES[code] || 'Unknown',
    empty: false
  };
}

function detectGstSupplyType(companyStateOrGstin, partyStateOrGstin) {
  const cCode = extractStateCode(companyStateOrGstin);
  const pCode = extractStateCode(partyStateOrGstin);
  if (!cCode || !pCode) return 'intra';
  return cCode === pCode ? 'intra' : 'inter';
}

function summarizeParties(store) {
  const todayIso = new Date().toISOString().slice(0, 10);
  const map = new Map();
  const getOrCreate = (name, gstin) => {
    const key = String(name || 'Walk-in').trim().toLowerCase();
    if (!map.has(key)) {
      map.set(key, {
        Name: String(name || 'Walk-in').trim(),
        Gstin: gstin || '',
        TotalSales: 0,
        TotalPurchases: 0,
        ReceivableBalance: 0,
        PayableBalance: 0,
        Aging0to30: 0,
        Aging31to60: 0,
        Aging60Plus: 0,
        TxCount: 0
      });
    }
    const rec = map.get(key);
    if (!rec.Gstin && gstin) rec.Gstin = gstin;
    return rec;
  };

  for (const p of (store.Parties || [])) {
    const rec = getOrCreate(p.Name, p.Gstin);
    rec.Id = p.Id;
    rec.PartyType = p.PartyType;
    rec.StateCode = p.StateCode || extractStateCode(p.Gstin || p.StateName);
    rec.IsMsme = Boolean(p.IsMsme);
    rec.Phone = p.Phone || '';
  }

  for (const e of (store.Ledger || [])) {
    const type = Number(e.EntryType) || 0;
    if (type === 4) continue; // Ignore quotes
    const rec = getOrCreate(e.PartyName, e.CustomerGstin);
    rec.TxCount++;
    const bal = Math.max(0, Number(e.BalanceDue) || 0);
    const age = daysBetween(parseDotNetDate(e.Date), todayIso);
    if (type === 0 || type === 3) {
      rec.TotalSales = round2(rec.TotalSales + (Number(e.TotalAmount) || 0));
      rec.ReceivableBalance = round2(rec.ReceivableBalance + bal);
    } else if (type === 5) {
      rec.TotalSales = round2(rec.TotalSales - (Number(e.TotalAmount) || 0));
    } else if (type === 1 || type === 2) {
      rec.TotalPurchases = round2(rec.TotalPurchases + (Number(e.TotalAmount) || 0));
      rec.PayableBalance = round2(rec.PayableBalance + bal);
    }
    if (bal > 0) {
      if (age <= 30) rec.Aging0to30 = round2(rec.Aging0to30 + bal);
      else if (age <= 60) rec.Aging31to60 = round2(rec.Aging31to60 + bal);
      else rec.Aging60Plus = round2(rec.Aging60Plus + bal);
    }
  }
  return Array.from(map.values());
}

// Phase 4: 30/60/90-Day Cash-Flow Forecast & SKU Profitability Quadrant
function calculateForecast(store) {
  const s = summarize(store, 'all');
  const startingCash = s.netCashFlow;
  const recurringMonthly = (store.RecurringExpenses || []).reduce((acc, r) => acc + (Number(r.Amount) || 0), 0);
  const fixedMonthly = Math.max(recurringMonthly, Number(store.Settings && store.Settings.MonthlyFixedOverhead) || 0);
  const gstOutflow = Math.max(0, s.netTaxLiability);

  const avgMonthlySalesInflow = s.saleCount > 0 ? round2(s.netSalesRevenue / Math.max(1, Object.keys(s.monthlySeries).length)) : 0;
  const avgMonthlyCogs = s.saleCount > 0 ? round2(s.totalCogs / Math.max(1, Object.keys(s.monthlySeries).length)) : 0;

  return [30, 60, 90].map((days) => {
    const months = days / 30;
    const recCollect = days === 30 ? s.totalReceivables * 0.7 : s.totalReceivables;
    const paySettle = days === 30 ? s.totalPayables * 0.8 : s.totalPayables;
    const projectedSales = avgMonthlySalesInflow * months;
    const projectedOutflows = (avgMonthlyCogs + fixedMonthly) * months + gstOutflow;
    const projectedCash = round2(startingCash + recCollect + projectedSales - paySettle - projectedOutflows);
    return {
      horizonDays: days,
      startingCash: round2(startingCash),
      expectedReceivables: round2(recCollect),
      expectedPayables: round2(paySettle),
      gstDueOutflow: round2(gstOutflow),
      operatingOutflow: round2(projectedOutflows - gstOutflow),
      projectedClosingCash: projectedCash
    };
  });
}

function calculateProductInsights(store) {
  const salesBySku = {};
  for (const e of (store.Ledger || [])) {
    if (Number(e.EntryType) !== 0) continue;
    const lines = (Array.isArray(e.Items) && e.Items.length > 0) ? e.Items : [e];
    for (const ln of lines) {
      const sku = (ln.ProductSku || '').trim();
      if (!sku) continue;
      if (!salesBySku[sku]) salesBySku[sku] = { unitsSold: 0, revenue: 0 };
      salesBySku[sku].unitsSold += Number(ln.Quantity) || 0;
      salesBySku[sku].revenue += Number(ln.NetAmountExclTax) || 0;
    }
  }

  return (store.Products || []).map((p) => {
    const cost = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
    const netSell = (Number(p.ListPrice) || 0) * (1 - clamp(Number(p.DefaultDiscountPercent) || 0, 0, 100) / 100);
    const marginPct = netSell > 0 ? round2(((netSell - cost) / netSell) * 100) : 0;
    const stats = salesBySku[p.Sku] || { unitsSold: 0, revenue: 0 };
    let quadrant = 'Slow Mover';
    if (marginPct >= 35 && stats.unitsSold >= 20) quadrant = 'Star (High Margin + Vol)';
    else if (stats.unitsSold >= 20) quadrant = 'Traffic Driver';
    else if (marginPct >= 35) quadrant = 'High-Margin Niche';
    else if (marginPct < 15) quadrant = 'Margin Leak';

    const reorderQty = (Number(p.StockQty) || 0) <= (Number(p.ReorderLevel) || 0)
      ? Math.max(10, (Number(p.ReorderLevel) || 10) * 2 - (Number(p.StockQty) || 0))
      : 0;

    return {
      Id: p.Id,
      Sku: p.Sku,
      Name: p.Name,
      StockQty: p.StockQty,
      ReorderLevel: p.ReorderLevel,
      RecommendedReorderQty: reorderQty,
      UnitsSold: stats.unitsSold,
      Revenue: round2(stats.revenue),
      GrossMarginPct: marginPct,
      Quadrant: quadrant
    };
  });
}

function amountToIndianWords(num) {
  const n = Math.floor(Math.abs(Number(num) || 0));
  if (n === 0) return 'Zero Rupees Only';
  const ones = ['', 'One', 'Two', 'Three', 'Four', 'Five', 'Six', 'Seven', 'Eight', 'Nine', 'Ten',
    'Eleven', 'Twelve', 'Thirteen', 'Fourteen', 'Fifteen', 'Sixteen', 'Seventeen', 'Eighteen', 'Nineteen'];
  const tens = ['', '', 'Twenty', 'Thirty', 'Forty', 'Fifty', 'Sixty', 'Seventy', 'Eighty', 'Ninety'];
  const twoDigits = (x) => x < 20 ? ones[x] : `${tens[Math.floor(x / 10)]}${x % 10 ? ' ' + ones[x % 10] : ''}`;
  const parts = [];
  const crore = Math.floor(n / 10000000);
  const lakh = Math.floor((n % 10000000) / 100000);
  const thousand = Math.floor((n % 100000) / 1000);
  const hundred = Math.floor((n % 1000) / 100);
  const rest = n % 100;
  if (crore) parts.push(`${twoDigits(crore)} Crore`);
  if (lakh) parts.push(`${twoDigits(lakh)} Lakh`);
  if (thousand) parts.push(`${twoDigits(thousand)} Thousand`);
  if (hundred) parts.push(`${ones[hundred]} Hundred`);
  if (rest) parts.push(twoDigits(rest));
  return `${parts.join(' ')} Rupees Only`;
}

function splitTax(amount, ratePct, isInclusive) {
  const amt = Math.max(0, Number(amount) || 0);
  const rate = Math.max(0, Number(ratePct) || 0) / 100;
  if (isInclusive) {
    const gross = round2(amt);
    const net = round2((1 + rate) > 0 ? amt / (1 + rate) : amt);
    return { netAmount: net, taxAmount: round2(gross - net), grossAmount: gross };
  }
  const net = round2(amt);
  const tax = round2(amt * rate);
  return { netAmount: net, taxAmount: tax, grossAmount: round2(net + tax) };
}

function calculateLoan(principal, annualRatePct, months) {
  const P = Math.max(0, Number(principal) || 0);
  const annual = Math.max(0, Number(annualRatePct) || 0);
  const n = Math.max(1, Math.min(360, Math.round(Number(months) || 12)));
  if (P <= 0) return { principal: 0, annualRatePercent: annual, months: n, monthlyEmi: 0, totalPayment: 0, totalInterest: 0, schedule: [] };

  const r = annual / 100 / 12;
  const emi = r <= 0 ? round2(P / n) : round2((P * r * Math.pow(1 + r, n)) / (Math.pow(1 + r, n) - 1));

  let bal = P;
  let totalInt = 0;
  let totalPay = 0;
  const schedule = [];

  for (let m = 1; m <= n; m++) {
    const interest = round2(bal * r);
    let prinPaid;
    let actualEmi = emi;
    if (m === n) {
      prinPaid = round2(bal);
      actualEmi = round2(prinPaid + interest);
    } else {
      prinPaid = round2(emi - interest);
      if (prinPaid > bal) {
        prinPaid = round2(bal);
        actualEmi = round2(prinPaid + interest);
      }
    }
    bal = Math.max(0, round2(bal - prinPaid));
    totalInt += interest;
    totalPay += actualEmi;
    schedule.push({ month: m, emi: actualEmi, principalPaid: prinPaid, interestPaid: interest, remainingBalance: bal });
  }
  return { principal: P, annualRatePercent: annual, months: n, monthlyEmi: emi, totalPayment: round2(totalPay), totalInterest: round2(totalInt), schedule };
}

function calculateDepreciation(assetCost, salvageValue, usefulLifeYears, method) {
  const cost = Math.max(0, Number(assetCost) || 0);
  const salvage = clamp(Number(salvageValue) || 0, 0, cost);
  const years = Math.max(1, Math.min(50, Math.round(Number(usefulLifeYears) || 5)));
  const rows = [];
  let book = cost;
  let accum = 0;

  if (method === 'straight_line' || Number(method) === 0) {
    const annual = (cost - salvage) / years;
    for (let y = 1; y <= years; y++) {
      const opening = round2(book);
      const dep = Math.max(0, y === years ? round2(book - salvage) : round2(annual));
      book = round2(book - dep);
      accum = round2(accum + dep);
      rows.push({ year: y, openingValue: opening, depreciationExpense: dep, accumulatedDepreciation: accum, closingBookValue: book });
    }
  } else {
    let rate = 1 / years;
    if (salvage > 0 && cost > 0) rate = 1 - Math.pow(salvage / cost, 1 / years);
    else rate = Math.min(0.6, 2 / years);
    for (let y = 1; y <= years; y++) {
      const opening = round2(book);
      let dep = y === years ? round2(book - salvage) : round2(opening * rate);
      if (book - dep < salvage) dep = round2(book - salvage);
      dep = Math.max(0, dep);
      book = round2(book - dep);
      accum = round2(accum + dep);
      rows.push({ year: y, openingValue: opening, depreciationExpense: dep, accumulatedDepreciation: accum, closingBookValue: book });
    }
  }
  return rows;
}

module.exports = {
  round2,
  clamp,
  parseDotNetDate,
  toDotNetDate,
  calculatePricing,
  calculateChannelMargins,
  calculateThreeTierPricing,
  calculateBreakEven,
  addFifoBatch,
  consumeFifoCost,
  computeLedgerEntry,
  summarize,
  calculateIndianCompanyTax,
  reconcileBankCsv,
  validateGstin,
  detectGstSupplyType,
  summarizeParties,
  calculateForecast,
  calculateProductInsights,
  INDIAN_GST_STATES,
  amountToIndianWords,
  splitTax,
  calculateLoan,
  calculateDepreciation
};
