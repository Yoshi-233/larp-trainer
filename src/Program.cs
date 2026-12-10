// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("LARP Trainer")]
[assembly: AssemblyProduct("larp-trainer")]
[assembly: AssemblyVersion("0.4.0.0")]
[assembly: AssemblyFileVersion("0.4.0.0")]
[assembly: AssemblyInformationalVersion("0.4.0-rc")]
namespace LarpTrainer {
    internal static class Program {
        [STAThread]
        static int Main(string[] args) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 1 && args[0] == "--smoke-test") {
                string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                string settings = Path.Combine(dir, "panel.cfg");
                try {
                    // A 0.2.0 configuration with a bank balance above the wallet limit.
                    var legacy = new[] { dir, "1", "123456", "2", "1", "3", "17", "68" };
                    File.WriteAllLines(settings, legacy);
                    using (var panel = new Panel(settings, false)) {
                        panel.Show(); Application.DoEvents();
                        var tools = (ComboBox)panel.Controls.Find("BetaTools",true)[0];
                        if (tools.Items.Count != Panel.Catalogue.Count || tools.Items.Count < 50) return 8;
                        tools.SelectedIndex = 12;
                        var language = (ComboBox)panel.Controls.Find("Language", true)[0];
                        var master = (Button)panel.Controls.Find("Action21", true)[0];
                        language.SelectedIndex = 0;
                        master.PerformClick();
                        foreach (int index in new[] { 1, 0, 1 }) {
                            language.SelectedIndex = index;
                            if (tools.SelectedIndex != 12 || tools.Text != Panel.Catalogue[12].ToString()) return 9;
                            foreach (int key in new[] {0,1,2,3,4,5,6,7,8,9,11,12,13,14,15,16,17,18,21,22,23,24,25,26}) {
                                var controls = panel.Controls.Find("Action"+key,true);
                                if (controls.Length != 1 || !(controls[0] is Button) || controls[0].AccessibleName != (string)controls[0].Tag) return 1;
                            }
                            if (!panel.Controls.Find("Action0", true)[0].Text.Contains(index == 0 ? "Invincibility" : "无敌")) return 1;
                            if (!panel.Controls.Find("Action22", true)[0].Text.Contains(index == 0 ? "waypoint" : "导航点")) return 1;
                            if (!panel.Controls.Find("Action26", true)[0].Text.Contains(index == 0 ? "collectibles" : "收集品")) return 1;
                            if (!master.Text.Contains(index == 0 ? "Paused" : "已暂停")) return 1;
                            var saved = File.ReadAllLines(settings);
                            if (saved.Length != 9 || saved[8] != (index == 0 ? "en" : "zh-CN")) return 1;
                            for (int i = 0; i < legacy.Length; i++) if (saved[i] != legacy[i]) return 1;
                        }
                        foreach (string name in new[] {"Runtime.zip","FitnessSave.ps1","fitness.cjs","story_collectibles.py","garage.zip","python.zip"})
                            if (typeof(Program).Assembly.GetManifestResourceInfo("LarpTrainer."+name) == null) return 1;
                        if (!panel.Visible || !panel.Text.Contains(Application.ProductVersion)) return 1;
                    }
                    Ui.Chinese = false;
                    using (var reopened = new Panel(settings, false)) {
                        if (((ComboBox)reopened.Controls.Find("Language",true)[0]).SelectedIndex != 1) return 1;
                        return reopened.Controls.Find("Action0",true)[0].Text.Contains("无敌") ? 0 : 1;
                    }
                } finally { Directory.Delete(dir,true); }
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
