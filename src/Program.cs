using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace FinAccountPro
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                if (Environment.OSVersion.Version.Major >= 6)
                {
                    SetProcessDPIAware();
                }
            }
            catch
            {
                // Manifest handles DPI awareness on newer Windows
            }

            if (args != null && args.Length > 0 && string.Equals(args[0], "--webui", StringComparison.OrdinalIgnoreCase))
            {
                LaunchWebUi(true);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        private static bool IsPortOpen(string host, int port, int timeoutMs)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(host, port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(timeoutMs);
                    if (!ok) return false;
                    client.EndConnect(ar);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void LaunchWebUi(bool showErrorDialog)
        {
            try
            {
                if (!IsPortOpen("127.0.0.1", 3840, 200))
                {
                    string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                    string serverJs = Path.Combine(baseDir, "web", "server.js");
                    if (File.Exists(serverJs))
                    {
                        string bundledNode = Path.Combine(baseDir, "runtime", "node.exe");
                        string rootNode = Path.Combine(baseDir, "node.exe");
                        string nodeExe = File.Exists(bundledNode)
                            ? bundledNode
                            : (File.Exists(rootNode) ? rootNode : "node.exe");

                        ProcessStartInfo psi = new ProcessStartInfo
                        {
                            FileName = nodeExe,
                            Arguments = "\"" + serverJs + "\"",
                            WorkingDirectory = Path.Combine(baseDir, "web"),
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            WindowStyle = ProcessWindowStyle.Hidden
                        };
                        Process.Start(psi);

                        for (int i = 0; i < 20; i++)
                        {
                            Thread.Sleep(150);
                            if (IsPortOpen("127.0.0.1", 3840, 150)) break;
                        }
                    }
                    else if (showErrorDialog)
                    {
                        MessageBox.Show("Web UI files were not found in " + Path.Combine(baseDir, "web"), "FinAccount Pro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                Process.Start("http://localhost:3840");
            }
            catch (Exception ex)
            {
                if (showErrorDialog)
                {
                    MessageBox.Show("Unable to launch Web UI: " + ex.Message, "FinAccount Pro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
