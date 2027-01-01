using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.IO.Compression;
using System.Windows;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using UglyToad.PdfPig;

class DocumentProbe
{
    static readonly Assembly App = Assembly.LoadFrom("Your-Maid.exe");
    static readonly Type Docs = App.GetType("Your_Maid.ChatDocuments",true);
    static readonly string Root = Path.GetFullPath("../../obj/DocumentProbe");
    static string Detect(string s) { return (string)Docs.GetMethod("Detect",(BindingFlags)40).Invoke(null,new object[]{s}); }
    static void Check(bool ok,string what) { if (!ok) throw new Exception(what); }
    static string Styled(string file,string ext,string text,string request,string expected)
    {
        var style=(string)Docs.GetMethod("Style",(BindingFlags)40).Invoke(null,new object[]{ext,request});
        Check(style==expected,request);
        string path=Path.Combine(Root,file);
        Docs.GetMethod("WriteStyled",(BindingFlags)40).Invoke(null,new object[]{path,ext,text,CancellationToken.None,style,request});
        return path;
    }
    static string Part(string file,string path)
    {
        using(var zip=ZipFile.OpenRead(file))
        using(var reader=new StreamReader(zip.GetEntry(path).Open())) return reader.ReadToEnd();
    }
    static string Write(string file,string ext,string content,CancellationToken token=default(CancellationToken))
    {
        string path = Path.Combine(Root,file);
        Docs.GetMethod("Write",(BindingFlags)40).Invoke(null,new object[]{path,ext,content,token});
        return path;
    }
    [STAThread] static void Main(string[] args)
    {
        Directory.CreateDirectory(Root);
        foreach (string row in new[]{
            "pdf|请帮我生成一份 PDF 会议纪要","docx|帮我做一个Word文档","txt|生成一个TXT购物清单",
            "pdf|Create a one-page PDF","docx|議事録をDOCXで作成して","pdf|Crea un PDF de ventas",
            "txt|Crée un fichier texte","|如何生成 PDF？","|不要生成PDF","|Explain how to save a PDF",
            "|请总结这份PDF","|翻译：生成一份PDF","|生成 PDF 和 TXT","|the word Christmas",
            "xlsx|生成一份Excel表格","pptx|帮我制作一个PPT","md|生成 Markdown 文件",
            "pptx|Create a PowerPoint presentation","xlsx|Generate an XLSX budget",
            "xlsx|Excelの表を作成して","pptx|スライドを作って","xlsx|Crea un Excel de gastos",
            "pptx|Genera un PPTX","pptx|Crée un PowerPoint","xlsx|Génère un fichier XLSX",
            "xlsx|制作一个客户表格","pptx|Make a presentation","pptx|Crea una presentación",
            "xlsx|Prépare un tableur","md|Markdownで作成して","md|Crea un Markdown",
            "md|Write a Markdown plan","md|Crée un document Markdown",
            "|如何制作PPT","|比较excel和ppt","|生成 PPT 和 Excel","docx|把 Markdown 导出为 DOCX",
            "|Write a 200 word essay","|Write a sentence with the word cat","pdf|做个PDF计划书"})
        {
            var p=row.Split('|');
            Check((Detect(p[1])??"")==p[0],row);
        }
        Console.WriteLine("PASS intent");
        foreach(var sample in new[] {"xlsx|折线图|line","xlsx|pie chart|pie","xlsx|グラフなし|none",
            "xlsx|gráfico de líneas|line","xlsx|graphique en secteurs|pie","pptx|极简|minimal",
            "pptx|business|business","pptx|ダーク|tech","pptx|minimalista|minimal","pptx|sombre|tech"})
        {
            string[] input=sample.Split('|');
            Check((string)Docs.GetMethod("Style",(BindingFlags)40).Invoke(null,new object[]{input[0],input[1]})==input[2],sample);
        }
        string table="# 业绩\n|客户|线索|成交率|\n|---|---:|---:|\n|001|55|21.82%|\n|=1+2|0|0%|\n\n## Notes\n|A|B|\n|---|---|\n|x|y|";
        string book=Write("clients.xlsx","xlsx",table);
        string sheet=Part(book,"xl/worksheets/sheet1.xml");
        Check(sheet.Contains("001") && sheet.Contains(">55<") && sheet.Contains("0.2182") && sheet.Contains("<f>1+2</f>"),"cell types");
        Check(Part(book,"xl/worksheets/sheet2.xml").Contains(">y<"),"sheets");
        string orders="# Sales\n|Region|Units|Price|Revenue|\n|---|---|---|---|\n|North|20|35|=B2*C2|\n|West|40|27|=B3*C3|\n|East|31|42|=B4*C4|\n|Total|=SUM(B2:B4)|=AVERAGE(C2:C4)|=SUM(D2:D4)|";
        foreach(string kind in new[]{"bar","line","pie","none"})
        {
            string path=Styled("sales-"+kind+".xlsx","xlsx",orders,"Revenue "+(kind=="none"?"no chart":kind+" chart"),kind);
            var xml=Part(path,"xl/worksheets/sheet1.xml");
            Check(xml.Contains("<f>SUM(D2:D4)</f><v>3082</v>") && xml.Contains("<v>91</v>"),"formula cache");
            if(kind=="none") Check(!xml.Contains("drawing"),"no chart");
            else
            {
                var chart=Part(path,"xl/charts/chart1.xml");
                Check(chart.Contains(kind+"Chart") && chart.Contains("$D$2:$D$4") && chart.Contains("1302"),kind);
            }
        }
        var limits=Part(Write("limits.xlsx","xlsx","|A|B|C|D|\n|---|---|---|---|\n|10|=ROUND(A2/3,2)|=MIN(A2:B2)|=MAX(A2:B2)|\n|=A3|=D3|=1/0|=B3|\n|=WEBSERVICE(\"http://invalid\")|=COUNT(A2:D2)|=($A$2+1)*2*3|=SUM(A1:A5)|"),"xl/worksheets/sheet1.xml");
        string notes=Styled("notes.xlsx","xlsx",orders+"\n|Notes||||","Revenue 折线图","line");
        Check(Part(notes,"xl/charts/chart1.xml").Contains("$D$2:$D$4"),"notes below totals");
        Check(limits.Contains("<v>3.33</v>") && limits.Contains("<v>66</v>") && limits.Contains("<v>4</v>") &&
            !limits.Contains("<f>WEBSERVICE") && !limits.Contains("<f>A3") && !limits.Contains("<f>1/0") && !limits.Contains("<f>B3"),"restricted formulas");
        string demo="## 客户周报自动化\n- 从数据收集到人工审核\n- 按客户跟踪每周表现\n## 销售数据分析\n- 比较当周与上周的线索数量\n- 核对广告投入及成交记录\n## 人工审批\n- 核对草稿并记录修改原因\n- 批准最新版本后导出 Word";
        foreach(var theme in new[]{"business","tech","minimal"})
        {
            string path=Styled("report-"+theme+".pptx","pptx",demo,theme,theme);
            Check(Part(path,"ppt/slides/slide2.xml").Contains("Illustration"),"editable art");
        }
        Console.WriteLine("PASS formulas, cached values, restricted inputs, charts, presentation styles");
        string story="## Weekly results\n- **55** leads\n- 12 sales\n\n## 下周计划\n- 跟进客户\n- 核对数据";
        var deck=Write("weekly.pptx","pptx",story);
        Check(Part(deck,"ppt/slides/slide2.xml").Contains("跟进客户") && !Part(deck,"ppt/slides/slide1.xml").Contains("**"),"slides");
        var more=Write("overflow.pptx","pptx","## 主题\n- 一\n- 二\n- 三\n- 四\n- 五\n- 六");
        Check(Part(more,"ppt/slides/slide2.xml").Contains("六"),"continuation");
        string md=story+"\n\n"+table+"\n\n"+new string((char)96,3)+"\n**literal**\n"+new string((char)96,3);
        Check(File.ReadAllText(Write("weekly.md","md",md))==md,"source");
        string word=Part(Write("weekly.docx","docx",md),"word/document.xml");
        Check(word.Contains("w:tbl") && word.Contains("w:b") && word.Contains("**literal**") && !word.Contains("**55**"),"markdown");
        var label=new System.Windows.Controls.TextBlock();
        App.GetType("Your_Maid.ChatMarkdown").GetMethod("Display",(BindingFlags)40).Invoke(null,new object[]{label,md});
        Check((string)label.Tag==md && label.Inlines.Count>6 && !label.Text.Contains("**55**"),"WPF Markdown");
        Console.WriteLine("PASS XLSX, PPTX, Markdown, WPF, Word table");
        string text="项目计划\nOffice 日本語 français español\n第一周完成测试。";
        var txt=Write("note.txt","txt",text);
        Check(File.ReadAllText(txt)==text,"txt");
        using(var z=ZipFile.OpenRead(Write("note.docx","docx",text)))
        using(var r=new StreamReader(z.GetEntry("word/document.xml").Open()))
            Check(r.ReadToEnd().Contains("第一周完成测试。"),"docx");
        var longText=text+"\n"+new string(Enumerable.Range(0x4e00,410).Select(i=>(char)i).ToArray())+
            "\n"+string.Concat(Enumerable.Repeat("Office Automation weekly status report.\n",70))+"最后一行";
        using(var pdf=PdfDocument.Open(Write("note.pdf","pdf",longText)))
        {
            Check(pdf.NumberOfPages>=2,"pages");
            string all=string.Concat(pdf.GetPages().Select(p=>p.Text));
            Check(all.Contains("项目计划") && all.Contains("最后一行") && all.Contains("日本語") && all.Contains("français"),"Unicode PDF");
        }
        using(var pdf=PdfDocument.Open(Write("emoji.pdf","pdf",text+" 🙂")))
            Check(pdf.NumberOfPages==1,"fallback");
        try { Write("note.txt","pdf",text); throw new Exception("extension"); }
        catch(TargetInvocationException ex){ Check(ex.InnerException is ArgumentException,"extension rejection"); }
        try { Write("note.txt","txt","other",new CancellationToken(true)); throw new Exception("cancel"); }
        catch(TargetInvocationException ex){ Check(ex.InnerException is OperationCanceledException,"cancelled"); }
        Check(File.ReadAllText(txt)==text,"unchanged");
        Console.WriteLine("PASS UTF8, DOCX, searchable multipage PDF, fallback, cancel, extension");
        if(args.Contains("--model"))
        {
            new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            TestModel();
            Dispatcher.Run();
        }
    }
    static async void TestModel()
    {
        try
        {
            App.GetType("Your_Maid.L10n").GetMethod("Refresh",(BindingFlags)40).Invoke(null,null);
            var et=App.GetType("Your_Maid.InferenceEngine");
            using(var engine=(IDisposable)Activator.CreateInstance(et,true))
            {
                var run=et.GetMethod("RunAsync");
                await (Task)run.Invoke(engine,new object[]{null,null,CancellationToken.None});
                foreach(string prompt in new[]{"生成一份 XLSX 表格，列为商品、数量、单价、金额，纸张买了3份单价10，笔买了4支单价8，金额用公式计算，最后一行合计金额，附金额折线图。",
                    "制作3页深色科技PPT，主题是客户周报自动化，介绍数据收集、生成草稿、人工审批。每页两条简短要点。",
                    "生成一份 Markdown 周会通知，周五下午三点在会议室开会，限80字。"})
                {
                string ext=Detect(prompt);
                var guide=(string)Docs.GetMethod("Guidance",(BindingFlags)40).Invoke(null,new object[]{ext,prompt});
                var messages=new System.Collections.Generic.List<object>{new {role="system",content=guide},new {role="user",content=prompt}};
                var data=new JavaScriptSerializer().Serialize(new {messages,stream=true,max_tokens=400});
                string answer="";
                await (Task)run.Invoke(engine,new object[]{data,(Action<string>)(s=>answer+=s),CancellationToken.None});
                if(ext=="pptx")
                    await (Task)Docs.GetMethod("CompleteSlides",(BindingFlags)40).Invoke(null,new object[]{engine,messages,prompt,answer,(Action<string>)(s=>answer+=s),CancellationToken.None});
                Console.WriteLine(answer);
                if(ext=="xlsx" || ext=="pptx") Styled("model."+ext,ext,answer,prompt,ext=="xlsx"?"line":"tech");
                else Write("model."+ext,ext,answer);
                if(ext=="md") { Write("model.docx","docx",answer); Write("model.pdf","pdf",answer); }
                }
            }
        }
        catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
        finally { Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal); }
    }
}
