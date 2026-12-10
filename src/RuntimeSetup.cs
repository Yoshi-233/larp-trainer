// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace LarpTrainer {
    internal static class RuntimeSetup {
        internal const string Hook = "ViceHook.dll", Plugin = "Kerosene.asi";
        const string HookHash = "895899F745180FC138B4AB8BCC58932351713369DE11974540F043591551E9B8";
        const string PluginHash = "1AB4710E6AE6E04E4AAD586390A3679F56899317B2D21463847E42EE47E20145";

        internal static string UserMods {
            get {
                string local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
                if (string.IsNullOrEmpty(local)) local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(local, "larp", "mods");
            }
        }
        internal static string SelectedExe(string root) {
            if (string.IsNullOrEmpty(root)) return null;
            string bin = Path.Combine(root, "bin", "larp.exe");
            if (File.Exists(bin)) return bin;
            string flat = Path.Combine(root, "larp.exe");
            return File.Exists(flat) ? flat : null;
        }
        internal static string Resolve(string exe, string userMods) {
            if (!string.IsNullOrEmpty(exe)) {
                var dir = new FileInfo(exe).Directory;
                foreach (var parent in new[] { dir.Parent, dir }) {
                    if (parent == null) continue;
                    var mods = Path.Combine(parent.FullName, "mods");
                    if (File.Exists(Path.Combine(mods, Hook)) || File.Exists(Path.Combine(mods, Plugin))) return mods;
                }
            }
            return userMods;
        }
        static void VerifyBinary(string path, string expected) {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create()) {
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != expected)
                    throw new IOException(Ui.Text("检测到不同版本的组件，请退出游戏并备份移走冲突文件后重试：") + path);
            }
        }
        static void CheckExisting(string dir, bool manual) {
            foreach (var name in new[] { Hook, Plugin }) {
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) VerifyBinary(path, name == Hook ? HookHash : PluginHash);
                else if (manual) throw new IOException(Ui.Format("已有手动安装缺少 {0}。请补全该安装或备份移走残留组件后重试：{1}", name, dir));
            }
        }
        static List<string> Unpack(string stage) {
            var data = new List<string>();
            using (var stream = typeof(RuntimeSetup).Assembly.GetManifestResourceStream("LarpTrainer.Runtime.zip")) {
                if (stream == null) throw new InvalidDataException(Ui.Text("此 EXE 缺少运行组件，请重新下载。"));
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read)) {
                    foreach (var entry in zip.Entries) {
                        string name = entry.FullName;
                        if (name.IndexOfAny(new[] { '\\', ':' }) >= 0 || name.StartsWith("/") ||
                            Array.Exists(name.Split('/'), part => part.Length == 0 || part == "." || part == ".."))
                            throw new InvalidDataException(Ui.Text("组件路径无效：") + name);
                        if (name != Hook && name != Plugin) {
                            if (!name.StartsWith("Kerosene/", StringComparison.Ordinal)) throw new InvalidDataException(name);
                            data.Add(name);
                        }
                        string file = Path.Combine(stage, name);
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        using (var input = entry.Open())
                        using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write)) input.CopyTo(output);
                    }
                }
            }
            VerifyBinary(Path.Combine(stage, Hook), HookHash);
            VerifyBinary(Path.Combine(stage, Plugin), PluginHash);
            // Publish data before the two files that LARP discovers at startup.
            data.Add(Plugin); data.Add(Hook);
            return data;
        }
        // Protect existing mods, including configurations, and never follow directory junctions during a merge.
        static void CheckDirectory(string dir) {
            if (Directory.Exists(dir) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(Ui.Text("该目录通过链接指向其他位置，请检查后手动准备组件：") + dir);
        }
        internal static bool Prepare(string exe, string userMods) {
            string target = Resolve(exe, userMods);
            bool manual = !string.Equals(Path.GetFullPath(target), Path.GetFullPath(userMods), StringComparison.OrdinalIgnoreCase);
            CheckExisting(target, manual);
            if (manual) return false;
            string parent = Path.GetDirectoryName(userMods);
            CheckDirectory(parent); CheckDirectory(userMods);
            Directory.CreateDirectory(parent);
            string stage = Path.Combine(parent, ".trainer-setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {
                var names = Unpack(stage);
                if (!Directory.Exists(target)) { Directory.Move(stage, target); return true; }
                var added = new List<string>();
                try {
                    foreach (string name in names) {
                        string dest = Path.Combine(target, name);
                        var dir = new DirectoryInfo(Path.GetDirectoryName(dest));
                        for (var d = dir; d != null && !string.Equals(d.FullName, parent, StringComparison.OrdinalIgnoreCase); d = d.Parent)
                            CheckDirectory(d.FullName);
                        if (File.Exists(dest)) continue;
                        Directory.CreateDirectory(dir.FullName);
                        File.Move(Path.Combine(stage, name), dest);
                        added.Add(dest);
                    }
                    return added.Count != 0;
                } catch {
                    foreach (string path in added) File.Delete(path);
                    throw;
                }
            } finally {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }
    }
}
