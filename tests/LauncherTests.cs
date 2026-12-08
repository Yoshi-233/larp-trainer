// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using LarpTrainer;

class LauncherTests {
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
    static void Main(string[] args) {
        if (args.Length == 1 && args[0] == "--fixture") { Thread.Sleep(30000); return; }

        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("LOCALAPPDATA", Path.Combine(root, "profile"));
        string bin = Path.Combine(root, "bin");
        Directory.CreateDirectory(bin);
        string exe = Path.Combine(bin, "larp.exe");
        try {
            File.Copy(Assembly.GetExecutingAssembly().Location, exe);
            using (var p = Process.Start(new ProcessStartInfo(exe, "--fixture") { UseShellExecute = false })) {
                try {
                    using (var g = Game.Find("no selected directory", true, p.Id)) {
                        Check(g.Id == p.Id && g.Root == root, "Stock process was not found");
                        Check(g.Running() && !g.HasLab, "Stock game must be detectable without a lab");
                        Check(Game.IdentifyBuild(g.Exe) == "未收录的构建", "Unknown launcher was misidentified");
                    }
                    try {
                        using (Game.Find(Path.Combine(root, "other"), false, p.Id)) {}
                        throw new Exception("A different installation matched in exact mode");
                    } catch (IOException) {}
                    Check(!Directory.Exists(Path.Combine(root, "mods")), "Discovery changed the game directory");
                } finally {
                    if (!p.HasExited) p.Kill();
                    p.WaitForExit();
                }
            }
            Console.WriteLine("Running launcher detection passed (Windows process fixture, no game plugins).");
        } finally { Directory.Delete(root, true); }
    }
}
