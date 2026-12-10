// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using LarpTrainer;

class RuntimeTests {
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Main() {
        string root = Path.Combine(Path.GetTempPath(), "larp-trainer-" + Guid.NewGuid().ToString("N"));
        string exe = Path.Combine(root, "game", "bin", "larp.exe");
        string user = Path.Combine(root, "user", "larp", "mods");
        string gameMods = Path.Combine(root, "game", "mods");
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            File.WriteAllText(exe, "fixture");
            Check(RuntimeSetup.SelectedExe(Path.Combine(root, "game")) == exe, "launcher path");
            Check(RuntimeSetup.Prepare(null, user), "clean installation before LARP starts");
            Check(RuntimeSetup.Resolve(exe, user) == user && !Directory.Exists(gameMods), "per-user installation");
            string data = Path.Combine(user, "Kerosene");
            Check(File.Exists(Path.Combine(data, "banner.png")) && File.Exists(Path.Combine(data, "licenses", "ViceHook-NOTICE.md")), "missing assets");
            Check(Directory.GetFiles(user).Length == 2 && Directory.GetDirectories(user).Length == 1, "unexpected top-level components");
            Check(Directory.GetFiles(user, "*.dll", SearchOption.AllDirectories).Length == 1, "unexpected loader");
            string ownData = Path.Combine(data, "vehicles.txt");
            File.WriteAllText(ownData, "custom");
            File.WriteAllText(Path.Combine(user, "other.asi"), "other");
            Check(!RuntimeSetup.Prepare(exe, user) && File.ReadAllText(ownData) == "custom", "repeat installation");
            File.Delete(Path.Combine(user, RuntimeSetup.Hook));
            Check(RuntimeSetup.Prepare(exe, user) && File.ReadAllText(Path.Combine(user, "other.asi")) == "other", "partial repair");
            Directory.CreateDirectory(gameMods);
            string manualHook = Path.Combine(gameMods, RuntimeSetup.Hook);
            File.Copy(Path.Combine(user, RuntimeSetup.Hook), manualHook);
            try { RuntimeSetup.Prepare(exe, user); throw new Exception("partial higher-priority installation accepted"); }
            catch (IOException) {}
            File.Copy(Path.Combine(user, RuntimeSetup.Plugin), Path.Combine(gameMods, RuntimeSetup.Plugin));
            Check(RuntimeSetup.Resolve(exe, user) == gameMods && RuntimeSetup.Prepare(exe, user) && !RuntimeSetup.Prepare(exe, user), "repair then reuse manual installation");
            File.WriteAllText(manualHook, "different version");
            try { RuntimeSetup.Prepare(exe, user); throw new Exception("overwrote manual runtime"); }
            catch (IOException) {}
            Check(File.ReadAllText(manualHook) == "different version", "changed manual runtime");
            Directory.Delete(gameMods, true);
            string hook = Path.Combine(user, RuntimeSetup.Hook);
            File.WriteAllText(hook, "custom runtime");
            try { RuntimeSetup.Prepare(exe, user); throw new Exception("overwrote pinned-name mismatch"); }
            catch (IOException) {}
            Check(File.ReadAllText(hook) == "custom runtime", "changed user runtime");
            Check(Directory.GetDirectories(Path.GetDirectoryName(user)).Length == 1, "staging residue");
            Console.WriteLine("Offline install, repeat, repair, path precedence, conflict and data preservation passed.");
        } finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
