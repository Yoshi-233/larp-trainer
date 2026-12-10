// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Collections.Generic;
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

    internal sealed partial class Panel : Form {
        readonly Button prepare;
        bool preparing, changingLanguage;
        readonly List<Action> translateControls = new List<Action>();
        readonly ComboBox language = Choice(new[] { "English", "简体中文" });
        static readonly string[] Roles = { "杰森", "露西娅" };
        bool? hookLoaded;
        long nextModuleCheck;
        readonly string settingsFile;
        readonly TextBox folder = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        readonly ComboBox account = Choice(Actions.Accounts), bond = Choice(Actions.Bonds),
            role = Choice(Roles), profile = Choice(Actions.Profiles);
        readonly NumericUpDown amount = new NumericUpDown { Minimum = 1, Maximum = 20000, Value = 10000, ThousandsSeparator = true, Width = 125 };
        readonly NumericUpDown hunger = NeedInput(), fatigue = NeedInput();
        readonly Label status = new Label { AutoSize = true, MaximumSize = new Size(690, 0) };
        readonly Label detected = new Label { AutoSize = true, MaximumSize = new Size(690, 0) };
        readonly Label switches = new Label { AutoSize = true, MaximumSize = new Size(690, 0) };
        const int Master = 21, Waypoint = 22, ToCoordinates = 23, Mark = 24, Recall = 25, Collect = 26;
        readonly TextBox coordinates = new TextBox { Width = 215 };
        static readonly string[] Collections = { "全部支持的收集类别", "收藏卡（含背包）", "已识别的刊物", "可登记的名表款式" };
        readonly ComboBox collection = Choice(Collections);
        static readonly string[] CollectionModes = { "all", "cards", "magazines", "watches" };
        string bookmark;
        readonly Button[] actions = new Button[Collect + 1];
        int pulseKey = -1;
        long pulseUntil;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 25 };
        readonly bool[] held = new bool[10];
        bool busy, refreshing, god, ammo, floor, focusLock, staminaLock, hidden, active = true, masterDown, closing;
        int pendingKey = -1;
        uint pendingPid, staminaDrain;
        bool pendingButton;
        FitnessSave training;
        bool applyingTraining;
        string godOwner, ammoOwner, floorOwner, hiddenOwner, staminaOwner;
        int checkedSession, session, floorAccount, floorAmount;
        long nextRefresh;
        static readonly Stopwatch clock = Stopwatch.StartNew();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
        static ComboBox Choice(string[] labels) {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145 };
            box.Items.AddRange(labels); box.SelectedIndex = 0; return box;
        }
        static NumericUpDown NeedInput() { return new NumericUpDown { Maximum = 100, Width = 76 }; }
        static FlowLayoutPanel Row(params Control[] controls) {
            var row = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0, 2, 0, 2) };
            row.Controls.AddRange(controls); return row;
        }
        Label Caption(string text) {
            var label = new Label { AutoSize = true, Margin = new Padding(2, 7, 5, 2) };
            translateControls.Add(delegate { label.Text = Ui.Text(text); });
            return label;
        }
        static Button Button(string name, Action click) {
            var b = new Button { Text = name, AutoSize = true }; b.Click += delegate { click(); }; return b;
        }
        void AddAction(TableLayoutPanel grid, int key, string shortcut, string label) {
            var button = Button(shortcut + "    " + label, delegate {
                Submit(key,true);
            });
            button.Name = "Action" + key;
            translateControls.Add(delegate {
                button.AccessibleName = shortcut + "    " + Ui.Text(label);
                button.Tag = button.AccessibleName;
            });
            button.Dock = DockStyle.Fill;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = SystemColors.ControlDark;
            button.UseVisualStyleBackColor = false;
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(6, 1, 2, 1);
            actions[key] = button;
            grid.Controls.Add(button);
        }
        internal Panel(string file, bool monitorGame = true) {
            settingsFile = file;
            Text = "LARP Trainer  ·  " + Application.ProductVersion;
            Font = new Font("Microsoft YaHei UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(780, 630); MinimumSize = new Size(630, 480);
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(17), ColumnCount = 1 };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(page);
            var path = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Fill };
            path.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); path.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); path.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var browse = Button("", Browse);
            path.Controls.Add(folder); path.Controls.Add(browse);
            prepare = Button("", PrepareRuntime);
            translateControls.Add(delegate {
                browse.Text = Ui.Text("选择 LARP 目录");
                prepare.Text = Ui.Text("准备运行组件");
            });
            path.Controls.Add(prepare);
            language.Name = "Language";
            language.AccessibleName = "Language / 语言";
            page.Controls.Add(Row(Caption("Language / 语言"), language));
            page.Controls.Add(path);
            page.Controls.Add(detected);
            page.Controls.Add(Row(Caption("目标账户"), account, Caption("目标余额"), amount));
            page.Controls.Add(Row(Caption("好感度"), bond, Caption("犯罪侧写"), role, profile));
            page.Controls.Add(Row(Caption("饥饿目标"), hunger, Caption("疲劳目标"), fatigue));
            page.Controls.Add(Row(Caption("瞬移坐标 X Y [Z]"), coordinates, Caption("批量收集"), collection));
            page.Controls.Add(Caption("直接点按钮，或在游戏中打开 Num Lock 后按对应快捷键。"));
            var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            AddAction(grid, 0, "Num 0", "无敌");
            AddAction(grid, 1, "Num 1", "无限弹匣");
            AddAction(grid, 2, "Num 2", "应用目标余额");
            AddAction(grid, 3, "Num 3", "自动补足余额");
            AddAction(grid, 4, "Num 4", "登记一组无氧（卧推）");
            AddAction(grid, 5, "Num 5", "登记一组有氧（跑步机）");
            AddAction(grid, 6, "Num 6", "设置饥饿值");
            AddAction(grid, 7, "Num 7", "设置疲劳值");
            AddAction(grid, 8, "Num 8", "清除警星");
            AddAction(grid, 9, "Num 9", "加满当前允许的警星");
            AddAction(grid, 11, "Alt + Num 1", "应用好感度");
            AddAction(grid, 12, "Alt + Num 2", "应用犯罪侧写");
            AddAction(grid, 13, "Alt + Num 3", "回满专注");
            AddAction(grid, 14, "Alt + Num 4", "无限专注（持续补满）");
            AddAction(grid, 15, "Alt + Num 5", "隐身（路人和警察忽略）");
            AddAction(grid, 16, "Alt + Num 6", "力量和有氧满级（下次读档）");
            AddAction(grid, 17, "Alt + Num 7", "消除警方关注");
            AddAction(grid, 18, "Alt + Num 8", "无限体力");
            AddAction(grid, Waypoint, "Ctrl + Num 1", "瞬移到地图导航点");
            AddAction(grid, ToCoordinates, "Ctrl + Num 2", "瞬移到输入坐标");
            AddAction(grid, Mark, "Ctrl + Num 3", "记录当前位置");
            AddAction(grid, Recall, "Ctrl + Num 4", "返回记录点");
            AddAction(grid, Collect, "Ctrl + Num 5", "登记所选收集品（下次读档）");
            AddAction(grid, Master, "Ctrl + Alt + Home", "快捷键和自动补充");
            AddBetaControls(page);
            page.Controls.Add(grid);
            page.Controls.Add(switches); page.Controls.Add(status);
            page.Controls.Add(Caption("游戏组件 Kerosene / ViceHook　·　角色机制参考 worldsmith by worldsmithh"));
            page.Controls.Add(Caption("收集模块改编自 Save Garage，是非官方版本。"));
            page.Controls.Add(Caption("Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)"));
            LoadSettings();
            language.SelectedIndex = Ui.Chinese ? 1 : 0;
            TranslatePanel();
            UpdateLimit();
            language.SelectedIndexChanged += delegate {
                Ui.Chinese = language.SelectedIndex == 1;
                TranslatePanel();
                Save();
                if (gamePid != 0) ShowDetection();
                else detected.Text = Ui.Text("正在检测已启动的 LARP…");
                nextCheck = 0;
                status.Text = applyingTraining ? Ui.Text("正在核验自动存档，请等面板提示完成后再启动。")
                    : preparing ? Ui.Text("正在校验并准备内置组件…") : Ui.Text("界面语言已切换。");
            };
            account.SelectedIndexChanged += delegate { if (!changingLanguage) { UpdateLimit(); Save(); } };
            amount.ValueChanged += delegate { Save(); };
            hunger.ValueChanged += delegate { Save(); }; fatigue.ValueChanged += delegate { Save(); };
            foreach (var box in new[] {bond,role,profile}) box.SelectedIndexChanged += delegate { Save(); };
            detected.Text = Ui.Text("正在检测已启动的 LARP…");
            status.Text = Ui.Text("第一次使用请点「准备运行组件」，再正常启动游戏。");
            timer.Tick += delegate { TickKeys(); };
            if (monitorGame) timer.Start();
            FormClosing += OnClose;
        }
        void TranslatePanel() {
            changingLanguage = true;
            try {
                foreach (var update in translateControls) update();
                TranslateChoices(account, Actions.Accounts);
                TranslateChoices(collection, Collections);
                TranslateChoices(bond, Actions.Bonds);
                TranslateChoices(profile, Actions.Profiles);
                TranslateChoices(role, Roles);
                Flags();
            } finally { changingLanguage = false; }
        }
        static void TranslateChoices(ComboBox box, string[] labels) {
            int selected = box.SelectedIndex;
            box.BeginUpdate();
            try {
                for (int i = 0; i < labels.Length; i++) box.Items[i] = Ui.Text(labels[i]);
                box.SelectedIndex = selected;
            } finally { box.EndUpdate(); }
        }
        void UpdateLimit() { amount.Maximum = account.SelectedIndex == 0 ? 20000 : 999999999; }
        async void PrepareRuntime() {
            if (preparing || busy || closing) return;
            if (RunnerOpen()) { status.Text = B("Save and close LARP before setting up components.","请先保存并退出 LARP，再准备运行组件。"); return; }
            preparing = true; prepare.Enabled = false;
            status.Text = Ui.Text("正在校验并准备内置组件…");
            try {
                string exe = detectedPath ?? RuntimeSetup.SelectedExe(folder.Text);
                string userMods = RuntimeSetup.UserMods;
                bool added = await Task.Run(() => RuntimeSetup.Prepare(exe, userMods));
                nextCheck = nextModuleCheck = 0;
                string path = RuntimeSetup.Resolve(exe, userMods);
                status.Text = (added ? Ui.Text("已准备组件。") : Ui.Text("已找到配套组件。")) +
                    (gamePid == 0 ? Ui.Text("现在可以启动 LARP。") : Ui.Text("请查看上方的本次加载状态。")) + Ui.Text(" 位置：") + path;
            } catch (Exception ex) { status.Text = Ui.Text("准备失败。") + ex.Message; }
            finally { preparing = false; prepare.Enabled = true; }
        }
        void Browse() {
            if (preparing || busy || god || ammo || floor || focusLock || staminaLock || hidden || training != null) { status.Text = Ui.Text("请先关闭已启用的功能并取消待执行的存档操作，再切换目录。"); return; }
            using (var pick = new FolderBrowserDialog { Description = Ui.Text("选择包含 bin 和 mods 的 LARP 根目录"), SelectedPath = folder.Text }) {
                if (pick.ShowDialog(this) != DialogResult.OK) return;
                folder.Text = pick.SelectedPath; Save();
            }
        }
        void LoadSettings() {
            if (!File.Exists(settingsFile)) { folder.Text = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar); return; }
            try {
                var x = File.ReadAllLines(settingsFile);
                if (x.Length < 6) return;
                if (x.Length >= 9 && (x[8] == "en" || x[8] == "zh-CN")) Ui.Chinese = x[8] == "zh-CN";
                folder.Text = x[0];
                account.SelectedIndex = Index(x[1], account.Items.Count); UpdateLimit();
                decimal n; if (decimal.TryParse(x[2], out n)) amount.Value = Math.Max(1, Math.Min(amount.Maximum, n));
                bond.SelectedIndex = Index(x[3],4); role.SelectedIndex = Index(x[4],2); profile.SelectedIndex = Index(x[5],4);
                if (x.Length >= 8) { hunger.Value = Index(x[6],101); fatigue.Value = Index(x[7],101); }
            } catch (IOException) {} catch (UnauthorizedAccessException) {}
        }
        static int Index(string x, int count) { int i; return int.TryParse(x, out i) && i >= 0 && i < count ? i : 0; }
        void Save() {
            if (changingLanguage) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                var tmp = settingsFile + ".new";
                File.WriteAllLines(tmp, new[] {folder.Text, account.SelectedIndex.ToString(), amount.Value.ToString("0"), bond.SelectedIndex.ToString(), role.SelectedIndex.ToString(), profile.SelectedIndex.ToString(), hunger.Value.ToString("0"), fatigue.Value.ToString("0"), Ui.Code});
                if (File.Exists(settingsFile)) File.Replace(tmp, settingsFile, null); else File.Move(tmp, settingsFile);
            } catch (IOException ex) { status.Text = ex.Message; } catch (UnauthorizedAccessException ex) { status.Text = ex.Message; }
        }
        void Flags() {
            switches.Text = string.Format(Ui.Text("快捷键 {0}    无敌 {1}    弹匣 {2}    补钱 {3}    无限专注 {4}    隐身 {5}    无限体力 {6}"),
                active ? Ui.Text("启用") : Ui.Text("暂停"), god ? Ui.Text("开") : Ui.Text("关"), ammo ? Ui.Text("开") : Ui.Text("关"), floor ? Ui.Text("开") : Ui.Text("关"), focusLock ? Ui.Text("开") : Ui.Text("关"), hidden ? Ui.Text("开") : Ui.Text("关"), staminaLock ? Ui.Text("开") : Ui.Text("关"));
            for (int key = 0; key < actions.Length; key++) {
                var button = actions[key];
                if (button == null) continue;
                bool on = (key == 0 && god) || (key == 1 && ammo) || (key == 3 && floor)
                    || (key == 14 && focusLock) || (key == 15 && hidden) || (key == 18 && staminaLock) || (key == Master && active);
                bool queued = training != null && key == (training.IsCollection ? Collect : 16);
                bool flash = key == pulseKey;
                button.BackColor = on || flash || queued ? Color.FromArgb(22, 101, 69) : SystemColors.Control;
                button.ForeColor = on || flash || queued ? Color.White : SystemColors.ControlText;
                string suffix = key == Master ? (active ? Ui.Text("  ·  已启用") : Ui.Text("  ·  已暂停")) :
                    queued ? (applyingTraining ? Ui.Text("  ·  正在写档") : Ui.Text("  ·  等待退出游戏")) : on ? Ui.Text("  ·  已开启") : flash ? Ui.Text("  ·  已执行") : "";
                button.Text = (string)button.Tag + suffix;
                button.AccessibleDescription = suffix.Trim(' ', '·');
            }
        }
        void ToggleMaster() {
            if (busy || preparing || closing) return;
            active = !active; pulseKey = -1; Flags(); Chime.Play(active ? 0 : 1);
        }
        void Reset() { bookmark = null; checkedSession = 0; session = 0; pendingKey = pulseKey = -1; god = ammo = floor = focusLock = staminaLock = hidden = false; Flags(); }
        void Submit(int key, bool fromButton) {
            if (refreshing) { pendingKey = key; pendingPid = gamePid; pendingButton = fromButton; return; }
            if (key == Master) ToggleMaster(); else Run(key,fromButton);
        }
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
            if (!hasLab) info = Ui.Text("请点「准备运行组件」。首次准备完成后，保存进度并重启游戏。");
            else if (hookLoaded == false) info = Ui.Text("已找到组件，当前游戏尚未加载 ViceHook。初次安装请保存进度并重启游戏。");
            else if (hookLoaded == true) info = Ui.Text("本次游戏已加载 ViceHook，进入故事模式后按键检查游戏回执。");
            else info = Ui.Text("已找到组件。进入故事模式后按键检查游戏回执。");
            detected.Text = "LARP " + Ui.Text(launcherVersion) + "  ·  " + info;
        }
        void TickKeys() {
            uint fg = Game.ForegroundPid();
            bool master = Down(0x11) && Down(0x12) && Down(0x24);
            bool ctrl = Down(0x11), alt = Down(0x12), shift = Down(0x10);
            int favorite = PollFavorites(ctrl,alt,shift);
            int press = -1;
            for (int i = 0; i < held.Length; i++) {
                bool now = Down(0x60 + i); if (now && !held[i]) press = i; held[i] = now;
            }
            bool toggleMaster = master && !masterDown; masterDown = master;
            long nowMs = clock.ElapsedMilliseconds;
            if (pulseKey >= 0 && nowMs >= pulseUntil) { pulseKey = -1; Flags(); }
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
                if (training != null && !applyingTraining && !busy && gamePid != 0 && gamePid != training.Session) {
                    training = null; status.Text = Ui.Text("检测到新的游戏进程，已取消上次待执行的存档操作。"); Flags();
                }
                if (training != null && !applyingTraining && !busy && gamePid == 0) { ApplyTraining(); return; }
            }
            if (gamePid == 0 || !hasLab || hookLoaded == false || preparing || closing || applyingTraining) return;
            if (!busy && pendingKey >= 0) {
                int next = pendingKey; pendingKey = -1;
                if (pendingPid == gamePid && (pendingButton || fg == gamePid)) { Submit(next,pendingButton); return; }
            }
            bool maintenanceDue = !busy && active && (floor || focusLock || hidden || staminaLock) && nowMs >= nextRefresh;
            if (fg != gamePid) {
                if (maintenanceDue) Run(20);
                return;
            }
            if (toggleMaster) { Submit(Master,false); return; }
            if (!active) return;
            if (favorite >= 0) { Submit(favorite,false); return; }
            if (press >= 0 && !shift && !(ctrl && alt)) {
                if (ctrl && (press < 1 || press > 5)) return;
                int key = ctrl ? Master + press : alt ? 10 + press : press;
                if (actions[key] != null) Submit(key,false);
            } else if (maintenanceDue) Run(20);
        }
        async void ApplyTraining() {
            applyingTraining = true;
            status.Text = Ui.Text("正在核验自动存档，请等面板提示完成后再启动。");
            Flags();
            try { status.Text = await training.Apply(); pulseKey = training.IsCollection ? Collect : 16; pulseUntil = clock.ElapsedMilliseconds + 1600; Chime.Play(2); }
            catch (Exception ex) { status.Text = Ui.Text("存档处理失败。") + ex.Message; }
            finally { training = null; applyingTraining = false; Flags(); }
        }
        async void Run(int key, bool fromButton = false) {
            if (busy || preparing || closing || applyingTraining) return;
            if (!active) { status.Text = Ui.Text("请先恢复快捷键和自动补充。"); return; }
            if (gamePid == 0 || !hasLab || hookLoaded == false) { status.Text = detected.Text; return; }
            busy = true; refreshing = key == 20;
            int acct = account.SelectedIndex, target = (int)amount.Value, b = bond.SelectedIndex, r = role.SelectedIndex, p = profile.SelectedIndex;
            Entry tool = key == SelectedTool ? Catalogue[tools.SelectedIndex] : key > SelectedTool ? FindTool(favorites[key-SelectedTool-1]) : null;
            string destination = coordinates.Text;
            int selection = collection.SelectedIndex;
            int need = (int)(key == 7 ? fatigue.Value : hunger.Value);
            try {
                using (var game = Game.Find(folder.Text, false, (int)gamePid)) {
                    if (key != 20 && !fromButton && Game.ForegroundPid() != (uint)game.Id) return;
                    if (session != game.Id) Reset();
                    session = game.Id;
                    var lab = new Lab(game.Mods, game.Running, tool != null || key == Waypoint || key == ToCoordinates || key == Recall ? 22000 : 6500);
                    int sound = 2; string result = "";
                    bool newGod = god, newAmmo = ammo, newFloor = floor, newFocus = focusLock, newHidden = hidden, newStamina = staminaLock;
                    await Task.Run(delegate {
                        // Probe the actual game and live actor before submitting a mutation.
                        if (checkedSession != game.Id) lab.CheckVersion();
                        string actor = Actions.Actor(lab.Exchange());
                        if (tool != null) { result = RunTool(lab,tool,out sound); return; }
                        switch (key) {
                            case 0: newGod = !god; if (newGod || Actions.Exists(lab,godOwner)) Actions.God(lab,newGod,newGod ? actor : godOwner); if (newGod) godOwner = actor; sound = newGod ? 0 : 1; result = Ui.Text("无敌状态已读回。"); break;
                            case 1: newAmmo = !ammo; if (newAmmo || Actions.Exists(lab,ammoOwner)) Actions.Ammo(lab,newAmmo,newAmmo ? actor : ammoOwner); if (newAmmo) ammoOwner = actor; sound = newAmmo ? 0 : 1; result = Ui.Text("无限弹匣指令已执行。"); break;
                            case 2: Actions.Cash(lab,acct,target); result = Ui.Format("{0}余额已确认 {1}", Ui.Text(Actions.Accounts[acct]), target.ToString("N0")); break;
                            case 3:
                                newFloor = !floor; if (newFloor) floorOwner = actor; if (newFloor && Actions.Balance(lab,acct) < target) Actions.Cash(lab,acct,target);
                                sound = newFloor ? 0 : 1; result = newFloor ? Ui.Format("将余额补到 {0} {1}", Ui.Text(Actions.Accounts[acct]), target.ToString("N0")) : Ui.Text("自动补钱已关闭。"); break;
                            case 4: case 5: result = Actions.Workout(lab,key == 5); break;
                            case 6: case 7: result = Actions.SetNeed(lab, key == 7, need); break;
                            case 8: case 9:
                                if (key == 9 && hidden) throw new IOException(Ui.Text("请先关闭隐身，再调高警星。"));
                                result = Actions.Stars(lab,actor,key == 9); break;
                            case 11: Actions.Bond(lab,b); result = Ui.Format("好感度已确认 {0}", Ui.Text(Actions.Bonds[b])); break;
                            case 12: Actions.Profile(lab,r,p); result = Ui.Format("{0}的犯罪侧写已确认 {1}", Ui.Text(r == 0 ? "杰森" : "露西娅"), Ui.Text(Actions.Profiles[p])); break;
                            case 13: result = Ui.Format("专注已补满，游戏读回 {0}。", Actions.Focus(lab,actor).ToString("0.##")); break;
                            case 14: newFocus = !focusLock; if (newFocus) Actions.Focus(lab,actor); sound = newFocus ? 0 : 1; result = newFocus ? Ui.Text("无限专注已开启，将持续补满当前角色的专注槽。") : Ui.Text("无限专注已关闭。"); break;
                            case 15:
                                if (!hidden) {
                                    Actions.Stealth(lab,actor,true,true); hiddenOwner = actor;
                                } else if (Actions.Exists(lab,hiddenOwner)) Actions.Stealth(lab,hiddenOwner,false);
                                newHidden = !hidden; sound = newHidden ? 0 : 1;
                                result = newHidden ? Ui.Text("路人和警方已收到忽略当前角色的指令。") : Ui.Text("已关闭忽略当前角色。"); break;
                            case Waypoint: result = Actions.Teleport(lab, Actions.Waypoint(lab)); break;
                            case ToCoordinates: result = Actions.Teleport(lab, destination); break;
                            case Mark: bookmark = Actions.Position(lab); result = Ui.Format("已记录本次游戏的位置 {0}。", bookmark); break;
                            case Recall:
                                if (bookmark == null) throw new IOException(Ui.Text("请先记录当前位置。"));
                                result = Actions.Teleport(lab, bookmark); break;
                            case 16: case Collect:
                                if (training != null && training.IsCollection != (key == Collect))
                                    throw new IOException(Ui.Text("请先取消已排队的存档操作。"));
                                if (training == null) {
                                    training = new FitnessSave(game,Actions.Protagonist(lab), key == Collect ? CollectionModes[selection] : "training");
                                    result = Ui.Format("{0}已排队。正常保存并退出游戏，保持面板打开。首次会下载 StorySave 约 34 MiB。再按一次可取消。", key == Collect ? Ui.Text(Collections[selection]) + " / " + Ui.Text(training.Name) : Ui.Text(training.Name));
                                    sound = 0;
                                } else { training = null; result = Ui.Text("已取消存档操作。"); sound = 1; }
                                break;
                            case 17: result = Actions.ClearHeat(lab,actor); break;
                            case 18:
                                if (!staminaLock) {
                                    staminaDrain = Actions.LockStamina(lab,actor); staminaOwner = actor;
                                } else if (Actions.Exists(lab,staminaOwner)) Actions.UnlockStamina(lab,staminaOwner,staminaDrain);
                                newStamina = !staminaLock; sound = newStamina ? 0 : 1;
                                result = newStamina ? Ui.Text("体力已补满，游戏确认消耗倍率为零。") : Ui.Text("无限体力已关闭。"); break;
                            case 20:
                                if (focusLock) Actions.Focus(lab,actor);
                                if (staminaLock && actor != staminaOwner) {
                                    if (Actions.Exists(lab,staminaOwner)) Actions.UnlockStamina(lab,staminaOwner,staminaDrain);
                                    newStamina = false; result = Ui.Text("角色已切换，已关闭上一角色的无限体力。");
                                } else if (staminaLock && !Actions.StaminaLocked(lab,actor)) staminaDrain = Actions.LockStamina(lab,actor);
                                if (hidden && actor != hiddenOwner) {
                                    if (Actions.Exists(lab,hiddenOwner)) Actions.Stealth(lab,hiddenOwner,false);
                                    newHidden = false; result = Ui.Text("已为上一个角色关闭隐身。");
                                } else if (hidden) Actions.Stealth(lab,actor,true);
                                if (floor && actor != floorOwner) throw new IOException(Ui.Text("角色已切换，请为当前角色重新启用自动补钱。"));
                                if (floor && Actions.Balance(lab,floorAccount) < floorAmount) Actions.Cash(lab,floorAccount,floorAmount);
                                break;
                        }
                    });
                    checkedSession = game.Id;
                    god = newGod; ammo = newAmmo; floor = newFloor; focusLock = newFocus; hidden = newHidden; staminaLock = newStamina;
                    if (key == 3 && floor) { floorAccount = acct; floorAmount = target; }
                    if (key != 20) {
                        pulseKey = sound == 2 ? key : -1;
                        pulseUntil = clock.ElapsedMilliseconds + 1600;
                        status.Text = result; Chime.Play(sound);
                    } else if (result.Length != 0) status.Text = result;
                }
            } catch (LabOccupiedException ex) {
                if (key != 20) status.Text = ex.Message;
            } catch (Exception ex) {
                if (key == 20) { floor = focusLock = false; status.Text = Ui.Text("自动补充已暂停。") + ex.Message; }
                else status.Text = ex.Message;
            } finally { busy = refreshing = false; Flags(); nextRefresh = clock.ElapsedMilliseconds + (focusLock ? 450 : 3500); }
        }
        async void OnClose(object sender, FormClosingEventArgs e) {
            if (applyingTraining) { e.Cancel = true; status.Text = Ui.Text("正在校验并提交自动存档，请稍候。"); return; }
            if (preparing) { e.Cancel = true; status.Text = Ui.Text("正在准备运行组件，请稍候。"); return; }
            if (closing) { e.Cancel = true; return; }
            if (busy) { e.Cancel = true; status.Text = Ui.Text("请等待本次游戏回执，再关闭窗口。"); return; }
            if (training != null) {
                if (MessageBox.Show(this,Ui.Text("存档操作仍在等待游戏退出。取消此操作并关闭面板？"),"LARP Trainer",MessageBoxButtons.YesNo) != DialogResult.Yes) {
                    e.Cancel = true; return;
                }
                training = null;
            }
            if (!god && !ammo && !hidden && !staminaLock) return;
            e.Cancel = true; closing = true; timer.Stop();
            try {
                using (var g = Game.Find(folder.Text, false, session)) {
                    if (g.Id == session) {
                        var lab = new Lab(g.Mods, g.Running);
                        await Task.Run(delegate {
                            lab.Exchange();
                            if (hidden && Actions.Exists(lab,hiddenOwner)) Actions.Stealth(lab,hiddenOwner,false);
                            if (staminaLock && Actions.Exists(lab,staminaOwner)) Actions.UnlockStamina(lab,staminaOwner,staminaDrain);
                            if (god && Actions.Exists(lab,godOwner)) Actions.God(lab,false,godOwner);
                            if (ammo && Actions.Exists(lab,ammoOwner)) Actions.Ammo(lab,false,ammoOwner);
                        });
                    }
                }
            } catch (Exception ex) {
                if (MessageBox.Show(this, Ui.Text("游戏未确认还原。退出后可重启游戏复位。\n") + ex.Message + Ui.Text("\n仍然退出？"),"LARP Trainer",MessageBoxButtons.YesNo) != DialogResult.Yes) {
                    closing = false; timer.Start(); return;
                }
            }
            Reset(); closing = false; BeginInvoke(new Action(Close));
        }
    }
}
