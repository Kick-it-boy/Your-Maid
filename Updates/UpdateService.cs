using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Your_Maid.Updates
{
    internal sealed class UpdateService
    {
        private readonly HttpClient client;
        private readonly string baseline, cache;
        private byte[] index, manifest;
        private static readonly Version Protocol = new Version(1, 0, 0);
        private static readonly HttpClient R2 = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false
        }) {
            BaseAddress = new Uri("https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/"),
            Timeout = Timeout.InfiniteTimeSpan
        };

        internal UpdateService() : this(R2,
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update-manifest.json"),
            Path.Combine(Path.GetDirectoryName(Preferences.FileName), "Updates")) { }

        internal UpdateService(HttpClient client, string baseline, string cache)
        {
            this.client = client;
            this.baseline = baseline;
            this.cache = cache;
        }

        private async Task Fetch(string key, Stream output, long limit, CancellationToken token,
            Action<long> advance = null, long offset = 0)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, key))
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                if (offset > 0) request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(offset, null);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token))
                {
                    if (response.StatusCode == System.Net.HttpStatusCode.PartialContent && offset > 0) {
                        var range = response.Content.Headers.ContentRange;
                        if (range == null || range.Unit != "bytes" || range.From != offset ||
                            range.To != limit - 1 || range.Length != limit) throw new InvalidDataException();
                        output.Position = offset;
                        advance?.Invoke(offset);
                    } else if (response.StatusCode == System.Net.HttpStatusCode.OK) {
                        if (offset > 0) { output.SetLength(0); offset = 0; }
                    } else if (response.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable)
                        throw new InvalidDataException();
                    else throw new HttpRequestException();
                    if (response.Content.Headers.ContentLength > limit - offset) throw new InvalidDataException();
                    using (var input = await response.Content.ReadAsStreamAsync())
                    using (timeout.Token.Register(input.Dispose))
                    {
                        var buffer = new byte[65536];
                        long total = offset;
                        int n;
                        while ((n = await input.ReadAsync(buffer, 0, buffer.Length, timeout.Token)) > 0)
                        {
                            if ((total += n) > limit) throw new InvalidDataException();
                            timeout.CancelAfter(TimeSpan.FromSeconds(20));
                            await output.WriteAsync(buffer, 0, n, timeout.Token);
                            advance?.Invoke(n);
                        }
                        timeout.Token.ThrowIfCancellationRequested();
                        if (advance != null && total < limit) throw new EndOfStreamException();
                    }
                }
            }
        }

        private async Task<byte[]> Read(string key, int limit, CancellationToken token)
        {
            using (var stream = new MemoryStream())
            {
                await Fetch(key, stream, limit, token);
                return stream.ToArray();
            }
        }

        internal async Task<UpdatePlan> Check(CancellationToken token)
        {
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(30));
                token = deadline.Token;
                index = await Read(UpdateManager.IndexKey, 66000, token);
                // No baseline yet: authenticate the index before requesting its manifest.
                var first = SignedRelease.Preview(index, null, null, null, DateTimeOffset.UtcNow);
                if (first.Status != UpdateStatus.FullInstaller ||
                    first.Release.MinimumUpdaterVersion > Protocol || !File.Exists(baseline) ||
                    new FileInfo(baseline).Length > UpdateFormat.MaxBytes) return first;
                var local = File.ReadAllBytes(baseline);
                manifest = await Read(first.Release.ManifestKey, UpdateFormat.MaxBytes, token);
                return SignedRelease.Preview(index, local, manifest, Protocol, DateTimeOffset.UtcNow);
            }
        }

        private static bool Matches(string path, UpdateFile file)
        {
            if (!File.Exists(path) || new FileInfo(path).Length != file.Size) return false;
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "")
                    .Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        internal async Task Stage(UpdatePlan plan, IProgress<int> progress, CancellationToken token)
        {
            if (plan.Status != UpdateStatus.Available || plan.Release.ExpiresUtc <= DateTimeOffset.UtcNow ||
                UpdateFormat.Digest(manifest) != plan.Release.ManifestHash) throw new InvalidDataException();
            var folder = Path.Combine(cache, plan.Release.ManifestHash);
            Directory.CreateDirectory(folder);
            long done = 0;
            int last = -1;
            Action<long> report = n => {
                done += n;
                int percent = (int)(done * 100 / Math.Max(1, plan.DownloadBytes));
                if (percent != last) progress?.Report(last = percent);
            };
            foreach (var file in plan.Changed.GroupBy(f => f.Sha256).Select(g => g.First()))
            {
                token.ThrowIfCancellationRequested();
                string path = Path.Combine(folder, file.Sha256);
                if (Matches(path, file)) { report(file.Size); continue; }
                string part = path + ".part";
                try
                {
                    if (File.Exists(part) && (File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException();
                    using (var output = new FileStream(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 65536, true))
                    {
                        if (output.Length > file.Size) output.SetLength(0);
                        if (output.Length == file.Size) report(file.Size);
                        else await Fetch(file.ObjectKey, output, file.Size, token, report, output.Length);
                        output.Flush(true);
                    }
                    if (!Matches(part, file)) throw new InvalidDataException();
                    token.ThrowIfCancellationRequested();
                    if (File.Exists(path)) File.Replace(part, path, null);
                    else File.Move(part, path);
                }
                catch (InvalidDataException) { File.Delete(part); throw; }
            }
            token.ThrowIfCancellationRequested();
            if (plan.Release.ExpiresUtc <= DateTimeOffset.UtcNow) throw new InvalidDataException();
            File.WriteAllBytes(Path.Combine(folder, "manifest.json"), manifest);
            File.WriteAllBytes(Path.Combine(folder, "latest.signed"), index);
        }
    }
}
