using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FinAccountProUninstaller
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool silent = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "/S", StringComparison.OrdinalIgnoreCase)) silent = true;
            }

            string installDir = Path.GetDirectoryName(Application.ExecutablePath);
            if (silent)
            {
                RunUninstall(installDir, true);
                return;
            }

            Application.Run(new UninstallForm(installDir));
        }

        public static void RunUninstall(string installDir, bool keepData)
        {
            // 1. Stop running FinAccountPro or local node server from installDir
            try
            {
                Process[] procs = Process.GetProcessesByName("FinAccountPro");
                for (int i = 0; i < procs.Length; i++)
                {
                    try { procs[i].Kill(); } catch { }
                }
            }
            catch { }

            try
            {
                Process[] nodes = Process.GetProcessesByName("node");
                for (int i = 0; i < nodes.Length; i++)
                {
                    try
                    {
                        string path = nodes[i].MainModule != null ? nodes[i].MainModule.FileName : "";
                        if (!string.IsNullOrEmpty(path) && path.IndexOf(installDir, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            nodes[i].Kill();
                        }
                    }
                    catch { }
                }
            }
            catch { }

            // 2. Preserve user data if requested
            if (keepData)
            {
                try
                {
                    string safeDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                        "FinAccountPro_SavedData");
                    string dataFile = Path.Combine(installDir, "finaccount_data.json");
                    string backupSrc = Path.Combine(installDir, "backups");
                    if (File.Exists(dataFile) || Directory.Exists(backupSrc))
                    {
                        if (!Directory.Exists(safeDir)) Directory.CreateDirectory(safeDir);
                        if (File.Exists(dataFile))
                        {
                            File.Copy(dataFile, Path.Combine(safeDir, "finaccount_data.json"), true);
                        }
                        if (Directory.Exists(backupSrc))
                        {
                            string backupDst = Path.Combine(safeDir, "backups");
                            if (!Directory.Exists(backupDst)) Directory.CreateDirectory(backupDst);
                            string[] bfiles = Directory.GetFiles(backupSrc);
                            for (int i = 0; i < bfiles.Length; i++)
                            {
                                File.Copy(bfiles[i], Path.Combine(backupDst, Path.GetFileName(bfiles[i])), true);
                            }
                        }
                    }
                }
                catch { }
            }

            // 3. Remove Desktop & Start Menu shortcuts
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string[] desktopLinks = new string[]
                {
                    Path.Combine(desktop, "FinAccount Pro India.lnk"),
                    Path.Combine(desktop, "FinAccount Pro Web UI.lnk")
                };
                for (int i = 0; i < desktopLinks.Length; i++)
                {
                    if (File.Exists(desktopLinks[i])) File.Delete(desktopLinks[i]);
                }

                string startMenu = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "FinAccount Pro India");
                if (Directory.Exists(startMenu))
                {
                    Directory.Delete(startMenu, true);
                }
            }
            catch { }

            // 4. Remove Registry Uninstall entry
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FinAccountProIndia",
                    false);
            }
            catch { }

            // 5. Schedule deferred cleanup of installDir so running Uninstall.exe can exit first
            try
            {
                string cmdArgs = string.Format("/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{0}\"", installDir);
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = cmdArgs,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch { }
        }
    }

    internal sealed class UninstallForm : Form
    {
        private readonly string _installDir;
        private readonly CheckBox _chkKeepData;

        public UninstallForm(string installDir)
        {
            _installDir = installDir;
            Text = "Uninstall FinAccount Pro India v4.0";
            Size = new Size(460, 240);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            Label lblTitle = new Label
            {
                Text = "Remove FinAccount Pro India v4.0?",
                Font = new Font("Segoe UI Semibold", 12.5f),
                ForeColor = Color.FromArgb(15, 23, 42),
                Left = 22, Top = 18, Width = 400, Height = 26
            };

            Label lblInfo = new Label
            {
                Text = "This will uninstall FinAccount Pro Desktop, the Web UI runtime, and shortcuts from:\r\n" + installDir,
                ForeColor = Color.FromArgb(71, 85, 105),
                Left = 22, Top = 50, Width = 400, Height = 44
            };

            _chkKeepData = new CheckBox
            {
                Text = "Keep a safe copy of my accounting data in Documents\\FinAccountPro_SavedData",
                Checked = true,
                Left = 22, Top = 104, Width = 405, Height = 36
            };

            Button btnCancel = new Button
            {
                Text = "Cancel",
                Left = 236, Top = 154, Width = 88, Height = 32,
                FlatStyle = FlatStyle.Flat
            };
            btnCancel.Click += delegate { Close(); };

            Button btnUninstall = new Button
            {
                Text = "Uninstall",
                Left = 334, Top = 154, Width = 92, Height = 32,
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnUninstall.FlatAppearance.BorderSize = 0;
            btnUninstall.Click += delegate
            {
                btnUninstall.Enabled = false;
                btnCancel.Enabled = false;
                Program.RunUninstall(_installDir, _chkKeepData.Checked);
                MessageBox.Show("FinAccount Pro India has been uninstalled.", "Uninstall Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            };

            Controls.AddRange(new Control[] { lblTitle, lblInfo, _chkKeepData, btnCancel, btnUninstall });
        }
    }
}
