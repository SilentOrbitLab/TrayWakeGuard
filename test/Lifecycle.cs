using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using TrayWakeGuard;

#if FIXTURE
class Lifecycle {
 static void Check(bool ok, string msg){
   if(!ok) throw new InvalidOperationException(msg);
   Console.WriteLine("PASS "+msg);
 }
 static Process Target(int milliseconds) {
   return Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TwgTestTarget.exe"),milliseconds.ToString()){
     UseShellExecute=false, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden});
 }
 static int Main(string[] a){
   if(a.Length==1) { Thread.Sleep(int.Parse(a[0]));return 0; }
   try {
     using(var w=new Watch()){
       w.Refresh();Check(!w.Running && !w.Screen.Active && !w.Power.Active && w.Probe.Error==0,"idle");
       using(var one=Target(1300)){
         w.Refresh();Check(w.Running && w.Power.Active && w.Screen.Active && w.Probe.Pid==one.Id,"target started");
         w.Refresh();Check(w.Power.Acquired==1 && w.Screen.Active && w.Screen.Acquired==1,"default SYSTEM and DISPLAY without duplicate requests");
         w.KeepDisplay=false;w.Refresh();
         Check(w.Power.Active && !w.Screen.Active && w.Power.Acquired==1 && w.Screen.Cleared==1,"eco keeps SYSTEM only");
         w.KeepDisplay=true;w.Refresh();
         Check(w.Power.Active && w.Screen.Active && w.Screen.Acquired==2,"bright restores DISPLAY");
         using(var two=Target(2450)){
            one.WaitForExit();w.Refresh();
            Check(w.Running && w.Power.Active && w.Screen.Active && w.Probe.Pid==two.Id && w.Power.Cleared==0,"remaining process");
            two.WaitForExit();w.Refresh();
            Check(!w.Running && !w.Screen.Active && !w.Power.Active && w.Power.Cleared==1,"last exit clears request");
         }
       }
       using(var again=Target(1600)){
         w.Refresh();Check(w.Running && w.Power.Active && w.Screen.Active && w.Probe.Pid==again.Id && w.Power.Acquired==2,"reopen");
         w.Suspended=true;w.Refresh();Check(!w.Screen.Active && !w.Power.Active && w.Power.Cleared==2,"suspend branch");
         w.Suspended=false;w.Refresh();Check(w.Screen.Active && w.Power.Active && w.Power.Acquired==3,"resume branch");
         w.Dispose();Check(!w.Screen.Active && !w.Power.Active && w.Power.Cleared==3,"utility disposal while target alive");
         Check(w.Screen.Acquired==w.Screen.Cleared && w.Power.Acquired==w.Power.Cleared,"balanced handle counts");
         again.WaitForExit();
       }
     }
     return 0;
   }catch(Exception e){ Console.Error.WriteLine(e);return 1; }
 }
}
#endif