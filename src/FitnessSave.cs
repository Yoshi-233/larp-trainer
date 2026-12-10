// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace LarpTrainer {
    internal sealed class FitnessSave {
        readonly string root, data, character, selection;
        internal bool IsCollection { get { return selection != "training"; } }
        internal readonly int Session;
        internal readonly string Name;

        internal FitnessSave(Game game, ulong player, string mode) {
            selection = mode;
            if (player != 0x257E5BAC && player != 0x2FE5AF54) throw new IOException(Ui.Text("请先切换到杰森或露西娅。"));
            character = player == 0x257E5BAC ? "jason" : "lucia";
            Name = player == 0x257E5BAC ? "杰森" : "露西娅";
            Session = game.Id;
            root = game.Root;
            string custom = Environment.GetEnvironmentVariable("LARP_DATA_DIR");
            string bundled = Path.Combine(root,"data");
            string standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"larp","data");
            if (!string.IsNullOrWhiteSpace(custom)) data = Path.GetFullPath(custom);
            else if (File.Exists(Path.Combine(root,"bin","launch.ps1")) || Directory.Exists(Path.Combine(bundled,"7952987A","saves"))) data = bundled;
            else data = standard;
            if (!File.Exists(Path.Combine(root, "game-dir.txt")) || !Directory.Exists(Path.Combine(data,"7952987A","saves")))
                throw new IOException(Ui.Text("找不到此 LARP 的游戏目录或自动存档目录。自定义安装请给面板设置同一 LARP_DATA_DIR。"));
        }
        static string Quote(string value) {
            if (value.IndexOf('"') >= 0) throw new IOException(Ui.Text("路径含无效字符。"));
            return "\"" + value.TrimEnd('\\') + "\"";
        }
        static void Extract(string dir, string file, bool bom) {
            using (var input = typeof(FitnessSave).Assembly.GetManifestResourceStream("LarpTrainer." + file))
            using (var output = new FileStream(Path.Combine(dir,file),FileMode.CreateNew)) {
                if (input == null) throw new IOException(Ui.Text("训练组件缺失。"));
                if (bom) { byte[] preamble = Encoding.UTF8.GetPreamble(); output.Write(preamble,0,preamble.Length); }
                input.CopyTo(output);
            }
        }
        internal async Task<string> Apply() {
            string dir = Path.Combine(Path.GetTempPath(),"LarpTrainer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try {
                Extract(dir,"FitnessSave.ps1",true);
                if (IsCollection) {
                    Extract(dir,"story_collectibles.py",false); Extract(dir,"python.zip",false); Extract(dir,"garage.zip",false);
                } else Extract(dir,"fitness.cjs",false);
                var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe")) {
                    Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File " +
                        Quote(Path.Combine(dir,"FitnessSave.ps1")) + " -GameRoot " + Quote(root) + " -DataRoot " + Quote(data) + " -Character " + character + " -Mode " + selection + " -Language " + Ui.Code,
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                };
                using (var process = Process.Start(start)) {
                    Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
                    await Task.WhenAll(output,error).ConfigureAwait(false);
                    process.WaitForExit();
                    if (process.ExitCode != 0) throw new IOException(error.Result.Trim());
                    return output.Result.Trim();
                }
            } finally { Directory.Delete(dir,true); }
        }
    }
}
