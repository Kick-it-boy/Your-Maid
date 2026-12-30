using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Your_Maid
{
    internal enum EngineState { Unloaded, Loading, Ready, Generating, Unloading, Error }

    // All state transitions run on the WPF dispatcher. Requests share a single server slot.
    internal sealed class InferenceEngine : IDisposable
    {
        private readonly SemaphoreSlim slot = new SemaphoreSlim(1);
        private readonly DispatcherTimer idle = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        private readonly DispatcherTimer pressure = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        private bool gpuFailed;
        internal InferenceProfile Profile { get; private set; }
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private Process process;
        private SafeFileHandle job;
        private HttpClient client;
        private string apiToken;
        internal bool ApiEnabled => apiToken != null;
        internal bool ApiReady => ApiEnabled && process != null && !process.HasExited &&
            (State == EngineState.Ready || State == EngineState.Generating);
        internal string ApiAuthorization => ApiReady ? "Bearer " + apiToken : null;
        public EngineState State { get; private set; }
        public event Action<EngineState> Changed;

        internal InferenceEngine()
        {
            idle.Tick += (s, e) => { if (!ApiEnabled) Stop(); };
            pressure.Tick += (s, e) =>
            {
                if (State == EngineState.Ready && InferenceProfile.UnderPressure()) Stop();
            };
        }

        // One llama process and one inference slot for desktop and workflow clients.
        internal async Task EnableApiAsync(string token, CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length < 32) throw new ArgumentException();
            using (var request = CancellationTokenSource.CreateLinkedTokenSource(cancellation,lifetime.Token))
            {
                if (!slot.Wait(0)) throw new InvalidOperationException();
                try
                {
                    request.Token.ThrowIfCancellationRequested();
                    if (ApiReady) return;
                    if (AutomationEnvironment.PortInUse(AutomationEnvironment.ApiPort)) throw new SocketException(10048);
                    Stop();
                    apiToken = token;
                    try
                    {
                        await StartAsync(request.Token,Preferences.Mode);
                        SetState(EngineState.Ready);
                        pressure.Start();
                    }
                    catch { Stop(true); throw; }
                }
                finally { slot.Release(); }
            }
        }

        internal void DisableApi()
        {
            if (!slot.Wait(0)) throw new InvalidOperationException();
            try { if (ApiEnabled) Stop(); }
            finally { slot.Release(); }
        }

        private void SetState(EngineState value)
        {
            State = value;
            Changed?.Invoke(value);
        }

        private async Task StartAsync(CancellationToken token, Performance mode)
        {
            if (process != null && !process.HasExited && (ApiEnabled || Profile.Mode == mode)) return;
            ReleaseServer();
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const string model = @"Models\Qwen3.5-4B-Q4_K_M.gguf";
            var path = Path.Combine(root, model);
            // Debug and Release builds share the project's original weights.
            if (!File.Exists(path) && Directory.GetParent(root.TrimEnd('\\'))?.Name == "bin")
                path = Path.GetFullPath(Path.Combine(root, @"..\..", model));
            if (!File.Exists(path)) throw new FileNotFoundException(L10n.Get("Model"), path);
            var exe = Path.Combine(root, @"Runtime\llama\llama-server.exe");
            if (!File.Exists(exe)) throw new FileNotFoundException(L10n.Get("Engine"), exe);
            if (!gpuFailed && File.Exists(Path.Combine(Path.GetDirectoryName(exe), "ggml-vulkan.dll")))
            {
                try
                {
                    await LaunchAsync(exe, path, InferenceProfile.Detect(true, mode), token);
                    return;
                }
                catch (Exception ex) when (!token.IsCancellationRequested &&
                    (ex is InvalidOperationException || ex is OperationCanceledException || ex is HttpRequestException))
                {
                    gpuFailed = true;
                    ReleaseServer();
                }
            }
            token.ThrowIfCancellationRequested();
            await LaunchAsync(exe, path, InferenceProfile.Detect(false, mode), token);
        }

        private async Task LaunchAsync(string exe, string path, InferenceProfile profile, CancellationToken token)
        {
            Profile = profile;
            SetState(EngineState.Loading);
            var listener = new TcpListener(IPAddress.Loopback, ApiEnabled ? AutomationEnvironment.ApiPort : 0);
            listener.ExclusiveAddressUse = true;
            int port;
            try { listener.Start(); port = ((IPEndPoint)listener.LocalEndpoint).Port; }
            finally { listener.Stop(); }
            var key = apiToken ?? Guid.NewGuid().ToString("N");
            var info = new ProcessStartInfo(exe,
                $"-m \"{path}\" --host 127.0.0.1 --port {port} {profile.Arguments} -np 1 --jinja --no-webui --reasoning off" +
                (ApiEnabled ? " --alias your-maid-weekly" : ""))
            {
                WorkingDirectory = Path.GetDirectoryName(exe), CreateNoWindow = true, UseShellExecute = false
            };
            info.EnvironmentVariables["LLAMA_API_KEY"] = key;
            process = Process.Start(info);
            job = EngineJob.Attach(process);
            var current = process;
            var dispatcher = Dispatcher.CurrentDispatcher;
            current.Exited += (s, e) => dispatcher.BeginInvoke(new Action(() =>
            {
                if (process == current && State == EngineState.Ready)
                {
                    if (profile.Gpu) gpuFailed = true;
                    Stop(true);
                }
            }));
            current.EnableRaisingEvents = true;
            client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
            {
                BaseAddress = new Uri($"http://127.0.0.1:{port}/"), Timeout = TimeSpan.FromMinutes(3)
            };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(profile.Gpu ? 60 : 120));
                while (!current.HasExited)
                {
                    await Task.Delay(200, timeout.Token);
                    try
                    {
                        using (var response = await client.GetAsync("health", timeout.Token))
                            if (response.IsSuccessStatusCode && !current.HasExited) return;
                    }
                    catch (HttpRequestException) { /* Still binding the local port. */ }
                }
                throw new InvalidOperationException(L10n.Get("StartError"));
            }
        }

        private sealed class Chunk { public Choice[] choices { get; set; } }
        private sealed class Choice { public Delta delta { get; set; } }
        private sealed class Delta { public string content { get; set; } }
        private sealed class TokenList { public int[] tokens { get; set; } }

        internal async Task<int> CountTokensAsync(string text, CancellationToken token)
        {
            var json = new JavaScriptSerializer();
            var body = json.Serialize(new { content = text, add_special = false });
            if (client == null) throw new InvalidOperationException(L10n.Get("NotReady"));
            using (var data = new StringContent(body, Encoding.UTF8, "application/json"))
            using (var response = await client.PostAsync("tokenize", data, token))
            {
                response.EnsureSuccessStatusCode();
                return json.Deserialize<TokenList>(await response.Content.ReadAsStringAsync()).tokens.Length;
            }
        }

        private async Task ReadStreamAsync(string body, Action<string> append, CancellationToken token)
        {
            var json = new JavaScriptSerializer();
            using (var request = new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions"))
            {
                request.Headers.ConnectionClose = true;
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    if (response.StatusCode == HttpStatusCode.BadRequest)
                        throw new ArgumentException(L10n.Get("TooLong"));
                    response.EnsureSuccessStatusCode();
                    // Framework's ReadLineAsync has no token. Close the response to interrupt a pending read.
                    using (token.Register(response.Dispose))
                    using (var reader = new StreamReader(await response.Content.ReadAsStreamAsync(), Encoding.UTF8))
                    {
                        while (true)
                        {
                            string line = await reader.ReadLineAsync();
                            token.ThrowIfCancellationRequested();
                            if (line == null) throw new EndOfStreamException();
                            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                            var data = line.Substring(5).TrimStart();
                            if (data == "[DONE]") return;
                            var choices = json.Deserialize<Chunk>(data)?.choices;
                            var text = choices?.Length > 0 ? choices[0]?.delta?.content : null;
                            if (!string.IsNullOrEmpty(text)) append(text);
                        }
                    }
                }
            }
        }

        public async Task RunAsync(string body = null, Action<string> append = null,
            CancellationToken cancel = default(CancellationToken))
        {
            using (var request = CancellationTokenSource.CreateLinkedTokenSource(cancel, lifetime.Token))
            {
                await slot.WaitAsync(request.Token);
                await RunExclusiveAsync(body, append, request);
            }
        }

        private async Task RunExclusiveAsync(string body, Action<string> append, CancellationTokenSource request)
        {
            idle.Stop();
            pressure.Stop();
            try
            {
                lifetime.Token.ThrowIfCancellationRequested();
                // A prepared message retains its profile even if settings change during file reading.
                var mode = body == null ? Preferences.Mode : Profile?.Mode ?? Preferences.Mode;
                await StartAsync(request.Token, mode);
                if (body == null) return;
                request.Token.ThrowIfCancellationRequested();
                SetState(EngineState.Generating);
                request.CancelAfter(TimeSpan.FromMinutes(3));
                bool started = false;
                try
                {
                    await ReadStreamAsync(body, piece => { started = true; append(piece); }, request.Token);
                }
                catch (Exception ex) when (!request.IsCancellationRequested && Profile?.Gpu == true &&
                    (ex is HttpRequestException || ex is IOException))
                {
                    gpuFailed = true;
                    // Never replay an answer once the user has seen any of it.
                    if (started) throw;
                    ReleaseServer();
                    await StartAsync(request.Token, mode);
                    SetState(EngineState.Generating);
                    await ReadStreamAsync(body, append, request.Token);
                }
            }
            catch (Exception) when (request.IsCancellationRequested)
            {
                if (State == EngineState.Loading) Stop();
                throw new OperationCanceledException(request.Token);
            }
            catch (ArgumentException) when (State == EngineState.Generating) { throw; }
            catch (Exception ex)
            {
                if (!lifetime.IsCancellationRequested) Stop(true);
                throw new InvalidOperationException(L10n.Get("Unavailable"), ex);
            }
            finally
            {
                if (process != null)
                {
                    SetState(EngineState.Ready);
                    if (!ApiEnabled) idle.Start();
                    pressure.Start();
                }
                slot.Release();
            }
        }

        private void Stop(bool failed = false)
        {
            apiToken = null;
            idle.Stop();
            pressure.Stop();
            if (process != null) SetState(EngineState.Unloading);
            ReleaseServer();
            SetState(failed ? EngineState.Error : EngineState.Unloaded);
        }

        private void ReleaseServer()
        {
            if (process != null)
            {
                if (job != null) job.Dispose();
                else if (!process.HasExited) process.Kill();
                process.Dispose();
                process = null;
                job = null;
            }
            client?.Dispose();
            client = null;
            Profile = null;
        }

        public void Dispose()
        {
            lifetime.Cancel();
            Stop();
        }
    }
}
