using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FinAccountProSetup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool silent = false;
            string silentDir = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "/S", StringComparison.OrdinalIgnoreCase))
                {
                    silent = true;
                }
                else if (args[i].StartsWith("/D=", StringComparison.OrdinalIgnoreCase))
                {
                    silentDir = args[i].Substring(3).Trim('"');
                }
            }

            if (silent)
            {
                string target = string.IsNullOrEmpty(silentDir) ? InstallEngine.GetDefaultInstallDir() : silentDir;
                try
                {
                    InstallEngine.PerformInstall(target, false, false, false, null);
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.Message);
                    return 1;
                }
            }

            Application.Run(new WizardForm());
            return 0;
        }
    }

    internal delegate void ProgressCallback(int percent, string message);

    internal static class InstallEngine
    {
        private const string PayloadResourceName = "FinAccountProSetup.payload.zip";

        public static string GetDefaultInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FinAccountPro");
        }

        public static void PerformInstall(
            string targetDir,
            bool desktopDesktopShortcut,
            bool desktopWebShortcut,
            bool startMenuAndRegistry,
            ProgressCallback onProgress)
        {
            if (string.IsNullOrEmpty(targetDir))
            {
                throw new ArgumentException("Installation folder cannot be empty.");
            }

            Report(onProgress, 4, "Preparing installation folder...");
            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            // Close any running instance from the target directory before overwriting
            StopProcessesInDir(targetDir);

            Report(onProgress, 10, "Extracting application & offline Web UI runtime...");
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream(PayloadResourceName))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("Embedded installer payload is missing.");
                }
                using (ZipArchive archive = new ZipArchive(resStream, ZipArchiveMode.Read))
                {
                    int total = Math.Max(1, archive.Entries.Count);
                    for (int i = 0; i < archive.Entries.Count; i++)
                    {
                        ZipArchiveEntry entry = archive.Entries[i];
                        string relPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        string destPath = Path.GetFullPath(Path.Combine(targetDir, relPath));

                        // Path traversal guard
                        if (!destPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            if (!Directory.Exists(destPath)) Directory.CreateDirectory(destPath);
                            continue;
                        }

                        string parent = Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                        {
                            Directory.CreateDirectory(parent);
                        }

                        // Never overwrite existing user financial data during reinstall/upgrade
                        if (string.Equals(entry.Name, "finaccount_data.json", StringComparison.OrdinalIgnoreCase) &&
                            File.Exists(destPath))
                        {
                            continue;
                        }

                        using (Stream entryStream = entry.Open())
                        using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            entryStream.CopyTo(fs);
                        }

                        int pct = 10 + (int)Math.Round(((i + 1) / (double)total) * 72.0);
                        Report(onProgress, pct, "Installing: " + relPath);
                    }
                }
            }

            string exePath = Path.Combine(targetDir, "FinAccountPro.exe");
            string icoPath = Path.Combine(targetDir, "app.ico");
            string readmePath = Path.Combine(targetDir, "README.txt");
            if (!File.Exists(readmePath)) readmePath = Path.Combine(targetDir, "README.md");
            string uninstallPath = Path.Combine(targetDir, "Uninstall.exe");

            if (desktopDesktopShortcut)
            {
                Report(onProgress, 86, "Creating Desktop shortcut (Desktop App)...");
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(
                    Path.Combine(desktop, "FinAccount Pro India.lnk"),
                    exePath,
                    "",
                    targetDir,
                    "FinAccount Pro India - Desktop Accounting & GST Suite",
                    File.Exists(icoPath) ? icoPath : exePath);
            }

            if (desktopWebShortcut)
            {
                Report(onProgress, 90, "Creating Desktop shortcut (Web UI)...");
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(
                    Path.Combine(desktop, "FinAccount Pro Web UI.lnk"),
                    exePath,
                    "--webui",
                    targetDir,
                    "Open FinAccount Pro India Modern Web UI in Browser",
                    File.Exists(icoPath) ? icoPath : exePath);
            }

            if (startMenuAndRegistry)
            {
                Report(onProgress, 94, "Creating Start Menu shortcuts...");
                string smFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "FinAccount Pro India");
                if (!Directory.Exists(smFolder)) Directory.CreateDirectory(smFolder);

                CreateShortcut(
                    Path.Combine(smFolder, "FinAccount Pro India.lnk"),
                    exePath,
                    "",
                    targetDir,
                    "FinAccount Pro India Desktop Application",
                    File.Exists(icoPath) ? icoPath : exePath);

                CreateShortcut(
                    Path.Combine(smFolder, "FinAccount Pro Web UI.lnk"),
                    exePath,
                    "--webui",
                    targetDir,
                    "Open FinAccount Pro India Web UI (Offline Browser Mode)",
                    File.Exists(icoPath) ? icoPath : exePath);

                if (File.Exists(readmePath))
                {
                    CreateShortcut(
                        Path.Combine(smFolder, "User Guide (README).lnk"),
                        readmePath,
                        "",
                        targetDir,
                        "FinAccount Pro India User Guide",
                        null);
                }

                if (File.Exists(uninstallPath))
                {
                    CreateShortcut(
                        Path.Combine(smFolder, "Uninstall FinAccount Pro.lnk"),
                        uninstallPath,
                        "",
                        targetDir,
                        "Uninstall FinAccount Pro India",
                        null);
                }

                Report(onProgress, 97, "Registering in Windows Apps & Features...");
                RegisterUninstaller(targetDir, exePath, icoPath, uninstallPath);
            }

            Report(onProgress, 100, "Installation completed cleanly!");
        }

        private static void Report(ProgressCallback cb, int pct, string msg)
        {
            if (cb != null) cb(pct, msg);
        }

        private static void StopProcessesInDir(string dir)
        {
            string[] names = new string[] { "FinAccountPro", "node" };
            for (int n = 0; n < names.Length; n++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(names[n]);
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try
                        {
                            string p = procs[i].MainModule != null ? procs[i].MainModule.FileName : "";
                            if (!string.IsNullOrEmpty(p) && p.IndexOf(dir, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                procs[i].Kill();
                                Thread.Sleep(150);
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }

        private static void CreateShortcut(string lnkPath, string targetPath, string args, string workDir, string desc, string iconPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
            if (!string.IsNullOrEmpty(args))
            {
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
            }
            if (!string.IsNullOrEmpty(desc))
            {
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
            }
            if (!string.IsNullOrEmpty(iconPath))
            {
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconPath + ", 0" });
            }
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        private static void RegisterUninstaller(string installDir, string exePath, string icoPath, string uninstallPath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FinAccountProIndia"))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "FinAccount Pro India (v4.0)");
                    key.SetValue("DisplayVersion", "4.0.0");
                    key.SetValue("Publisher", "FinAccount Pro India");
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("DisplayIcon", File.Exists(icoPath) ? icoPath : exePath);
                    key.SetValue("UninstallString", "\"" + uninstallPath + "\"");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("EstimatedSize", 102400, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }

    internal sealed class WizardForm : Form
    {
        private readonly Panel[] _pages = new Panel[4];
        private int _pageIndex = 0;

        private TextBox _txtPath;
        private CheckBox _chkDeskApp, _chkDeskWeb, _chkStartMenu;
        private ProgressBar _progress;
        private Label _lblProgressMsg;
        private RadioButton _rbLaunchDesktop, _rbLaunchWeb, _rbLaunchNone;
        private CheckBox _chkOpenReadme;
        private Button _btnBack, _btnNext, _btnCancel;

        public WizardForm()
        {
            Text = "FinAccount Pro India v4.0 — Setup Wizard";
            Size = new Size(640, 470);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5f);

            BuildLayout();
            ShowPage(0);
        }

        private void BuildLayout()
        {
            // Header Banner
            Panel header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 82,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(24, 16, 24, 14)
            };
            Label lblTitle = new Label
            {
                Text = "FinAccount Pro India v4.0",
                Font = new Font("Segoe UI Semibold", 15f),
                ForeColor = Color.White,
                Left = 24, Top = 14, Width = 560, Height = 30
            };
            Label lblSub = new Label
            {
                Text = "Complete Offline Business Accounting, Indian GST, Pricing & Tax Suite",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Left = 24, Top = 46, Width = 560, Height = 20
            };
            header.Controls.Add(lblSub);
            header.Controls.Add(lblTitle);

            // Footer Navigation
            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.White
            };
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(226, 232, 240)))
                {
                    e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            _btnBack = new Button { Text = "< Back", Left = 310, Top = 13, Width = 92, Height = 32, FlatStyle = FlatStyle.Flat };
            _btnBack.Click += delegate { if (_pageIndex > 0) ShowPage(_pageIndex - 1); };

            _btnNext = new Button
            {
                Text = "Next >",
                Left = 410, Top = 13, Width = 104, Height = 32,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _btnNext.FlatAppearance.BorderSize = 0;
            _btnNext.Click += OnNextClicked;

            _btnCancel = new Button { Text = "Cancel", Left = 522, Top = 13, Width = 90, Height = 32, FlatStyle = FlatStyle.Flat };
            _btnCancel.Click += delegate
            {
                if (MessageBox.Show("Exit FinAccount Pro Setup?", "Confirm Exit", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    Close();
                }
            };

            footer.Controls.AddRange(new Control[] { _btnBack, _btnNext, _btnCancel });

            Panel body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(26, 20, 26, 14) };

            BuildWelcomePage(body);
            BuildOptionsPage(body);
            BuildInstallingPage(body);
            BuildFinishPage(body);

            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(header);
        }

        private void BuildWelcomePage(Panel body)
        {
            Panel p = new Panel { Dock = DockStyle.Fill };
            Label h = new Label
            {
                Text = "Welcome to FinAccount Pro India Setup",
                Font = new Font("Segoe UI Semibold", 13f),
                ForeColor = Color.FromArgb(15, 23, 42),
                Left = 0, Top = 4, Width = 570, Height = 28
            };
            Label info = new Label
            {
                Text =
                    "This wizard will install FinAccount Pro India on your computer in less than 10 seconds.\r\n\r\n" +
                    "What gets installed:\r\n" +
                    "  • Desktop App (FinAccountPro.exe) — Fast native Windows accounting interface\r\n" +
                    "  • Modern Web UI (localhost:3840) — Bundled offline browser experience & mobile view\r\n" +
                    "  • Indian GST & Tax Suite — CGST/SGST/IGST, UPI QR Invoices, Quotes, Sec 115BAA/BAC\r\n" +
                    "  • 100% Private Local Storage — Your data stays safely on your PC (no subscriptions)\r\n\r\n" +
                    "No technical setup or internet connection is required after installation.\r\nClick Next to choose your preferences.",
                ForeColor = Color.FromArgb(51, 65, 85),
                Left = 0, Top = 42, Width = 570, Height = 220
            };
            p.Controls.AddRange(new Control[] { h, info });
            body.Controls.Add(p);
            _pages[0] = p;
        }

        private void BuildOptionsPage(Panel body)
        {
            Panel p = new Panel { Dock = DockStyle.Fill };
            Label h = new Label
            {
                Text = "Choose Install Location & Shortcuts",
                Font = new Font("Segoe UI Semibold", 12.5f),
                ForeColor = Color.FromArgb(15, 23, 42),
                Left = 0, Top = 4, Width = 570, Height = 26
            };

            Label lblDir = new Label
            {
                Text = "Destination Folder (per-user install, no Administrator password needed):",
                ForeColor = Color.FromArgb(71, 85, 105),
                Left = 0, Top = 40, Width = 560, Height = 20
            };

            _txtPath = new TextBox
            {
                Text = InstallEngine.GetDefaultInstallDir(),
                Left = 0, Top = 64, Width = 472, Height = 26
            };

            Button btnBrowse = new Button { Text = "Browse...", Left = 482, Top = 62, Width = 88, Height = 28, FlatStyle = FlatStyle.Flat };
            btnBrowse.Click += delegate
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _txtPath.Text;
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                    {
                        _txtPath.Text = Path.Combine(fbd.SelectedPath, "FinAccountPro");
                    }
                }
            };

            _chkDeskApp = new CheckBox { Text = "Create Desktop shortcut for FinAccount Pro Desktop App", Checked = true, Left = 0, Top = 114, Width = 560, Height = 24 };
            _chkDeskWeb = new CheckBox { Text = "Create Desktop shortcut for Modern Web UI (Opens in browser)", Checked = true, Left = 0, Top = 144, Width = 560, Height = 24 };
            _chkStartMenu = new CheckBox { Text = "Add Start Menu shortcuts & register in Windows Apps (Recommended)", Checked = true, Left = 0, Top = 174, Width = 560, Height = 24 };

            Label lblReq = new Label
            {
                Text = "Disk space required: ~98 MB (includes standalone offline Web UI runtime & sample database).",
                ForeColor = Color.FromArgb(100, 116, 139),
                Left = 0, Top = 224, Width = 560, Height = 20
            };

            p.Controls.AddRange(new Control[] { h, lblDir, _txtPath, btnBrowse, _chkDeskApp, _chkDeskWeb, _chkStartMenu, lblReq });
            body.Controls.Add(p);
            _pages[1] = p;
        }

        private void BuildInstallingPage(Panel body)
        {
            Panel p = new Panel { Dock = DockStyle.Fill };
            Label h = new Label
            {
                Text = "Installing FinAccount Pro India...",
                Font = new Font("Segoe UI Semibold", 12.5f),
                ForeColor = Color.FromArgb(15, 23, 42),
                Left = 0, Top = 16, Width = 570, Height = 26
            };

            _progress = new ProgressBar { Left = 0, Top = 64, Width = 570, Height = 26, Minimum = 0, Maximum = 100 };
            _lblProgressMsg = new Label
            {
                Text = "Starting installation...",
                ForeColor = Color.FromArgb(71, 85, 105),
                Left = 0, Top = 102, Width = 570, Height = 40
            };

            p.Controls.AddRange(new Control[] { h, _progress, _lblProgressMsg });
            body.Controls.Add(p);
            _pages[2] = p;
        }

        private void BuildFinishPage(Panel body)
        {
            Panel p = new Panel { Dock = DockStyle.Fill };
            Label h = new Label
            {
                Text = "Setup Complete! FinAccount Pro India is ready.",
                Font = new Font("Segoe UI Semibold", 13f),
                ForeColor = Color.FromArgb(22, 163, 74),
                Left = 0, Top = 8, Width = 570, Height = 28
            };
            Label info = new Label
            {
                Text = "You can switch anytime between the Desktop App and Modern Web UI — both stay automatically synced.",
                ForeColor = Color.FromArgb(51, 65, 85),
                Left = 0, Top = 42, Width = 570, Height = 36
            };

            _rbLaunchDesktop = new RadioButton { Text = "Launch FinAccount Pro Desktop App now (Recommended)", Checked = true, Left = 0, Top = 96, Width = 550, Height = 26 };
            _rbLaunchWeb = new RadioButton { Text = "Launch Modern Web UI in Browser now (http://localhost:3840)", Left = 0, Top = 128, Width = 550, Height = 26 };
            _rbLaunchNone = new RadioButton { Text = "Do not launch now (just close wizard)", Left = 0, Top = 160, Width = 550, Height = 26 };
            _chkOpenReadme = new CheckBox { Text = "Open User Guide (README.txt)", Checked = false, Left = 0, Top = 204, Width = 400, Height = 24 };

            p.Controls.AddRange(new Control[] { h, info, _rbLaunchDesktop, _rbLaunchWeb, _rbLaunchNone, _chkOpenReadme });
            body.Controls.Add(p);
            _pages[3] = p;
        }

        private void ShowPage(int idx)
        {
            _pageIndex = idx;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = (i == idx);
            }
            _btnBack.Visible = (idx == 1);
            _btnCancel.Visible = (idx != 3);
            if (idx == 0)
            {
                _btnNext.Enabled = true;
                _btnNext.Text = "Next >";
            }
            else if (idx == 1)
            {
                _btnNext.Enabled = true;
                _btnNext.Text = "Install";
            }
            else if (idx == 2)
            {
                _btnNext.Enabled = false;
                _btnCancel.Enabled = false;
            }
            else if (idx == 3)
            {
                _btnNext.Enabled = true;
                _btnNext.Text = "Finish";
            }
        }

        private void OnNextClicked(object sender, EventArgs e)
        {
            if (_pageIndex == 0)
            {
                ShowPage(1);
                return;
            }
            if (_pageIndex == 1)
            {
                StartInstallation();
                return;
            }
            if (_pageIndex == 3)
            {
                string dir = _txtPath.Text.Trim();
                string exe = Path.Combine(dir, "FinAccountPro.exe");
                string readme = Path.Combine(dir, "README.txt");
                try
                {
                    if (_chkOpenReadme.Checked && File.Exists(readme))
                    {
                        Process.Start(readme);
                    }
                    if (_rbLaunchDesktop.Checked && File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = dir });
                    }
                    else if (_rbLaunchWeb.Checked && File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo { FileName = exe, Arguments = "--webui", WorkingDirectory = dir });
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Installed cleanly, but could not auto-launch: " + ex.Message, "FinAccount Pro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                Close();
            }
        }

        private void StartInstallation()
        {
            string targetDir = _txtPath.Text.Trim();
            bool dApp = _chkDeskApp.Checked;
            bool dWeb = _chkDeskWeb.Checked;
            bool sm = _chkStartMenu.Checked;

            ShowPage(2);

            Thread worker = new Thread(delegate()
            {
                try
                {
                    InstallEngine.PerformInstall(targetDir, dApp, dWeb, sm, delegate(int pct, string msg)
                    {
                        if (IsDisposed) return;
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _progress.Value = Math.Max(0, Math.Min(100, pct));
                            _lblProgressMsg.Text = msg;
                        });
                    });

                    BeginInvoke((MethodInvoker)delegate
                    {
                        ShowPage(3);
                    });
                }
                catch (Exception ex)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show("Installation failed: " + ex.Message, "Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        _btnCancel.Enabled = true;
                        ShowPage(1);
                    });
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }
    }
}
