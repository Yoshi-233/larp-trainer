// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading.Tasks;

namespace LarpTrainer {
    internal static class Companion {
        internal const string Version = "3.4.5";
        const string Archive = "Menyoo-DX12-v3.4.5-Windows-x64";
        const string Digest = "57ABB7FD1E4BB7A1322911FCB42C1E7F6EC2FD934420E5366078FDB8F162BC7E";
        internal static string Expand(string zipFile, string emptyDir) {
            if (RuntimeSetup.Hash(zipFile) != Digest) throw new InvalidDataException("Menyoo DX12 SHA-256 mismatch.");
            using (var file = File.OpenRead(zipFile))
            using (var zip = new ZipArchive(file,ZipArchiveMode.Read)) {
                foreach (var entry in zip.Entries) {
                    if (entry.Name.Length == 0) continue;
                    string name = entry.FullName;
                    if (!name.StartsWith(Archive + "/",StringComparison.Ordinal) ||
                        name.IndexOfAny(new[] { ':','\\' }) >= 0 ||
                        Array.Exists(name.Split('/'), part => part == ".." || part == "." || part.Length == 0))
                        throw new InvalidDataException("Invalid Menyoo package entry.");
                    string path = Path.Combine(emptyDir,name);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var input = entry.Open())
                    using (var output = new FileStream(path,FileMode.CreateNew,FileAccess.Write)) input.CopyTo(output);
                }
            }
            string installer = Path.Combine(emptyDir,Archive,"scripts","install.ps1");
            if (!File.Exists(installer)) throw new InvalidDataException("Official installer missing.");
            return installer;
        }
        internal static async Task Install(string gameRoot) {
            string install = RuntimeSetup.SelectedExe(gameRoot);
            if (install == null) throw new IOException(Panel.B("Choose the LARP launcher folder first.","请先选择 LARP 启动器目录。"));
            string stage = Path.Combine(Path.GetTempPath(),"larp-menyoo-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {
                string zip = Path.Combine(stage,"upstream.zip");
                using (var web = new WebClient()) {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    web.Headers["User-Agent"] = "LARP-Trainer/0.4.0-beta";
                    await web.DownloadFileTaskAsync(new Uri("https://github.com/joeplenty/menyoo-dx12/releases/download/v3.4.5/" + Archive + ".zip"),zip);
                }
                string script = await Task.Run(() => Expand(zip,stage));
                // Both paths are local Windows filenames. No command interpreter parses gameRoot.
                string root = Path.Combine(Path.GetFullPath(gameRoot),".");
                var start = new ProcessStartInfo {
                    FileName = Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments = "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + script + "\" -SkipBuild -GameDir \"" + root + "\"",
                    WorkingDirectory = Path.GetDirectoryName(script), UseShellExecute = false
                };
                await Task.Run(delegate {
                    using (var installer = Process.Start(start)) {
                        installer.WaitForExit();
                        if (installer.ExitCode != 0) throw new IOException("Menyoo installer exit " + installer.ExitCode);
                    }
                });
            } finally { if (Directory.Exists(stage)) Directory.Delete(stage,true); }
        }
    }
}
