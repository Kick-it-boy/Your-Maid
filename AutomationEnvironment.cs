using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Your_Maid
{
    internal static class AutomationEnvironment
    {
        internal const int ApiPort = 18084;
        internal const int EditorPort = 5678;
        internal const string Workflows = "http://localhost:5678/home/workflows";
        private static readonly SemaphoreSlim Starting = new SemaphoreSlim(1,1);

        internal static bool PortInUse(int port)
        {
            var probe = new TcpListener(IPAddress.Loopback, port);
            try { probe.ExclusiveAddressUse=true; probe.Start(); return false; }
            catch (SocketException) { return true; }
            finally { probe.Stop(); }
        }

        internal static string Node()
        {
            string paths = Environment.GetEnvironmentVariable("NVM_SYMLINK") + ";" +
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Author Software\nvm\.nodejs") + ";" +
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs") + ";" +
                Environment.GetEnvironmentVariable("PATH");
            foreach (string folder in paths.Split(';'))
            {
                string root = folder.Trim().Trim('"');
                if (root.Length < 3 || root[1]!=':' || root[2]!='\\' || root.IndexOfAny(Path.GetInvalidPathChars())>=0) continue;
                string file=Path.Combine(root,"node.exe");
                if (File.Exists(file)) return file;
            }
            return null;
        }

        internal static string Lab => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"n8n-weekly-lab");
        internal static bool Installed => File.Exists(Path.Combine(Lab,@"node_modules\n8n\bin\n8n"));

        internal static ProcessStartInfo StartInfo(string node,string directory,int port)
        {
            var info = new ProcessStartInfo(node,@"node_modules/n8n/bin/n8n start") {
                WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true
            };
            info.EnvironmentVariables["N8N_LISTEN_ADDRESS"]="127.0.0.1";
            info.EnvironmentVariables["N8N_PORT"]=port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            info.EnvironmentVariables["GENERIC_TIMEZONE"]="America/Toronto";
            info.EnvironmentVariables["N8N_DIAGNOSTICS_ENABLED"]="false";
            return info;
        }

        internal static async Task<bool> ReadyAsync(int port,CancellationToken cancel)
        {
            using (var http = new HttpClient(new HttpClientHandler {UseProxy=false,AllowAutoRedirect=false}) {
                BaseAddress=new Uri("http://127.0.0.1:"+port+"/"),Timeout=TimeSpan.FromSeconds(2),MaxResponseContentBufferSize=262144 })
            using (cancel.Register(http.CancelPendingRequests))
            {
                try
                {
                    var ready=await http.GetStringAsync("healthz/readiness").ConfigureAwait(false);
                    if (!ready.Replace(" ","").Contains("\"status\":\"ok\"")) return false;
                    cancel.ThrowIfCancellationRequested();
                    return (await http.GetStringAsync("home/workflows").ConfigureAwait(false)).Contains("n8n:config:");
                }
                catch (HttpRequestException) { return false; }
                catch (OperationCanceledException) { cancel.ThrowIfCancellationRequested(); return false; }
            }
        }

        internal static async Task<string> EnsureEditorAsync(CancellationToken cancel)
        {
            await Starting.WaitAsync(cancel);
            try
            {
                if (await ReadyAsync(EditorPort,cancel)) return null;
                if (PortInUse(EditorPort)) return "EnvPort";
                string node=Node();
                if (node==null || !Installed) return "EnvMissing";
                cancel.ThrowIfCancellationRequested();
                // The user's scheduler must outlive the window. Disposing this handle does not terminate n8n.
                using (var launched=Process.Start(StartInfo(node,Lab,EditorPort)))
                {
                    for(int i=0;i<60;i++)
                    {
                        await Task.Delay(1000,cancel);
                        if (await ReadyAsync(EditorPort,cancel)) return null;
                        if (launched.HasExited && launched.ExitCode!=0) return "EnvFailed";
                    }
                }
                return "EnvTimeout";
            }
            finally { Starting.Release(); }
        }

        internal static string LoadOrCreateToken(string path)
        {
            if (File.Exists(path))
            {
                var value=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
                if (value.Length!=32) throw new InvalidDataException();
                return Convert.ToBase64String(value);
            }
            var bytes=new byte[32];
            using (var rng=RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var encrypted=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
            using (var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                file.Write(encrypted,0,encrypted.Length);
            return Convert.ToBase64String(bytes);
        }
    }
}
