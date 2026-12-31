using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;

[assembly:AssemblyTitle("Tray Wake Guard")]
[assembly:AssemblyProduct("Tray Wake Guard")]
[assembly:AssemblyDescription("ChatGPT 桌面端运行时可选常亮或省电防睡眠")]
[assembly:AssemblyVersion("1.1.0.0")]
[assembly:AssemblyFileVersion("1.1.0.0")]

namespace TrayWakeGuard {
    internal static class Program {
#if FIXTURE
        const string Key=@"Local\TWG.Lab.";
#else
        const string Key=@"Local\TrayWakeGuard.1.";
#endif
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        internal static void Alert(Exception e){MessageBox.Show(e.Message,Install.Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        [STAThread] static int Main(string[] args) {
            try {
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                string mode=args.Length==0?"":args[0].ToLowerInvariant();
                string prefix=Key+WindowsIdentity.GetCurrent().User.Value;
                if(mode=="--exit" || mode=="--toggle" || mode=="--bright" || mode=="--eco") {
                    EventWaitHandle cmd;
                    if(!EventWaitHandle.TryOpenExisting(prefix+mode,out cmd)) return 2;
                    using(cmd) cmd.Set();
                    return 0;
                }
                if(!Install.Installed && mode!="--portable"){
                    if(mode!="")return 2;
                    DialogResult choice=MessageBox.Show("是否安装 Tray Wake Guard 并在每次登录时自动启动？\n\n"+
                        "是　仅为当前用户安装到\n"+Install.FileName+"\n\n否　仅本次试用，不添加启动项\n取消　直接退出\n\n"+
                        "GPT 运行时默认保持屏幕常亮。右键托盘图标可选省电模式。",Install.Title,
                        MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                    if(choice==DialogResult.Cancel)return 0;
                    if(choice==DialogResult.Yes){
                        using(var check=new Mutex(false,prefix)){
                            if(!check.WaitOne(0)){MessageBox.Show("请先从托盘退出正在运行的副本。",Install.Title);return 1;}
                            check.ReleaseMutex();
                        }
                        Install.CopyAndStart();return 0;
                    }
                    mode="--trial";
                }
                bool first;
                using(var mutex=new Mutex(true,prefix,out first)){
                    if(!first){if(mode!="--tray" && mode!="--portable")MessageBox.Show("已在运行，请查看任务栏托盘。",Install.Title);return 2;}
                    try {
                        using(var w=new Tray(prefix,mode=="--welcome"||mode=="--trial")) Application.Run();
                    } finally {mutex.ReleaseMutex();}
                }
                return 0;
            } catch(Exception e){ Alert(e);return 1; }
        }
    }

    // An invisible top-level window receives power, resume and logoff broadcasts.
    internal sealed class Tray : NativeWindow, IDisposable {
        readonly Watch watch=new Watch();
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=2000};
        readonly EventWaitHandle stop,flip,bright,eco;
        readonly ContextMenuStrip menu=new ContextMenuStrip();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Icon[] icons=new Icon[4];
        readonly ToolStripMenuItem app=new ToolStripMenuItem(),power=new ToolStripMenuItem(),
            screen=new ToolStripMenuItem(),
            brightMode=new ToolStripMenuItem("常亮模式　防睡眠并保持亮屏"),
            ecoMode=new ToolStripMenuItem("省电模式　防睡眠，允许熄屏"),
            toggle=new ToolStripMenuItem("启用自动防睡眠"),startup=new ToolStripMenuItem("登录时启动"),
            battery=new ToolStripMenuItem("电池供电时，系统可能限制防睡眠时长");
        bool done=false;
        public Tray(string id,bool hello) {
            stop=new EventWaitHandle(false,EventResetMode.AutoReset,id+"--exit");
            flip=new EventWaitHandle(false,EventResetMode.AutoReset,id+"--toggle");
            bright=new EventWaitHandle(false,EventResetMode.AutoReset,id+"--bright");
            eco=new EventWaitHandle(false,EventResetMode.AutoReset,id+"--eco");
            CreateHandle(new CreateParams { Caption="Tray Wake Guard Monitor",Style=0 });
            for(int i=0;i<4;i++)icons[i]=Glyph.Make(i);
            var title=new ToolStripLabel(Install.Title+"  1.1"+(Install.Installed?"":"  ·  试用"));
            title.Font=new Font(menu.Font,FontStyle.Bold);
            menu.Items.Add(title);
            menu.Items.Add(new ToolStripSeparator());
            app.Enabled=power.Enabled=screen.Enabled=battery.Enabled=false;
            menu.Items.Add(app);menu.Items.Add(power);menu.Items.Add(screen);menu.Items.Add(battery);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(toggle);
            toggle.Click+=delegate{Toggle();};
            menu.Items.Add(brightMode);menu.Items.Add(ecoMode);
            brightMode.Click+=delegate{SetMode(true);};
            ecoMode.Click+=delegate{SetMode(false);};
            if(Install.Installed){
                menu.Items.Add(startup);
                startup.Click+=delegate{try{Install.Startup=!Install.Startup;startup.Checked=Install.Startup;}catch(Exception ex){Program.Alert(ex);}};
                startup.Checked=Install.Startup;
            }
            menu.Items.Add("使用说明",null,delegate{
                MessageBox.Show("左键单击图标可开启或暂停，右键查看状态。\n\n"+
                    "绿勾　已请求阻止系统自动睡眠\n灰圈　正在等待 ChatGPT\n黄条　暂停或电量过低\n红色　检测或请求失败\n\n"+
                    "最小化、关闭到托盘时仍生效。完全退出 GPT 后自动解除。\n"+
                    "常亮模式默认保持亮屏，省电模式允许自动熄屏。\n手动睡眠、锁屏和关机仍由系统管理。\n"+
                    "电池供电时，现代待机会限制请求时长。电量低至 5% 或系统报告危急电量时暂停。",Install.Title);
            });
            menu.Items.Add(new ToolStripSeparator());
            if(Install.Installed)menu.Items.Add("卸载 Tray Wake Guard…",null,delegate{
                if(MessageBox.Show("移除本工具、偏好和登录启动项？\n保留 ChatGPT 以及其他文件。",
                    Install.Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                try {Install.Remove();Application.ExitThread();}catch(Exception ex){Program.Alert(ex);}
            });
            menu.Items.Add("退出",null,delegate{Application.ExitThread();});
            tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)Toggle();};
            watch.Enabled=!Install.Paused;watch.KeepDisplay=Install.KeepDisplay;
            Refresh();tray.Visible=true;
            timer.Tick+=delegate{
                if(stop.WaitOne(0)){Application.ExitThread();return;}
                if(bright.WaitOne(0))SetMode(true);
                else if(eco.WaitOne(0))SetMode(false);
                else if(flip.WaitOne(0))Toggle();
                else Refresh();
            };
            timer.Start();
            if(hello) tray.ShowBalloonTip(4000,Install.Title,"已在托盘运行。左键切换防睡眠，右键查看状态。",ToolTipIcon.Info);
        }
        void SetMode(bool keep){
            watch.KeepDisplay=keep;Refresh();
            try{Install.KeepDisplay=keep;}catch(Exception e){Program.Alert(e);}
        }
        void Toggle(){
            watch.Enabled=!watch.Enabled;Refresh();
            try{Install.Paused=!watch.Enabled;}catch(Exception e){Program.Alert(e);}
        }
        void Refresh(){
            watch.Refresh();
            string a=watch.Probe.Error!=0?"检测失败 "+watch.Probe.Error:watch.Running?"运行中":"未运行";
            string b=watch.Power.Active?"已请求":watch.Suspended?"休眠中":!watch.Enabled?"已暂停":
                watch.Critical?"低电量暂停":watch.Power.Error!=0?"请求失败 "+watch.Power.Error:"未启用";
            string d=watch.Screen.Active?"已请求常亮":watch.Screen.Error!=0?"请求失败 "+watch.Screen.Error:
                watch.KeepDisplay?"未请求":"允许自动熄屏";
            int color=(watch.Probe.Error!=0 || watch.Power.Error!=0 || watch.Screen.Error!=0)?3:watch.Power.Active?1:(!watch.Enabled || watch.Critical)?2:0;
            string tip="Tray Wake Guard "+(watch.KeepDisplay?"常亮":"省电")+"\nGPT："+a+"  防睡眠："+b+"\n屏幕："+d+(watch.OnBattery?"（电池）":"");
            if(tip.Length>63)tip=tip.Substring(0,63);
            brightMode.Checked=watch.KeepDisplay;ecoMode.Checked=!watch.KeepDisplay;
            toggle.Checked=watch.Enabled;screen.Text="屏幕　"+d;
            if(tray.Text==tip)return;
            tray.Icon=icons[color];tray.Text=tip;
            app.Text="ChatGPT / Codex　"+a;power.Text="系统防睡眠　"+(watch.Power.Active?"已开启（系统请求）":b);
            battery.Visible=watch.OnBattery;toggle.Checked=watch.Enabled;
        }
        protected override void WndProc(ref Message m){
            if(!done){
                if(m.Msg==0x218){ // WM_POWERBROADCAST
                    int e=m.WParam.ToInt32();
                    if(e==4){watch.Suspended=true;watch.Release();}
                    else if(e==18 || e==7 || e==6){watch.Suspended=false;watch.Release();Refresh();}
                    else if(e==10)Refresh();
                }
                if(m.Msg==0x11){m.Result=new IntPtr(1);return;} // allow logoff
                if(m.Msg==0x16 && m.WParam!=IntPtr.Zero){watch.Dispose();Application.ExitThread();}
            }
            base.WndProc(ref m);
        }
        public void Dispose(){
            if(done)return; done=true;timer.Stop();watch.Dispose();tray.Visible=false;
            tray.Dispose();timer.Dispose();menu.Dispose();
            foreach(var i in icons)if(i!=null)i.Dispose();
            stop.Dispose();flip.Dispose();bright.Dispose();eco.Dispose();DestroyHandle();
        }
    }
}