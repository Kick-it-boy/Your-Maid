using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Your_Maid.Search
{
    internal interface IPageSource
    {
        Task<string> ReadPageAsync(SearchHit hit, string language, CancellationToken token);
    }

    internal sealed partial class DirectSearchProvider
    {
        // Only construct requests to known origins. DOI links never redirect the client to publishers.
        internal static Uri PageEndpoint(SearchHit hit)
        {
            if (!Uri.TryCreate(hit.Url,UriKind.Absolute,out var url) || url.Scheme != "https" ||
                !url.IsDefaultPort || url.UserInfo.Length != 0 || hit.Url.Length > 2048) return null;
            switch (hit.Source)
            {
                case SearchSource.MicrosoftLearn:
                    if (url.Host != "learn.microsoft.com" ||
                        !Regex.IsMatch(url.AbsolutePath,@"^/(zh-cn|en-us|fr-fr|ja-jp|es-es)/[a-z0-9]",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                        return null;
                    return new Uri("https://learn.microsoft.com" + url.AbsolutePath +
                        (IsView(url.Query) ? url.Query : ""));
                case SearchSource.Wikipedia:
                    if (!Regex.IsMatch(url.Host,@"^(zh|en|fr|ja|es)\.wikipedia\.org$") ||
                        url.AbsolutePath != "/" || !Regex.IsMatch(url.Query,@"^\?curid=[1-9][0-9]{0,9}$")) return null;
                    return new Uri("https://" + url.Host + "/w/api.php?action=query&format=json&prop=extracts" +
                        "&explaintext=1&exchars=1200&pageids=" + url.Query.Substring(7));
                case SearchSource.Crossref:
                    if (url.Host != "doi.org" || !Regex.IsMatch(url.AbsolutePath,@"^/10\.[0-9]{4,9}/.+")) return null;
                    return new Uri("https://api.crossref.org/works/" + Uri.EscapeDataString(
                        Uri.UnescapeDataString(url.AbsolutePath.Substring(1))));
                default: return null;
            }
        }

        private static bool IsView(string query) => Regex.IsMatch(query,@"\A\?view=[a-zA-Z0-9._-]{1,80}\z");

        internal static Uri LearnView(Uri original, Uri location)
        {
            if (original.Host != "learn.microsoft.com" || original.Query.Length != 0 ||
                location == null || !Uri.TryCreate(original,location,out var next) ||
                next.GetLeftPart(UriPartial.Path) != original.GetLeftPart(UriPartial.Path) ||
                next.UserInfo.Length != 0 || next.Fragment.Length != 0 || !IsView(next.Query)) return null;
            return new Uri(original,next.Query);
        }

        internal static bool PublicAddress(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            var a = address.GetAddressBytes();
            if (a.Length == 16)
                return (a[0] & 0xe0) == 0x20 && !(a[0]==0x20 && a[1]==1 && a[2]==13 && a[3]==184) &&
                    !(a[0]==0x20 && a[1]==2);
            return a[0] != 0 && a[0] != 10 && a[0] != 127 && a[0] < 224 &&
                !(a[0]==169 && a[1]==254) && !(a[0]==172 && a[1]>=16 && a[1]<=31) &&
                !(a[0]==100 && a[1]>=64 && a[1]<=127) &&
                !(a[0]==192 && (a[1]==168 || a[1]==0)) &&
                !(a[0]==198 && (a[1]==18 || a[1]==19 || a[1]==51 && a[2]==100)) &&
                !(a[0]==203 && a[1]==0 && a[2]==113);
        }

        private static object Field(object value,string key) =>
            value is IDictionary<string,object> map && map.TryGetValue(key,out var item) ? item : null;

        public async Task<string> ReadPageAsync(SearchHit hit,string language,CancellationToken token)
        {
            var endpoint = PageEndpoint(hit);
            if (endpoint == null) return "";
            lock (retryAfter)
                if (retryAfter.TryGetValue(endpoint.Host,out var until) && until > DateTimeOffset.UtcNow) return "";
            if (ReferenceEquals(this,Shared))
            {
                var addresses = await Dns.GetHostAddressesAsync(endpoint.Host).ConfigureAwait(false);
                if (addresses.Length == 0 || !addresses.All(PublicAddress)) return "";
            }
            token.ThrowIfCancellationRequested();
            bool html = hit.Source == SearchSource.MicrosoftLearn;
            var payload = await Download(endpoint,language,true,html,token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (html) return PageText.Extract(payload);
            var root = new JavaScriptSerializer { RecursionLimit=32, MaxJsonLength=524288 }.DeserializeObject(payload);
            if (hit.Source == SearchSource.Crossref)
                return PageText.Extract(Field(Field(root,"message"),"abstract") as string);
            var pages = Field(Field(root,"query"),"pages");
            var page = Field(pages,new Uri(hit.Url).Query.Substring(7));
            return PageText.Clean(Field(page,"extract") as string);
        }
    }
}
