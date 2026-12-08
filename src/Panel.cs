// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LarpTrainer {
    internal static class Chime {
        // Three short original PCM tones. Keep their streams alive for async playback.
        static readonly SoundPlayer[] players = { Make(640, 925), Make(660, 395), Make(820, 820) };
        static SoundPlayer Make(double start, double end) {
            const int rate = 22050, count = 3500;
            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + count * 2);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(count * 2);
            double phase = 0;
            for (int i = 0; i < count; i++) {
                double t = (double)i / count;
                phase += 2 * Math.PI * (start + (end - start) * t) / rate;
                w.Write((short)(12500 * Math.Min(1, i / 80.0) * Math.Exp(-5 * t) * Math.Sin(phase)));
            }
            w.Flush(); stream.Position = 0;
            var player = new SoundPlayer(stream); player.Load();
            return player;
        }
        internal static void Play(int tone) { try { players[tone].Play(); } catch (InvalidOperationException) {} }
    }

    internal sealed class Panel : Form {
        readonly Button prepare;
        bool preparing;
        bool? hookLoaded;
        long nextModuleCheck;
        readonly string settingsFile;
        readonly TextBox folder = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        readonly ComboBox account = Choice(Actions.Accounts), bond = Choice(Actions.Bonds),
            role = Choice(new[] { "杰森", "露西娅" }), profile = Choice(Actions.Profiles);
        readonly NumericUpDown amount = new NumericUpDown { Minimum = 1, Maximum = 20000, Value = 10000, ThousandsSeparator = true, Width = 125 };
        readonly Label status = new Label { AutoSize = true, MaximumSize = new Size(690, 0) };
        readonly Label detected = new Label { AutoSize = true, MaximumSize = new Size(690, 0) };
        readonly Label switches = new Label { AutoSize = true };
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 25 };
        readonly bool[] held = new bool[10];
        bool busy, god, ammo, floor, focusLock, active = true, masterDown, closing;
        string godOwner, ammoOwner, floorOwner;
        int checkedSession, session, floorAccount, floorAmount;
        long nextRefresh;
        static readonly Stopwatch clock = Stopwatch.StartNew();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
        static ComboBox Choice(string[] labels) {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145 };
            box.Items.AddRange(labels); box.SelectedIndex = 0; return box;
        }
        static FlowLayoutPanel Row(params Control[] controls) {
            var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0, 2, 0, 2) };
            row.Controls.AddRange(controls); return row;
        }
        static Label Caption(string s) { return new Label { Text = s, AutoSize = true, Margin = new Padding(2, 7, 5, 2) }; }
        static Button Button(string name, Action click) {
            var b = new Button { Text = name, AutoSize = true }; b.Click += delegate { click(); }; return b;
        }
        internal Panel(string file) {
            settingsFile = file;
            Text = "LARP Trainer  ·  0.1.1";
            Font = new Font("Microsoft YaHei UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(760, 500); MinimumSize = new Size(600, 450);
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(17), ColumnCount = 1 };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(page);
            var path = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Fill };
            path.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); path.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); path.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            path.Controls.Add(folder); path.Controls.Add(Button("选择 LARP 目录", Browse));
            prepare = Button("准备运行组件", PrepareRuntime);
            path.Controls.Add(prepare);
            page.Controls.Add(path);
            page.Controls.Add(detected);
            page.Controls.Add(Caption("键盘快捷键   ·   打开 Num Lock，切回游戏后使用"));
            page.Controls.Add(Caption("Num 0    无敌开关                 Num 1    无限弹匣开关"));
            page.Controls.Add(Caption("Num 2    应用目标余额           Num 3    自动补足余额开关"));
            page.Controls.Add(Caption("Num 4–7  预留：每日无氧、有氧、饥饿、疲劳（待实现）"));
            page.Controls.Add(Caption("Num 8    清除当前警星           Num 9    当前允许的最高警星"));
            page.Controls.Add(Caption("Alt + Num 1    应用好感度      Alt + Num 2    应用犯罪侧写"));
            page.Controls.Add(Caption("Alt + Num 3    回满专注          Alt + Num 4    自动补充专注开关"));
            page.Controls.Add(Caption("Ctrl + Alt + Home    暂停 / 恢复快捷键和自动补充"));
            page.Controls.Add(Row(Caption("好感度"), bond, Caption("犯罪侧写"), role, profile));
            page.Controls.Add(Row(Caption("目标账户"), account, Caption("目标余额"), amount));
            page.Controls.Add(switches); page.Controls.Add(status);
            page.Controls.Add(Caption("游戏组件 Kerosene / ViceHook　·　角色机制参考 worldsmith by worldsmithh"));
            LoadSettings(); UpdateLimit(); Flags();
            account.SelectedIndexChanged += delegate { UpdateLimit(); Save(); };
            amount.ValueChanged += delegate { Save(); };
            foreach (var box in new[] {bond,role,profile}) box.SelectedIndexChanged += delegate { Save(); };
            detected.Text = "正在检测已启动的 LARP…";
            status.Text = "第一次使用请点「准备运行组件」，再正常启动游戏。";
            timer.Tick += delegate { TickKeys(); }; timer.Start();
            FormClosing += OnClose;
        }
        void UpdateLimit() { amount.Maximum = account.SelectedIndex == 0 ? 20000 : 999999999; }
        async void PrepareRuntime() {
            if (preparing || busy || closing) return;
            preparing = true; prepare.Enabled = false;
            status.Text = "正在校验并准备内置组件…";
            try {
                string exe = detectedPath ?? RuntimeSetup.SelectedExe(folder.Text);
                string userMods = RuntimeSetup.UserMods;
                bool added = await Task.Run(() => RuntimeSetup.Prepare(exe, userMods));
                nextCheck = nextModuleCheck = 0;
                string path = RuntimeSetup.Resolve(exe, userMods);
                status.Text = (added ? "已准备组件。" : "已找到配套组件。") +
                    (gamePid == 0 ? "现在可以启动 LARP。" : "请查看上方的本次加载状态。") + " 位置：" + path;
            } catch (Exception ex) { status.Text = "准备失败。" + ex.Message; }
            finally { preparing = false; prepare.Enabled = true; }
        }
        void Browse() {
            if (preparing || busy || god || ammo || floor || focusLock) { status.Text = "请先关闭已启用的功能，再切换目录。"; return; }
            using (var pick = new FolderBrowserDialog { Description = "选择包含 bin 和 mods 的 LARP 根目录", SelectedPath = folder.Text }) {
                if (pick.ShowDialog(this) != DialogResult.OK) return;
                folder.Text = pick.SelectedPath; Save();
            }
        }
        void LoadSettings() {
            if (!File.Exists(settingsFile)) { folder.Text = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar); return; }
            try {
                var x = File.ReadAllLines(settingsFile);
                if (x.Length != 6) return;
                folder.Text = x[0];
                account.SelectedIndex = Index(x[1], account.Items.Count); UpdateLimit();
                decimal n; if (decimal.TryParse(x[2], out n)) amount.Value = Math.Max(1, Math.Min(amount.Maximum, n));
                bond.SelectedIndex = Index(x[3],4); role.SelectedIndex = Index(x[4],2); profile.SelectedIndex = Index(x[5],4);
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        static int Index(string x, int count) { int i; return int.TryParse(x, out i) && i >= 0 && i < count ? i : 0; }
        void Save() {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                var tmp = settingsFile + ".new";
                File.WriteAllLines(tmp, new[] {folder.Text, account.SelectedIndex.ToString(), amount.Value.ToString("0"), bond.SelectedIndex.ToString(), role.SelectedIndex.ToString(), profile.SelectedIndex.ToString()});
                if (File.Exists(settingsFile)) File.Replace(tmp, settingsFile, null); else File.Move(tmp, settingsFile);
            } catch (IOException ex) { status.Text = ex.Message; } catch (UnauthorizedAccessException ex) { status.Text = ex.Message; }
        }
        void Flags() {
            switches.Text = string.Format("快捷键 {0}    无敌 {1}    无限弹匣 {2}    自动补钱 {3}    自动专注 {4}",
                active ? "启用" : "暂停", god ? "开" : "关", ammo ? "开" : "关", floor ? "开" : "关", focusLock ? "开" : "关");
        }
        void Reset() { checkedSession = 0; session = 0; god = ammo = floor = focusLock = false; Flags(); }
        string gameRoot, detectedPath, launcherVersion; uint gamePid; long nextCheck;
        bool hasLab;
        async void Identify(string path, uint pid) {
            string version;
            try { version = await Task.Run(() => Game.IdentifyBuild(path)); }
            catch (IOException) { version = "无法读取启动器版本"; }
            catch (UnauthorizedAccessException) { version = "无法读取启动器版本"; }
            if (!IsDisposed && gamePid == pid && detectedPath == path) {
                launcherVersion = version;
                ShowDetection();
            }
        }
        void ShowDetection() {
            string info;
            if (!hasLab) info = "请点「准备运行组件」。首次准备完成后，保存进度并重启游戏。";
            else if (hookLoaded == false) info = "已找到组件，当前游戏尚未加载 ViceHook。初次安装请保存进度并重启游戏。";
            else if (hookLoaded == true) info = "本次游戏已加载 ViceHook，进入故事模式后按键检查游戏回执。";
            else info = "已找到组件。进入故事模式后按键检查游戏回执。";
            detected.Text = "LARP " + launcherVersion + "  ·  " + info;
        }
        void TickKeys() {
            uint fg = Game.ForegroundPid();
            bool master = Down(0x11) && Down(0x12) && Down(0x24);
            bool ctrl = Down(0x11), alt = Down(0x12), shift = Down(0x10);
            int press = -1;
            for (int i = 0; i < held.Length; i++) {
                bool now = Down(0x60 + i); if (now && !held[i]) press = i; held[i] = now;
            }
            bool toggleMaster = master && !masterDown; masterDown = master;
            long nowMs = clock.ElapsedMilliseconds;
            if (nowMs >= nextCheck || gameRoot != folder.Text) {
                gameRoot = folder.Text; nextCheck = nowMs + 1000;
                try {
                    using (var g = Game.Find(gameRoot, true)) {
                        uint pid = (uint)g.Id;
                        bool changed = gamePid != pid || detectedPath != g.Exe;
                        gamePid = pid; detectedPath = g.Exe;
                        folder.Text = gameRoot = g.Root;
                        hasLab = g.HasLab;
                        if (changed) {
                            launcherVersion = "正在识别版本…";
                            hookLoaded = null; nextModuleCheck = 0;
                            Identify(g.Exe, pid);
                        }
                        if (hasLab && hookLoaded != true && nowMs >= nextModuleCheck) {
                            hookLoaded = g.HookLoaded(); nextModuleCheck = nowMs + 3000;
                        }
                        ShowDetection();
                    }
                } catch (IOException ex) {
                    gamePid = 0; hasLab = false; hookLoaded = null; detectedPath = null; detected.Text = ex.Message;
                }
                if (!busy && session != 0 && gamePid != session) Reset();
            }
            if (fg == 0 || fg != gamePid || !hasLab || hookLoaded == false || preparing || busy || closing) return;
            if (toggleMaster) { active = !active; Flags(); Chime.Play(active ? 0 : 1); return; }
            if (!active) return;
            if (press >= 0 && !shift && !ctrl) {
                if ((!alt && (press <= 3 || press >= 8)) || (alt && press >= 1 && press <= 4)) Run(alt ? 10 + press : press);
            } else if ((floor || focusLock) && nowMs >= nextRefresh) Run(20);
        }
        async void Run(int key) {
            if (busy) return;
            busy = true; nextRefresh = clock.ElapsedMilliseconds + 3500;
            int acct = account.SelectedIndex, target = (int)amount.Value, b = bond.SelectedIndex, r = role.SelectedIndex, p = profile.SelectedIndex;
            try {
                using (var game = Game.Find(folder.Text, false, (int)gamePid)) {
                    if (Game.ForegroundPid() != (uint)game.Id) return;
                    if (session != game.Id) Reset();
                    session = game.Id;
                    var lab = new Lab(game.Mods, game.Running);
                    int sound = 2; string result = "";
                    bool newGod = god, newAmmo = ammo, newFloor = floor, newFocus = focusLock;
                    await Task.Run(delegate {
                        // Probe the actual game and live actor before submitting a mutation.
                        if (checkedSession != game.Id) lab.CheckVersion();
                        string actor = Actions.Actor(lab.Exchange());
                        switch (key) {
                            case 0: newGod = !god; if (newGod || Actions.Exists(lab,godOwner)) Actions.God(lab,newGod,newGod ? actor : godOwner); if (newGod) godOwner = actor; sound = newGod ? 0 : 1; result = "无敌状态已读回。"; break;
                            case 1: newAmmo = !ammo; if (newAmmo || Actions.Exists(lab,ammoOwner)) Actions.Ammo(lab,newAmmo,newAmmo ? actor : ammoOwner); if (newAmmo) ammoOwner = actor; sound = newAmmo ? 0 : 1; result = "无限弹匣指令已执行。"; break;
                            case 2: Actions.Cash(lab,acct,target); result = Actions.Accounts[acct] + "余额已确认 " + target.ToString("N0"); break;
                            case 3:
                                newFloor = !floor; if (newFloor) floorOwner = actor; if (newFloor && Actions.Balance(lab,acct) < target) Actions.Cash(lab,acct,target);
                                sound = newFloor ? 0 : 1; result = newFloor ? "将余额补到 " + Actions.Accounts[acct] + " " + target.ToString("N0") : "自动补钱已关闭。"; break;
                            case 8: case 9: Actions.Stars(lab,key == 9); result = "警星已读回。"; break;
                            case 11: Actions.Bond(lab,b); result = "好感度已确认 " + Actions.Bonds[b]; break;
                            case 12: Actions.Profile(lab,r,p); result = (r == 0 ? "杰森" : "露西娅") + "的犯罪侧写已确认 " + Actions.Profiles[p]; break;
                            case 13: Actions.Focus(lab); result = "专注已补充。"; break;
                            case 14: newFocus = !focusLock; if (newFocus) Actions.Focus(lab); sound = newFocus ? 0 : 1; result = newFocus ? "自动补充专注已开启。" : "自动补充专注已关闭。"; break;
                            case 20:
                                if (floor && actor != floorOwner) throw new IOException("角色已切换，请为当前角色重新启用自动补钱。");
                                if (floor && Actions.Balance(lab,floorAccount) < floorAmount) Actions.Cash(lab,floorAccount,floorAmount);
                                if (focusLock) Actions.Focus(lab);
                                break;
                        }
                    });
                    checkedSession = game.Id;
                    god = newGod; ammo = newAmmo; floor = newFloor; focusLock = newFocus;
                    if (key == 3 && floor) { floorAccount = acct; floorAmount = target; }
                    if (key != 20) { status.Text = result; Chime.Play(sound); }
                }
            } catch (Exception ex) {
                if (key == 20) { floor = focusLock = false; status.Text = "自动补充已暂停。" + ex.Message; }
                else status.Text = ex.Message;
            } finally { busy = false; Flags(); nextRefresh = clock.ElapsedMilliseconds + 3500; }
        }
        async void OnClose(object sender, FormClosingEventArgs e) {
            if (preparing) { e.Cancel = true; status.Text = "正在准备运行组件，请稍候。"; return; }
            if (closing) { e.Cancel = true; return; }
            if (busy) { e.Cancel = true; status.Text = "请等待本次游戏回执，再关闭窗口。"; return; }
            if (!god && !ammo) return;
            e.Cancel = true; closing = true; timer.Stop();
            try {
                using (var g = Game.Find(folder.Text, false, session)) {
                    if (g.Id == session) {
                        var lab = new Lab(g.Mods, g.Running);
                        await Task.Run(delegate { lab.Exchange(); if (god && Actions.Exists(lab,godOwner)) Actions.God(lab,false,godOwner); if (ammo && Actions.Exists(lab,ammoOwner)) Actions.Ammo(lab,false,ammoOwner); });
                    }
                }
            } catch (Exception ex) {
                if (MessageBox.Show(this, "游戏未确认还原。退出后可重启游戏复位。\n" + ex.Message + "\n仍然退出？","LARP Trainer",MessageBoxButtons.YesNo) != DialogResult.Yes) {
                    closing = false; timer.Start(); return;
                }
            }
            Reset(); closing = false; BeginInvoke(new Action(Close));
        }
    }
}
