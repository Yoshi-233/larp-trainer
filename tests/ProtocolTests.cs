// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using LarpTrainer;
class ProtocolTests {
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static void Fails(Action a) { try { a(); } catch (IOException) { return; } throw new Exception("Expected refusal"); }
    static string dir, log, run;
    static string Line(string x) { return "[00:01] [Kerosene] lab: " + x + "\r\n"; }
    static string Returned(string id, ulong value) {
        return Line("native " + id + " args -> " + value.ToString("X16") + " 0000000000000000");
    }
    static void Respond(Action<Lab> action, Func<string[], string> response, bool live = true, int requests = 1) {
        var lab = new Lab(dir, () => true, 10000);
        var server = Task.Run(delegate {
            string previous = null;
            for (int i = 0; i < requests; i++) {
                var w = Stopwatch.StartNew(); string[] cmd = null;
                while (w.ElapsedMilliseconds < 9000) {
                    if (File.Exists(run)) {
                        try { string[] lines; using (var file=new FileStream(run,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) using(var reader=new StreamReader(file)) lines=reader.ReadToEnd().TrimEnd('\n').Split('\n'); if (lines.Length > 0 && lines[0] != previous) { cmd = lines; break; } }
                        catch (FileNotFoundException) { }
                    }
                    Thread.Sleep(5);
                }
                Check(cmd != null,"Missing test request"); previous = cmd[0];
                string token = cmd[0].Substring(6);
                string text = Line("> state " + token) + Line(token + " player " + (live ? "12:14" : "0:0") + " model 0021 heading 1.00 visible 1 alive 1 speed 0.00") + response(cmd) + Line("done");
                // The final receipt line can span two reads.
                File.AppendAllText(log,text.Substring(0,text.Length-3)); Thread.Sleep(65);
                File.AppendAllText(log,text.Substring(text.Length-3));
            }
        });
        try { action(lab); } finally { server.GetAwaiter().GetResult(); }
        Check(!File.Exists(run), "Our request was not cleaned up");
    }
    static void Main() {
        dir = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,"Kerosene"));
        log = Path.Combine(dir,"ViceHook.log"); run = Path.Combine(dir,"Kerosene","lab.run");
        try {
            File.WriteAllText(log, "[Kerosene] v0.10.1-alpha-lt-beta1 ready (game 1794606036, ViceHook 000302, larp): test\n" + Line("done"));
            var lab = new Lab(dir, () => true, 120);
            lab.CheckVersion();
            File.AppendAllText(log, "[Kerosene] v0.10.1-alpha-lt-beta1 ready (game 99, ViceHook 000302, larp): test\n");
            Fails(lab.CheckVersion);
            Check(Actions.Coordinates("-1.25, 3.0 0") == "-1.25 3 0","Coordinate normalization");
            foreach (string bad in new[] {"12", "1 2 3 4", "NaN 2", "0 Infinity", "1 2\\ntpg 2 2"})
                Fails(() => Actions.Coordinates(bad));
            Respond(l => Check(Actions.Position(l) == "-5 3.2 4", "Bookmark"), c => {
                Check(c[1] == "where", "Read current mover position");
                return Line("at -5.0 3.2 4.0 heading 2.1");
            });
            Respond(l => Fails(() => Actions.Waypoint(l)), c => Returned(Actions.WaypointActive, 0));
            Respond(l => Check(Actions.Waypoint(l) == "-12.5 42", "Waypoint XY lanes"), c =>
                c[1] == Actions.N(Actions.WaypointActive) ? Returned(Actions.WaypointActive, 1) :
                Returned(Actions.WaypointCoords,0x42280000C1480000ul) + Returned(Actions.WaypointActive, 1), true, 2);
            foreach (string destination in new[] {"1 2", "1 2 0"}) {
                Respond(l => Check(Actions.Teleport(l,destination).Contains("1 2 0"),"Read back actual landing"), c => {
                    Check(c[1] == "tpg " + destination && c[2] == "where", "Ground/exact landing mode");
                    return Line("tpg landed, ground 0.0, put at 0.0, 300 ms") + Line("> where") + Line("at 1.0 2.0 0.0 heading 2.1");
                });
            }
            Respond(l => Fails(() => Actions.Teleport(l,"1 2")), c => Line("tpg NO GROUND, ground 0.0, put at 0.0, 10000 ms"));
            Respond(l => Fails(() => Actions.Teleport(l,"1 2")), c => Line("tpg landed, ground 0.0, put at 1.0, 300 ms"));
            Respond(l => Fails(() => Actions.Teleport(l,"1 2")), c => Line("tpg landed, ground 0.0, put at 1.0, 300 ms") + Line("> where") + Line("at 850.0 99.0 1.0 heading 0.0"));
            Respond(l => Actions.Cash(l,1,1000000), c => { Check(c[1] == "wallet bank set 1000000","Wrong bank"); return Line("wallet bank set 1000000: ok, 20 -> 1000000"); });
            Respond(l => Actions.Cash(l,0,1), c => { Check(c[1] == "wallet set 1", "Wrong pocket"); return Line("wallet wallet set 1: ok, 20 -> 1"); });
            Respond(l => Actions.Cash(l,2,123), c => { Check(c[1] == "wallet stash set 123", "Wrong stash"); return Line("wallet stash set 123: ok, 1 -> 123"); });
            Respond(l => Fails(() => Actions.Cash(l,0,200)), c => Line("wallet wallet set 200: ok, 1 -> 100"));
            Respond(l => Fails(() => Actions.Cash(l,1,100)), c => Line("wallet bank set 100: no cash item, 0 -> 0"));
            Respond(l => Fails(() => l.Exchange()), c => "", false);
            Respond(l => Check(Actions.Balance(l,1) == 302, "Balance mapping"), c => Line("wallet game balances: cash 211, bank 302, stash 410, total 923"));
            Respond(l => Actions.God(l,true,"0x12 0x14"), c => { Check(c[1].EndsWith("0x14 1") && c[2].EndsWith("0x14 0"),"Wrong god flags"); return Line("native " + Actions.DamageGet + " me -> 0000000000000000 0000000000000000"); });
            Respond(l => Fails(() => Actions.Stars(l,"0x12 0x14",false)), c => {
                Check(c[1].EndsWith("0x12 0x14") && c[3] == Actions.N(Actions.WantedGet,"0x12 0x14"),"Wanted action lost its actor");
                return Line("native " + Actions.WantedGet + " 0x12 0x14 -> 0000000000000002 0000000000000000");
            });
            Respond(l => Actions.Focus(l,"0x12 0x14"), c => {
                Check(c[1].EndsWith("0x12 0x14 0 0x3F800000") && c[2].EndsWith("0x12 0x14 0"),"Focus action lost its actor");
                return Line("native " + Actions.FocusGet + " 0x12 0x14 0 -> 000000003f800000 0000000000000000");
            });
            int getNeed = 0;
            Respond(l => Check(Actions.SetNeed(l,true,17).Contains("50 → 17"),"Fatigue readback"), c => {
                if (c[1] == Actions.N(Actions.CharacterId)) return Returned(Actions.CharacterId,0x257E5BAC);
                Check(c[c.Length-1] == Actions.N(Actions.StatGet,"0x257E5BAC 10"),"Fatigue owner/slot");
                if (++getNeed == 1) return Returned(Actions.StatGet,50);
                Check(c[1] == Actions.N(Actions.StatSet,"0x257E5BAC 10 17"),"Fatigue target");
                return Returned(Actions.StatGet,17);
            },true,3);
            Respond(l => Fails(() => Actions.SetNeed(l,false,20)), c => Returned(Actions.CharacterId,0));
            int workouts = 0;
            Respond(l => Check(Actions.Workout(l,true).Contains("0 → 1"),"Workout not verified"), c => {
                if (c[1] == Actions.N(Actions.CharacterId)) return Returned(Actions.CharacterId,0x2FE5AF54);
                if (c[1].StartsWith("bset")) {
                    Check(c[1].Contains("0xB3634B85"),"Wrong workout protagonist");
                    return Returned("0x37FD10C1898043D5",1) + Line("native buf1 " + (workouts++).ToString("X16") + " 0000000000000001 0");
                }
                Check(c[2].EndsWith(" 60 1"),"Wrong treadmill activity");
                return Returned("0x2D863BDBD9D067A5",0) + Returned("0xE5DA754A18F1D809",0);
            },true,5);
            Respond(l => Actions.Stealth(l,"0x12 0x14",true), c => {
                Check(c[1] == Actions.N(Actions.IgnoreEveryone,"0x12 0x14 1") && c[2] == Actions.N(Actions.IgnorePolice,"0x12 0x14 1"),"Both ignore commands must target the intended actor");
                string reply = ""; for (int i = 1; i < c.Length; i++) {
                    Check(c[i].EndsWith(" 0x12 0x14 1"),"Ignore switch targeted another player");
                    reply += Line(c[i] + " -> 0000000000000000 0000000000000000");
                }
                return reply;
            });
            int heatReads = 0;
            Func<string[],string> heat = c => {
                string reply = "";
                bool records = c[1].StartsWith("native 0x15FA506FF1BA23FF");
                if (records) heatReads++;
                for (int i = 1; i < c.Length; i++) {
                    if (!c[i].StartsWith("native ")) continue;
                    ulong value = records && i == 1 && heatReads == 1 ? 1u : 0u;
                    reply += Line(c[i] + " -> " + value.ToString("X16") + " 0000000000000000");
                }
                return reply;
            };
            Respond(l => Check(Actions.ClearHeat(l,"0x12 0x14").Contains(Ui.Chinese ? "警方关注已清除，当前 0 星" : "Police attention cleared. Wanted level: 0 stars."),"Nonzero heat at zero stars was missed"),heat,true,5);
            Respond(l => Fails(() => Actions.ClearHeat(l,"0x12 0x14")),c => {
                string reply = heat(c);
                return c[1].StartsWith("native 0x15FA506FF1BA23FF") ?
                    reply.Replace("0x14 4 0 0 1 -> 0000000000000000","0x14 4 0 0 1 -> 0000000000000001") : reply;
            },true,5);
            int staminaCalls = 0;
            Respond(l => {
                uint saved = Actions.LockStamina(l,"0x12 0x14");
                Check(saved == 0x3F000000,"Lost original stamina multiplier");
                Actions.UnlockStamina(l,"0x12 0x14",saved);
            },c => {
                switch (++staminaCalls) {
                    case 1: return Returned(Actions.DrainGet,0x3F000000) + Returned(Actions.StaminaMax,0x42200000);
                    case 2:
                        Check(c[2] == Actions.N(Actions.DrainSet,"0x12 0x14 0"),"Stamina drain not locked");
                        return Returned(Actions.DrainGet,0) + Returned(Actions.StaminaGet,0x42200000) + Returned(Actions.StaminaMax,0x42200000);
                    case 3: return Returned(Actions.DrainGet,0);
                    default:
                        Check(c[1].EndsWith("0x12 0x14 0x3F000000"),"Stamina must restore the original multiplier");
                        return Returned(Actions.DrainGet,0x3F000000);
                }
            },true,4);
            Respond(l => Actions.Bond(l,2), c => { Check(c[1].EndsWith("0x7B63028A"),"Wrong tier"); return Line("native " + Actions.BondGet + " -> 0000000000000002 0000000000000000"); });
            Respond(l => Fails(() => Actions.Profile(l,1,0)), c => { Check(c[1].EndsWith("0x2FE5AF54"),"Wrong character"); return Line("native " + Actions.ProfileCondition + " 0x2FE5AF54 -> 0000000000000003 0000000000000000"); });
            try { Actions.Cash(lab,0,20001); throw new Exception("Over-limit accepted"); } catch (ArgumentOutOfRangeException) {}
            Fails(() => lab.Exchange("wallet")); Check(!File.Exists(run),"Timeout left stale commands");
            File.WriteAllText(run,"someone else's job"); Fails(() => lab.Exchange("wallet"));
            Check(File.ReadAllText(run) == "someone else's job","Overwrote foreign command file");
            Console.WriteLine("Protocol tests passed (scripted game replies).");
        } finally { Directory.Delete(dir,true); }
    }
}
