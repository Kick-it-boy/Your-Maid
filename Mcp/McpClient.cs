using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

namespace Your_Maid
{
    // Single-flight JSON-RPC over UTF-8 stdio. The owner bounds each session with a job and timeout.
    internal sealed class McpClient
    {
        private readonly StreamReader output;
        private readonly StreamWriter input;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength=4000000, RecursionLimit=24 };
        private int sequence;

        internal McpClient(Process process)
        {
            output=process.StandardOutput;
            input=new StreamWriter(process.StandardInput.BaseStream,new UTF8Encoding(false)) { AutoFlush=true, NewLine="\n" };
        }

        private Map Request(string method, object args)
        {
            int id=++sequence;
            input.WriteLine(json.Serialize(new { jsonrpc="2.0", id, method, @params=args }));
            while (true)
            {
                string line=output.ReadLine();
                if (line==null) throw new EndOfStreamException();
                if (line.Length>4000000) throw new InvalidDataException();
                var response=json.Deserialize<Map>(line);
                if (!"2.0".Equals(response["jsonrpc"])) throw new InvalidDataException();
                if (response.TryGetValue("method",out var inbound))
                {
                    if (response.TryGetValue("id",out var requestId))
                    {
                        if ("ping".Equals(inbound))
                            input.WriteLine(json.Serialize(new { jsonrpc="2.0", id=requestId, result=new Map() }));
                        else input.WriteLine(json.Serialize(new { jsonrpc="2.0", id=requestId,
                            error=new { code=-32601,message="Method not found" } }));
                    }
                    continue;
                }
                if (!id.Equals(response["id"]) || response.ContainsKey("error")) throw new InvalidDataException();
                return (Map)response["result"];
            }
        }

        internal void CloseInput() => input.Close();

        internal string[] Connect()
        {
            const string version="2025-11-25";
            var hello=Request("initialize",new { protocolVersion=version, capabilities=new Map(),
                clientInfo=new { name="Your-Maid",version=typeof(McpClient).Assembly.GetName().Version.ToString() } });
            if (!version.Equals(hello["protocolVersion"]) || !((Map)hello["capabilities"]).ContainsKey("tools"))
                throw new InvalidDataException();
            input.WriteLine(json.Serialize(new { jsonrpc="2.0",method="notifications/initialized" }));
            Request("ping",new Map());
            return ((System.Collections.IList)Request("tools/list",new Map())["tools"]).Cast<Map>().Select(tool=>(string)tool["name"]).ToArray();
        }

        internal string Call(string name,object arguments)
        {
            var result=Request("tools/call",new {name,arguments});
            if (result.TryGetValue("isError",out var failed) && true.Equals(failed)) throw new FormatException();
            var first=(Map)((System.Collections.IList)result["content"])[0];
            if (!"text".Equals(first["type"])) throw new InvalidDataException();
            return (string)first["text"];
        }
    }

    internal sealed class OfficeDeployment
    {
        private readonly string folder;
        private string FileName => Path.Combine(folder,"MaidOffice.exe");
        internal bool Automatic
        {
            get => !File.Exists(Path.Combine(folder,"automatic.off"));
            set
            {
                Directory.CreateDirectory(folder);
                var path=Path.Combine(folder,"automatic.off");
                if (value) File.Delete(path);
                else if (!File.Exists(path)) File.Create(path).Dispose();
            }
        }
        internal bool Installed => File.Exists(FileName);
        internal OfficeDeployment(string directory)
        {
            folder=directory;
        }

        private static byte[] Package()
        {
            using (var source=typeof(OfficeDeployment).Assembly.GetManifestResourceStream("MaidOffice.exe"))
            using (var buffer=new MemoryStream())
            {
                source.CopyTo(buffer);
                return buffer.ToArray();
            }
        }

        // Hold the verified image open without write/delete sharing until the child exits.
        private static bool Matches(FileStream file, byte[] package)
        {
            if (file.Length!=package.Length) return false;
            var buffer=new byte[4096];
            int offset=0, read;
            while ((read=file.Read(buffer,0,buffer.Length))>0)
                for (int i=0;i<read;i++)
                    if (buffer[i]!=package[offset++]) return false;
            return offset==package.Length;
        }

        private static FileStream OpenImage(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint)!=0 || File.Exists(path+".config"))
                throw new InvalidDataException();
            return File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        }

        private string Run(string path,string tool,string text,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var start=new ProcessStartInfo(path) {
                WorkingDirectory=folder, UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=new UTF8Encoding(false,true)
            };
            using (var process=Process.Start(start))
            {
                try
                {
                    using (var job=EngineJob.Attach(process))
                    using (var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    using (timeout.Token.Register(job.Dispose))
                    {
                        timeout.CancelAfter(10000);
                        process.BeginErrorReadLine();
                        var client=new McpClient(process);
                        var names=client.Connect();
                        if (OfficeTools.Names.Except(names).Any()) throw new InvalidDataException();
                        string result;
                        try { result=tool==null ? "" : client.Call(tool,tool=="local_time" ? (object)new Map() : new { text }); }
                        finally
                        {
                            client.CloseInput();
                            process.WaitForExit(1000);
                        }
                        if (!process.HasExited || process.ExitCode!=0) throw new IOException();
                        timeout.Token.ThrowIfCancellationRequested();
                        return result;
                    }
                }
                catch (Exception) when (cancel.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancel);
                }
                finally
                {
                    if (!process.HasExited) { process.Kill(); process.WaitForExit(1000); }
                }
            }
        }

        // Validate a staged service before replacing a previously installed version.
        internal Task<string> Execute(string tool,string text,CancellationToken token) => Task.Run(() => {
            if (tool!=null && !OfficeTools.Names.Contains(tool)) throw new ArgumentException();
            token.ThrowIfCancellationRequested();
            var dir=Directory.CreateDirectory(folder);
            if ((dir.Attributes & FileAttributes.ReparsePoint)!=0) throw new IOException();
            var bytes=Package();
            if (File.Exists(FileName+".config")) throw new InvalidDataException();
            if (Installed)
                using (var image=OpenImage(FileName))
                    if (Matches(image,bytes)) return Run(FileName,tool,text,token);
            var staged=Path.Combine(folder,Guid.NewGuid().ToString("N")+".exe");
            bool created=false;
            try
            {
                using (var output=File.Open(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;
                    output.Write(bytes,0,bytes.Length);
                }
                string result;
                using (var image=OpenImage(staged))
                {
                    if (!Matches(image,bytes)) throw new InvalidDataException();
                    result=Run(staged,tool,text,token);
                }
                token.ThrowIfCancellationRequested();
                RetryFile(() => {
                    token.ThrowIfCancellationRequested();
                    if (Installed) File.Replace(staged,FileName,null);
                    else File.Move(staged,FileName);
                });
                return result;
            }
            finally
            {
                if (created && File.Exists(staged)) RetryFile(() => File.Delete(staged));
            }
        },token);

        private static void RetryFile(Action action)
        {
            for (int n=0;;n++)
            {
                try { action(); return; }
                catch (Exception ex) when (n<10 && (ex is IOException || ex is UnauthorizedAccessException))
                { Thread.Sleep(60); }
            }
        }

        internal void Remove() => RetryFile(() => File.Delete(FileName));
    }
}
