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
            if (last == null || !last.Contains("[Kerosene] v0.9.2-alpha ready (game 1794606036,"))
                throw new IOException("需要 Kerosene 0.9.2-alpha 和游戏 1.0.2.1，请检查 mods 里的 ViceHook.log。");
        }

        // Kerosene watches for a changed, complete file every 500 ms. File.Move also
        // reserves the slot without replacing another tool's pending command.
        internal string Exchange(params string[] commands) {
            if (!running()) throw new IOException("当前游戏进程已退出。");
            string token = "LT" + Guid.NewGuid().ToString("N");
            string body = "state " + token + "\n" + string.Join("\n", commands) + "\n";
            string temp = commandFile + "." + token + ".tmp";
            bool installed = false;
            try {
                using (var log = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                    log.Seek(0, SeekOrigin.End);
                    File.WriteAllText(temp, body, new UTF8Encoding(false));
                    if (File.Exists(commandFile)) throw new IOException("Kerosene 的 lab.run 正在被占用，请等现有任务结束或移走旧文件。");
                    File.Move(temp, commandFile);
                    installed = true;
                    var lines = new StringBuilder();
                    string partial = "";
                    bool mine = false;
                    byte[] buf = new byte[8192];
                    var watch = Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds < timeout && running()) {
                        if (log.Length < log.Position) throw new IOException("游戏日志已重新创建，请重新连接。");
                        int n = log.Read(buf, 0, buf.Length);
                        if (n == 0) { Thread.Sleep(45); continue; }
                        string[] parts = (partial + Encoding.UTF8.GetString(buf, 0, n)).Split('\n');
                        partial = parts[parts.Length - 1];
                        if (partial.Length > 65536) throw new IOException("游戏日志格式异常。");
                        for (int i = 0; i + 1 < parts.Length; i++) {
                            string line = parts[i].TrimEnd('\r');
                            const string prefix = "[Kerosene] lab: ";
                            int offset = line.IndexOf(prefix, StringComparison.Ordinal);
                            if (offset < 0) continue;
                            string entry = line.Substring(offset + prefix.Length);
                            if (entry == "> state " + token) { mine = true; continue; }
                            if (!mine) continue;
                            if (entry.StartsWith("> state LT", StringComparison.Ordinal))
                                throw new IOException("另一个请求已占用游戏通道。");
                            if (entry == "done") {
                                if (!Regex.IsMatch(lines.ToString(), "^" + token + @" player (?!0:0 )[0-9A-Fa-f]+:[0-9A-Fa-f]+ .* alive 1\b", RegexOptions.Multiline))
                                    throw new IOException("当前没有存活且可操作的角色。");
                                return lines.ToString();
                            }
                            lines.Append(entry).Append('\n');
                            if (lines.Length > 131072) throw new IOException("游戏回执过大。");
                        }
                    }
                    throw new IOException("未收到本次游戏回执，请确认已进入自由活动、取消暂停并加载了 Kerosene。");
                }
            } finally {
                // Only remove the exact request we created. Leave any foreign file untouched.
                if (installed && File.Exists(commandFile) && File.ReadAllText(commandFile) == body) File.Delete(commandFile);
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }

    internal static class Actions {
        internal const string WantedGet = "0xF6740262543ACD06", WantedMax = "0x1D4867B52FB3052E",
            DamageGet = "0x0D0FFA028A20618C", BondGet = "0x079CC8ACD422F8FD", ProfileGet = "0x6FD083FFCF8D1155",
            ProfileCondition = "0x8E7E5529D775CC9F", FocusGet = "0xCB46515410D66217";
        internal static string N(string id, string args = "") { return "native " + id + (args.Length == 0 ? "" : " " + args); }
        internal static ulong Value(string log, string id) {
            var hits = Regex.Matches(log, "^native " + id + @" .*?-> ([0-9a-fA-F]{16}) [0-9a-fA-F]{16}$", RegexOptions.Multiline);
            if (hits.Count == 0) throw new IOException("缺少游戏读回值 " + id);
            return ulong.Parse(hits[hits.Count-1].Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
        internal static void Expect(string log, string id, ulong target) {
            if (Value(log, id) != target) throw new IOException("已发送，游戏读回值与目标不一致。");
        }
        internal static readonly string[] Accounts = { "随身现金", "银行（BuckMe）", "藏钱处（stash）" };
        internal static readonly string[] Bonds = { "Running on Empty", "Not So Hot", "Crazy in Love", "Hot Together" };
        internal static readonly string[] Profiles = { "专业", "老练", "暴力", "疯狂" };
        internal static void Cash(Lab lab, int account, int amount) {
            int cap = account == 0 ? 20000 : 999999999;
            if (account < 0 || account >= Accounts.Length || amount < 1 || amount > cap)
                throw new ArgumentOutOfRangeException("amount", "这个账户的目标范围是 1–" + cap.ToString("N0") + "。");
            string bucket = new[] { "wallet", "bank", "stash" }[account];
            string number = amount.ToString(CultureInfo.InvariantCulture);
            string log = lab.Exchange("wallet " + (account == 0 ? "" : bucket + " ") + "set " + number);
            var m = Regex.Match(log, "^wallet " + bucket + " set " + number + @": (.*), (-?\d+) -> (-?\d+)$", RegexOptions.Multiline);
            if (!m.Success || m.Groups[1].Value != "ok" || m.Groups[3].Value != number)
                throw new IOException(m.Success ? "游戏返回 " + m.Groups[1].Value + "，余额 " + m.Groups[3].Value : "没有收到余额回执。");
        }
        internal static long Balance(Lab lab, int account) {
            var m = Regex.Match(lab.Exchange("wallet"), @"^wallet game balances: cash (\d+), bank (\d+), stash (\d+), total (\d+)$", RegexOptions.Multiline);
            if (!m.Success) throw new IOException("没有读到游戏账户余额。");
            return long.Parse(m.Groups[account + 1].Value, CultureInfo.InvariantCulture);
        }
        internal static string Actor(string log) {
            var m = Regex.Match(log, @"^LT[0-9a-f]{32} player ([0-9A-Fa-f]{1,16}):([0-9A-Fa-f]{1,16}) ", RegexOptions.Multiline);
            if (!m.Success) throw new IOException("无法确认当前角色。");
            return "0x" + m.Groups[1].Value + " 0x" + m.Groups[2].Value;
        }
        internal static bool Exists(Lab lab, string actor) {
            const string id = "0xD1F0E9882BD42914";
            return Value(lab.Exchange(N(id, actor)), id) != 0;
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
        internal static void Stars(Lab lab, bool max) {
            ulong n = max ? Value(lab.Exchange(N(WantedMax)), WantedMax) : 0;
            if (max && (n < 1 || n > 6)) throw new IOException("当前剧情阶段没有可用的警星上限。");
            var ops = new List<string> { N("0x6D738559B1B46693", "me") };
            if (max) ops.Add(N("0x88C97E5E37D82C5F", "me " + n));
            ops.Add("wait 200");
            ops.Add(N(WantedGet, "me"));
            Expect(lab.Exchange(ops.ToArray()), WantedGet, n);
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
                throw new IOException("游戏限制了此档位，已保留章节限制。");
            // Level and displayed state are separate. Change the label only after the level matched.
            Expect(lab.Exchange(N("0x3F29BC097139E9E0", tier.ToString(CultureInfo.InvariantCulture)), N(BondGet)), BondGet, (ulong)tier);
        }
        internal static void Profile(Lab lab, int who, int tier) {
            string role = who == 0 ? "0x257E5BAC" : "0x2FE5AF54";
            if (Value(lab.Exchange(N(ProfileCondition, role)), ProfileCondition) != 0)
                throw new IOException("此角色有特殊剧情侧写，已保留当前状态。");
            float[] targets = { 4f, -26f, -56f, -86f };
            ulong[] levels = { 7, 5, 4, 2 };
            string bits = "0x" + BitConverter.ToUInt32(BitConverter.GetBytes(targets[tier]), 0).ToString("X8");
            string log = lab.Exchange(N("0x4FA3A918D3A62600", role + " " + bits), N(ProfileGet, role));
            Expect(log, ProfileGet, levels[tier]);
        }
        internal static void Focus(Lab lab) {
            string log = lab.Exchange(N("0x74C5D2DAF356C98E", "me 0 0x3F800000"), N(FocusGet, "me 0"));
            float value = BitConverter.ToSingle(BitConverter.GetBytes((uint)Value(log, FocusGet)), 0);
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.99f) throw new IOException("专注槽没有确认回满。");
        }
    }
}
