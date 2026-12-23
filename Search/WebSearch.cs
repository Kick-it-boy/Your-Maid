using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Your_Maid.Search
{
    // Only trusted application adapters implement this contract. No conversation or file context.
    internal interface IWebSearchProvider
    {
        Task<IReadOnlyList<SearchHit>> SearchAsync(SearchRequest request, CancellationToken cancellation);
    }

    internal sealed class SearchRequest
    {
        internal string Keywords { get; }
        internal string Language { get; }
        internal int Limit { get; }
        internal IProgress<SearchSource> Progress { get; }

        internal SearchRequest(string keywords, AppLanguage language, Performance mode, IProgress<SearchSource> progress = null)
        {
            Progress = progress;
            Keywords = keywords;
            switch (L10n.Resolve(language, CultureInfo.CurrentUICulture))
            {
                case AppLanguage.Chinese: Language = "zh"; break;
                case AppLanguage.Japanese: Language = "ja"; break;
                case AppLanguage.Spanish: Language = "es"; break;
                case AppLanguage.French: Language = "fr"; break;
                default: Language = "en"; break;
            }
            Limit = mode == Performance.Eco ? 3 : mode == Performance.High ? 8 : 5;
        }
    }

    internal sealed class SearchHit
    {
        internal string Title { get; }
        internal string Url { get; }
        internal string Snippet { get; }
        internal SearchSource? Source { get; }
        internal string SourceLabel(AppLanguage language) =>
            Source.HasValue ? L10n.Get("WebSource" + Source.Value, language) : new Uri(Url).Host;

        internal SearchHit(string title, string url, string snippet, SearchSource? source = null)
        {
            Source = source;
            Title = title;
            Url = url;
            Snippet = snippet;
        }
    }

    internal enum SearchStatus
    {
        Disabled, Private, Unavailable, InvalidQuery, Busy, Success, Empty, Timeout, Cancelled, Failed
    }

    internal sealed class SearchResponse
    {
        internal SearchStatus Status { get; }
        internal IReadOnlyList<SearchHit> Hits { get; }
        internal string Message(AppLanguage language) => L10n.Get("WebSearch" + Status, language);

        internal SearchResponse(SearchStatus status)
        {
            Status = status;
            Hits = Array.Empty<SearchHit>();
        }

        private SearchResponse(List<SearchHit> hits)
        {
            Status = hits.Count == 0 ? SearchStatus.Empty : SearchStatus.Success;
            Hits = hits.AsReadOnly();
        }

        private static string PlainText(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "";
            int count = Math.Min(max, value.Length);
            if (char.IsHighSurrogate(value[count - 1])) count--;
            var chars = value.Substring(0,count).ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (char.IsControl(chars[i]) || char.GetUnicodeCategory(chars[i]) == UnicodeCategory.Format)
                    chars[i] = ' ';
            return new string(chars).Trim();
        }

        // Display metadata only. A future page reader must also validate DNS and every redirect.
        private static string NormalizeUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 2048 || value.Contains("\\")) return null;
            foreach (char c in value) if (char.IsControl(c) || char.IsWhiteSpace(c)) return null;
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.HostNameType != UriHostNameType.Dns)
                return null;
            try
            {
                string host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
                if (!host.Contains(".") || IPAddress.TryParse(host, out _) || host.Contains("..")) return null;
                foreach (var suffix in LocalSuffixes)
                    if (host.EndsWith(suffix, StringComparison.Ordinal)) return null;
                return new UriBuilder(uri) { Host = host, Fragment = "" }.Uri.AbsoluteUri;
            }
            catch (UriFormatException) { return null; }
        }

        private static readonly string[] LocalSuffixes =
            { ".localhost", ".local", ".lan", ".internal", ".home.arpa", ".intranet", ".corp" };

        internal static SearchResponse Normalize(IReadOnlyList<SearchHit> raw, int limit)
        {
            if (raw == null) return new SearchResponse(SearchStatus.Failed);
            var hits = new List<SearchHit>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Math.Min(raw.Count, 32) && hits.Count < limit; i++)
            {
                var item = raw[i];
                if (item == null) continue;
                string title = PlainText(item.Title, 160);
                string url = NormalizeUrl(item.Url);
                if (title.Length == 0 || url == null || !seen.Add(url)) continue;
                hits.Add(new SearchHit(title, url, PlainText(item.Snippet, 500), item.Source));
            }
            return new SearchResponse(hits);
        }
    }
}
