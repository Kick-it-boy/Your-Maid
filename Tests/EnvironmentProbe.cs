using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

class EnvironmentProbe
{
    [STAThread] static void Main()
    {
        new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        Test();
        Dispatcher.Run();
    }

    static async void Test()
    {
        try
        {
            var asm=Assembly.LoadFrom("Your-Maid.exe");
            var flags=(BindingFlags)36;
            var type=asm.GetType("Your_Maid.InferenceEngine");
            var local=asm.GetType("Your_Maid.AutomationEnvironment");
            var keys=(BindingFlags)40;
            if ((bool)local.GetMethod("PortInUse",keys).Invoke(null,new object[]{18084}))
                throw new Exception("Port 18084 already occupied. Test skipped.");
            var key=Guid.NewGuid().ToString("N");
            using(var engine=(IDisposable)Activator.CreateInstance(type,true))
            using(var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}))
            {
                var start=type.GetMethod("EnableApiAsync",flags);
                await (Task)start.Invoke(engine,new object[]{key,CancellationToken.None});
                var child=(Process)type.GetField("process",flags).GetValue(engine);
                http.BaseAddress=new Uri("http://127.0.0.1:18084/");
                const string path="v1/chat/completions";
                const string data="{\"model\":\"your-maid-weekly\",\"messages\":[{\"role\":\"user\",\"content\":\"Say hello.\"}],\"max_tokens\":12}";
                using(var deny=await http.PostAsync(path,new StringContent(data,Encoding.UTF8,"application/json")))
                    if(deny.StatusCode!=HttpStatusCode.Unauthorized) throw new Exception("Authentication gate");
                http.DefaultRequestHeaders.Add("Authorization","Bearer "+key);
                using(var reply=await http.PostAsync(path,new StringContent(data,Encoding.UTF8,"application/json")))
                    if(!reply.IsSuccessStatusCode || !(await reply.Content.ReadAsStringAsync()).Contains("\"choices\""))
                        throw new Exception("Completion");
                string result="";
                await (Task)type.GetMethod("RunAsync").Invoke(engine,new object[]{
                    data.Replace("\"max_tokens\"","\"stream\":true,\"max_tokens\""),new Action<string>(s=>result+=s),CancellationToken.None});
                if(result.Length==0 || child!=type.GetField("process",flags).GetValue(engine)) throw new Exception("Shared chat");
                if(((DispatcherTimer)type.GetField("idle",flags).GetValue(engine)).IsEnabled) throw new Exception("Idle");
                type.GetMethod("DisableApi",flags).Invoke(engine,null);
                await Task.Delay(600);
                if ((bool)local.GetMethod("PortInUse",keys).Invoke(null,new object[]{18084})) throw new Exception("Port still open");
                Console.WriteLine("PASS local API, 401, actual completion, shared streaming chat, idle policy, shutdown");
            }
        }
        catch(Exception ex){Console.WriteLine(ex); Environment.ExitCode=1;}
        finally { Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal); }
    }
}
