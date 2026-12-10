// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace LarpTrainer {
    internal sealed class LabOccupiedException : IOException {
        internal LabOccupiedException() : base(Ui.Text("游戏指令正在执行，请等待当前回执。")) {}
    }
    internal sealed class Lab {
        readonly string commandFile, logFile;
        readonly Func<bool> running;
        readonly int timeout;
        internal Lab(string mods, Func<bool> running, int timeout = 6500) {
            commandFile = Path.Combine(mods, "Kerosene", "lab.run");
            logFile = Path.Combine(mods, "ViceHook.log");
            this.running = running;
            this.timeout = timeout;
        }

        internal void CheckVersion() {
            string last = null;
            using (var file = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(file)) {
                string line;
                while ((line = reader.ReadLine()) != null)
                    if (line.Contains("[Kerosene] v") && line.Contains(" ready (game ")) last = line;
            }
            if (last == null || !last.Contains("[Kerosene] v0.10.1-alpha-lt-beta1 ready (game 1794606036,"))
                throw new IOException(Ui.Text("需要 Kerosene 0.10.1-alpha-lt-beta1 和游戏 1.0.2.1，请检查 mods 里的 ViceHook.log。"));
        }

        // Kerosene watches for a changed, complete file every 500 ms. File.Move also
        // reserves the slot without replacing another tool's pending command.
        internal string Exchange(params string[] commands) {
            if (!running()) throw new IOException(Ui.Text("当前游戏进程已退出。"));
            string token = "LT" + Guid.NewGuid().ToString("N");
            string body = "state " + token + "\n" + string.Join("\n", commands) + "\n";
            string temp = commandFile + "." + token + ".tmp";
            bool installed = false;
            try {
                using (var log = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                    log.Seek(0, SeekOrigin.End);
                    File.WriteAllText(temp, body, new UTF8Encoding(false));
                    if (File.Exists(commandFile)) throw new LabOccupiedException();
                    try { File.Move(temp, commandFile); }
                    catch (IOException) { if (File.Exists(commandFile)) throw new LabOccupiedException(); throw; }
                    installed = true;
                    var lines = new StringBuilder();
                    string partial = "";
                    bool mine = false;
                    byte[] buf = new byte[8192];
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < timeout && running()) {
                        if (log.Length < log.Position) throw new IOException(Ui.Text("游戏日志已重新创建，请重新连接。"));
                        int n = log.Read(buf, 0, buf.Length);
                        if (n == 0) { Thread.Sleep(45); continue; }
                        string[] parts = (partial + Encoding.UTF8.GetString(buf, 0, n)).Split('\n');
                        partial = parts[parts.Length - 1];
                        if (partial.Length > 65536) throw new IOException(Ui.Text("游戏日志格式异常。"));
                        for (int i = 0; i + 1 < parts.Length; i++) {
                            string line = parts[i].TrimEnd('\r');
                            const string prefix = "[Kerosene] lab: ";
                            int offset = line.IndexOf(prefix, StringComparison.Ordinal);
                            if (offset < 0) continue;
                            string entry = line.Substring(offset + prefix.Length);
                            if (entry == "> state " + token) { mine = true; continue; }
                            if (!mine) continue;
                            if (entry.StartsWith("> state LT", StringComparison.Ordinal))
                                throw new IOException(Ui.Text("另一个请求已占用游戏通道。"));
                            if (entry == "done") {
                                if (!Regex.IsMatch(lines.ToString(), "^" + token + @" player (?!0:0 )[0-9A-Fa-f]+:[0-9A-Fa-f]+ .* alive 1\b", RegexOptions.Multiline))
                                    throw new IOException(Ui.Text("当前没有存活且可操作的角色。"));
                                return lines.ToString();
                            }
                            lines.Append(entry).Append('\n');
                            if (lines.Length > 131072) throw new IOException(Ui.Text("游戏回执过大。"));
                        }
                    }
                    throw new IOException(Ui.Text("未收到本次游戏回执，请确认已进入自由活动、取消暂停并加载了 Kerosene。"));
                }
            } finally {
                // Only remove the exact request we created. Leave any foreign file untouched.
                if (installed && File.Exists(commandFile) && File.ReadAllText(commandFile) == body) File.Delete(commandFile);
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }

    internal static class Actions {
        internal const string WaypointActive = "0x3954A11BDFD4E440", WaypointCoords = "0x3C0878C4D64CF2F8";
        internal static string Coordinates(string input) {
            string[] fields = Regex.Split((input ?? "").Trim(), @"[\s,]+");
            if (fields.Length < 2 || fields.Length > 3)
                throw new IOException(Ui.Text("请输入 X Y 或 X Y Z，使用小数点。"));
            for (int i = 0; i < fields.Length; i++) {
                float n;
                if (!float.TryParse(fields[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n)
                    || float.IsNaN(n) || float.IsInfinity(n) || Math.Abs(n) > 100000)
                    throw new IOException(Ui.Text("请输入 X Y 或 X Y Z，使用小数点。"));
                fields[i] = n.ToString("R", CultureInfo.InvariantCulture);
            }
            return string.Join(" ", fields);
        }
        internal static string Position(Lab lab) {
            var found = Regex.Match(lab.Exchange("where"), @"^at ([+-]?[0-9.]+ [+-]?[0-9.]+ [+-]?[0-9.]+) heading ", RegexOptions.Multiline);
            if (!found.Success) throw new IOException(Ui.Text("未读到当前位置。"));
            return Coordinates(found.Groups[1].Value);
        }
        internal static string Waypoint(Lab lab) {
            if (Value(lab.Exchange(N(WaypointActive)), WaypointActive) != 1)
                throw new IOException(Ui.Text("请先在游戏地图上设置导航点。"));
            string report = lab.Exchange(N(WaypointCoords), N(WaypointActive));
            if (Value(report, WaypointActive) != 1) throw new IOException(Ui.Text("请先在游戏地图上设置导航点。"));
            // Kerosene's Vector3 has four consecutive float lanes. The first VM cell contains X and Y.
            byte[] xy = BitConverter.GetBytes(Value(report, WaypointCoords));
            return Coordinates(string.Format(CultureInfo.InvariantCulture, "{0:R} {1:R}",
                BitConverter.ToSingle(xy, 0), BitConverter.ToSingle(xy, 4)));
        }
        internal static string Teleport(Lab lab, string input) {
            string target = Coordinates(input);
            string report = lab.Exchange("tpg " + target, "where");
            if (Regex.IsMatch(report, @"^tpg NO GROUND,", RegexOptions.Multiline))
                throw new IOException(Ui.Text("目的地地面未加载，请选择其他落点。"));
            var landed = Regex.Match(report, @"^tpg landed,[^\n]*\n(?:> where\n)?at ([+-]?[0-9.]+ [+-]?[0-9.]+ [+-]?[0-9.]+) heading ", RegexOptions.Multiline);
            if (!landed.Success) throw new IOException(Ui.Text("游戏未确认落点，请查看角色位置。"));
            string position = Coordinates(landed.Groups[1].Value);
            string[] actual = position.Split(' '), requested = target.Split(' ');
            for (int i = 0; i < requested.Length; i++) {
                if (Math.Abs(float.Parse(actual[i], CultureInfo.InvariantCulture) - float.Parse(requested[i], CultureInfo.InvariantCulture)) > 3)
                    throw new IOException(Ui.Text("游戏未确认落点，请查看角色位置。"));
            }
            return Ui.Format("已瞬移，游戏读回坐标 {0}。", position);
        }
        internal const string WantedGet = "0xF6740262543ACD06", WantedMax = "0x1D4867B52FB3052E",
            DamageGet = "0x0D0FFA028A20618C", BondGet = "0x079CC8ACD422F8FD", ProfileGet = "0x6FD083FFCF8D1155",
            ProfileCondition = "0x8E7E5529D775CC9F", FocusGet = "0xCB46515410D66217";
        internal static string N(string id, string args = "") { return "native " + id + (args.Length == 0 ? "" : " " + args); }
        internal static ulong Value(string log, string id) {
            var hits = Regex.Matches(log, "^native " + Regex.Escape(id) + @" .*?-> ([0-9a-fA-F]{16}) [0-9a-fA-F]{16}$", RegexOptions.Multiline);
            if (hits.Count == 0) throw new IOException(Ui.Text("缺少游戏读回值 ") + id);
            return ulong.Parse(hits[hits.Count-1].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
        internal static void Expect(string log, string id, ulong target) {
            if (Value(log, id) != target) throw new IOException(Ui.Text("已发送，游戏读回值与目标不一致。"));
        }
        internal static readonly string[] Accounts = { "随身现金", "银行（BuckMe）", "藏钱处（stash）" };
        internal static readonly string[] Bonds = { "感情枯竭", "关系冷淡", "热恋", "如胶似漆" };
        internal static readonly string[] Profiles = { "专业", "老练", "暴力", "疯狂" };
        internal static void Cash(Lab lab, int account, int amount) {
            int cap = account == 0 ? 20000 : 999999999;
            if (account < 0 || account >= Accounts.Length || amount < 1 || amount > cap)
                throw new ArgumentOutOfRangeException("amount", Ui.Format("这个账户的目标范围是 1–{0}。", cap.ToString("N0")));
            string bucket = new[] { "wallet", "bank", "stash" }[account];
            string number = amount.ToString(CultureInfo.InvariantCulture);
            string log = lab.Exchange("wallet " + (account == 0 ? "" : bucket + " ") + "set " + number);
            var m = Regex.Match(log, "^wallet " + bucket + " set " + number + @": (.*), (-?\d+) -> (-?\d+)$", RegexOptions.Multiline);
            if (!m.Success || m.Groups[1].Value != "ok" || m.Groups[3].Value != number)
                throw new IOException(m.Success ? Ui.Format("游戏返回 {0}，余额 {1}", m.Groups[1].Value, m.Groups[3].Value) : Ui.Text("没有收到余额回执。"));
        }
        internal static long Balance(Lab lab, int account) {
            var m = Regex.Match(lab.Exchange("wallet"), @"^wallet game balances: cash (\d+), bank (\d+), stash (\d+), total (\d+)$", RegexOptions.Multiline);
            if (!m.Success) throw new IOException(Ui.Text("没有读到游戏账户余额。"));
            return long.Parse(m.Groups[account + 1].Value, CultureInfo.InvariantCulture);
        }
        internal static string Actor(string log) {
            var m = Regex.Match(log, @"^LT[0-9a-f]{32} player ([0-9A-Fa-f]{1,16}):([0-9A-Fa-f]{1,16}) ", RegexOptions.Multiline);
            if (!m.Success) throw new IOException(Ui.Text("无法确认当前角色。"));
            return "0x" + m.Groups[1].Value + " 0x" + m.Groups[2].Value;
        }
        internal static bool Exists(Lab lab, string actor) {
            const string id = "0xD1F0E9882BD42914";
            return Value(lab.Exchange(N(id, actor)), id) != 0;
        }
        internal const string IgnoreEveryone = "0x76DA47ADCB9CF589", IgnorePolice = "0x3CDC5451252F7504";
        static readonly string[] ignorePlayer = { IgnoreEveryone, IgnorePolice,
            "0xC1633965659D7DBA", "0xCC94A82A03884C23", "0xD8FBD72A131C3CB4",
            "0x69669A8B7D0EE1ED", "0xC6E004E4798B2EC7" };
        internal static void Stealth(Lab lab, string actor, bool enabled, bool clearExisting = false) {
            string args = actor + (enabled ? " 1" : " 0");
            var ops = new List<string>();
            foreach (string id in ignorePlayer) ops.Add(N(id,args));
            if (enabled && clearExisting) {
                ops.Add(N("0x6D738559B1B46693",actor));
                ops.Add(N(ClearFactionCrimes,actor + " " + LawFaction + " 0 0"));
            }
            string report = lab.Exchange(ops.ToArray());
            foreach (string id in ignorePlayer) Value(report,id);
        }
        internal static void God(Lab lab, bool on, string actor) {
            string flag = on ? "1" : "0", damage = on ? "0" : "1";
            string log = lab.Exchange(N("0x3BD903475A3C78C9", actor + " " + flag), N("0x46F179E0F2F92ADD", actor + " " + damage), N(DamageGet, actor));
            Expect(log, DamageGet, on ? 0u : 1u);
        }
        internal static void Ammo(Lab lab, bool on, string actor) {
            string id = "0x494358BE0455E1F9";
            string log = lab.Exchange(N(id, actor + (on ? " 1" : " 0")));
            Value(log, id); // Setter returns void. This confirms dispatch, not rounds fired.
        }
        internal const string CharacterId = "0x726FFB7950D1EB82", StatGet = "0x5BEA2E0B99571F5A",
            StatSet = "0xC9441974E6FA0BD7";
        internal static ulong Protagonist(Lab lab) {
            ulong who = Value(lab.Exchange(N(CharacterId)), CharacterId);
            if (who != 0x257E5BAC && who != 0x2FE5AF54) throw new IOException(Ui.Text("当前角色不是杰森或露西娅。"));
            return who;
        }
        const string GetStatInt = "0x37FD10C1898043D5";
        static int Workouts(Lab lab, ulong who) {
            string owner = who == 0x257E5BAC ? "0x25350E5C" : "0xB3634B85";
            // numworkoutscompleted, no qualifier, current protagonist. Keep the next scratch
            // cell nonzero so Kerosene also prints a successful zero result.
            string report = lab.Exchange("bset 0 0 0x0A5C48B6 0 " + owner + " 0xFFFFFFFF",
                "bset 1 clear","bset 1 8 1",N(GetStatInt,"@0 @1"));
            Expect(report,GetStatInt,1);
            var m = Regex.Match(report,@"^native buf1 00000000([0-9A-Fa-f]{8}) 0000000000000001 ",RegexOptions.Multiline);
            int count;
            if (!m.Success || !int.TryParse(m.Groups[1].Value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out count) || count < 0)
                throw new IOException(Ui.Text("未能从当前角色读到训练次数。"));
            return count;
        }
        internal static string Workout(Lab lab, bool cardio) {
            ulong who = Protagonist(lab);
            int before = Workouts(lab,who);
            string exercise = cardio ? "0xC98031BF" : "0xF1E57A28";
            const string start = "0x2D863BDBD9D067A5", finish = "0xE5DA754A18F1D809";
            string report = lab.Exchange(N(start,"0 " + exercise),N(finish,"0 " + exercise + (cardio ? " 60 1" : " 12 1")), "wait 350");
            Value(report,start); Value(report,finish);
            int after = Workouts(lab,who);
            if (Protagonist(lab) != who || after != (long)before + 1)
                throw new IOException(Ui.Text("已提交一组训练，未确认完成数增加一次，请查看健身记录后再试。"));
            return Ui.Format("{0}完成，游戏训练次数 {1} → {2}。", Ui.Text(cardio ? "有氧跑步机" : "无氧卧推"), before, after);
        }
        internal static string SetNeed(Lab lab, bool fatigue, int target) {
            if (target < 0 || target > 100) throw new ArgumentOutOfRangeException("target");
            ulong who = Protagonist(lab);
            // PedAttribute::AttributeType, SA_Hunger = 9 and SA_Fatigued = 10.
            // Keep the same protagonist for both reads and the write, even across a player switch.
            string args = "0x" + who.ToString("X8") + (fatigue ? " 10" : " 9");
            ulong before = Value(lab.Exchange(N(StatGet, args)), StatGet);
            if (before > 100) throw new IOException(Ui.Text("角色属性读数超出 0–100，已取消操作。"));
            string log = lab.Exchange(N(StatSet, args + " " + target.ToString(CultureInfo.InvariantCulture)), N(StatGet, args));
            Expect(log, StatGet, (ulong)target);
            return Ui.Format("{0}{1}属性已读回 {2} → {3}", Ui.Text(who == 0x257E5BAC ? "杰森" : "露西娅"), Ui.Text(fatigue ? "疲劳" : "饥饿"), before, target);
        }
        internal static string Stars(Lab lab, string actor, bool max) {
            ulong n = max ? Value(lab.Exchange(N(WantedMax)), WantedMax) : 0;
            if (max && (n < 1 || n > 6)) throw new IOException(Ui.Text("当前剧情阶段没有可用的警星上限。"));
            var ops = new List<string> { N("0x6D738559B1B46693", actor) };
            if (max) ops.Add(N("0x88C97E5E37D82C5F", actor + " " + n));
            ops.Add("wait 200");
            ops.Add(N(WantedGet, actor));
            ulong actual = Value(lab.Exchange(ops.ToArray()),WantedGet);
            if (n == 6 && actual == 5) return Ui.Text("游戏报告上限 6 星，当前实际为 5 星。");
            if (actual != n) throw new IOException(Ui.Format("游戏实际为 {0} 星，未达到目标 {1} 星。", actual, n));
            return Ui.Format("游戏已确认 {0} 星。", actual);
        }
        const string LawFaction = "0x11CA4541", CrimeRecord = "0x15FA506FF1BA23FF",
            LawStanding = "0x1DF6322485C715F2", InHeatArea = "0x5AF525F1D06C8F78",
            ClearFactionCrimes = "0xD2E370F78B14A944", CurrentLawFaction = "0x9AB9EA8A6F0865EC";
        static bool Heat(Lab lab, string actor, string faction) {
            string zero = actor + " 0 0 0 1", four = actor + " 4 0 0 1";
            string report = lab.Exchange(N(CrimeRecord,zero),N(CrimeRecord,four),N(LawStanding,actor + " " + faction + " " + actor + " 1"),
                N(InHeatArea,actor + " " + faction));
            bool record0 = Value(report,CrimeRecord + " " + zero) != 0, record4 = Value(report,CrimeRecord + " " + four) != 0;
            ulong standing = Value(report,LawStanding), inArea = Value(report,InHeatArea);
            return record0 || record4 || standing != 0 || inArea != 0;
        }
        internal static string ClearHeat(Lab lab, string actor) {
            bool before = Heat(lab,actor,LawFaction);
            ulong faction = Value(lab.Exchange(N(CurrentLawFaction,actor)),CurrentLawFaction);
            string local = "0x" + ((uint)faction).ToString("X8");
            var ops = new List<string> { N(ClearFactionCrimes,actor + " " + LawFaction + " 0 0") };
            if (faction != 0 && local != LawFaction) {
                before |= Heat(lab,actor,local);
                ops.Add(N(ClearFactionCrimes,actor + " " + local + " 0 0"));
            }
            ops.Add("wait 350");
            Value(lab.Exchange(ops.ToArray()),ClearFactionCrimes);
            bool remaining = Heat(lab,actor,LawFaction);
            if (faction != 0 && local != LawFaction) remaining |= Heat(lab,actor,local);
            ulong stars = Value(lab.Exchange(N(WantedGet,actor)),WantedGet);
            if (remaining) throw new IOException(Ui.Format("仍有警方关注记录。当前 {0} 星，请脱离追捕后再试。", stars));
            return Ui.Format("{0}，当前 {1} 星。", Ui.Text(before ? "警方关注已清除" : "已检查，当前没有残留关注"), stars);
        }
        internal static void Bond(Lab lab, int tier) {
            // Respect the story's upper/lower bounds. Read the game's threshold for this tier.
            string[] keys = { "0x2948DE57", "0x8D39A637", "0x7B63028A", "0xF1ACEF1C" };
            const string threshold = "0x3BD829C2732F126A", current = "0x90E741FD01D39097";
            string log = lab.Exchange(N(threshold, keys[tier]), N("0xE511D254B392363D", "$r 0"),
                "wait 200", N(current), N(BondGet));
            if (Value(log, BondGet) == (ulong)tier) return;
            int requested = unchecked((int)(uint)Value(log, threshold));
            float accepted = BitConverter.ToSingle(BitConverter.GetBytes((uint)Value(log, current)), 0);
            if (float.IsNaN(accepted) || Math.Abs(accepted - requested) > 0.01f)
                throw new IOException(Ui.Text("游戏限制了此档位，已保留章节限制。"));
            // Level and displayed state are separate. Change the label only after the level matched.
            Expect(lab.Exchange(N("0x3F29BC097139E9E0", tier.ToString(CultureInfo.InvariantCulture)), N(BondGet)), BondGet, (ulong)tier);
        }
        internal static void Profile(Lab lab, int who, int tier) {
            string role = who == 0 ? "0x257E5BAC" : "0x2FE5AF54";
            if (Value(lab.Exchange(N(ProfileCondition, role)), ProfileCondition) != 0)
                throw new IOException(Ui.Text("此角色有特殊剧情侧写，已保留当前状态。"));
            float[] targets = { 4f, -26f, -56f, -86f };
            ulong[] levels = { 7, 5, 4, 2 };
            string bits = "0x" + BitConverter.ToUInt32(BitConverter.GetBytes(targets[tier]), 0).ToString("X8");
            string log = lab.Exchange(N("0x4FA3A918D3A62600", role + " " + bits), N(ProfileGet, role));
            Expect(log, ProfileGet, levels[tier]);
        }
        internal const string StaminaGet = "0x76C5574A88A5E358", StaminaMax = "0x49EC11AA34BD501D",
            DrainGet = "0xA65F76A47DA0922A", DrainSet = "0x7A276DB410A5C2DD";
        static float FloatValue(string report, string id) {
            float value = BitConverter.ToSingle(BitConverter.GetBytes((uint)Value(report,id)),0);
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0) throw new IOException(Ui.Text("游戏返回了无效的体能读数。"));
            return value;
        }
        internal static uint LockStamina(Lab lab, string actor) {
            string prior = lab.Exchange(N(DrainGet,actor),N(StaminaMax,actor));
            FloatValue(prior,DrainGet);
            if (FloatValue(prior,StaminaMax) <= 0) throw new IOException(Ui.Text("当前角色没有可用的体力槽。"));
            uint original = (uint)Value(prior,DrainGet);
            string report = lab.Exchange(N("0x76405DE098A97F2F",actor + " 0x42C80000"),
                N(DrainSet,actor + " 0"),N(DrainGet,actor),N(StaminaGet,actor),N(StaminaMax,actor));
            try {
                Expect(report,DrainGet,0);
                if (Math.Abs(FloatValue(report,StaminaGet) - FloatValue(report,StaminaMax)) > 0.05f)
                    throw new IOException(Ui.Text("游戏没有确认体力已满。"));
            } catch (IOException) { UnlockStamina(lab,actor,original); throw; }
            return original;
        }
        internal static void UnlockStamina(Lab lab, string actor, uint original) {
            // A mission may have already replaced our modifier with its own.
            if (Value(lab.Exchange(N(DrainGet,actor)),DrainGet) != 0) return;
            Expect(lab.Exchange(N(DrainSet,actor + " 0x" + original.ToString("X8")),N(DrainGet,actor)),DrainGet,original);
        }
        internal static bool StaminaLocked(Lab lab, string actor) {
            return Value(lab.Exchange(N(DrainGet,actor)),DrainGet) == 0;
        }
        internal static float Focus(Lab lab, string actor) {
            string log = lab.Exchange(N("0x74C5D2DAF356C98E", actor + " 0 0x3F800000"), N(FocusGet, actor + " 0"));
            float value = FloatValue(log,FocusGet);
            if (value < 0.99f) throw new IOException(Ui.Text("专注槽没有确认回满。"));
            return value;
        }
    }
}
