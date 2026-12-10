// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LarpTrainer {
    internal sealed partial class Panel {
        internal static string B(string en,string zh) { return Ui.Chinese ? zh : en; }
        internal sealed class Entry {
            internal readonly string Id, English, Chinese, Kind;
            internal Entry(string[] row) { Id=row[0]; English=row[1]; Chinese=row[2]; Kind=row[3]; }
            public override string ToString() { return B(English,Chinese); }
        }
        internal static readonly List<Entry> Catalogue = LoadCatalogue();
        static List<Entry> LoadCatalogue() {
            var list = new List<Entry>();
            var seen = new HashSet<string>();
            using (var reader = new StreamReader(typeof(Panel).Assembly.GetManifestResourceStream("LarpTrainer.Actions"))) {
                string line;
                while ((line=reader.ReadLine()) != null) {
                    var fields=line.Split('|');
                    if (fields.Length != 6 || !seen.Add(fields[0])) throw new InvalidDataException("Invalid trainer catalogue.");
                    list.Add(new Entry(fields));
                }
            }
            return list;
        }
        const int SelectedTool = 27;
        readonly ComboBox tools = new ComboBox { Name="BetaTools", Width=320, DropDownStyle=ComboBoxStyle.DropDownList, MaxDropDownItems=18 };
        readonly ComboBox slot = Choice(new[] {"1","2","3","4"});
        readonly ComboBox keyboard = Choice(new[] {"Ctrl + Num 6","Ctrl + Num 7","Ctrl + Num 8","Ctrl + Num 9","Ctrl + F1","Ctrl + F2","Ctrl + F3","Ctrl + F4"});
        readonly ComboBox pad = Choice(new[] {"—","Back + A","Back + B","Back + X","Back + Y"});
        readonly string[] favorites = {"heal","repair","bookmarks","dash"};
        readonly int[] keys = {0,1,2,3}, pads = {0,0,0,0};
        readonly bool[] betaHeld = new bool[4];
        readonly Label bound = new Label { AutoSize=true, MaximumSize=new System.Drawing.Size(690,0) };
        bool noXinput;
        [StructLayout(LayoutKind.Sequential)] struct Controller {
            public uint Packet;
            public ushort Buttons;
            public byte LeftTrigger,RightTrigger;
            public short LX,LY,RX,RY;
        }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint user,out Controller state);
        string BetaFile { get { return settingsFile+".favorites"; } }
        static Entry FindTool(string id) { return Catalogue.Find(x => x.Id==id); }
        void AddBetaControls(TableLayoutPanel page) {
            var run = Button("",delegate { Submit(SelectedTool,true); });
            var assign = Button("",BindFavorite);
            var install = Button("",InstallMenyoo);
            var help = new Label { AutoSize=true,MaximumSize=new System.Drawing.Size(690,0) };
            var advanced = new Label { AutoSize=true,MaximumSize=new System.Drawing.Size(690,0) };
            var title = new Label { AutoSize=true };
            slot.Width=46;
            ReadFavorites();
            foreach (var item in Catalogue) tools.Items.Add(item.ToString());
            tools.SelectedIndex=0;
            page.Controls.Add(Row(title,tools,run));
            page.Controls.Add(help);
            page.Controls.Add(Row(slot,keyboard,pad,assign));
            page.Controls.Add(bound);
            page.Controls.Add(Row(install,advanced));
            slot.SelectedIndexChanged += delegate { LoadBinding(); };
            translateControls.Add(delegate {
                title.Text=B("Story tools","故事模式工具");
                run.Text=B("Run / open in game","执行／在游戏中打开");
                assign.Text=B("Save favourite binding","保存常用功能及按键");
                install.Text=B("Install Menyoo DX12 (optional)","安装 Menyoo DX12（可选）");
                advanced.Text=B("Menyoo: nitro, auto-drive, outfit presets, telekinesis, scene editor, co-op and scripts. Open with RB + D-pad Down or F7.","Menyoo 提供氮气、自动驾驶、外观预设、念动力、场景编辑、合作和脚本。用 RB＋十字键下或 F7 打开。");
                help.Text=B("Choose a tool and run it, or bind it to a favourite below. Menu entries open inside the game. Use arrows and Enter; Backspace returns.","选一项直接执行，或在下面绑定快捷键。目录和参数在游戏中打开，用方向键和回车操作，退格返回。");
                int selected=tools.SelectedIndex;
                tools.BeginUpdate();
                try { for(int i=0;i<Catalogue.Count;i++) tools.Items[i]=Catalogue[i].ToString(); tools.SelectedIndex=selected; }
                finally { tools.EndUpdate(); }
                LoadBinding();
            });
        }
        void ReadFavorites() {
            try {
                if (!File.Exists(BetaFile)) return;
                var rows=File.ReadAllLines(BetaFile);
                if(rows.Length!=favorites.Length) return;
                var ids=new string[4]; var vk=new int[4]; var gp=new int[4];
                for(int i=0;i<4;i++) {
                    var c=rows[i].Split('|');
                    if(c.Length!=3 || FindTool(c[0])==null || !int.TryParse(c[1],out vk[i]) || vk[i]<0 || vk[i]>=keyboard.Items.Count ||
                        !int.TryParse(c[2],out gp[i]) || gp[i]<0 || gp[i]>=pad.Items.Count) return;
                    ids[i]=c[0];
                }
                if(vk.Distinct().Count()!=4 || gp.Where(x=>x!=0).Distinct().Count()!=gp.Count(x=>x!=0)) return;
                ids.CopyTo(favorites,0); vk.CopyTo(keys,0); gp.CopyTo(pads,0);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        void LoadBinding() {
            int i=slot.SelectedIndex;
            keyboard.SelectedIndex=keys[i]; pad.SelectedIndex=pads[i];
            bound.Text=string.Join("    ",favorites.Select((id,n)=> (n+1)+". "+FindTool(id)+" ["+keyboard.Items[keys[n]]+(pads[n]==0?"":" / "+pad.Items[pads[n]])+"]").ToArray());
        }
        void BindFavorite() {
            int selected=slot.SelectedIndex, key=keyboard.SelectedIndex, controller=pad.SelectedIndex;
            for(int i=0;i<4;i++) if(i!=selected && (keys[i]==key || (controller!=0 && pads[i]==controller))) {
                status.Text=B("Another favourite uses that binding.","另一个常用项已绑定该按键。"); return;
            }
            var rows=new string[4];
            var id=Catalogue[tools.SelectedIndex].Id;
            for(int i=0;i<4;i++) rows[i]=i==selected ? id+"|"+key+"|"+controller : favorites[i]+"|"+keys[i]+"|"+pads[i];
            string tmp=BetaFile+".new";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(BetaFile));
                File.WriteAllLines(tmp,rows);
                if(File.Exists(BetaFile)) File.Replace(tmp,BetaFile,null); else File.Move(tmp,BetaFile);
                favorites[selected]=id; keys[selected]=key; pads[selected]=controller;
                LoadBinding();
                status.Text=B("Favourite saved.","常用功能已保存。");
            } catch(IOException ex) { status.Text=ex.Message; } catch(UnauthorizedAccessException ex) { status.Text=ex.Message; }
        }
        int PollFavorites(bool ctrl,bool alt,bool shift) {
            int controller=0;
            if(!noXinput && Array.Exists(pads,p=>p!=0)) {
                try {
                    for(uint user=0;user<4;user++) {
                        Controller state;
                        if(XInputGetState(user,out state)==0 && (state.Buttons&0x20)!=0) controller |= state.Buttons;
                    }
                } catch(DllNotFoundException) { noXinput=true; } catch(EntryPointNotFoundException) { noXinput=true; }
            }
            int press=-1;
            for(int i=0;i<4;i++) {
                int code=keys[i]<4 ? 0x66+keys[i] : 0x70+keys[i]-4;
                bool down=(ctrl && !alt && !shift && Down(code)) || (pads[i]>0 && (controller & (0x1000 << (pads[i]-1)))!=0);
                if(down && !betaHeld[i]) press=SelectedTool+1+i;
                betaHeld[i]=down;
            }
            return press;
        }
        static string RunTool(Lab lab, Entry tool, out int tone) {
            return ParseToolReceipt(tool,lab.Exchange("trainer "+tool.Id),out tone);
        }
        internal static string ParseToolReceipt(Entry tool,string report,out int tone) {
            string prefix="trainer "+tool.Id+" ";
            string line=report.Split('\n').LastOrDefault(x=>x.StartsWith(prefix,StringComparison.Ordinal));
            if(line==null) throw new IOException(B("Missing Beta runtime receipt. Close LARP and set up components again.","缺少 Beta 组件回执。请退出 LARP，重新准备运行组件。"));
            string value=line.Substring(prefix.Length).Trim();
            tone=value=="on" || value=="temporary" ? 0 : value=="off" ? 1 : 2;
            switch(value) {
                case "opened": return tool+" · "+B("Open in the game window","已在游戏窗口打开");
                case "on": return tool+" · "+B("On","已开启");
                case "off": return tool+" · "+B("Off","已关闭");
                case "temporary": return tool+" · "+B("Active for three seconds","已开启三秒");
                case "dispatched": return tool+" · "+B("Game callback ran; check the effect in game","已调用游戏操作，请在画面中确认效果");
                case "no-vehicle": throw new IOException(B("Enter a vehicle first.","请先进入载具。"));
                case "on-ground-only": throw new IOException(B("Land before using super jump.","请落地后再超级跳跃。"));
                case "in-air-only": throw new IOException(B("Jump before using air dash.","请先起跳，再使用空中冲刺。"));
                case "on-foot-only": throw new IOException(B("Exit the vehicle first.","请先下车。"));
                default: throw new IOException(tool+" · "+B("Unavailable in the current game state","当前游戏状态无法执行")+" ("+value+")");
            }
        }
        static bool RunnerOpen() {
            var running=Process.GetProcessesByName("larp");
            try { return running.Length!=0; } finally { foreach(var p in running) p.Dispose(); }
        }
        async void InstallMenyoo() {
            if(preparing || busy || closing || applyingTraining) return;
            if(RunnerOpen()) { status.Text=B("Save and close LARP before installation.","请保存并退出 LARP 后安装。"); return; }
            string root=folder.Text;
            if(RuntimeSetup.SelectedExe(root)==null) { Browse(); root=folder.Text; if(RuntimeSetup.SelectedExe(root)==null) return; }
            if(MessageBox.Show(this,B("Download the official Menyoo DX12 3.4.5 package (70 MiB), verify it and run its installer for this launcher?","下载 Menyoo DX12 3.4.5 官方原包（70 MiB），校验后为此启动器运行官方安装程序？")+"\n"+root,
                "Menyoo DX12",MessageBoxButtons.OKCancel)!=DialogResult.OK) return;
            preparing=true;
            status.Text=B("Downloading and verifying Menyoo. Keep the panel open.","正在下载并校验 Menyoo，请保持面板开启。");
            try {
                await Companion.Install(root);
                status.Text=B("Menyoo installer completed. Start LARP and use RB + D-pad Down. F7 can be rebound in Settings.","Menyoo 安装程序已完成。启动 LARP 后按 RB＋十字键下。F7 可在设置中改绑。");
            } catch(Exception ex) { status.Text=ex.Message; } finally { preparing=false; }
        }
    }
}
