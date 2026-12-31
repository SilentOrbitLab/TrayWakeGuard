using System;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TrayWakeGuard {
    // A snapshot is needed only while waiting for GPT. Once found, a handle
    // stays tied to that exact process even if Windows later reuses its PID.
    internal sealed class DesktopProbe : IDisposable {
        const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
#if FIXTURE
        const string Image = "TwgTestTarget.exe";
#else
        const string Image = "ChatGPT.exe";
#endif
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Entry {
            public uint size, usage, pid;
            public UIntPtr heap;
            public uint module, threads, parent;
            public int priority;
            public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern SafeWaitHandle CreateToolhelp32Snapshot(uint what,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool Process32FirstW(SafeWaitHandle h,ref Entry e);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool Process32NextW(SafeWaitHandle h,ref Entry e);
        [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint pid,out uint sid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll",SetLastError=true)] static extern SafeWaitHandle OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(SafeWaitHandle handle,uint millis);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetPackageFamilyName(SafeWaitHandle process,ref uint length,StringBuilder family);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(SafeWaitHandle process,uint flags,StringBuilder name,ref uint length);
        readonly uint session;
        SafeWaitHandle current;
        public uint Pid { get; private set; }
        public int Error { get; private set; }
        public DesktopProbe() {
            if(!ProcessIdToSessionId(GetCurrentProcessId(),out session)) throw new InvalidOperationException("无法读取 Windows 会话。");
        }
        static bool Match(SafeWaitHandle handle) {
            uint size=1024;
            var path=new StringBuilder((int)size);
            if(!QueryFullProcessImageNameW(handle,0,path,ref size)) return false;
#if FIXTURE
            return String.Equals(path.ToString(), System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Image),StringComparison.OrdinalIgnoreCase);
#else
            if(!path.ToString().EndsWith(@"\app\"+Image,StringComparison.OrdinalIgnoreCase)) return false;
            size=128;
            var family=new StringBuilder((int)size);
            return GetPackageFamilyName(handle,ref size,family)==0 &&
                   String.Equals(family.ToString(),Family,StringComparison.OrdinalIgnoreCase);
#endif
        }
        public bool Running() {
            if(current!=null && WaitForSingleObject(current,0)==258) return true; // WAIT_TIMEOUT
            Dispose();
            Error=0;
            using(var snapshot=CreateToolhelp32Snapshot(2,0)) {
                var e=new Entry {size=(uint)Marshal.SizeOf(typeof(Entry))};
                if(snapshot.IsInvalid || !Process32FirstW(snapshot,ref e)) {
                    Error=Marshal.GetLastWin32Error();return false;
                }
                do {
                    uint sid;
                    if(!String.Equals(e.name,Image,StringComparison.OrdinalIgnoreCase) ||
                       !ProcessIdToSessionId(e.pid,out sid) || sid!=session) continue;
                    var h=OpenProcess(0x101000,false,e.pid); // SYNCHRONIZE | QUERY_LIMITED_INFORMATION
                    if(!h.IsInvalid && Match(h) && WaitForSingleObject(h,0)==258) {
                        current=h;Pid=e.pid;return true;
                    }
                    h.Dispose();
                } while(Process32NextW(snapshot,ref e));
                int err=Marshal.GetLastWin32Error();
                if(err!=18) Error=err;
            }
            return false;
        }
        public void Dispose() {
            if(current!=null) current.Dispose();
            current=null;Pid=0;
        }
    }

    internal sealed class SystemRequest : IDisposable {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Reason {
            public uint version,flags;
            [MarshalAs(UnmanagedType.LPWStr)] public string text;
            // Remaining space of the detailed-reason union on 64-bit Windows.
            public IntPtr reserved1,reserved2;
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern SafeFileHandle PowerCreateRequest(ref Reason reason);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool PowerSetRequest(SafeFileHandle h,int type);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool PowerClearRequest(SafeFileHandle h,int type);
        // Independent handles keep the SYSTEM request intact when the display mode changes.
        const int DisplayRequired=0, SystemRequired=1;
        readonly int type;
        public SystemRequest(bool display=false) {type=display?DisplayRequired:SystemRequired;}
        SafeFileHandle request;
        public bool Active { get { return request!=null; } }
        public int Error { get; private set; }
        public int Acquired { get; private set; }
        public int Cleared { get; private set; }
        public void Update(bool wanted) {
            Error=0;
            if(!wanted) {Dispose();return;}
            if(Active) return;
            var why=new Reason {version=0,flags=1,text=type==DisplayRequired?"Tray Wake Guard - ChatGPT 正在运行，保持屏幕常亮":"Tray Wake Guard - ChatGPT 正在运行，阻止系统自动睡眠"};
            var h=PowerCreateRequest(ref why);
            if(h.IsInvalid || !PowerSetRequest(h,type)) {
                Error=Marshal.GetLastWin32Error();h.Dispose();return;
            }
            request=h;Acquired++;
        }
        public void Dispose() {
            if(request==null)return;
            if(PowerClearRequest(request,type)) Cleared++;
            else Error=Marshal.GetLastWin32Error();
            request.Dispose();request=null; // Final handle closure also releases on abnormal exit.
        }
    }

    internal sealed class Watch : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct Battery { public byte ac,flags,percent,saver;public uint left,full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Battery b);
        public readonly DesktopProbe Probe=new DesktopProbe();
        public readonly SystemRequest Power=new SystemRequest();
        public readonly SystemRequest Screen=new SystemRequest(true);
        public bool Enabled=true, KeepDisplay=true, Suspended, Running, Critical, OnBattery;
        public void Release() {Screen.Dispose();Power.Dispose();}
        public static bool Low(byte ac,byte flags,byte percent) {
            return ac!=1 && (percent<=5 || (flags!=255 && (flags&4)!=0));
        }
        public void Refresh() {
            if(Suspended) {Release();return;}
            Running=Probe.Running();
            Battery b;
            bool got=GetSystemPowerStatus(out b);
            Critical=got && Low(b.ac,b.flags,b.percent);
            OnBattery=got && b.ac==0;
            bool needed=Running && Enabled && !Critical;
            if(!needed || !KeepDisplay) Screen.Update(false);
            Power.Update(needed);
            if(needed && KeepDisplay) Screen.Update(Power.Active);
        }
        public void Dispose() {Release();Probe.Dispose();}
    }
}
