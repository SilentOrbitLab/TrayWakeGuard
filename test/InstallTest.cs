using System;
using System.IO;
using System.Threading;
using TrayWakeGuard;
using Microsoft.Win32;
#if FIXTURE
class InstallTest {
 static void Check(bool good){if(!good)throw new Exception("Test failed");}
 static int Main(string[] args){
   try { return Run(args); }
   catch(Exception e){ Console.Error.WriteLine(e); return 1; }
 }
 static int Run(string[] args){
   string baseKey=@"Software\TrayWakeGuard_Lab";
   if(Install.Installed){
      if(args.Length!=1 || args[0]!="--welcome")return 2;
      Check(Install.Startup);
      Install.Startup=false;Check(!Install.Startup);
      Install.Startup=true;Check(Install.Startup);
      Install.Paused=true;Check(Install.Paused);
      Install.Paused=false;Check(!Install.Paused);
      Check(Install.KeepDisplay);
      Install.KeepDisplay=false;Check(!Install.KeepDisplay);
      Install.KeepDisplay=true;Check(Install.KeepDisplay);
      Install.Remove(); return 0;
   }
   string folder=Path.GetDirectoryName(Install.FileName);
   if(Directory.Exists(folder)||Registry.CurrentUser.OpenSubKey(baseKey)!=null)throw new Exception("Lab already exists. Stopping.");
   if(!Watch.Low(0,4,10)||!Watch.Low(0,1,5)||Watch.Low(1,4,2)||Watch.Low(0,255,255)||Watch.Low(0,2,10))return 1;
   Console.WriteLine("PASS battery thresholds");
   Install.CopyAndStart();
   for(int i=0;i<60 && File.Exists(Install.FileName);i++) Thread.Sleep(250);
   Check(!File.Exists(Install.FileName) && !Install.Startup);
   Thread.Sleep(500);
   Check(!Directory.Exists(folder));
   using(var k=Registry.CurrentUser.OpenSubKey(baseKey+@"\Run")) Check(k!=null&&k.ValueCount==0);
   Registry.CurrentUser.DeleteSubKey(baseKey+@"\Run");
   Registry.CurrentUser.DeleteSubKey(baseKey);
   Console.WriteLine("PASS isolated install, registration toggles, preferences, uninstall, cleanup");
   return 0;
 }
}
#endif
