'use strict';

const http = require('http');
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const engine = require('./engine');
const qr = require('./qr');

const PORT = Number(process.env.PORT || 3840);
const APP_ROOT = path.resolve(__dirname, '..');
function resolveWritableDataDir() {
  if (process.env.FINACCOUNT_DATA_DIR) return process.env.FINACCOUNT_DATA_DIR;
  try {
    const probe = path.join(APP_ROOT, `.write_test_${process.pid}_${Date.now()}`);
    fs.writeFileSync(probe, 'ok');
    fs.unlinkSync(probe);
    return APP_ROOT;
  } catch {
    const appData = process.env.APPDATA || require('os').homedir();
    const dir = path.join(appData, 'FinAccountPro');
    if (!fs.existsSync(dir)) fs.mkdirSync(dir, { recursive: true });
    return dir;
  }
}
const ROOT_DIR = resolveWritableDataDir();
const DATA_PATH = path.join(ROOT_DIR, 'finaccount_data.json');
const BACKUP_DIR = path.join(ROOT_DIR, 'backups');
const PUBLIC_DIR = path.resolve(__dirname, 'public');

function newId() {
  return crypto.randomBytes(16).toString('hex');
}

function ensureBackupDir() {
  if (!fs.existsSync(BACKUP_DIR)) {
    fs.mkdirSync(BACKUP_DIR, { recursive: true });
  }
}

function hashPasscode(passcode, saltHex) {
  return crypto.pbkdf2Sync(String(passcode), saltHex, 50000, 32, 'sha256').toString('hex');
}

function signToken(secret, expMs) {
  const payload = String(expMs);
  const sig = crypto.createHmac('sha256', secret).update(payload).digest('hex');
  return `${payload}.${sig}`;
}

function verifyToken(token, secret) {
  if (!token || !secret) return false;
  const parts = String(token).split('.');
  if (parts.length !== 2) return false;
  const expMs = Number(parts[0]);
  if (!expMs || Date.now() > expMs) return false;
  const expected = crypto.createHmac('sha256', secret).update(parts[0]).digest('hex');
  try {
    return crypto.timingSafeEqual(Buffer.from(parts[1], 'hex'), Buffer.from(expected, 'hex'));
  } catch {
    return false;
  }
}

function parseCookies(req) {
  const raw = req.headers.cookie || '';
  const map = {};
  raw.split(';').forEach((part) => {
    const idx = part.indexOf('=');
    if (idx > 0) {
      map[part.slice(0, idx).trim()] = decodeURIComponent(part.slice(idx + 1).trim());
    }
  });
  return map;
}

function createSampleData() {
  const today = new Date();
  const fmt = (dt) => `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
  const addDays = (dt, d) => new Date(dt.getFullYear(), dt.getMonth(), dt.getDate() + d);
  const addMonths = (dt, m) => new Date(dt.getFullYear(), dt.getMonth() + m, dt.getDate());

  const p1 = {
    Id: newId(), Sku: 'HSN-8471-M', HsnSac: '84716060', Name: 'Wireless Ergonomic Mouse', Category: 'IT Peripherals',
    UnitCost: 650, LandingCost: 45, TotalCostPrice: 695, ListPrice: 1499, DefaultDiscountPercent: 10,
    TaxRatePercent: 18, FeePercent: 2.0, StockQty: 140, ReorderLevel: 25, Notes: 'GST 18% Slab | HSN 84716060',
    StockBatches: [{ DateIso: fmt(addMonths(today, -2)), QtyRemaining: 140, UnitCost: 695 }]
  };
  const p2 = {
    Id: newId(), Sku: 'HSN-8471-K', HsnSac: '84716040', Name: 'Mechanical Keyboard Pro', Category: 'IT Peripherals',
    UnitCost: 1850, LandingCost: 110, TotalCostPrice: 1960, ListPrice: 4499, DefaultDiscountPercent: 15,
    TaxRatePercent: 18, FeePercent: 2.0, StockQty: 65, ReorderLevel: 15, Notes: 'GST 18% Slab | HSN 84716040',
    StockBatches: [{ DateIso: fmt(addMonths(today, -2)), QtyRemaining: 65, UnitCost: 1960 }]
  };
  const p3 = {
    Id: newId(), Sku: 'HSN-4202-B', HsnSac: '42021290', Name: 'Laptop Executive Backpack', Category: 'Accessories',
    UnitCost: 780, LandingCost: 60, TotalCostPrice: 840, ListPrice: 1999, DefaultDiscountPercent: 5,
    TaxRatePercent: 12, FeePercent: 2.0, StockQty: 18, ReorderLevel: 20, Notes: 'GST 12% Slab | Low Stock',
    StockBatches: [{ DateIso: fmt(addMonths(today, -1)), QtyRemaining: 18, UnitCost: 840 }]
  };
  const p4 = {
    Id: newId(), Sku: 'HSN-4901-L', HsnSac: '49011010', Name: 'GST Accounting Ledger Pack', Category: 'Stationery',
    UnitCost: 190, LandingCost: 15, TotalCostPrice: 205, ListPrice: 499, DefaultDiscountPercent: 0,
    TaxRatePercent: 5, FeePercent: 1.5, StockQty: 210, ReorderLevel: 30, Notes: 'GST 5% Slab | High Margin',
    StockBatches: [{ DateIso: fmt(addMonths(today, -1)), QtyRemaining: 210, UnitCost: 205 }]
  };

  const parties = [
    { Id: newId(), Name: 'Reliance Digital Store (MH)', PartyType: 'Customer', Phone: '+91 98201 11223', Email: 'ap@reliancedigital.in', Gstin: '27AAACR5055K1Z8', StateName: 'Maharashtra (27)', StateCode: '27', IsMsme: false, MsmeCategory: '', UdyamNo: '', CreditDays: 30, Address: 'BKC, Mumbai 400051' },
    { Id: newId(), Name: 'Infosys Procurement (KA)', PartyType: 'Customer', Phone: '+91 80411 22334', Email: 'vendors@infosys.com', Gstin: '29AAACI4798L1Z2', StateName: 'Karnataka (29)', StateCode: '29', IsMsme: false, MsmeCategory: '', UdyamNo: '', CreditDays: 30, Address: 'Electronic City, Bengaluru 560100' },
    { Id: newId(), Name: 'Zoho Corp Supply (TN)', PartyType: 'Customer', Phone: '+91 44674 47000', Email: 'billing@zohocorp.com', Gstin: '33AAACZ1234F1Z1', StateName: 'Tamil Nadu (33)', StateCode: '33', IsMsme: false, MsmeCategory: '', UdyamNo: '', CreditDays: 15, Address: 'Estancia IT Park, Chennai 603202' },
    { Id: newId(), Name: 'MicroPack Udyam (MSME)', PartyType: 'Vendor', Phone: '+91 98112 99887', Email: 'sales@micropack.in', Gstin: '27AABFM1122C1Z9', StateName: 'Maharashtra (27)', StateCode: '27', IsMsme: true, MsmeCategory: 'Micro', UdyamNo: 'UDYAM-MH-19-0012345', CreditDays: 45, Address: 'MIDC Andheri, Mumbai 400093' },
    { Id: newId(), Name: 'Noida Electronics Hub (UP)', PartyType: 'Vendor', Phone: '+91 99100 55667', Email: 'dispatch@noidahub.in', Gstin: '09AAACN8877D1Z4', StateName: 'Uttar Pradesh (09)', StateCode: '09', IsMsme: false, MsmeCategory: '', UdyamNo: '', CreditDays: 30, Address: 'Sector 63, Noida 201301' }
  ];

  const recurringExpenses = [
    { Id: newId(), Title: 'Office & Godown Rent', PartyName: 'BKC Commercial Towers', Category: 'Rent', Amount: 35000, TaxRatePercent: 18, GstSupplyType: 'intra', DayOfMonth: 5, LastPostedMonth: fmt(today).slice(0, 7) },
    { Id: newId(), Title: 'Broadband & Cloud ERP', PartyName: 'JioFiber & Zoho Books', Category: 'Software & Utilities', Amount: 8500, TaxRatePercent: 18, GstSupplyType: 'intra', DayOfMonth: 10, LastPostedMonth: fmt(today).slice(0, 7) }
  ];

  const mkSale = (dt, ref, party, gstin, p, qty, disc, feePct, supplyType, paidFrac, mode, entryType) => {
    const e = {
      Id: newId(), Date: engine.toDotNetDate(fmt(dt)), EntryType: entryType != null ? entryType : 0, ReferenceNo: ref, PartyName: party,
      CustomerGstin: gstin || '', Category: p.Category, Description: p.Name, ProductSku: p.Sku, HsnSac: p.HsnSac,
      GstSupplyType: supplyType || 'intra', Quantity: qty, UnitCostPrice: p.TotalCostPrice, UnitListPrice: p.ListPrice,
      DiscountPercent: disc, TaxRatePercent: p.TaxRatePercent, TaxInclusive: false, FeeAmount: 0, PaymentMode: mode || 'UPI'
    };
    engine.computeLedgerEntry(e);
    e.FeeAmount = e.EntryType === 0 ? engine.round2(e.TotalAmount * (feePct / 100)) : 0;
    if (paidFrac != null && paidFrac < 1) {
      e.PaidAmount = engine.round2(e.TotalAmount * paidFrac);
      e.PaymentStatus = paidFrac <= 0 ? 'Unpaid' : 'Partial';
    } else {
      e.PaidAmount = e.TotalAmount;
      e.PaymentStatus = 'Paid';
    }
    return engine.computeLedgerEntry(e);
  };
  const mkExp = (dt, ref, party, cat, desc, amt, tax, supplyType, extra) => engine.computeLedgerEntry(Object.assign({
    Id: newId(), Date: engine.toDotNetDate(fmt(dt)), EntryType: 2, ReferenceNo: ref, PartyName: party,
    Category: cat, Description: desc, ProductSku: '', HsnSac: '998314', GstSupplyType: supplyType || 'intra',
    Quantity: 1, UnitCostPrice: amt, UnitListPrice: 0, DiscountPercent: 0, TaxRatePercent: tax, TaxInclusive: false, FeeAmount: 0,
    PaymentMode: 'NEFT/RTGS'
  }, extra || {}));
  const mkPurch = (dt, ref, party, p, qty, unitCost, tax, supplyType, extra) => engine.computeLedgerEntry(Object.assign({
    Id: newId(), Date: engine.toDotNetDate(fmt(dt)), EntryType: 1, ReferenceNo: ref, PartyName: party,
    Category: 'Inventory Restock', Description: 'Restock: ' + p.Name, ProductSku: p.Sku, HsnSac: p.HsnSac, GstSupplyType: supplyType || 'inter',
    Quantity: qty, UnitCostPrice: unitCost, UnitListPrice: 0, DiscountPercent: 0, TaxRatePercent: tax, TaxInclusive: false, FeeAmount: 0,
    PaymentMode: 'NEFT/RTGS'
  }, extra || {}));

  const m1 = addMonths(today, -1);
  const m2 = addMonths(today, -2);

  return {
    Settings: {
      CompanyName: 'BharatTech Distributors Pvt. Ltd.',
      CurrencySymbol: '₹',
      DefaultTaxRate: 18,
      TaxName: 'GST (CGST+SGST / IGST)',
      MonthlyFixedOverhead: 65000,
      Gstin: '27AABCU9603R1ZM',
      StateName: 'Maharashtra (27)',
      EntityType: 'sec115baa',
      GstScheme: 'regular',
      UpiId: 'bharattech@icici',
      BankDetails: 'ICICI Bank • A/C 001205009811 • IFSC ICIC0000012',
      InvoiceTerms: '1. Goods once sold will be subject to GST Credit Note rules. 2. Subject to Mumbai jurisdiction.'
    },
    Auth: { Enabled: false, PinHash: '', PinSalt: '', SessionSecret: newId() },
    AuditLog: [{ Timestamp: new Date().toISOString(), Action: 'SAMPLE_INIT', Reference: 'SYSTEM', Details: 'Initialized v4 Indian GST, Parties & Forecasting dataset' }],
    Parties: parties,
    RecurringExpenses: recurringExpenses,
    Products: [p1, p2, p3, p4],
    Ledger: [
      mkSale(addDays(m2, -3), 'GST-1001', 'Reliance Digital Store (MH)', '27AAACR5055K1Z8', p1, 45, 10, 2.0, 'intra', 1, 'NEFT/RTGS'),
      mkSale(addDays(m2, -1), 'GST-1002', 'Infosys Procurement (KA)', '29AAACI4798L1Z2', p2, 20, 15, 2.0, 'inter', 1, 'NEFT/RTGS'),
      mkExp(m2, 'EXP-201', 'BKC Commercial Towers', 'Rent', 'Office & Godown Rent (18% GST ITC)', 35000, 18, 'intra'),
      mkSale(addDays(m1, -4), 'GST-1003', 'TechMahindra Retail (MH)', '27AAACT2727Q1ZW', p2, 28, 10, 2.0, 'intra', 1, 'UPI'),
      mkSale(addDays(m1, -2), 'GST-1004', 'Delhi Traders (DL)', '', p3, 35, 5, 2.0, 'inter', 0.5, 'UPI'),
      mkSale(m1, 'GST-1005', 'Kalyani Stationers (MH)', '', p4, 60, 0, 1.5, 'intra', 1, 'Cash'),
      mkExp(m1, 'EXP-202', 'BKC Commercial Towers', 'Rent', 'Office & Godown Rent (18% GST ITC)', 35000, 18, 'intra'),
      mkExp(addDays(m1, 1), 'EXP-203', 'GTA Roadlines (RCM 5%)', 'Freight & RCM', 'Goods Transport Agency (RCM)', 12000, 5, 'intra', { IsRcm: true }),
      mkPurch(addDays(today, -50), 'PO-790', 'MicroPack Udyam (MSME)', p3, 30, 840, 12, 'intra', { IsMsmeVendor: true, MsmeMaxDays: 45, PaymentStatus: 'Unpaid', PaidAmount: 0 }),
      mkPurch(addDays(today, -8), 'PO-801', 'Noida Electronics Hub (UP)', p1, 80, 695, 18, 'inter'),
      mkSale(addDays(today, -5), 'GST-1006', 'Zoho Corp Supply (TN)', '33AAACZ1234F1Z1', p1, 32, 10, 2.0, 'inter', 0, 'NEFT/RTGS'),
      mkSale(addDays(today, -2), 'GST-1007', 'Pune IT Mart (MH)', '', p2, 18, 15, 2.0, 'intra', 1, 'UPI'),
      mkSale(today, 'QT-3001', 'Infosys Procurement (KA)', '29AAACI4798L1Z2', p2, 15, 10, 0, 'inter', 0, 'NEFT/RTGS', 4),
      mkExp(addDays(today, -1), 'EXP-204', 'BKC Commercial Towers', 'Rent', 'Office & Godown Rent (18% GST ITC)', 35000, 18, 'intra'),
      mkExp(today, 'EXP-205', 'JioFiber & Zoho Books', 'Software & Utilities', 'Broadband & Cloud ERP (18% GST ITC)', 8500, 18, 'intra')
    ]
  };
}

function loadStore(dataPath) {
  const target = dataPath || DATA_PATH;
  try {
    if (fs.existsSync(target)) {
      const raw = fs.readFileSync(target, 'utf8');
      const data = JSON.parse(raw);
      if (!data.Settings) data.Settings = {};
      if (!data.Settings.CurrencySymbol) data.Settings.CurrencySymbol = '₹';
      if (!data.Settings.EntityType) data.Settings.EntityType = 'sec115baa';
      if (!data.Settings.GstScheme) data.Settings.GstScheme = 'regular';
      if (!data.Settings.StateName) data.Settings.StateName = 'Maharashtra (27)';
      if (!data.Auth) data.Auth = { Enabled: false, PinHash: '', PinSalt: '', SessionSecret: newId() };
      if (!data.Auth.SessionSecret) data.Auth.SessionSecret = newId();
      if (!Array.isArray(data.AuditLog)) data.AuditLog = [];
      if (!Array.isArray(data.Parties)) data.Parties = [];
      if (!Array.isArray(data.RecurringExpenses)) data.RecurringExpenses = [];
      if (!Array.isArray(data.Products)) data.Products = [];
      if (!Array.isArray(data.Ledger)) data.Ledger = [];
      return data;
    }
  } catch (err) {
    console.error('Error loading store:', err.message);
  }
  const sample = createSampleData();
  saveStore(sample, target);
  return sample;
}

function runDailyAutoBackup(store) {
  try {
    ensureBackupDir();
    const todayYmd = new Date().toISOString().slice(0, 10);
    const dailyFile = `auto_daily_${todayYmd}.json`;
    const dailyPath = path.join(BACKUP_DIR, dailyFile);
    if (!fs.existsSync(dailyPath)) {
      const payload = { backupVersion: '4.0-india', createdAt: new Date().toISOString(), appName: 'FinAccount Pro India', data: store };
      fs.writeFileSync(dailyPath, JSON.stringify(payload), 'utf8');
      // Retain only last 14 daily backups
      const dailies = fs.readdirSync(BACKUP_DIR).filter((f) => f.startsWith('auto_daily_') && f.endsWith('.json')).sort().reverse();
      for (let i = 14; i < dailies.length; i++) {
        try { fs.unlinkSync(path.join(BACKUP_DIR, dailies[i])); } catch {}
      }
    }
  } catch {}
}

function saveStore(store, dataPath) {
  const target = dataPath || DATA_PATH;
  if (Array.isArray(store.AuditLog) && store.AuditLog.length > 300) {
    store.AuditLog = store.AuditLog.slice(0, 300);
  }
  const tmpPath = `${target}.${process.pid}.tmp`;
  fs.writeFileSync(tmpPath, JSON.stringify(store), 'utf8');
  fs.renameSync(tmpPath, target);
  if (target === DATA_PATH) runDailyAutoBackup(store);
}

function addAudit(store, action, ref, details) {
  if (!Array.isArray(store.AuditLog)) store.AuditLog = [];
  store.AuditLog.unshift({
    Timestamp: new Date().toISOString(),
    Action: action,
    Reference: ref || '-',
    Details: details || ''
  });
}

function createBackupSnapshot(prefix, dataPath) {
  ensureBackupDir();
  const store = loadStore(dataPath);
  const stamp = new Date().toISOString().replace(/[:.]/g, '-').slice(0, 19);
  const name = `${prefix || 'backup'}_${stamp}.json`;
  const payload = {
    backupVersion: '4.0-india',
    createdAt: new Date().toISOString(),
    appName: 'FinAccount Pro India',
    data: store
  };
  fs.writeFileSync(path.join(BACKUP_DIR, name), JSON.stringify(payload, null, 2), 'utf8');
  return name;
}

function listBackups() {
  ensureBackupDir();
  return fs.readdirSync(BACKUP_DIR)
    .filter((f) => f.endsWith('.json'))
    .map((f) => {
      const st = fs.statSync(path.join(BACKUP_DIR, f));
      return { fileName: f, sizeBytes: st.size, modifiedAt: st.mtime.toISOString() };
    })
    .sort((a, b) => b.modifiedAt.localeCompare(a.modifiedAt));
}

function validateAndExtractBackup(parsed) {
  const candidate = (parsed && parsed.data && (parsed.data.Settings || parsed.data.Products || parsed.data.Ledger))
    ? parsed.data
    : parsed;
  if (!candidate || typeof candidate !== 'object' || !Array.isArray(candidate.Products) || !Array.isArray(candidate.Ledger)) {
    throw new Error('Invalid backup JSON format. Expected Settings, Products, and Ledger arrays.');
  }
  if (!candidate.Settings) candidate.Settings = { CompanyName: 'Restored Business', CurrencySymbol: '₹', DefaultTaxRate: 18, TaxName: 'GST', MonthlyFixedOverhead: 50000 };
  if (!candidate.Auth) candidate.Auth = { Enabled: false, PinHash: '', PinSalt: '', SessionSecret: newId() };
  if (!Array.isArray(candidate.AuditLog)) candidate.AuditLog = [];
  if (!Array.isArray(candidate.Parties)) candidate.Parties = [];
  if (!Array.isArray(candidate.RecurringExpenses)) candidate.RecurringExpenses = [];
  return candidate;
}

function encryptBackup(dataObj, passphrase) {
  const salt = crypto.randomBytes(16);
  const iv = crypto.randomBytes(12);
  const key = crypto.pbkdf2Sync(String(passphrase), salt, 100000, 32, 'sha256');
  const cipher = crypto.createCipheriv('aes-256-gcm', key, iv);
  const plaintext = Buffer.from(JSON.stringify({ backupVersion: '4.0-india-enc', createdAt: new Date().toISOString(), data: dataObj }), 'utf8');
  const encrypted = Buffer.concat([cipher.update(plaintext), cipher.final()]);
  const tag = cipher.getAuthTag();
  return {
    encrypted: true,
    algorithm: 'aes-256-gcm',
    salt: salt.toString('hex'),
    iv: iv.toString('hex'),
    tag: tag.toString('hex'),
    ciphertext: encrypted.toString('base64')
  };
}

function decryptBackup(encObj, passphrase) {
  if (!encObj || !encObj.encrypted || !encObj.ciphertext) throw new Error('Invalid encrypted backup envelope.');
  const salt = Buffer.from(encObj.salt, 'hex');
  const iv = Buffer.from(encObj.iv, 'hex');
  const tag = Buffer.from(encObj.tag, 'hex');
  const key = crypto.pbkdf2Sync(String(passphrase), salt, 100000, 32, 'sha256');
  const decipher = crypto.createDecipheriv('aes-256-gcm', key, iv);
  decipher.setAuthTag(tag);
  const decrypted = Buffer.concat([decipher.update(Buffer.from(encObj.ciphertext, 'base64')), decipher.final()]);
  return validateAndExtractBackup(JSON.parse(decrypted.toString('utf8')));
}

function readJsonBody(req) {
  return new Promise((resolve, reject) => {
    const chunks = [];
    req.on('data', (c) => chunks.push(c));
    req.on('end', () => {
      try {
        const text = Buffer.concat(chunks).toString('utf8');
        resolve(text ? JSON.parse(text) : {});
      } catch (e) {
        reject(e);
      }
    });
    req.on('error', reject);
  });
}

function sendJson(res, status, obj) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Cache-Control': 'no-store' });
  res.end(JSON.stringify(obj));
}

function escapeCsv(v) {
  const s = v == null ? '' : String(v);
  return /[",\r\n]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
}

function escHtml(v) {
  return String(v == null ? '' : v)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function formatStateForClient(store, period) {
  const ledgerView = store.Ledger.map((e) => Object.assign({}, e, { DateIso: engine.parseDotNetDate(e.Date) }));
  const summary = engine.summarize(store, period || 'all');
  const partySummaries = engine.summarizeParties(store);
  const forecast = engine.calculateForecast(store);
  const productInsights = engine.calculateProductInsights(store);
  return {
    settings: store.Settings,
    authEnabled: Boolean(store.Auth && store.Auth.Enabled),
    auditLog: (store.AuditLog || []).slice(0, 60),
    parties: store.Parties || [],
    partySummaries,
    recurringExpenses: store.RecurringExpenses || [],
    products: store.Products,
    productInsights,
    ledger: ledgerView,
    summary,
    forecast,
    backups: listBackups()
  };
}

function isRequestAuthenticated(req, store) {
  if (!store.Auth || !store.Auth.Enabled) return true;
  const cookies = parseCookies(req);
  return verifyToken(cookies.finacct_sess, store.Auth.SessionSecret);
}

const MIME = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon'
};

function createAppServer(customDataPath) {
  const activeDataPath = customDataPath || DATA_PATH;

  return http.createServer(async (req, res) => {
    try {
      const urlObj = new URL(req.url, `http://localhost:${PORT}`);
      const pathname = urlObj.pathname;

      if (pathname === '/api/auth/status' && req.method === 'GET') {
        const store = loadStore(activeDataPath);
        return sendJson(res, 200, {
          authEnabled: Boolean(store.Auth && store.Auth.Enabled),
          authenticated: isRequestAuthenticated(req, store)
        });
      }

      if (pathname === '/api/auth/login' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        if (!store.Auth || !store.Auth.Enabled) return sendJson(res, 200, { ok: true });
        const hashed = hashPasscode(body.passcode || '', store.Auth.PinSalt);
        if (hashed !== store.Auth.PinHash) {
          addAudit(store, 'AUTH_FAILED', 'LOGIN', 'Invalid PIN/passcode attempt');
          saveStore(store, activeDataPath);
          return sendJson(res, 401, { error: 'Invalid passcode' });
        }
        const token = signToken(store.Auth.SessionSecret, Date.now() + 86400000);
        addAudit(store, 'AUTH_LOGIN', 'SESSION', 'Unlocked web session');
        saveStore(store, activeDataPath);
        res.writeHead(200, {
          'Content-Type': 'application/json; charset=utf-8',
          'Set-Cookie': `finacct_sess=${encodeURIComponent(token)}; HttpOnly; Path=/; SameSite=Lax; Max-Age=86400`
        });
        return res.end(JSON.stringify({ ok: true }));
      }

      if (pathname === '/api/auth/logout' && req.method === 'POST') {
        res.writeHead(200, {
          'Content-Type': 'application/json; charset=utf-8',
          'Set-Cookie': 'finacct_sess=; HttpOnly; Path=/; SameSite=Lax; Max-Age=0'
        });
        return res.end(JSON.stringify({ ok: true }));
      }

      if (pathname.startsWith('/api/')) {
        const storeCheck = loadStore(activeDataPath);
        if (!isRequestAuthenticated(req, storeCheck)) {
          return sendJson(res, 401, { error: 'Authentication required' });
        }
      }

      if (pathname === '/api/auth/configure' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        if (body.enable) {
          const pin = String(body.passcode || '').trim();
          if (pin.length < 4) return sendJson(res, 400, { error: 'Passcode must be at least 4 characters.' });
          const salt = crypto.randomBytes(16).toString('hex');
          store.Auth = { Enabled: true, PinSalt: salt, PinHash: hashPasscode(pin, salt), SessionSecret: newId() };
          addAudit(store, 'AUTH_ENABLED', 'SECURITY', 'Passcode lock enabled');
          saveStore(store, activeDataPath);
          const token = signToken(store.Auth.SessionSecret, Date.now() + 86400000);
          res.writeHead(200, {
            'Content-Type': 'application/json; charset=utf-8',
            'Set-Cookie': `finacct_sess=${encodeURIComponent(token)}; HttpOnly; Path=/; SameSite=Lax; Max-Age=86400`
          });
          return res.end(JSON.stringify(formatStateForClient(store, 'all')));
        } else {
          store.Auth = { Enabled: false, PinHash: '', PinSalt: '', SessionSecret: newId() };
          addAudit(store, 'AUTH_DISABLED', 'SECURITY', 'Passcode lock disabled');
          saveStore(store, activeDataPath);
          return sendJson(res, 200, formatStateForClient(store, 'all'));
        }
      }

      if (pathname === '/api/state' && req.method === 'GET') {
        const store = loadStore(activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, urlObj.searchParams.get('period') || 'all'));
      }

      if (pathname === '/api/pricing' && req.method === 'POST') return sendJson(res, 200, engine.calculatePricing(await readJsonBody(req)));
      if (pathname === '/api/pricing/channels' && req.method === 'POST') return sendJson(res, 200, engine.calculateChannelMargins(await readJsonBody(req)));
      if (pathname === '/api/pricing/tiers' && req.method === 'POST') return sendJson(res, 200, engine.calculateThreeTierPricing(await readJsonBody(req)));
      if (pathname === '/api/breakeven' && req.method === 'POST') return sendJson(res, 200, engine.calculateBreakEven(await readJsonBody(req)));
      if (pathname === '/api/india-tax' && req.method === 'POST') return sendJson(res, 200, engine.calculateIndianCompanyTax(await readJsonBody(req)));
      if (pathname === '/api/reconcile' && req.method === 'POST') {
        const body = await readJsonBody(req);
        return sendJson(res, 200, engine.reconcileBankCsv(body.csvText, loadStore(activeDataPath).Ledger));
      }
      if (pathname === '/api/loan' && req.method === 'POST') {
        const body = await readJsonBody(req);
        return sendJson(res, 200, engine.calculateLoan(body.principal, body.annualRatePercent, body.months));
      }
      if (pathname === '/api/depreciation' && req.method === 'POST') {
        const body = await readJsonBody(req);
        return sendJson(res, 200, engine.calculateDepreciation(body.assetCost, body.salvageValue, body.usefulLifeYears, body.method));
      }

      // Parties CRUD (Phase 2)
      if (pathname === '/api/parties' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const gstinCheck = engine.validateGstin(body.Gstin);
        if (!gstinCheck.valid) return sendJson(res, 400, { error: 'Invalid 15-character GSTIN format.' });
        const store = loadStore(activeDataPath);
        const sc = gstinCheck.stateCode || engine.extractStateCode ? (gstinCheck.stateCode || String(body.StateCode || '').slice(0, 2)) : String(body.StateCode || '');
        const party = {
          Id: newId(),
          Name: String(body.Name || '').trim(),
          PartyType: String(body.PartyType || 'Customer'),
          Phone: String(body.Phone || '').trim(),
          Email: String(body.Email || '').trim(),
          Gstin: String(body.Gstin || '').trim().toUpperCase(),
          StateCode: sc,
          StateName: gstinCheck.stateName ? `${gstinCheck.stateName} (${sc})` : String(body.StateName || ''),
          IsMsme: Boolean(body.IsMsme),
          MsmeCategory: String(body.MsmeCategory || ''),
          UdyamNo: String(body.UdyamNo || '').trim().toUpperCase(),
          CreditDays: Number(body.CreditDays) || (body.IsMsme ? 45 : 30),
          Address: String(body.Address || '').trim()
        };
        store.Parties.push(party);
        addAudit(store, 'PARTY_ADD', party.Name, party.Gstin || party.PartyType);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname.startsWith('/api/parties/') && req.method === 'PUT') {
        const id = pathname.slice('/api/parties/'.length);
        const body = await readJsonBody(req);
        const gstinCheck = engine.validateGstin(body.Gstin);
        if (!gstinCheck.valid) return sendJson(res, 400, { error: 'Invalid 15-character GSTIN format.' });
        const store = loadStore(activeDataPath);
        const idx = store.Parties.findIndex((p) => p.Id === id);
        if (idx < 0) return sendJson(res, 404, { error: 'Party not found' });
        const sc = gstinCheck.stateCode || String(body.StateCode || '');
        store.Parties[idx] = {
          Id: id,
          Name: String(body.Name || '').trim(),
          PartyType: String(body.PartyType || 'Customer'),
          Phone: String(body.Phone || '').trim(),
          Email: String(body.Email || '').trim(),
          Gstin: String(body.Gstin || '').trim().toUpperCase(),
          StateCode: sc,
          StateName: gstinCheck.stateName ? `${gstinCheck.stateName} (${sc})` : String(body.StateName || ''),
          IsMsme: Boolean(body.IsMsme),
          MsmeCategory: String(body.MsmeCategory || ''),
          UdyamNo: String(body.UdyamNo || '').trim().toUpperCase(),
          CreditDays: Number(body.CreditDays) || (body.IsMsme ? 45 : 30),
          Address: String(body.Address || '').trim()
        };
        addAudit(store, 'PARTY_EDIT', store.Parties[idx].Name, store.Parties[idx].Gstin);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname.startsWith('/api/parties/') && req.method === 'DELETE') {
        const id = pathname.slice('/api/parties/'.length);
        const store = loadStore(activeDataPath);
        store.Parties = store.Parties.filter((p) => p.Id !== id);
        addAudit(store, 'PARTY_DELETE', id, 'Deleted party');
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      // Recurring Expenses (Phase 3)
      if (pathname === '/api/recurring' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        store.RecurringExpenses.push({
          Id: newId(),
          Title: String(body.Title || 'Monthly Expense').trim(),
          PartyName: String(body.PartyName || '').trim(),
          Category: String(body.Category || 'Rent').trim(),
          Amount: Math.max(0, Number(body.Amount) || 0),
          TaxRatePercent: Math.max(0, Number(body.TaxRatePercent) || 0),
          GstSupplyType: body.GstSupplyType === 'inter' ? 'inter' : 'intra',
          DayOfMonth: Math.max(1, Math.min(28, Number(body.DayOfMonth) || 1)),
          LastPostedMonth: ''
        });
        addAudit(store, 'RECURRING_ADD', body.Title, `₹${body.Amount}/mo`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname === '/api/recurring/post-due' && req.method === 'POST') {
        const store = loadStore(activeDataPath);
        const curMonth = new Date().toISOString().slice(0, 7);
        const todayIso = new Date().toISOString().slice(0, 10);
        let posted = 0;
        for (const r of store.RecurringExpenses) {
          if (r.LastPostedMonth === curMonth) continue;
          const entry = engine.computeLedgerEntry({
            Id: newId(),
            Date: engine.toDotNetDate(todayIso),
            EntryType: 2,
            ReferenceNo: `REC-${store.Ledger.length + 101}`,
            PartyName: r.PartyName || r.Title,
            Category: r.Category || 'Rent',
            Description: r.Title + ` (${curMonth})`,
            HsnSac: '998314',
            GstSupplyType: r.GstSupplyType || 'intra',
            Quantity: 1,
            UnitCostPrice: r.Amount,
            UnitListPrice: 0,
            DiscountPercent: 0,
            TaxRatePercent: r.TaxRatePercent,
            TaxInclusive: false,
            FeeAmount: 0,
            PaymentMode: 'NEFT/RTGS',
            PaymentStatus: 'Paid'
          });
          store.Ledger.push(entry);
          r.LastPostedMonth = curMonth;
          posted++;
        }
        if (posted > 0) addAudit(store, 'RECURRING_POSTED', curMonth, `Posted ${posted} recurring expense(s)`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, { posted, state: formatStateForClient(store, 'all') });
      }

      if (pathname.startsWith('/api/recurring/') && req.method === 'DELETE') {
        const id = pathname.slice('/api/recurring/'.length);
        const store = loadStore(activeDataPath);
        store.RecurringExpenses = store.RecurringExpenses.filter((r) => r.Id !== id);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname === '/api/settings' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        store.Settings = {
          CompanyName: String(body.CompanyName || 'My Indian Business').trim() || 'My Indian Business',
          CurrencySymbol: String(body.CurrencySymbol || '₹').trim() || '₹',
          DefaultTaxRate: Math.max(0, Number(body.DefaultTaxRate) || 0),
          TaxName: String(body.TaxName || 'GST').trim() || 'GST',
          MonthlyFixedOverhead: Math.max(0, Number(body.MonthlyFixedOverhead) || 0),
          Gstin: String(body.Gstin || '').trim().toUpperCase(),
          StateName: String(body.StateName || 'Maharashtra (27)').trim(),
          EntityType: String(body.EntityType || 'sec115baa'),
          GstScheme: String(body.GstScheme || 'regular'),
          UpiId: String(body.UpiId || '').trim(),
          BankDetails: String(body.BankDetails || '').trim(),
          InvoiceTerms: String(body.InvoiceTerms || '').trim()
        };
        addAudit(store, 'SETTINGS_UPDATED', store.Settings.CompanyName, `Currency ${store.Settings.CurrencySymbol}, Regime ${store.Settings.EntityType}`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname === '/api/ledger' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        const dateIso = body.DateIso || body.Date || new Date().toISOString().slice(0, 10);
        const entry = {
          Id: newId(),
          Date: engine.toDotNetDate(dateIso),
          EntryType: Number(body.EntryType) || 0,
          ReferenceNo: String(body.ReferenceNo || '').trim(),
          PartyName: String(body.PartyName || '').trim(),
          CustomerGstin: String(body.CustomerGstin || '').trim().toUpperCase(),
          Category: String(body.Category || 'General').trim(),
          Description: String(body.Description || '').trim(),
          ProductSku: String(body.ProductSku || '').trim(),
          HsnSac: String(body.HsnSac || '').trim(),
          GstSupplyType: body.GstSupplyType === 'inter' ? 'inter' : 'intra',
          Quantity: Math.max(0, Number(body.Quantity) || 0),
          UnitCostPrice: Math.max(0, Number(body.UnitCostPrice) || 0),
          UnitListPrice: Math.max(0, Number(body.UnitListPrice) || 0),
          DiscountPercent: engine.clamp(Number(body.DiscountPercent) || 0, 0, 100),
          TaxRatePercent: Math.max(0, Number(body.TaxRatePercent) || 0),
          TaxInclusive: Boolean(body.TaxInclusive),
          FeeAmount: Math.max(0, Number(body.FeeAmount) || 0),
          PaymentMode: String(body.PaymentMode || 'UPI'),
          PaidAmount: body.PaidAmount != null ? Number(body.PaidAmount) : null,
          PaymentStatus: body.PaymentStatus || 'Paid',
          IsRcm: Boolean(body.IsRcm),
          IsMsmeVendor: Boolean(body.IsMsmeVendor),
          MsmeMaxDays: Number(body.MsmeMaxDays) || 45,
          Items: Array.isArray(body.Items) && body.Items.length > 0 ? body.Items : undefined
        };

        // FIFO Stock updates (Skip Quotes EntryType=4; Credit Note EntryType=5 restores stock!)
        if (body.adjustStock && entry.EntryType !== 4) {
          const lineTargets = entry.Items && entry.Items.length > 0 ? entry.Items : (entry.ProductSku ? [entry] : []);
          for (const ln of lineTargets) {
            if (!ln.ProductSku) continue;
            const prod = store.Products.find((p) => p.Sku.toLowerCase() === String(ln.ProductSku).toLowerCase());
            if (!prod) continue;
            const delta = Math.round(Number(ln.Quantity) || 0);
            if (entry.EntryType === 0 && delta > 0) {
              const fifo = engine.consumeFifoCost(prod, delta);
              ln.UnitCostPrice = fifo.avgUnitCost;
              prod.StockQty = Math.max(0, (prod.StockQty || 0) - delta);
            } else if ((entry.EntryType === 1 || entry.EntryType === 5) && delta > 0) {
              engine.addFifoBatch(prod, delta, Number(ln.UnitCostPrice) || prod.TotalCostPrice, dateIso);
              prod.StockQty = (prod.StockQty || 0) + delta;
            } else if (entry.EntryType === 6 && delta > 0) {
              engine.consumeFifoCost(prod, delta);
              prod.StockQty = Math.max(0, (prod.StockQty || 0) - delta);
            }
          }
        }

        engine.computeLedgerEntry(entry);
        store.Ledger.push(entry);
        addAudit(store, 'LEDGER_ADD', entry.ReferenceNo, `${entry.PartyName} • Total ${entry.TotalAmount}`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, body.period || 'all'));
      }

      // Quote -> Tax Invoice conversion (Phase 3)
      if (pathname.startsWith('/api/ledger/') && pathname.endsWith('/convert') && req.method === 'POST') {
        const id = pathname.slice('/api/ledger/'.length, -'/convert'.length);
        const store = loadStore(activeDataPath);
        const quote = store.Ledger.find((e) => e.Id === id && Number(e.EntryType) === 4);
        if (!quote) return sendJson(res, 404, { error: 'Open quote not found' });

        const todayIso = new Date().toISOString().slice(0, 10);
        const inv = JSON.parse(JSON.stringify(quote));
        inv.Id = newId();
        inv.Date = engine.toDotNetDate(todayIso);
        inv.EntryType = 0;
        inv.ReferenceNo = `GST-${1001 + store.Ledger.length}`;
        inv.PaymentStatus = 'Unpaid';
        inv.PaidAmount = 0;
        delete inv.ConvertedInvoiceId;

        const lineTargets = inv.Items && inv.Items.length > 0 ? inv.Items : (inv.ProductSku ? [inv] : []);
        for (const ln of lineTargets) {
          if (!ln.ProductSku) continue;
          const prod = store.Products.find((p) => p.Sku.toLowerCase() === String(ln.ProductSku).toLowerCase());
          if (prod && Number(ln.Quantity) > 0) {
            const delta = Math.round(Number(ln.Quantity));
            const fifo = engine.consumeFifoCost(prod, delta);
            ln.UnitCostPrice = fifo.avgUnitCost;
            prod.StockQty = Math.max(0, (prod.StockQty || 0) - delta);
          }
        }
        engine.computeLedgerEntry(inv);
        quote.ConvertedInvoiceId = inv.Id;
        quote.PaymentStatus = 'Converted';
        store.Ledger.push(inv);
        addAudit(store, 'QUOTE_CONVERTED', inv.ReferenceNo, `Converted ${quote.ReferenceNo} to GST Tax Invoice`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname.startsWith('/api/ledger/') && pathname.endsWith('/payment') && req.method === 'POST') {
        const id = pathname.slice('/api/ledger/'.length, -'/payment'.length);
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        const entry = store.Ledger.find((e) => e.Id === id);
        if (!entry) return sendJson(res, 404, { error: 'Entry not found' });
        const addPay = Math.max(0, Number(body.amount) || 0);
        entry.PaidAmount = engine.round2((Number(entry.PaidAmount) || 0) + addPay);
        if (body.paymentMode) entry.PaymentMode = String(body.paymentMode);
        engine.computeLedgerEntry(entry);
        addAudit(store, 'PAYMENT_RECORDED', entry.ReferenceNo, `Paid ${addPay} via ${entry.PaymentMode}; Balance ${entry.BalanceDue}`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, body.period || 'all'));
      }

      if (pathname.startsWith('/api/ledger/') && req.method === 'PUT') {
        const id = pathname.slice('/api/ledger/'.length);
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        const idx = store.Ledger.findIndex((e) => e.Id === id);
        if (idx < 0) return sendJson(res, 404, { error: 'Entry not found' });
        const entry = Object.assign({}, store.Ledger[idx], {
          Date: engine.toDotNetDate(body.DateIso || body.Date),
          EntryType: Number(body.EntryType) || 0,
          ReferenceNo: String(body.ReferenceNo || '').trim(),
          PartyName: String(body.PartyName || '').trim(),
          CustomerGstin: String(body.CustomerGstin || '').trim().toUpperCase(),
          Category: String(body.Category || 'General').trim(),
          Description: String(body.Description || '').trim(),
          ProductSku: String(body.ProductSku || '').trim(),
          HsnSac: String(body.HsnSac || '').trim(),
          GstSupplyType: body.GstSupplyType === 'inter' ? 'inter' : 'intra',
          Quantity: Math.max(0, Number(body.Quantity) || 0),
          UnitCostPrice: Math.max(0, Number(body.UnitCostPrice) || 0),
          UnitListPrice: Math.max(0, Number(body.UnitListPrice) || 0),
          DiscountPercent: engine.clamp(Number(body.DiscountPercent) || 0, 0, 100),
          TaxRatePercent: Math.max(0, Number(body.TaxRatePercent) || 0),
          TaxInclusive: Boolean(body.TaxInclusive),
          FeeAmount: Math.max(0, Number(body.FeeAmount) || 0),
          PaymentMode: String(body.PaymentMode || 'UPI'),
          PaidAmount: body.PaidAmount != null ? Number(body.PaidAmount) : store.Ledger[idx].PaidAmount,
          PaymentStatus: body.PaymentStatus || 'Paid',
          IsRcm: Boolean(body.IsRcm),
          IsMsmeVendor: Boolean(body.IsMsmeVendor),
          MsmeMaxDays: Number(body.MsmeMaxDays) || 45,
          Items: Array.isArray(body.Items) && body.Items.length > 0 ? body.Items : undefined
        });
        engine.computeLedgerEntry(entry);
        store.Ledger[idx] = entry;
        addAudit(store, 'LEDGER_EDIT', entry.ReferenceNo, `Updated ${entry.PartyName} • Total ${entry.TotalAmount}`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, body.period || 'all'));
      }

      if (pathname.startsWith('/api/ledger/') && req.method === 'DELETE') {
        const id = pathname.slice('/api/ledger/'.length);
        const store = loadStore(activeDataPath);
        const target = store.Ledger.find((e) => e.Id === id);
        store.Ledger = store.Ledger.filter((e) => e.Id !== id);
        addAudit(store, 'LEDGER_DELETE', target ? target.ReferenceNo : id, target ? target.Description : '');
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, urlObj.searchParams.get('period') || 'all'));
      }

      if (pathname === '/api/products' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        const uc = Math.max(0, Number(body.UnitCost) || 0);
        const lc = Math.max(0, Number(body.LandingCost) || 0);
        const qty = Math.max(0, Math.round(Number(body.StockQty) || 0));
        const prod = {
          Id: newId(),
          Sku: String(body.Sku || '').trim(),
          HsnSac: String(body.HsnSac || '').trim(),
          Name: String(body.Name || '').trim(),
          Category: String(body.Category || 'General').trim(),
          UnitCost: uc,
          LandingCost: lc,
          TotalCostPrice: engine.round2(uc + lc),
          ListPrice: Math.max(0, Number(body.ListPrice) || 0),
          DefaultDiscountPercent: engine.clamp(Number(body.DefaultDiscountPercent) || 0, 0, 100),
          TaxRatePercent: Math.max(0, Number(body.TaxRatePercent) || 0),
          FeePercent: Math.max(0, Number(body.FeePercent) || 0),
          StockQty: qty,
          ReorderLevel: Math.max(0, Math.round(Number(body.ReorderLevel) || 0)),
          Notes: String(body.Notes || '').trim(),
          StockBatches: qty > 0 ? [{ DateIso: new Date().toISOString().slice(0, 10), QtyRemaining: qty, UnitCost: engine.round2(uc + lc) }] : []
        };
        store.Products.push(prod);
        addAudit(store, 'PRODUCT_ADD', prod.Sku, `${prod.Name} (Qty ${qty})`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname === '/api/products/restock-po' && req.method === 'POST') {
        const store = loadStore(activeDataPath);
        const insights = engine.calculateProductInsights(store).filter((i) => i.RecommendedReorderQty > 0);
        if (insights.length === 0) return sendJson(res, 200, { created: false, state: formatStateForClient(store, 'all') });
        const todayIso = new Date().toISOString().slice(0, 10);
        const items = insights.map((ins) => {
          const p = store.Products.find((x) => x.Id === ins.Id);
          const uc = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
          engine.addFifoBatch(p, ins.RecommendedReorderQty, uc, todayIso);
          p.StockQty += ins.RecommendedReorderQty;
          return { ProductSku: p.Sku, HsnSac: p.HsnSac, Description: p.Name, Quantity: ins.RecommendedReorderQty, UnitCostPrice: uc, UnitListPrice: 0, DiscountPercent: 0, TaxRatePercent: p.TaxRatePercent };
        });
        const po = engine.computeLedgerEntry({
          Id: newId(),
          Date: engine.toDotNetDate(todayIso),
          EntryType: 1,
          ReferenceNo: `PO-${800 + store.Ledger.length}`,
          PartyName: 'Auto-Restock Supplier',
          Category: 'Inventory Restock',
          Description: `Restock PO (${items.length} low-stock SKUs)`,
          GstSupplyType: 'inter',
          Items: items,
          PaymentStatus: 'Unpaid',
          PaidAmount: 0
        });
        store.Ledger.push(po);
        addAudit(store, 'AUTO_RESTOCK_PO', po.ReferenceNo, `${items.length} low-stock SKU(s) restocked`);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, { created: true, poRef: po.ReferenceNo, state: formatStateForClient(store, 'all') });
      }

      if (pathname.startsWith('/api/products/') && req.method === 'PUT') {
        const id = pathname.slice('/api/products/'.length);
        const body = await readJsonBody(req);
        const store = loadStore(activeDataPath);
        const idx = store.Products.findIndex((p) => p.Id === id);
        if (idx < 0) return sendJson(res, 404, { error: 'Product not found' });
        const uc = Math.max(0, Number(body.UnitCost) || 0);
        const lc = Math.max(0, Number(body.LandingCost) || 0);
        const prev = store.Products[idx];
        store.Products[idx] = {
          Id: id,
          Sku: String(body.Sku || '').trim(),
          HsnSac: String(body.HsnSac || '').trim(),
          Name: String(body.Name || '').trim(),
          Category: String(body.Category || 'General').trim(),
          UnitCost: uc,
          LandingCost: lc,
          TotalCostPrice: engine.round2(uc + lc),
          ListPrice: Math.max(0, Number(body.ListPrice) || 0),
          DefaultDiscountPercent: engine.clamp(Number(body.DefaultDiscountPercent) || 0, 0, 100),
          TaxRatePercent: Math.max(0, Number(body.TaxRatePercent) || 0),
          FeePercent: Math.max(0, Number(body.FeePercent) || 0),
          StockQty: Math.max(0, Math.round(Number(body.StockQty) || 0)),
          ReorderLevel: Math.max(0, Math.round(Number(body.ReorderLevel) || 0)),
          Notes: String(body.Notes || '').trim(),
          StockBatches: prev.StockBatches || []
        };
        addAudit(store, 'PRODUCT_EDIT', store.Products[idx].Sku, store.Products[idx].Name);
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname.startsWith('/api/products/') && req.method === 'DELETE') {
        const id = pathname.slice('/api/products/'.length);
        const store = loadStore(activeDataPath);
        const prod = store.Products.find((p) => p.Id === id);
        store.Products = store.Products.filter((p) => p.Id !== id);
        addAudit(store, 'PRODUCT_DELETE', prod ? prod.Sku : id, prod ? prod.Name : '');
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      // Printable Indian GST Tax Invoice with Verified Scannable UPI QR Code SVG
      if (pathname.startsWith('/api/invoice/') && pathname.endsWith('.html')) {
        const id = pathname.slice('/api/invoice/'.length, -'.html'.length);
        const store = loadStore(activeDataPath);
        const e = store.Ledger.find((x) => x.Id === id);
        if (!e) { res.writeHead(404); return res.end('Invoice not found'); }
        const st = store.Settings;
        const cur = st.CurrencySymbol || '₹';
        const fm = (v) => escHtml(cur) + Number(v || 0).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        const lines = (Array.isArray(e.Items) && e.Items.length > 0)
          ? e.Items
          : [{ ProductSku: e.ProductSku, HsnSac: e.HsnSac, Description: e.Description, Quantity: e.Quantity, UnitListPrice: e.UnitListPrice, DiscountPercent: e.DiscountPercent, NetAmountExclTax: e.NetAmountExclTax, TaxRatePercent: e.TaxRatePercent, TaxAmount: e.TaxAmount, TotalAmount: e.TotalAmount }];
        const isInter = e.GstSupplyType === 'inter';
        const docTitle = Number(e.EntryType) === 4 ? 'QUOTATION / ESTIMATE' : (Number(e.EntryType) === 5 ? 'GST CREDIT NOTE' : 'TAX INVOICE');
        const payAmt = Number(e.BalanceDue > 0 ? e.BalanceDue : e.TotalAmount).toFixed(2);
        const upiUri = st.UpiId
          ? `upi://pay?pa=${encodeURIComponent(st.UpiId)}&pn=${encodeURIComponent(st.CompanyName)}&am=${payAmt}&cu=INR&tn=${encodeURIComponent(e.ReferenceNo)}`
          : '';
        const qrSvg = upiUri ? qr.generateQrSvg(upiUri, 128) : '';

        const rowsHtml = lines.map((ln, idx) => {
          const halfTax = (Number(ln.TaxAmount) || 0) / 2;
          const taxCols = isInter
            ? `<td class="num">${Number(ln.TaxRatePercent)}%</td><td class="num">${fm(ln.TaxAmount)}</td>`
            : `<td class="num">${(Number(ln.TaxRatePercent) / 2).toFixed(1)}% / ${fm(halfTax)}</td><td class="num">${(Number(ln.TaxRatePercent) / 2).toFixed(1)}% / ${fm(halfTax)}</td>`;
          return `<tr>
            <td>${idx + 1}</td>
            <td><strong>${escHtml(ln.Description)}</strong><br><small>${escHtml(ln.ProductSku || '')}</small></td>
            <td>${escHtml(ln.HsnSac || '-')}</td>
            <td class="num">${ln.Quantity}</td>
            <td class="num">${fm(ln.UnitListPrice)}</td>
            <td class="num">${Number(ln.DiscountPercent).toFixed(1)}%</td>
            <td class="num">${fm(ln.NetAmountExclTax)}</td>
            ${taxCols}
            <td class="num"><strong>${fm(ln.TotalAmount)}</strong></td>
          </tr>`;
        }).join('');

        const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><title>${docTitle} ${escHtml(e.ReferenceNo)}</title>
<style>body{font-family:'Segoe UI',Arial,sans-serif;margin:28px;color:#0f172a;background:#f8fafc}.inv{max-width:920px;margin:auto;background:#fff;border:1px solid #cbd5e1;border-radius:10px;padding:28px}.top{display:flex;justify-content:space-between;border-bottom:2px solid #0f172a;padding-bottom:14px;margin-bottom:16px}.meta{display:grid;grid-template-columns:1fr 1fr;gap:16px;margin-bottom:16px;background:#f8fafc;padding:12px;border-radius:8px}table{width:100%;border-collapse:collapse;margin-top:10px}th,td{border:1px solid #cbd5e1;padding:8px;font-size:13px;text-align:left}th{background:#f1f5f9}.num{text-align:right}.tot{margin-top:16px;display:flex;justify-content:space-between;align-items:flex-start;gap:20px}.upi-box{display:flex;gap:14px;align-items:center;border:1px solid #cbd5e1;border-radius:8px;padding:10px;background:#f8fafc}.print-btn{padding:8px 16px;background:#2563eb;color:#fff;border:none;border-radius:6px;cursor:pointer;font-weight:700}@media print{.no-print{display:none}body{margin:0;background:#fff}.inv{border:none}}</style></head>
<body><div class="inv">
<div class="no-print" style="text-align:right;margin-bottom:12px;"><button class="print-btn" onclick="window.print()">Print / Save as PDF</button></div>
<div class="top">
  <div><h1 style="margin:0;font-size:22px;">${escHtml(st.CompanyName)}</h1><div>GSTIN: <strong>${escHtml(st.Gstin || 'Unregistered')}</strong> | State: ${escHtml(st.StateName || '-')}</div></div>
  <div style="text-align:right;"><h2 style="margin:0;color:#2563eb;">${docTitle}</h2><div>Ref #: <strong>${escHtml(e.ReferenceNo)}</strong></div><div>Date: ${escHtml(engine.parseDotNetDate(e.Date))}</div></div>
</div>
<div class="meta">
  <div><strong>Billed To:</strong><br>${escHtml(e.PartyName)}<br>Buyer GSTIN: ${escHtml(e.CustomerGstin || 'B2C / Unregistered')}</div>
  <div><strong>Supply &amp; Payment:</strong><br>Supply Type: ${isInter ? 'Inter-State (IGST)' : 'Intra-State (CGST + SGST)'}<br>Status: <strong>${escHtml(e.PaymentStatus || 'Paid')}</strong> (${escHtml(e.PaymentMode || 'UPI')})</div>
</div>
<table><thead><tr><th>#</th><th>Item / Description</th><th>HSN/SAC</th><th class="num">Qty</th><th class="num">Rate</th><th class="num">Disc</th><th class="num">Taxable</th>${isInter ? '<th class="num">IGST %</th><th class="num">IGST Amt</th>' : '<th class="num">CGST</th><th class="num">SGST</th>'}<th class="num">Total</th></tr></thead><tbody>${rowsHtml}</tbody></table>
<div class="tot">
  <div style="flex:1;">
    <strong>Amount in Words:</strong><br>${escHtml(engine.amountToIndianWords(e.TotalAmount))}<br><br>
    ${upiUri ? `<div class="upi-box">${qrSvg}<div><strong>Scan &amp; Pay via UPI</strong><br>UPI ID: <code>${escHtml(st.UpiId)}</code><br>Amount: <strong>${fm(payAmt)}</strong><br><a class="no-print" href="${escHtml(upiUri)}">Tap to Open UPI App</a></div></div>` : ''}
    ${st.BankDetails ? `<p style="font-size:12px;color:#475569;"><strong>Bank:</strong> ${escHtml(st.BankDetails)}</p>` : ''}
    ${st.InvoiceTerms ? `<p style="font-size:11.5px;color:#64748b;">${escHtml(st.InvoiceTerms)}</p>` : ''}
  </div>
  <div style="width:320px;">
    <table style="width:100%;margin-top:0;">
      <tr><td>Taxable Value</td><td class="num">${fm(e.NetAmountExclTax)}</td></tr>
      <tr><td>Total GST</td><td class="num">${fm(e.TaxAmount)}</td></tr>
      <tr><th>Grand Total</th><th class="num">${fm(e.TotalAmount)}</th></tr>
      <tr><td>Paid Amount</td><td class="num">${fm(e.PaidAmount != null ? e.PaidAmount : e.TotalAmount)}</td></tr>
      <tr><th>Balance Due</th><th class="num">${fm(e.BalanceDue || 0)}</th></tr>
    </table>
    <div style="margin-top:36px;text-align:right;font-size:12px;border-top:1px solid #cbd5e1;padding-top:6px;">For ${escHtml(st.CompanyName)}<br><strong>Authorised Signatory</strong></div>
  </div>
</div></div></body></html>`;
        res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
        return res.end(html);
      }

      if (pathname === '/api/export/gstr.json') {
        const store = loadStore(activeDataPath);
        const period = urlObj.searchParams.get('period') || 'all';
        const s = engine.summarize(store, period);
        const out = {
          gstin: store.Settings.Gstin || '',
          legalName: store.Settings.CompanyName,
          period,
          generatedAt: new Date().toISOString(),
          gstr3bSummary: {
            outwardTaxableSupplies: s.netSalesRevenue,
            outputCgst: s.outputCgst, outputSgst: s.outputSgst, outputIgst: s.outputIgst,
            rcmLiability: s.rcmTaxPayable, eligibleItcTotal: s.inputTaxPaid, netGstPayable: s.netTaxLiability
          },
          gstr1: {
            b2bCount: s.gstr1.b2b.length, b2b: s.gstr1.b2b, b2cl: s.gstr1.b2cl, b2cs: s.gstr1.b2cs,
            hsnSummary: Object.values(s.gstr1.hsnSummary)
          }
        };
        res.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8', 'Content-Disposition': 'attachment; filename="GSTR1_3B_Summary.json"' });
        return res.end(JSON.stringify(out, null, 2));
      }

      if (pathname === '/api/backup' && req.method === 'GET') {
        const store = loadStore(activeDataPath);
        const stamp = new Date().toISOString().replace(/[:.]/g, '-').slice(0, 19);
        const payload = { backupVersion: '4.0-india', createdAt: new Date().toISOString(), appName: 'FinAccount Pro India', data: store };
        res.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8', 'Content-Disposition': `attachment; filename="FinAccountPro_Backup_${stamp}.json"` });
        return res.end(JSON.stringify(payload, null, 2));
      }

      if (pathname === '/api/backup/encrypted' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const pass = String(body.passphrase || '');
        if (pass.length < 4) return sendJson(res, 400, { error: 'Passphrase must be at least 4 characters.' });
        const store = loadStore(activeDataPath);
        addAudit(store, 'BACKUP_ENCRYPTED', 'AES-256-GCM', 'Downloaded encrypted backup');
        saveStore(store, activeDataPath);
        return sendJson(res, 200, encryptBackup(store, pass));
      }

      if (pathname === '/api/restore/encrypted' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const extracted = decryptBackup(body.envelope, body.passphrase || '');
        createBackupSnapshot('pre_restore', activeDataPath);
        addAudit(extracted, 'RESTORE_ENCRYPTED', 'AES-256-GCM', 'Restored encrypted backup');
        saveStore(extracted, activeDataPath);
        return sendJson(res, 200, formatStateForClient(extracted, 'all'));
      }

      if (pathname === '/api/restore' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const extracted = validateAndExtractBackup(body);
        createBackupSnapshot('pre_restore', activeDataPath);
        addAudit(extracted, 'RESTORE_JSON', 'BACKUP', 'Restored JSON backup');
        saveStore(extracted, activeDataPath);
        return sendJson(res, 200, formatStateForClient(extracted, 'all'));
      }

      if (pathname === '/api/backups/create' && req.method === 'POST') {
        const name = createBackupSnapshot('manual', activeDataPath);
        return sendJson(res, 200, { created: name, state: formatStateForClient(loadStore(activeDataPath), 'all') });
      }

      if (pathname === '/api/backups/restore' && req.method === 'POST') {
        const body = await readJsonBody(req);
        const safeName = path.basename(String(body.fileName || ''));
        const fullPath = path.join(BACKUP_DIR, safeName);
        if (!safeName || !fs.existsSync(fullPath)) return sendJson(res, 404, { error: 'Backup snapshot not found' });
        const parsed = JSON.parse(fs.readFileSync(fullPath, 'utf8'));
        const extracted = validateAndExtractBackup(parsed);
        createBackupSnapshot('pre_restore', activeDataPath);
        addAudit(extracted, 'RESTORE_SNAPSHOT', safeName, 'Restored server snapshot');
        saveStore(extracted, activeDataPath);
        return sendJson(res, 200, formatStateForClient(extracted, 'all'));
      }

      if (pathname === '/api/reset' && req.method === 'POST') {
        createBackupSnapshot('pre_reset', activeDataPath);
        const store = loadStore(activeDataPath);
        store.Products = [];
        store.Ledger = [];
        store.Parties = [];
        store.RecurringExpenses = [];
        addAudit(store, 'LEDGER_RESET', 'SYSTEM', 'Emptied ledger, products, and parties');
        saveStore(store, activeDataPath);
        return sendJson(res, 200, formatStateForClient(store, 'all'));
      }

      if (pathname === '/api/sample' && req.method === 'POST') {
        createBackupSnapshot('pre_sample', activeDataPath);
        const sample = createSampleData();
        saveStore(sample, activeDataPath);
        return sendJson(res, 200, formatStateForClient(sample, 'all'));
      }

      if (pathname === '/api/export/ledger.csv') {
        const store = loadStore(activeDataPath);
        const types = ['Sale', 'Purchase', 'Expense', 'OtherIncome', 'Quote', 'CreditNote', 'DebitNote'];
        const lines = ['Date,Type,Reference,Party,BuyerGSTIN,Category,SKU,HSN_SAC,SupplyType,Status,PaidAmount,BalanceDue,Description,Qty,UnitCost,UnitListPrice,DiscountPct,GrossAmount,DiscountAmount,NetExclTax,GstPct,GstAmount,TotalInvoice,COGS,Fees,NetProfit'];
        for (const e of store.Ledger) {
          lines.push([
            engine.parseDotNetDate(e.Date), types[e.EntryType] || 'Sale',
            escapeCsv(e.ReferenceNo), escapeCsv(e.PartyName), escapeCsv(e.CustomerGstin || ''), escapeCsv(e.Category), escapeCsv(e.ProductSku), escapeCsv(e.HsnSac || ''), escapeCsv(e.GstSupplyType || 'intra'),
            escapeCsv(e.PaymentStatus || 'Paid'), e.PaidAmount != null ? e.PaidAmount : e.TotalAmount, e.BalanceDue || 0, escapeCsv(e.Description),
            e.Quantity, e.UnitCostPrice, e.UnitListPrice, e.DiscountPercent, e.GrossAmount, e.DiscountAmount,
            e.NetAmountExclTax, e.TaxRatePercent, e.TaxAmount, e.TotalAmount, e.CogsAmount, e.FeeAmount, e.ProfitAmount
          ].join(','));
        }
        res.writeHead(200, { 'Content-Type': 'text/csv; charset=utf-8', 'Content-Disposition': 'attachment; filename="FinAccount_India_Ledger.csv"' });
        return res.end(lines.join('\r\n'));
      }

      if (pathname === '/api/export/products.csv') {
        const store = loadStore(activeDataPath);
        const lines = ['SKU,HSN_SAC,Name,Category,UnitCost,LandingCost,TotalCost,ListPrice,DefaultDiscountPct,GstSlabPct,FeePct,StockQty,ReorderLevel,CostValuation'];
        for (const p of store.Products) {
          const tc = (Number(p.UnitCost) || 0) + (Number(p.LandingCost) || 0);
          lines.push([
            escapeCsv(p.Sku), escapeCsv(p.HsnSac || ''), escapeCsv(p.Name), escapeCsv(p.Category),
            p.UnitCost, p.LandingCost, tc, p.ListPrice, p.DefaultDiscountPercent, p.TaxRatePercent, p.FeePercent, p.StockQty, p.ReorderLevel, (p.StockQty * tc).toFixed(2)
          ].join(','));
        }
        res.writeHead(200, { 'Content-Type': 'text/csv; charset=utf-8', 'Content-Disposition': 'attachment; filename="FinAccount_India_Products.csv"' });
        return res.end(lines.join('\r\n'));
      }

      if (pathname === '/api/export/pnl.html') {
        const store = loadStore(activeDataPath);
        const period = urlObj.searchParams.get('period') || 'all';
        const s = engine.summarize(store, period);
        const cur = store.Settings.CurrencySymbol || '₹';
        const fm = (v) => (v < 0 ? '-' : '') + escHtml(cur) + Math.abs(v).toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        const html = `<!DOCTYPE html><html><head><meta charset="utf-8"><title>P&L - ${escHtml(store.Settings.CompanyName)}</title>
<style>body{font-family:'Segoe UI',Arial,sans-serif;margin:40px;background:#f8fafc;color:#0f172a}.card{background:#fff;border:1px solid #cbd5e1;border-radius:10px;padding:28px;max-width:860px;margin:auto}table{width:100%;border-collapse:collapse;margin-top:14px}th,td{padding:10px 12px;border-bottom:1px solid #e2e8f0;text-align:left}th{background:#f1f5f9}td.num{text-align:right}.total{font-weight:700;background:#f8fafc}.pos{color:#059669}.neg{color:#dc2626}</style></head>
<body><div class="card"><h1>${escHtml(store.Settings.CompanyName)}</h1><p>GSTIN: ${escHtml(store.Settings.Gstin || 'N/A')} | State: ${escHtml(store.Settings.StateName || 'N/A')} | Period: ${escHtml(period)}</p>
<table><tr><th>Line Item</th><th style="text-align:right">Amount (${escHtml(cur)})</th></tr>
<tr><td>Gross Sales (at MRP / List Price)</td><td class="num">${fm(s.grossSalesAtList)}</td></tr>
<tr><td>Less: Discounts Given</td><td class="num neg">${fm(-s.totalDiscountsGiven)}</td></tr>
<tr class="total"><td>Net Sales Revenue (Excl. GST)</td><td class="num">${fm(s.netSalesRevenue)}</td></tr>
<tr><td>Less: Cost of Goods Sold (COGS)</td><td class="num neg">${fm(-s.totalCogs)}</td></tr>
<tr class="total pos"><td>Gross Profit (${s.grossMarginPercent.toFixed(2)}% Margin)</td><td class="num">${fm(s.grossProfit)}</td></tr>
<tr><td>Other Income</td><td class="num">${fm(s.otherIncome)}</td></tr>
<tr><td>Less: Payment / Marketplace Fees</td><td class="num neg">${fm(-s.totalPaymentFees)}</td></tr>
<tr><td>Less: Operating Expenses</td><td class="num neg">${fm(-s.totalOperatingExpenses)}</td></tr>
<tr class="total ${s.netOperatingProfit >= 0 ? 'pos' : 'neg'}"><td>Net Operating Profit (${s.netProfitMarginPercent.toFixed(2)}% Net Margin)</td><td class="num">${fm(s.netOperatingProfit)}</td></tr>
<tr><td>Receivables / Payables</td><td class="num">${fm(s.totalReceivables)} / ${fm(s.totalPayables)}</td></tr>
<tr><td>Output GST Collected + RCM</td><td class="num">${fm(s.outputTaxCollected + s.rcmTaxPayable)}</td></tr>
<tr><td>Input GST Credit (ITC) Available</td><td class="num">${fm(s.inputTaxPaid)}</td></tr>
<tr class="total"><td>Net GST Payable / (ITC Credit)</td><td class="num">${fm(s.netTaxLiability)}</td></tr>
<tr><td>Net Operating Cash Flow</td><td class="num">${fm(s.netCashFlow)}</td></tr>
<tr><td>Inventory Asset Value (at Cost)</td><td class="num">${fm(s.inventoryCostValuation)}</td></tr>
</table></div></body></html>`;
        res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8', 'Content-Disposition': 'attachment; filename="FinAccount_India_PnL.html"' });
        return res.end(html);
      }

      let relPath = pathname === '/' ? '/index.html' : pathname;
      const safePath = path.normalize(path.join(PUBLIC_DIR, relPath));
      if (!safePath.startsWith(PUBLIC_DIR) || !fs.existsSync(safePath) || fs.statSync(safePath).isDirectory()) {
        res.writeHead(404, { 'Content-Type': 'text/plain' });
        return res.end('Not found');
      }
      const ext = path.extname(safePath).toLowerCase();
      res.writeHead(200, { 'Content-Type': MIME[ext] || 'application/octet-stream' });
      fs.createReadStream(safePath).pipe(res);
    } catch (err) {
      console.error(err);
      sendJson(res, 500, { error: err.message || 'Internal error' });
    }
  });
}

if (require.main === module) {
  const server = createAppServer();
  server.listen(PORT, '127.0.0.1', () => {
    console.log(`FinAccount Pro India Web UI listening at http://localhost:${PORT}`);
  });
}

module.exports = { createAppServer, createSampleData };
