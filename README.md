# FinAccount Pro India (v4.0) — Complete Business Accounting, GST & Margin Suite

**FinAccount Pro India** is an all-in-one offline Windows accounting, Indian GST billing, profit margin/discount pricing, inventory FIFO, and tax-planning suite built for Indian businesses, traders, MSMEs, startups, and freelancers.

You get **two interfaces that share the exact same database** (`finaccount_data.json`):
1. **Desktop App (`FinAccountPro.exe`)** — Instant native Windows app.
2. **Modern Web UI (`http://localhost:3840`)** — Glassmorphism UI (Dark & Daylight themes), mobile-friendly cards, interactive hover charts, UPI QR invoice printing, `Ctrl+K` Command Palette, and more — works 100% offline using the bundled runtime (no coding or Node.js installation needed!).

---

## 1. Easy Installation (For Any Windows 10 / 11 PC — Zero Technical Skills Needed)

### Option A: Using the Setup Wizard (Recommended)
1. Double-click **`FinAccountPro_Setup_v4.0_x64.exe`**.
2. Click **Next** on the Welcome screen.
3. Choose whether you want Desktop and Start Menu shortcuts (all helpful defaults are pre-checked). You do **not** need Administrator privileges (`%LocalAppData%\FinAccountPro` is selected by default).
4. Click **Install** and wait a few seconds.
5. Click **Finish**!

After installing, you will see two icons on your Desktop and Start Menu:
- **FinAccount Pro India** — Opens the fast Windows Desktop application.
- **FinAccount Pro Web UI** — Starts the offline local server silently and opens the modern Web UI in your browser (`http://localhost:3840`).

### Option B: Portable / Complete ZIP (`FinAccountPro_v4.0_Complete_Win64.zip`)
If you prefer not to install, simply extract the ZIP file to any folder (e.g., Desktop or USB drive) and double-click **`FinAccountPro.exe`** (or **`Start Web UI.bat`**).

---

## 2. How to Use the App (Quick Start)

1. **Explore or Start Fresh:**
   - First launch automatically loads realistic **Indian sample data** (INR `₹`, GST slabs, sample customers/vendors, SKUs, quotes, and invoices) so you can click around and see everything in action immediately.
   - Ready to enter your own business? Click **Empty Ledger** in the top bar (Desktop or Web UI), then open **Settings / Company & Currency** to fill in your **Business Name, 15-digit GSTIN, Home State Code, UPI VPA ID (`yourname@okbank`), Bank Account, and Invoice Terms**.

2. **Switching Between Desktop & Web UI:**
   - Inside the Desktop app, click the **Web UI** button in the top bar anytime to open the browser version.
   - If you save data in the Web UI while the Desktop app is open, click **Reload Sync** in the Desktop app to refresh instantly.

3. **Keyboard Shortcut Power Tip (Web UI):**
   - Press **`Ctrl + K`** (or click the Search pill at the top) to jump to any page, record a sale, or search any customer, invoice, or product.

---

## 3. Complete Feature Overview

### Pricing, Profit Margin & Discount Calculator
- **Forward & Reverse Calculations:** Enter Cost Price + Freight/Landing + Overhead and solve either **Forward Margin** (from List Price), **Required List Price** (for a target Profit Margin %, Markup %, or Fixed `₹` Profit).
- **Stacked Discounts:** Primary Trade Discount (`%` or flat `₹`) + Secondary Cash Discount (`%`).
- **Indian GST Inclusive / Exclusive Billing:** Auto-computes Base Price, Taxable Value, CGST+SGST or IGST, Compensation Cess, Payment Gateway fees, Net Profit per unit, and Break-Even Units.
- **Marketplace Channels & 3-Tier Pricing:** Compare real take-home margins across **Direct Website/Store, Amazon India, Flipkart, and Meesho** (including Marketplace Commissions, Closing Fees, Shipping, TCS/TDS, and 18% GST ITC on fees) plus Retail / Wholesale / VIP 3-tier price tables.

### Indian GST & Invoicing Suite
- **Customers & Vendors (Party Master):** Save parties with 15-character **GSTIN validation**, automatic State detection, MSME/Udyam 43B(h) vendor tracking, `0–30 / 31–60 / 60+` day overdue aging, and printable Party Statements.
- **Auto Intra-State vs Inter-State GST:** Selecting a Party automatically picks **Intra-State (CGST + SGST)** when their State matches yours, or **Inter-State (IGST)** otherwise.
- **Quotations & 1-Click Invoice Conversion:** Issue Estimates/Quotes without affecting P&L, stock, or GST, then convert won quotes to Tax Invoices in one click.
- **GST Credit Notes & Debit Notes:** Issue Sales Returns (restoring FIFO stock and reducing Output GST) or Purchase Returns.
- **Printable GST Tax Invoices with Offline Scannable UPI QR Code:** Generates clean A4 Tax Invoices with a locally generated UPI Payment QR (`upi://pay?...`), HSN/SAC tax breakup table, Indian Rupee amount in words (`Lakhs` / `Crores`), and WhatsApp reminder link.
- **GSTR-1 / GSTR-3B & HSN Summary:** B2B, B2CL, B2CS breakdown plus Input Tax Credit (ITC) and Reverse Charge (RCM) tracking.

### Indian Corporate, Firm & Proprietor Income Tax Engine
- Compare and estimate annual Income Tax + Advance Tax quarterly schedule (`15 Jun / 15 Sep / 15 Dec / 15 Mar`):
  - **Sec 115BAA** (22% Corporate Tax + 10% Surcharge + 4% Cess = `25.168%`)
  - **Sec 115BAB** (15% New Manufacturing Company)
  - **Old / Regular Domestic Company (25% / 30%)**
  - **LLP / Partnership Firm (30%)**
  - **Proprietorship / Individual — New Regime Sec 115BAC** (with Sec 87A zero-tax rebate up to ₹12L) & **Old Regime** (80C, 80D, 80CCD(1B), 24(b))
  - **Presumptive Taxation:** Sec 44AD (6% digital / 8% cash) & Sec 44ADA (50% professional)
  - **Additional Shields:** Sec 80JJAA Employment Deduction, Sec 80-IAC Startup Tax Holiday, and Written-Down-Value (WDV) Depreciation Shield.

### Cash-Flow Forecasting, Inventory FIFO & Automation
- **30 / 60 / 90-Day Cash-Flow Forecast:** Estimates runway including expected receivables collection, payables due, recurring fixed expenses, and net GST outflow.
- **Recurring Monthly Expenses:** Schedule rent, salaries, hosting, and retainers; post all due bills in one click.
- **1-Click Bank CSV Reconciliation:** Upload bank statement CSVs, match amounts automatically, and click **Mark Paid** or **Post Entry**.
- **FIFO Inventory & SKU Quadrant:** Batch-level FIFO cost consumption, low-stock alerts, 1-click Auto-Restock Purchase Order, and 4-quadrant product margin/volume classification.

---

## 4. Data Safety, Backups & Encryption

- **Data File Location:** Stored locally on your computer as `finaccount_data.json` inside your installation folder (or `%AppData%\FinAccountPro\finaccount_data.json` if installed in a read-only system folder).
- **Zero Cloud Lock-in:** Everything stays private on your PC unless you intentionally start your own tunnel.
- **Atomic Writes & Daily Snapshots:** Every save writes to a temp file before replacing cleanly, and the `backups\` folder automatically maintains daily snapshots (`auto_daily_YYYY-MM-DD.json`) for 14 days.
- **AES-256-GCM Encrypted Backups:** Download password-protected `.json` backups from the Web UI and restore them anytime.

---

## 5. Uninstalling Cleanly

You can uninstall anytime just like any standard Windows application:
- Open **Windows Settings -> Apps -> Installed apps** -> search **FinAccount Pro India** -> click **Uninstall**; OR
- Open **Start Menu -> FinAccount Pro India -> Uninstall FinAccount Pro**.

*(Note: You can choose to export a backup first if you want to keep your accounting records.)*

---

## 6. For Developers — Package Contents & Building from Source

```text
fin-account-pro/
├── FinAccountPro.exe        # Compiled Windows x64 Desktop Application (.NET 4.x)
├── runtime/node.exe         # Bundled portable Node.js x64 runtime for zero-setup Web UI
├── web/                     # Local HTTP server (server.js), engine.js, qr.js & UI (public/)
├── src/                     # C# 5 WinForms source (Models, AccountingEngine, MainForm, Dialogs, etc.)
├── tests/                   # C# unit test runner (TestRunner.cs)
├── installer/               # Native Setup Wizard & Uninstaller source code
├── build.ps1                # Full build & automated test script
└── README.md                # This guide
```

To rebuild `FinAccountPro.exe` and run all unit tests on Windows (uses built-in `.NET 4.0 csc.exe`, zero external SDKs required):
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
& .\runtime\node.exe .\web\test_web.js
```
