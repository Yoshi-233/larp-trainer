// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("LARP Trainer")]
[assembly: AssemblyProduct("larp-trainer")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]
namespace LarpTrainer {
    internal static class Program {
        [STAThread]
        static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 1 && args[0] == "--smoke-test") {
                using (var panel = new Panel(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "test.cfg"))) {
                    panel.Show(); Application.DoEvents();
                    foreach (int key in new[] {0,1,2,3,4,5,6,7,8,9,11,12,13,14,15,16,17,18,21}) {
                        var controls = panel.Controls.Find("Action"+key,true);
                        if (controls.Length != 1 || !(controls[0] is Button) || controls[0].AccessibleName != (string)controls[0].Tag) return 1;
                    }
                    foreach (string name in new[] {"Runtime.zip","FitnessSave.ps1","fitness.cjs"})
                        if (typeof(Program).Assembly.GetManifestResourceInfo("LarpTrainer."+name) == null) return 1;
                    return panel.Visible && panel.Text.Contains(Application.ProductVersion) ? 0 : 1;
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
