using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Your_Maid.Search
{
    internal sealed class PageResult
    {
        internal readonly SearchHit Hit;
        internal readonly string Body;
        internal readonly bool Cached;
        internal readonly bool Attempted;

        internal PageResult(SearchHit hit, string body = "", bool cached = false, bool attempted = false)
        {
            Hit = hit;
            Body = body;
            Cached = cached;
            Attempted = attempted;
        }
    }

    // Owned by a single authorization period, never persisted or shared across chat windows.
    internal sealed class WebPageReader
    {
        private readonly IPageSource source;
        private readonly Func<DateTimeOffset> clock;
        private readonly Dictionary<string,Entry> cache = new Dictionary<string,Entry>();
        private sealed class Entry
        {
            internal string Text;
            internal DateTimeOffset Expires;
        }

        internal WebPageReader(IPageSource source, Func<DateTimeOffset> clock = null)
        {
            this.source = source;
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        }

        private async Task<PageResult> ReadOne(SearchHit hit, string key, string language, CancellationToken token)
        {
            lock (cache)
            {
                if (cache.TryGetValue(key,out var entry) && entry.Expires > clock())
                    return new PageResult(hit,entry.Text,true,true);
            }
            try
            {
                var body = await source.ReadPageAsync(hit,language,token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(body)) return new PageResult(hit,attempted:true);
                lock (cache)
                {
                    if (cache.Count >= 24) cache.Remove(cache.OrderBy(pair=>pair.Value.Expires).First().Key);
                    cache[key] = new Entry { Text=body, Expires=clock().AddMinutes(15) };
                }
                return new PageResult(hit,body,false,true);
            }
            catch (Exception) { return new PageResult(hit,attempted:true); }
        }

        internal async Task<IReadOnlyList<PageResult>> ReadAsync(IReadOnlyList<SearchHit> hits,
            string language, Performance mode, CancellationToken cancellation, int timeoutMs = 4000)
        {
            cancellation.ThrowIfCancellationRequested();
            int budget = source == null || mode == Performance.Eco ? 0 : mode == Performance.High ? 3 : 2;
            var urls = new HashSet<string>(StringComparer.Ordinal);
            var jobs = new List<Task<PageResult>>();
            var selected = new List<SearchHit>();
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                var token = deadline.Token;
                deadline.CancelAfter(timeoutMs);
                foreach (var hit in hits)
                {
                    var endpoint = DirectSearchProvider.PageEndpoint(hit);
                    var key = language + "|" + (endpoint == null ? hit.Url : endpoint.AbsoluteUri);
                    if (!urls.Add(key)) continue;
                    selected.Add(hit);
                    if (budget > 0 && endpoint != null)
                    {
                        budget--;
                        jobs.Add(Task.Run(() => ReadOne(hit,key,language,token)));
                    }
                    else jobs.Add(Task.FromResult(new PageResult(hit)));
                }
                var all = Task.WhenAll(jobs);
                await Task.WhenAny(all,Task.Delay(Timeout.Infinite,token)).ConfigureAwait(false);
                cancellation.ThrowIfCancellationRequested();
                var output = new List<PageResult>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0; i<jobs.Count; i++)
                {
                    var hit = selected[i];
                    var task = jobs[i];
                    var result = task.Status == TaskStatus.RanToCompletion ? task.Result : new PageResult(hit,attempted:true);
                    if (result.Body.Length == 0) { output.Add(result); continue; }
                    var unique = result.Body.Split('\n').Where(p=>seen.Add(Regex.Replace(p,@"\s+",""))).ToArray();
                    if (unique.Length != 0)
                        output.Add(new PageResult(hit,string.Join("\n",unique),result.Cached,true));
                }
                return output.AsReadOnly();
            }
        }
    }
}
