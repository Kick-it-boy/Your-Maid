using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Your_Maid;
using Your_Maid.Search;

internal sealed class WebPageProbe : IPageSource, IWebSearchProvider
{
    private int calls;
    private const string intro = "The introductory paragraph appears on multiple documentation pages.";
    private static readonly SearchHit[] hits = {
        new SearchHit("First","https://learn.microsoft.com/en-us/doc#one","first",SearchSource.MicrosoftLearn),
        new SearchHit("Alias","https://learn.microsoft.com/en-us/doc?utm_source=example","alias",SearchSource.MicrosoftLearn),
        new SearchHit("Second","https://learn.microsoft.com/en-us/second","second",SearchSource.MicrosoftLearn),
        new SearchHit("Third","https://learn.microsoft.com/en-us/third","third",SearchSource.MicrosoftLearn)
    };

    public Task<IReadOnlyList<SearchHit>> SearchAsync(SearchRequest request,CancellationToken token) =>
        Task.FromResult<IReadOnlyList<SearchHit>>(hits);

    public async Task<string> ReadPageAsync(SearchHit hit,string language,CancellationToken token)
    {
        Interlocked.Increment(ref calls);
        if (hit.Title=="delay") await Task.Delay(60000,token);
        if (hit.Title=="bad") throw new System.IO.IOException();
        return hit.Title=="Third" ? intro+"\nUseful details" : intro;
    }

    private static void Verify(bool value,string message)
    {
        if (!value) throw new Exception(message);
    }

    internal static async Task Run()
    {
        var html="<html class='show-breadcrumb'><body><nav>hidden</nav><main>"+
            "<div class='content'>Heading</div><div class='content'><p>"+intro+"</p><p>"+intro+"</p>"+
            "<script>hidden</script><style>hidden</style><p hidden>hidden</p><aside>hidden</aside>"+
            "<div class='cookie-banner'>hidden</div><p aria-hidden='true'>hidden</p>"+
            "<form>hidden</form><p style='display:none'>hidden</p><p>A &amp; B</p></div></main></body></html>";
        Verify(PageText.Extract(html)=="Heading\n"+intro+"\nA & B","article filtering");
        Verify(PageText.Clean(new string('a',9000)).Length==6000,"article bound");
        Verify(PageText.Extract("<script>"+intro+"</script>")=="","script only");
        foreach (var url in new[]{"http://learn.microsoft.com/en-us/doc","https://localhost/en-us/doc",
            "https://learn.microsoft.com.invalid/en-us/doc","https://user@learn.microsoft.com/en-us/doc",
            "https://learn.microsoft.com:8443/en-us/doc","https://learn.microsoft.com/api/search","file:///C:/x"})
            Verify(DirectSearchProvider.PageEndpoint(new SearchHit("",url,"",SearchSource.MicrosoftLearn))==null,"origin");
        var original=new Uri("https://learn.microsoft.com/en-us/doc");
        Verify(DirectSearchProvider.LearnView(original,new Uri("https://learn.microsoft.com/en-us/doc?view=v1"))!=null,"same view");
        foreach (var url in new[]{"https://example.org/en-us/doc?view=v1","https://learn.microsoft.com/en-us/other?view=v1",
            "http://learn.microsoft.com/en-us/doc?view=v1","https://learn.microsoft.com/en-us/doc?view=v1&other=1"})
            Verify(DirectSearchProvider.LearnView(original,new Uri(url))==null,"redirect refusal");
        foreach (string ip in new[]{"127.0.0.1","10.0.0.1","169.254.169.254","192.168.3.2","172.16.0.1","::1","fe80::1","fd00::1","::ffff:127.0.0.1"})
            Verify(!DirectSearchProvider.PublicAddress(IPAddress.Parse(ip)),"non-public IP");
        var provider=new WebPageProbe();
        var now=DateTimeOffset.UtcNow;
        var reader=new WebPageReader(provider,()=>now);
        var none=CancellationToken.None;
        var eco=await reader.ReadAsync(hits,"en",Performance.Eco,none);
        Verify(provider.calls==0 && eco.All(p=>!p.Attempted),"eco");
        var normal=await reader.ReadAsync(hits,"en",Performance.Balanced,none);
        Verify(provider.calls==2 && normal.Count==2 && !normal[1].Attempted,"balanced and URL and body dedup");
        var high=await reader.ReadAsync(hits,"en",Performance.High,none);
        Verify(provider.calls==3 && high[0].Cached && high[1].Body=="Useful details","cache and paragraph dedup");
        now=now.AddMinutes(15);
        await reader.ReadAsync(hits,"en",Performance.High,none);
        Verify(provider.calls==6,"cache expiry");
        var fallback=await reader.ReadAsync(new[]{
            new SearchHit("bad","https://learn.microsoft.com/en-us/bad","original",SearchSource.MicrosoftLearn),
            new SearchHit("delay","https://learn.microsoft.com/en-us/delay","slow",SearchSource.MicrosoftLearn)
        },"en",Performance.High,none,60);
        Verify(fallback.Count==2 && fallback.All(p=>p.Attempted && p.Body.Length==0),"fallback");
        var session=new WebSearchSession(provider);
        session.SetEnabled(true);
        var result=await session.SearchAsync("test",AppLanguage.English,Performance.Balanced,none);
        await session.ReadPagesAsync(result,AppLanguage.English,Performance.Balanced,none);
        session.Reset(false);
        session.SetEnabled(true);
        bool rejected=false;
        try { await session.ReadPagesAsync(result,AppLanguage.English,Performance.Balanced,none); }
        catch (OperationCanceledException) { rejected=true; }
        Verify(rejected,"old search rejected");
        result=await session.SearchAsync("test",AppLanguage.English,Performance.Balanced,none);
        var fresh=await session.ReadPagesAsync(result,AppLanguage.English,Performance.Balanced,none);
        Verify(!fresh[0].Cached,"per-session cache");
        foreach (var lang in new[]{AppLanguage.Chinese,AppLanguage.English,AppLanguage.Japanese,AppLanguage.Spanish,AppLanguage.French})
            foreach (var key in new[]{"WebReading","WebAbstract","WebAbstractCached","WebExcerpt","WebExcerptCached","WebSnippetOnly"})
                Verify(!string.IsNullOrWhiteSpace(L10n.Get(key,lang)),"language");
        Console.WriteLine("PASS page filtering, origins, redirects, budgets, dedup, deadlines, cache expiry, chat isolation and languages");
    }
}
