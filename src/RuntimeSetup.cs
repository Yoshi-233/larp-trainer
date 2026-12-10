// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace LarpTrainer {
    internal static class RuntimeSetup {
        internal const string Hook = "ViceHook.dll", Plugin = "Kerosene.asi";
        const string LegacyHook = "895899F745180FC138B4AB8BCC58932351713369DE11974540F043591551E9B8";
        const string LegacyPlugin = "1AB4710E6AE6E04E4AAD586390A3679F56899317B2D21463847E42EE47E20145";

        const string HookHash = "BECFED30AB81B0C15228C0E2239DA8719F4DDD421BAACF4A21E88857A420DD36";
        const string StockPlugin = "F04C2167785F5DB2A87C5D74ABF32A1324BBD65EC05A0CA7735394CDB024FBDD";
        const string PluginHash = RuntimeHashes.Plugin;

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
        internal static string Hash(string path) {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create()) {
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
            }
        }
        static void VerifyBinary(string path, string expected) {
            if (Hash(path) != expected) throw Conflict(path);
        }
        static IOException Conflict(string path) {
            return new IOException(Ui.Text("检测到不同版本的组件，请退出游戏并备份移走冲突文件后重试：") + path);
        }
        // The published beta can have a different build hash even with the same native sources.
        static bool PreviousPlugin(string hash) {
            const string publishedBeta = "6D555A6E854441C8F824328051D8B20B45D45DBEE0BEE80EE277DD3786FDA18D";
            return hash != PluginHash && (hash == LegacyPlugin || hash == StockPlugin || hash == publishedBeta);
        }
        static void CheckExisting(string dir, bool manual) {
            foreach (var name in new[] { Hook, Plugin }) {
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw Conflict(path);
                    string hash = Hash(path);
                    if (name == Hook ? hash != HookHash && hash != LegacyHook :
                        hash != PluginHash && !PreviousPlugin(hash)) throw Conflict(path);
                }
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

            string parent = Path.GetDirectoryName(target);
            CheckDirectory(parent); CheckDirectory(target);
            Directory.CreateDirectory(parent);
            string stage = Path.Combine(parent, ".trainer-setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            bool keepBackups = false;
            try {
                var names = Unpack(stage);
                if (!Directory.Exists(target)) { Directory.Move(stage, target); return true; }
                var added = new List<string>();
                var replaced = new Dictionary<string,string>();
                var legacy = new Dictionary<string,string>(StringComparer.Ordinal);
                using (var reader = new StreamReader(typeof(RuntimeSetup).Assembly.GetManifestResourceStream("LarpTrainer.LegacyAssets"))) {
                    string line;
                    while ((line = reader.ReadLine()) != null) if (line.Length > 65) legacy.Add(line.Substring(65),line.Substring(0,64));
                }
                try {
                    foreach (string name in names) {
                        string dest = Path.Combine(target, name);
                        var dir = new DirectoryInfo(Path.GetDirectoryName(dest));
                        for (var d = dir; d != null && !string.Equals(d.FullName, parent, StringComparison.OrdinalIgnoreCase); d = d.Parent)
                            CheckDirectory(d.FullName);
                        if (File.Exists(dest)) {
                            if ((File.GetAttributes(dest) & FileAttributes.ReparsePoint) != 0) throw Conflict(dest);
                            string prior;
                            bool binary = name == Hook || name == Plugin;
                            if (!binary && !legacy.ContainsKey(name)) continue;
                            prior = Hash(dest);
                            bool replace = name == Hook ? prior == LegacyHook :
                                name == Plugin ? PreviousPlugin(prior) : legacy[name] == prior;
                            if (replace) {
                                string backup = Path.Combine(stage,"previous",name);
                                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                                File.Replace(Path.Combine(stage,name), dest, backup);
                                replaced.Add(dest,backup);
                            } else if (binary && prior != (name == Hook ? HookHash : PluginHash)) throw Conflict(dest);
                            continue;
                        }
                        Directory.CreateDirectory(dir.FullName);
                        File.Move(Path.Combine(stage, name), dest);
                        added.Add(dest);
                    }
                    return added.Count != 0 || replaced.Count != 0;
                } catch {
                    keepBackups = true;
                    try {
                        foreach (var pair in replaced) File.Replace(pair.Value,pair.Key,null);
                        foreach (string path in added) File.Delete(path);
                        keepBackups = false;
                    } catch (Exception restoreError) {
                        throw new IOException("Component rollback: " + stage,restoreError);
                    }
                    throw;
                }
            } finally {
                if (!keepBackups && Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }
    }
}
