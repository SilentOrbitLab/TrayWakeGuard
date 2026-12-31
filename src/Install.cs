using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Security.Cryptography;

namespace TrayWakeGuard {
    internal static class Install {
        internal const string Title="Tray Wake Guard";
#if FIXTURE
        const string RunKey=@"Software\TrayWakeGuard_Lab\Run";
        const string PrefKey=@"Software\TrayWakeGuard_Lab\Preferences";
        static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tray Wake Guard Lab");
#else
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string PrefKey=@"Software\TrayWakeGuard";
        static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Title);
#endif
        internal static readonly string FileName=Path.Combine(Folder,"TrayWakeGuard.exe");
        static readonly string Launch="\""+FileName+"\" --tray";
        internal static bool Installed {get{return string.Equals(Application.ExecutablePath,FileName,StringComparison.OrdinalIgnoreCase);}}
        internal static bool Paused {
            get {return Installed && Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+PrefKey,"Paused",0),1);}
            set {
                if(!Installed)return;
                using(var k=Registry.CurrentUser.CreateSubKey(PrefKey)) k.SetValue("Paused",value?1:0,RegistryValueKind.DWord);
            }
        }
        // New and upgraded installs start in always-on mode unless explicitly changed.
        internal static bool KeepDisplay {
            get {return !Installed || !Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+PrefKey,"KeepDisplay",1),0);}
            set {
                if(!Installed)return;
                using(var k=Registry.CurrentUser.CreateSubKey(PrefKey)) k.SetValue("KeepDisplay",value?1:0,RegistryValueKind.DWord);
            }
        }
        internal static bool Startup {
            get {return Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,"TrayWakeGuard",null),Launch);}
            set {
                using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
                    object old=k.GetValue("TrayWakeGuard",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if(old!=null && !Object.Equals(old,Launch)){
                        if(value) throw new IOException("同名启动项已存在，已保留原设置。");
                        return;
                    }
                    if(value) k.SetValue("TrayWakeGuard",Launch,RegistryValueKind.String);
                    else k.DeleteValue("TrayWakeGuard",false);
                }
            }
        }
        static string Hash(string path) {
            using(var sha=SHA256.Create())
            using(var f=File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
        }
        static void CheckFolder() {
            if((File.GetAttributes(Folder)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("安装目录是链接，操作已取消。");
        }
        public static void CopyAndStart() {
            Directory.CreateDirectory(Folder);
            CheckFolder();
            bool copied=false, prior=Startup;
            try {
                if(!File.Exists(FileName)) {File.Copy(Application.ExecutablePath,FileName,false);copied=true;}
                else if(Hash(FileName)!=Hash(Application.ExecutablePath))
                    throw new IOException("目标位置已有其他文件。请先卸载旧版，或检查 "+FileName);
                Startup=true;
                using(var p=Process.Start(new ProcessStartInfo(FileName,"--welcome"){UseShellExecute=false,WorkingDirectory=Folder})) {}
            } catch {
                if(!prior && Startup) Startup=false;
                if(copied) File.Delete(FileName);
                throw;
            }
        }
        public static void Remove() {
            if(!Installed)throw new InvalidOperationException();
            CheckFolder();
            var expected=Hash(FileName);
            // A running EXE is locked. The inbox, unelevated shell waits for this PID,
            // verifies the same bytes, then removes ONE file and an empty folder.
            string script=@"$ErrorActionPreference='Stop'
$p=[Environment]::GetEnvironmentVariable('TWG_UNINSTALL_FILE','Process')
$d=[IO.Path]::GetDirectoryName($p)
$proc=Get-Process -Id "+Process.GetCurrentProcess().Id+@" -ErrorAction SilentlyContinue
if($proc -and !$proc.WaitForExit(15000)){exit 2}
if(([IO.File]::GetAttributes($d) -band 1024) -ne 0){exit 3}
if(([IO.File]::GetAttributes($p) -band 1024) -ne 0){exit 4}
for($i=0;$i -lt 20;$i++){
    if(![IO.File]::Exists($p)){break}
    $sha=[Security.Cryptography.SHA256]::Create()
    try {$hash=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($p))).Replace('-','')}
    finally {$sha.Dispose()}
    if($hash -ne '"+expected+@"'){exit 5}
    try {[IO.File]::Delete($p);break} catch [IO.IOException] { [Threading.Thread]::Sleep(250) }
}
if([IO.File]::Exists($p)){exit 6}
if([IO.Directory]::GetFileSystemEntries($d).Length -eq 0){[IO.Directory]::Delete($d,$false)}";
            var si=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoLogo -NoProfile -NonInteractive -Command \""+script+"\""){
                CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory};
            si.EnvironmentVariables["TWG_UNINSTALL_FILE"]=FileName;
            Startup=false;
            using(var k=Registry.CurrentUser.OpenSubKey(PrefKey,true)){
                if(k!=null){
                    k.DeleteValue("Paused",false);
                    k.DeleteValue("KeepDisplay",false);
                    if(k.ValueCount==0 && k.SubKeyCount==0) Registry.CurrentUser.DeleteSubKey(PrefKey,false);
                }
            }
            using(var p=Process.Start(si)) {}
        }
    }
}
