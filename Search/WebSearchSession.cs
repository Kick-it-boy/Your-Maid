using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace Your_Maid.Search
{
    // One instance per chat window. Only the UI may grant consent, never a provider or a skill.
    internal sealed class WebSearchSession
    {
        private readonly IWebSearchProvider provider;
        private readonly int timeoutMs;
        private readonly object gate = new object();
        private TaskCompletionSource<bool> active;
        private bool enabled, privateChat;
        private WebPageReader pages;
        private SearchResponse latest;
        private CancellationTokenSource reading;

        internal WebSearchSession(IWebSearchProvider provider = null, int timeoutMs = 8000)
        {
            if (timeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutMs));
            this.provider = provider;
            this.timeoutMs = timeoutMs;
        }

        internal bool Enabled { get { lock (gate) return enabled; } }

        internal bool SetEnabled(bool value)
        {
            lock (gate)
            {
                enabled = value && !privateChat && provider != null;
                if (!enabled) Stop();
                else if (pages == null) pages = new WebPageReader(provider as IPageSource);
                return enabled;
            }
        }

        internal void Reset(bool isPrivate)
        {
            lock (gate)
            {
                privateChat = isPrivate;
                enabled = false;
                Stop();
            }
        }

        private void Stop()
        {
            latest = null;
            pages = null;
            reading?.Cancel();
            reading = null;
            active?.TrySetResult(true);
            active = null;
        }

        internal Task<SearchResponse> SearchAsync(string keywords, AppLanguage language,
            Performance mode, CancellationToken cancellation) =>
            SearchWithProgressAsync(keywords, language, mode, cancellation, null);

        internal async Task<SearchResponse> SearchWithProgressAsync(string keywords, AppLanguage language,
            Performance mode, CancellationToken cancellation, IProgress<SearchSource> progress)
        {
            TaskCompletionSource<bool> stop;
            lock (gate)
            {
                if (privateChat) return new SearchResponse(SearchStatus.Private);
                if (provider == null) return new SearchResponse(SearchStatus.Unavailable);
                if (!enabled) return new SearchResponse(SearchStatus.Disabled);
                if (cancellation.IsCancellationRequested) return new SearchResponse(SearchStatus.Cancelled);
                if (active != null || reading != null) return new SearchResponse(SearchStatus.Busy);
                latest = null;
                if (keywords == null || keywords.Length > 256 || string.IsNullOrWhiteSpace(keywords))
                    return new SearchResponse(SearchStatus.InvalidQuery);
                foreach (var c in keywords)
                    if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)
                        return new SearchResponse(SearchStatus.InvalidQuery);
                active = stop = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            var source = new CancellationTokenSource();
            using (cancellation.Register(() => stop.TrySetResult(true)))
            try
            {
                var request = new SearchRequest(keywords.Trim(), language, mode, progress);
                var token = source.Token;
                var timer = Task.Delay(timeoutMs, token);
                var work = Task.Run(() => stop.Task.IsCompleted
                    ? Task.FromResult(new SearchResponse(SearchStatus.Cancelled))
                    : QueryProvider(request, token));
                var winner = await Task.WhenAny(work, timer, stop.Task).ConfigureAwait(false);
                lock (gate)
                {
                    if (active != stop || stop.Task.IsCompleted)
                        return new SearchResponse(SearchStatus.Cancelled);
                    if (winner == timer) return new SearchResponse(SearchStatus.Timeout);
                    if (work.Result.Status == SearchStatus.Success) latest = work.Result;
                    return work.Result;
                }
            }
            finally
            {
                lock (gate)
                {
                    if (active == stop) active = null;
                }
                // Provider callbacks must not run while the session lock is held.
                try { source.Cancel(); }
                catch (AggregateException) { /* Do not expose adapter exceptions to the UI. */ }
                finally { source.Dispose(); }
            }
        }

        internal async Task<IReadOnlyList<PageResult>> ReadPagesAsync(SearchResponse result,
            AppLanguage language, Performance mode, CancellationToken token)
        {
            WebPageReader reader;
            CancellationTokenSource operation;
            lock (gate)
            {
                if (!enabled || privateChat || pages == null || result == null || latest != result || reading != null)
                    throw new OperationCanceledException();
                reader = pages;
                reading = operation = CancellationTokenSource.CreateLinkedTokenSource(token);
            }
            try
            {
                string locale = new SearchRequest("",language,mode).Language;
                var results = await reader.ReadAsync(result.Hits,locale,mode,operation.Token).ConfigureAwait(false);
                operation.Token.ThrowIfCancellationRequested();
                return results;
            }
            finally
            {
                lock (gate) { if (reading == operation) reading = null; }
                operation.Dispose();
            }
        }

        private async Task<SearchResponse> QueryProvider(SearchRequest request, CancellationToken token)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                var hits = await provider.SearchAsync(request, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                return SearchResponse.Normalize(hits, request.Limit);
            }
            catch (OperationCanceledException)
            {
                return new SearchResponse(token.IsCancellationRequested ? SearchStatus.Cancelled : SearchStatus.Timeout);
            }
            catch (TimeoutException) { return new SearchResponse(SearchStatus.Timeout); }
            catch (Exception)
            {
                // Provider exceptions may contain a URL, query or credentials. Never surface them in chat.
                return new SearchResponse(SearchStatus.Failed);
            }
        }
    }
}
