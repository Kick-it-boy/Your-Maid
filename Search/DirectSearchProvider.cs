using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Your_Maid.Search
{
    // In-process service. No listening port, credentials or startup connectivity probes.
    internal sealed partial class DirectSearchProvider : IWebSearchProvider, IPageSource
    {
        internal static readonly DirectSearchProvider Shared = new DirectSearchProvider(
            new HttpClient(new HttpClientHandler {
                AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            }) { Timeout = Timeout.InfiniteTimeSpan });

        private readonly HttpClient http;
        private readonly Dictionary<string,DateTimeOffset> retryAfter = new Dictionary<string,DateTimeOffset>();
        private readonly int timeoutMs;
        internal Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;
        internal DirectSearchProvider(HttpClient http, int timeoutMs = 3400)
        {
            this.http = http;
            this.timeoutMs = timeoutMs;
        }

        private void Cooldown(string host, TimeSpan delay)
        {
            lock (retryAfter)
            {
                var until = Clock().AddSeconds(Math.Max(1,Math.Min(86400,delay.TotalSeconds)));
                if (!retryAfter.TryGetValue(host,out var previous) || until > previous)
                    retryAfter[host] = until;
            }
        }

        public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchRequest request, CancellationToken cancellation)
        {
            var tasks = SearchSources.Route(request.Keywords)
                .Select(source => QueryOne(source, request, cancellation)).ToArray();
            try { await Task.WhenAll(tasks).ConfigureAwait(false); }
            catch (Exception) { cancellation.ThrowIfCancellationRequested(); }
            cancellation.ThrowIfCancellationRequested();
            var lists = tasks.Where(t => t.Status == TaskStatus.RanToCompletion).Select(t => t.Result).ToArray();
            if (lists.Length == 0)
            {
                if (tasks.Any(t => t.Exception?.GetBaseException() is TimeoutException)) throw new TimeoutException();
                throw new HttpRequestException();
            }
            // Round robin in intent order, independent of network latency.
            var merged = new List<SearchHit>();
            for (int i = 0; i < request.Limit; i++)
                foreach (var list in lists)
                    if (i < list.Count) merged.Add(list[i]);
            return SearchResponse.Normalize(merged,request.Limit).Hits;
        }

        private async Task<IReadOnlyList<SearchHit>> QueryOne(SearchSource source, SearchRequest request, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var endpoint = SearchSources.Endpoint(source, request);
            lock (retryAfter)
                if (retryAfter.TryGetValue(endpoint.Host,out var until) && until > Clock()) throw new HttpRequestException();
            using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                attempt.CancelAfter(timeoutMs);
                try
                {
                    request.Progress?.Report(source);
                    var fetch = Fetch(endpoint, source, request, attempt.Token);
                    // Some framework DNS and socket operations do not abort immediately.
                    if (await Task.WhenAny(fetch,Task.Delay(Timeout.Infinite,attempt.Token)).ConfigureAwait(false) != fetch)
                    {
                        ObserveLateFailure(fetch);
                        throw new OperationCanceledException(attempt.Token);
                    }
                    var hits = await fetch.ConfigureAwait(false);
                    cancellation.ThrowIfCancellationRequested();
                    return hits;
                }
                catch (Exception error) when (error is OperationCanceledException ||
                    error is HttpRequestException || error is IOException || error is InvalidDataException ||
                    error is ArgumentException || error is InvalidOperationException || error is FormatException ||
                    error is WebException || error is OverflowException)
                {
                    cancellation.ThrowIfCancellationRequested();
                        Cooldown(endpoint.Host,TimeSpan.FromSeconds(30));
                    if (attempt.IsCancellationRequested) throw new TimeoutException();
                    throw new HttpRequestException();
                }
            }
        }

        private static void ObserveLateFailure(Task task)
        {
            task.ContinueWith(t => { var ignored = t.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private async Task<IReadOnlyList<SearchHit>> Fetch(Uri endpoint, SearchSource source, SearchRequest query, CancellationToken token)
        {
            var json = await Download(endpoint,query.Language,false,false,token).ConfigureAwait(false);
            return SearchSources.Parse(source,query,json);
        }

        private async Task<string> Download(Uri endpoint, string language, bool page, bool html, CancellationToken token)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get,endpoint))
            {
                request.Headers.UserAgent.ParseAdd("Your-Maid/" + BuildVersion.Number + " (https://github.com/Kick-it-boy/Your-Maid)");
                request.Headers.Accept.ParseAdd(html ? "text/html" : "application/json");
                request.Headers.AcceptLanguage.ParseAdd(language);
                using (var response = await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false))
                {
                    if (html && page && ((int)response.StatusCode == 301 || (int)response.StatusCode == 302))
                    {
                        // Learn may require a specific documentation version on the same page.
                        var view = LearnView(endpoint,response.Headers.Location);
                        if (view == null) throw new InvalidDataException();
                        response.Dispose();
                        return await Download(view,language,true,true,token).ConfigureAwait(false);
                    }
                    if ((int)response.StatusCode == 429 || response.StatusCode == HttpStatusCode.ServiceUnavailable)
                    {
                        var retry = response.Headers.RetryAfter;
                        Cooldown(endpoint.Host,retry?.Delta ?? (retry?.Date - Clock()) ?? TimeSpan.FromMinutes(1));
                    }
                    int max = page ? 524288 : 262144;
                    if (page && !string.Equals(response.Content.Headers.ContentType?.MediaType,
                        html ? "text/html" : "application/json",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException();
                    if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > max)
                        throw new InvalidDataException();
                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (token.Register(input.Dispose))
                    using (var data = new MemoryStream())
                    {
                        var buffer = new byte[8192];
                        int count;
                        while ((count = await input.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false)) > 0)
                        {
                            if (data.Length + count > max) throw new InvalidDataException();
                            data.Write(buffer,0,count);
                        }
                        token.ThrowIfCancellationRequested();
                        return new UTF8Encoding(false,true).GetString(data.ToArray());
                    }
                }
            }
        }
    }
}
