using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    internal static class ChatDocuments
    {
        private static int RequestedSlides(string prompt)
        {
            var count=Regex.Match(prompt,@"(?<!\d)([1-9]\d?)\s*[- ]?\s*(?:页|枚|ページ|slides?|pages?|diapositivas?|diapositives?)",Options);
            return count.Success ? int.Parse(count.Groups[1].Value) : 0;
        }

        // A compact model may stop after just one section. Keep the original context and
        // request missing slides only, without adding synthetic turns to chat history.
        internal static async Task CompleteSlides(InferenceEngine engine,List<object> messages,string prompt,
            string draft,Action<string> append,CancellationToken token)
        {
            int target=RequestedSlides(prompt);
            if(target<2 || string.IsNullOrWhiteSpace(draft)) return;
            var json=new JavaScriptSerializer();
            for(int attempt=0;attempt<3;attempt++)
            {
                var pages=OfficePackage.SlideTitles(draft);
                if(pages.Length>=target) return;
                string titles=string.Join(" / ",pages.Take(12));
                var request=new List<object>(messages) {
                    new {role="assistant",content=titles},
                    new {role="user",content="以上是已完成的标题。根据原始任务和语言要求，只续写第"+(pages.Length+1)+"至第"+target+"页。每页用 ## 标题和两条简短要点。不要重复已有标题。"}
                };
                var body=json.Serialize(new {messages=request,stream=true,max_tokens=engine.Profile?.Compact==true?320:640});
                var more=new StringBuilder();
                try { await engine.RunAsync(body,s=>more.Append(s),token); }
                catch(ArgumentException) { return; } // Keep the existing draft if context is full.
                token.ThrowIfCancellationRequested();
                bool added=false;
                foreach(string section in Regex.Split(more.ToString(),@"(?m)(?=^#{1,2} )"))
                {
                    if(!section.StartsWith("#",StringComparison.Ordinal)) continue;
                    var candidate=OfficePackage.SlideTitles(section);
                    if(candidate.Length==0 || pages.Contains(candidate[0],StringComparer.OrdinalIgnoreCase)) continue;
                    var delta="\n\n"+section.Trim();
                    if(draft.Length+delta.Length>64000) return;
                    draft+=delta;
                    append(delta);
                    added=true;
                    pages=OfficePackage.SlideTitles(draft);
                    if(pages.Length>=target) return;
                }
                if(!added) return;
            }
        }

        internal static string Guidance(string ext,string prompt)
        {
            const string prefix="\n应用负责文件生成和保存。直接输出完整内容，不要开场白、操作说明、文件名或代码围栏。";
            switch(ext)
            {
                case "xlsx": return prefix+"你只需生成 Markdown 表格，使用 | 分列，第1行为列名，第二行为分隔线，数据从 Excel 第2行开始。首列为类别，数值不带单位。计算列和合计必须写真实 Excel 公式，例 =B2*C2 或 =SUM(D2:D4)，只用同表 A1 引用、四则运算、SUM、AVERAGE、MIN、MAX、COUNT、ROUND。程序会自动绘制图表。最后一行数据后立刻停止，不输出备注、解释、程序代码或绘图建议。";
                case "pptx":
                    int count=RequestedSlides(prompt);
                    string length=count>0 ? "必须正好输出"+count+"个二级标题，每个标题对应一页。逐页覆盖主题，不要遗漏最后一页。" : "";
                    return prefix+"只用 Markdown 写幻灯片。每页以 ## 加空格和简短标题开始，下一行起用 - 列出2到4条简短要点。每页不要超过100字。不添加其他标题或页码。"+length;
                case "txt": return prefix+"首行为标题，随后分段写纯文本，不用 Markdown。";
                default: return prefix+"使用 Markdown 排版，以 # 标题开头，使用 ## 小标题和简短段落，按需要使用列表、加粗和表格。";
            }
        }
        private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex Format = new Regex(
            @"(?<![a-z0-9])(?:pdf|docx|txt|xlsx|excel|pptx?|powerpoint|markdown|md|Word(?=\s*(?:document\b|file\b|format\b|[^\x00-\x7f]|[.?!,]|$)))(?![a-z0-9])|幻灯片|演示文稿|电子表格|スライド|プレゼン資料|表計算シート|纯文本文件|文本文档|文本文件|テキストファイル|plain text file|archivo de texto|fichier texte", Options);
        private static readonly Regex Request = new Regex(
            @"生成|创建|制作|导出|写成|整理成|保存为|存为|做成|做一|做个|写一|写个|输出为|转成|转换为|作って|作成|出力|保存|書き出|まとめて|\b(create|make|generate|write|export|save|draft|prepare|crea|crear|genera|generar|escribe|exporta|guarda|prepara|haz|crée|créer|créez|génère|générer|générez|rédige|exporte|enregistre|prépare|préparez)\b", Options);
        private static readonly Regex Slides = new Regex(@"幻灯片|演示文稿|スライド|プレゼン資料|\b(slides?|slide deck|presentation|presentación|diapositivas|présentation|diaporama)\b", Options);
        private static readonly Regex Spreadsheet = new Regex(@"表格|表計算シート|\b(spreadsheet|workbook|hoja de cálculo|tableur|classeur)\b", Options);
        private static readonly Regex Advice = new Regex(
            @"如何|怎么|怎样|为什么|(?:不要|不用|无需)(?!图表|图)|别生成|不想|方法|やり方|しないで|\b(how (do|can|to|would)|explain|don['’]t|do not|cómo|comment|sin crear|no (generes|crees)|ne pas)\b", Options);

        internal static string Detect(string input)
        {
            // Do not treat pasted content, attachment text or model output as a save instruction.
            var line = input.Split(new[] { '\r','\n','：',':' }, 2)[0];
            if (line.Length > 400 || Advice.IsMatch(line) || !Request.IsMatch(line)) return null;
            string found = null;
            foreach (Match match in Format.Matches(line))
            {
                string name = match.Value.ToLowerInvariant();
                string ext;
                switch(name)
                {
                    case "excel": case "xlsx": case "电子表格": case "表計算シート": ext="xlsx"; break;
                    case "ppt": case "pptx": case "powerpoint": case "幻灯片": case "演示文稿":
                    case "スライド": case "プレゼン資料": ext="pptx"; break;
                    case "markdown": case "md": ext="md"; break;
                    case "pdf": ext="pdf"; break;
                    case "word": case "docx": ext="docx"; break;
                    default: ext="txt"; break;
                }
                if (found=="md") found=null;
                if (ext=="md" && found!=null) continue;
                if (found != null && found != ext) return null;
                found = ext;
            }
            if (found!=null) return found;
            bool slides=Slides.IsMatch(line), sheet=Spreadsheet.IsMatch(line);
            return slides==sheet ? null : slides ? "pptx" : "xlsx";
        }

        internal static void Write(string path, string ext, string text, CancellationToken token)
        {
            WriteStyled(path,ext,text,token,Style(ext,""),"");
        }

        internal static string Style(string ext,string prompt)
        {
            if(ext=="xlsx")
            {
                if(Regex.IsMatch(prompt,@"无图|不要图|无需图|不用图|不带图|no chart|without.*chart|グラフなし|sin gráfico|sans graphique",Options)) return "none";
                if(Regex.IsMatch(prompt,@"折线|趋势图|line (chart|graph)|折れ線|líneas|courbe|linéaire",Options)) return "line";
                if(Regex.IsMatch(prompt,@"饼图|饼状|pie (chart|graph)|円グラフ|circular|secteurs|camembert",Options)) return "pie";
                return "bar";
            }
            if(Regex.IsMatch(prompt,@"极简|minimal|ミニマル|シンプル|épuré",Options)) return "minimal";
            if(Regex.IsMatch(prompt,@"科技|深色|夜间|dark|tech|テック|ダーク|tecnol|oscur[oa]|sombre",Options)) return "tech";
            return "business";
        }

        internal static void WriteStyled(string path,string ext,string text,CancellationToken token,string style,string prompt)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(text) || text.Length > 64000 ||
                !string.Equals(Path.GetExtension(path), "." + ext, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException();
            byte[] data;
            switch (ext)
            {
                case "xlsx": case "pptx": case "docx": data = OfficePackage.Render(ext,text,token,style,prompt); break;
                case "pdf": data = ChatPdf.Render(text, token); break;
                case "md": case "txt": data = new UTF8Encoding(false,true).GetBytes(text); break;
                default: throw new ArgumentException();
            }
            token.ThrowIfCancellationRequested();
            var temp = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(temp, data);
                token.ThrowIfCancellationRequested();
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public partial class ChatWindow
    {
        private async Task SaveDocument(string ext, string text, TextBlock reply, CancellationToken token,string prompt="")
        {
            if (!IsLoaded || token.IsCancellationRequested) return;
            var dialog = new SaveFileDialog {
                FileName = "Your-Maid-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                DefaultExt = "." + ext, Filter = ext.ToUpperInvariant() + " (*." + ext + ")|*." + ext,
                OverwritePrompt = true
            };
            try
            {
                string[] styles=ext=="xlsx" ? new[]{"bar","line","pie","none"} :
                    ext=="pptx" ? new[]{"business","tech","minimal"} : null;
                if(styles!=null)
                {
                    dialog.Filter=string.Join("|",Array.ConvertAll(styles,s=>L10n.Get("Doc_"+s)+" (*."+ext+")|*."+ext));
                    dialog.FilterIndex=1+Array.IndexOf(styles,ChatDocuments.Style(ext,prompt));
                    if(ext=="pptx" && text.Length<=64000)
                        dialog.Title=string.Format(L10n.Get("DocSlideCount"),OfficePackage.SlideTitles(text).Length);
                }
                if (dialog.ShowDialog(this) != true) return;
                string path = dialog.FileName;
                string style=styles==null ? "" : styles[dialog.FilterIndex-1];
                await Task.Run(() => ChatDocuments.WriteStyled(path,ext,text,token,style,prompt),token);
                if (IsLoaded) reply.ToolTip = L10n.Get("DocSaved") + " " + Path.GetFileName(path);
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (IsLoaded) MessageBox.Show(this,L10n.Get("DocFailed"),"Your-Maid",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }

        private void EnableDocumentMenu(TextBlock label)
        {
            label.ContextMenuOpening += (s,e) => {
                if (Busy || label == welcome || string.IsNullOrWhiteSpace(label.Text)) { e.Handled = true; return; }
                label.ContextMenu.Items.Clear();
                foreach (string ext in new[] { "pdf","docx","xlsx","pptx","md","txt" })
                {
                    string type=ext=="xlsx" ? "Excel (.xlsx)" : ext=="pptx" ? "PowerPoint (.pptx)" :
                        ext=="md" ? "Markdown (.md)" : ext.ToUpperInvariant();
                    var item = new MenuItem { Header = L10n.Get("DocSaveAs") + " " + type + "…" };
                    if (ext=="xlsx") item.ToolTip=L10n.Get("DocExcelTip");
                    if (ext=="pptx") item.ToolTip=L10n.Get("DocSlidesTip");
                    if (ext=="md") item.ToolTip=L10n.Get("DocMarkdownTip");
                    item.Click += async (sender,args) => await SaveDocument(ext,label.Tag as string ?? label.Text,label,CancellationToken.None);
                    label.ContextMenu.Items.Add(item);
                }
            };
            label.ContextMenu = new ContextMenu();
        }
    }
}
