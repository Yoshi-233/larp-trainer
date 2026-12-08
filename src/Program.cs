// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("LARP Trainer")]
[assembly: AssemblyProduct("larp-trainer")]
[assembly: AssemblyVersion("0.1.1.0")]
[assembly: AssemblyFileVersion("0.1.1.0")]
[assembly: AssemblyInformationalVersion("0.1.1")]
namespace LarpTrainer {
    internal static class Program {
        [STAThread]
        static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 1 && args[0] == "--smoke-test") {
                using (var panel = new Panel(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "test.cfg"))) {
                    panel.Show(); Application.DoEvents();
                    return panel.Visible && panel.Text.Contains("0.1.1") && typeof(Program).Assembly.GetManifestResourceInfo("LarpTrainer.Runtime.zip") != null ? 0 : 1;
                }
            }
            bool owner;
            using (var singleton = new Mutex(true, @"Local\Yoshi233.LarpTrainer", out owner)) {
                if (!owner) return 0;
                string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LarpTrainer", "panel.cfg");
                Application.Run(new Panel(settings));
            }
            return 0;
        }
    }
}
