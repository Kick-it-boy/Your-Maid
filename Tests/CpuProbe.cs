using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
class CpuProbe {
 [STAThread] static void Main(){
 new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
 SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
 Test(); Dispatcher.Run();
 }
 static async void Test(){

 try {
 var asm=Assembly.LoadFrom("Your-Maid.exe");
 asm.GetType("Your_Maid.L10n").GetMethod("Refresh",(BindingFlags)40).Invoke(null,null);
 var et=asm.GetType("Your_Maid.InferenceEngine");
 using(var engine=(IDisposable)Activator.CreateInstance(et,true)){

 var flags=(BindingFlags)36;
 var prefs=asm.GetType("Your_Maid.Preferences");
 var eco=Enum.Parse(asm.GetType("Your_Maid.Performance"),"Eco");
 prefs.GetProperty("Mode",(BindingFlags)40).SetValue(null,eco);
 var profile=asm.GetType("Your_Maid.InferenceProfile");
 foreach(ulong memory in new ulong[]{4096,8192,16384}){
 var spec=Activator.CreateInstance(profile,flags,null,new object[]{false,memory,memory/2,2,Enum.Parse(eco.GetType(),"Balanced")},null);
 Console.WriteLine(memory+"MiB "+profile.GetField("Arguments",flags).GetValue(spec));
 if((bool)profile.GetField("Compact",flags).GetValue(spec)!=(memory<=8192))throw new Exception("profile");
 }
 et.GetField("gpuFailed",flags).SetValue(engine,true);
 IntPtr mask=(IntPtr)(Environment.ProcessorCount>2 ? 5 : Environment.ProcessorCount==2 ? 3 : 1);
 Process.GetCurrentProcess().ProcessorAffinity=mask;
 var run=et.GetMethod("RunAsync");
 var sw=Stopwatch.StartNew();
 await (Task)run.Invoke(engine,new object[]{null,null,CancellationToken.None});
 var child=(Process)et.GetField("process",flags).GetValue(engine);
 child.ProcessorAffinity=mask;
 Console.WriteLine("CPU ready ms="+sw.ElapsedMilliseconds+" WS MiB="+child.WorkingSet64/1048576);
 string body="{\"messages\":[{\"role\":\"user\",\"content\":\"List the first three months in English.\"}],\"temperature\":0,\"stream\":true,\"max_tokens\":48}";
 for(int i=0;i<2;i++){
 var cts=new CancellationTokenSource();
 sw.Restart(); string answer="";
 try{
 await (Task)run.Invoke(engine,new object[]{body,new Action<string>(s=>{
 if(answer=="")Console.WriteLine("First content ms="+sw.ElapsedMilliseconds);
 answer+=s;
 if(i==0)cts.Cancel();
 }),cts.Token});
 if(i==0 || answer.Length==0)throw new Exception("cancel/retry");
 }catch(OperationCanceledException){if(i!=0)throw;Console.WriteLine("Cancellation OK");}
 child.Refresh();
 Console.WriteLine("ms="+sw.ElapsedMilliseconds+" peak MiB="+child.PeakWorkingSet64/1048576+" "+answer);
 }
 Console.WriteLine("PASS CPU");

 }
 }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 finally { Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);}
 }
}
