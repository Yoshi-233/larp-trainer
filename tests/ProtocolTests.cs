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
    static void Respond(Action<Lab> action, Func<string[], string> response, bool live = true) {
        var lab = new Lab(dir, () => true, 2000);
        var server = Task.Run(delegate {
            var w = Stopwatch.StartNew();
            while (!File.Exists(run) && w.ElapsedMilliseconds < 1800) Thread.Sleep(5);
            var cmd = File.ReadAllLines(run);
            string token = cmd[0].Substring(6);
            string text = Line("> state " + token) + Line(token + " player " + (live ? "12:14" : "0:0") + " model 0021 heading 1.00 visible 1 alive 1 speed 0.00") + response(cmd) + Line("done");
            // The final receipt line can span two reads.
            File.AppendAllText(log,text.Substring(0,text.Length-3)); Thread.Sleep(65);
            File.AppendAllText(log,text.Substring(text.Length-3));
        });
        try { action(lab); } finally { server.GetAwaiter().GetResult(); }
        Check(!File.Exists(run), "Our request was not cleaned up");
    }
    static void Main() {
        dir = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,"Kerosene"));
        log = Path.Combine(dir,"ViceHook.log"); run = Path.Combine(dir,"Kerosene","lab.run");
        try {
            File.WriteAllText(log, "[Kerosene] v0.9.2-alpha ready (game 1794606036, ViceHook 000302, larp): test\n" + Line("done"));
            var lab = new Lab(dir, () => true, 120);
            lab.CheckVersion();
            File.AppendAllText(log, "[Kerosene] v0.9.2-alpha ready (game 99, ViceHook 000302, larp): test\n");
            Fails(lab.CheckVersion);
            Respond(l => Actions.Cash(l,1,1000000), c => { Check(c[1] == "wallet bank set 1000000","Wrong bank"); return Line("wallet bank set 1000000: ok, 20 -> 1000000"); });
            Respond(l => Actions.Cash(l,0,1), c => { Check(c[1] == "wallet set 1", "Wrong pocket"); return Line("wallet wallet set 1: ok, 20 -> 1"); });
            Respond(l => Actions.Cash(l,2,123), c => { Check(c[1] == "wallet stash set 123", "Wrong stash"); return Line("wallet stash set 123: ok, 1 -> 123"); });
            Respond(l => Fails(() => Actions.Cash(l,0,200)), c => Line("wallet wallet set 200: ok, 1 -> 100"));
            Respond(l => Fails(() => Actions.Cash(l,1,100)), c => Line("wallet bank set 100: no cash item, 0 -> 0"));
            Respond(l => Fails(() => l.Exchange()), c => "", false);
            Respond(l => Check(Actions.Balance(l,1) == 302, "Balance mapping"), c => Line("wallet game balances: cash 211, bank 302, stash 410, total 923"));
            Respond(l => Actions.God(l,true,"0x12 0x14"), c => { Check(c[1].EndsWith("0x14 1") && c[2].EndsWith("0x14 0"),"Wrong god flags"); return Line("native " + Actions.DamageGet + " me -> 0000000000000000 0000000000000000"); });
            Respond(l => Fails(() => Actions.Stars(l,false)), c => Line("native " + Actions.WantedGet + " me -> 0000000000000002 0000000000000000"));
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
