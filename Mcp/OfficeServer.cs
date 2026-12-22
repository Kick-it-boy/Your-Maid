using System;
using System.Globalization;
using System.Text;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;

// Standalone stdio service. No file, network, shell or model access.
internal static class OfficeServer
{
    private const string Version = "2025-11-25";
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength=4000000, RecursionLimit=16 };
    private static void Reply(object id, object result) =>
        Console.WriteLine(Json.Serialize(new { jsonrpc="2.0", id, result }));
    private static void Error(object id, int code, string message) =>
        Console.WriteLine(Json.Serialize(new { jsonrpc="2.0", id, error=new { code, message } }));

    public static void Main()
    {
        Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
        bool started=false, ready=false;
        string line;
        while ((line=Console.ReadLine()) != null)
        {
            object id=null;
            try
            {
                var request=Json.Deserialize<Map>(line);
                if (!"2.0".Equals(request["jsonrpc"])) { Error(null,-32600,"Invalid request"); continue; }
                string method=(string)request["method"];
                if (!request.TryGetValue("id",out id))
                {
                    if (started && method=="notifications/initialized") ready=true;
                    continue;
                }
                if (method=="initialize" && !started)
                {
                    started=true;
                    Reply(id,new { protocolVersion=Version, capabilities=new { tools=new Map() },
                        serverInfo=new { name="your-maid-office", version="2.0.0" } });
                }
                else if (method=="ping") Reply(id,new Map());
                else if (!ready) Error(id,-32002,"Not initialized");
                else if (method=="tools/list")
                {
                    Reply(id,new { tools=new object[] {
                        new { name="local_time", description="Current local time and UTC offset",
                            inputSchema=new { type="object", properties=new Map(), additionalProperties=false } },
                        OfficeFunctions.Schema("calculator","Decimal arithmetic with parentheses and percentages",512),
                        OfficeFunctions.Schema("date_math","ISO date plus/minus days or two dates separated by ..",100),
                        OfficeFunctions.Schema("excel_stats","Numeric columns, comma-separated values, one column per line",3200000),
                        OfficeFunctions.Schema("word_document","Convert plain text to a Base64 DOCX package",64000),
                        new { name="text_count", description="Count text elements and lines",
                            inputSchema=new { type="object", properties=new { text=new { type="string",maxLength=3000 } },
                                required=new[]{"text"},additionalProperties=false } }
                    }});
                }
                else if (method=="tools/call")
                {
                    var p=(Map)request["params"];
                    var args=p.TryGetValue("arguments",out var a) ? (Map)a : new Map();
                    string text;
                    if ("local_time".Equals(p["name"]) && args.Count==0)
                        text=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz",CultureInfo.InvariantCulture);
                    else if ("text_count".Equals(p["name"]) && args.Count==1 &&
                        args.TryGetValue("text",out var value) && value is string s && s.Length<=3000)
                    {
                        s=s.Replace("\r\n","\n").Replace('\r','\n');
                        text=new StringInfo(s.Replace("\n","")).LengthInTextElements + "," +
                            (s.Length==0 ? 0 : s.Split('\n').Length);
                    }
                    else if (args.Count==1 && args.TryGetValue("text",out var raw) && raw is string input &&
                        !"text_count".Equals(p["name"]) && !"local_time".Equals(p["name"]))
                    {
                        try { text=OfficeFunctions.Compute((string)p["name"],input); }
                        catch (Exception) { Reply(id,new {content=new[]{new {type="text",text="Invalid input"}},isError=true}); continue; }
                    }
                    else { Error(id,-32602,"Invalid tool or arguments"); continue; }
                    Reply(id,new { content=new[]{new {type="text",text}}, isError=false });
                }
                else Error(id,-32601,"Method not found");
            }
            catch (Exception) { Error(id,-32602,"Invalid parameters"); }
        }
    }
}
