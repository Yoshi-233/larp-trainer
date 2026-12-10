// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace LarpTrainer {
    internal sealed class Game : IDisposable {
        internal readonly string Root, Exe;
        readonly Process process;
        internal int Id { get { return process.Id; } }
        internal string Mods { get { return RuntimeSetup.Resolve(Exe, RuntimeSetup.UserMods); } }
        internal bool HasLab {
            get {
                return File.Exists(Path.Combine(Mods, "Kerosene.asi"))
                    && File.Exists(Path.Combine(Mods, "ViceHook.dll"));
            }
        }

        internal bool? HookLoaded() {
            try {
                string expected = Path.Combine(Mods, RuntimeSetup.Hook);
                foreach (ProcessModule module in process.Modules) {
                    if (string.Equals(module.FileName, expected, StringComparison.OrdinalIgnoreCase)) return true;
                }
                return false;
            } catch (Win32Exception) { return null; } catch (InvalidOperationException) { return null; }
        }

        Game(Process p, string path) {
            process = p;
            Exe = path;
            var parent = new FileInfo(path).Directory;
            Root = parent.Parent != null && parent.Name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                ? parent.Parent.FullName : parent.FullName;
        }

        internal static Game Find(string preferredRoot, bool discover, int requiredPid = 0) {
            var candidates = new List<Game>();
            Game selected = null;
            try {
                foreach (var p in Process.GetProcessesByName("larp")) {
                    bool retained = false;
                    try {
                        if (requiredPid != 0 && p.Id != requiredPid) continue;
                        string path = p.MainModule.FileName;
                        if (!string.Equals(Path.GetFileName(path), "larp.exe", StringComparison.OrdinalIgnoreCase))
                            continue;
                        candidates.Add(new Game(p, path));
                        retained = true;
                    } catch (Win32Exception) {} catch (InvalidOperationException) {}
                    finally {
                        if (!retained) p.Dispose();
                    }
                }
                var matches = candidates.FindAll(g => string.Equals(g.Root, preferredRoot, StringComparison.OrdinalIgnoreCase));
                if (matches.Count == 1) selected = matches[0];
                else if (discover && candidates.Count == 1) selected = candidates[0];
                if (selected != null) return selected;
                if (candidates.Count > 1) throw new IOException(Ui.Text("检测到多个 LARP 实例。请选择正在游玩的目录，同一目录仅保留一个实例。"));
                throw new IOException(Ui.Text("等待 larp.exe。请正常启动游戏，面板会自动识别。"));
            } finally {
                foreach (var g in candidates) if (g != selected) g.Dispose();
            }
        }

        internal static string IdentifyBuild(string exe) {
            // Hash only the launcher file on disk. The game image and saves are never opened here.
            using (var stream = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var hash = SHA256.Create()) {
                string sum = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                switch (sum) {
                    case "81c91bd9cb52651537b29d1d1e05b83b15b553514357d7ad21eeed4db2c8f897": return "1.2.4";
                    case "90c4ca5a645f60d2ff1ea21f04ca2650e14041503b1f17d0179b3998ad86389d": return "1.2.5";
                    case "62d78fe11dd3ae0d8da685df95b7f5a0fdc28ba5f061db7185bb47f948fa77ac": return "1.2.6-rc.1";
                    case "cb992ae9a72b8b2f34d681796bf3fdd59bf88f9ea70cad04a57653709dac1081": return "1.3.1-rc.3";
                    default: return "未收录的构建";
                }
            }
        }

        internal bool Running() { return !process.HasExited; }
        public void Dispose() { process.Dispose(); }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);
        internal static uint ForegroundPid() { uint id; GetWindowThreadProcessId(GetForegroundWindow(), out id); return id; }
    }
}
