using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Your_Maid.Search
{
    internal enum SearchSource { MicrosoftLearn, Wikipedia, Crossref }

    internal static class SearchSources
    {
        private static readonly Regex Office = new Regex(
            @"excel|outlook|powerpoint|microsoft|sharepoint|windows|onedrive|office|teams|\bword\b|vlookup|sumif|pivot.?table|数据透视|电子表格|电子邮件|表計算|hoja de cálculo|tableur",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex Research = new Regex(
            @"论文|文献|期刊|学术|論文|学術|文献|研究|\b(doi|paper|journal|research|citation|bibliography|revista|investigación|artículo|étude|publication|recherche)\b",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        internal static SearchSource[] Route(string keywords)
        {
            if (Research.IsMatch(keywords))
                return new[] { SearchSource.Crossref, SearchSource.Wikipedia };
            if (Office.IsMatch(keywords))
                return new[] { SearchSource.MicrosoftLearn, SearchSource.Wikipedia };
            return new[] { SearchSource.Wikipedia, SearchSource.MicrosoftLearn };
        }

        private static string Locale(string language)
        {
            switch (language)
            {
                case "zh": return "zh-cn";
                case "en": return "en-us";
                case "ja": return "ja-jp";
                case "es": return "es-es";
                case "fr": return "fr-fr";
                default: throw new ArgumentOutOfRangeException(nameof(language));
            }
        }

        internal static Uri Endpoint(SearchSource source, SearchRequest request)
        {
            string locale = Locale(request.Language);
            string q = Uri.EscapeDataString(request.Keywords);
            string limit = request.Limit.ToString(CultureInfo.InvariantCulture);
            switch (source)
            {
                case SearchSource.MicrosoftLearn:
                    return new Uri("https://learn.microsoft.com/api/search?locale=" + locale +
                        "&%24top=" + limit + "&search=" + q);
                case SearchSource.Wikipedia:
                    return new Uri("https://" + request.Language + ".wikipedia.org/w/api.php?action=query" +
                        "&list=search&format=json&utf8=1&srprop=snippet&srlimit=" + limit + "&srsearch=" + q);
                case SearchSource.Crossref:
                    return new Uri("https://api.crossref.org/works?select=title,URL,publisher&rows=" +
                        limit + "&query.bibliographic=" + q);
                default: throw new ArgumentOutOfRangeException(nameof(source));
            }
        }

        private static object Field(object row, string name)
        {
            if (row is IDictionary<string,object> map && map.TryGetValue(name,out var value)) return value;
            return null;
        }

        private static string Text(object value)
        {
            var text = value as string;
            if (string.IsNullOrEmpty(text)) return "";
            if (text.Length > 4096) text = text.Substring(0,4096);
            return WebUtility.HtmlDecode(Regex.Replace(text, "<[^>]{0,256}>", ""));
        }

        internal static IReadOnlyList<SearchHit> Parse(SearchSource source, SearchRequest request, string json)
        {
            var data = new JavaScriptSerializer { RecursionLimit = 20, MaxJsonLength = 262144 }.DeserializeObject(json);
            object rows;
            switch (source)
            {
                case SearchSource.MicrosoftLearn: rows = Field(data,"results"); break;
                case SearchSource.Wikipedia: rows = Field(Field(data,"query"),"search"); break;
                case SearchSource.Crossref: rows = Field(Field(data,"message"),"items"); break;
                default: throw new ArgumentOutOfRangeException(nameof(source));
            }
            if (!(rows is object[] items)) throw new InvalidDataException();
            var hits = new List<SearchHit>();
            for (int i=0; i<Math.Min(items.Length,32); i++)
            {
                var item = items[i];
                string title, url, snippet;
                if (source == SearchSource.Wikipedia)
                {
                    title = Text(Field(item,"title"));
                    if (!(Field(item,"pageid") is int id) || id <= 0) continue;
                    url = "https://" + request.Language + ".wikipedia.org/?curid=" + id.ToString(CultureInfo.InvariantCulture);
                    snippet = Text(Field(item,"snippet"));
                }
                else if (source == SearchSource.Crossref)
                {
                    if (!(Field(item,"title") is object[] titles) || titles.Length == 0) continue;
                    title = Text(titles[0]);
                    url = Field(item,"URL") as string;
                    if (!string.Equals(Host(url),"doi.org",StringComparison.OrdinalIgnoreCase)) continue;
                    snippet = Text(Field(item,"publisher"));
                }
                else
                {
                    title = Text(Field(item,"title"));
                    url = Field(item,"url") as string;
                    if (!string.Equals(Host(url),"learn.microsoft.com",StringComparison.OrdinalIgnoreCase)) continue;
                    snippet = Text(Field(item,"description"));
                }
                hits.Add(new SearchHit(title,url,snippet,source));
            }
            return SearchResponse.Normalize(hits,request.Limit).Hits;
        }

        private static string Host(string url) =>
            url != null && url.Length <= 2048 && Uri.TryCreate(url,UriKind.Absolute,out var uri) ? uri.Host : "";
    }
}
