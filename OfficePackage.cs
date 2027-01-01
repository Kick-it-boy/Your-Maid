using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Linq;

namespace Your_Maid
{
    internal sealed partial class OfficePackage
    {
        private readonly Package zip;
        private readonly string style, prompt;
        private const string Rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
        private static readonly XNamespace R=Rel.TrimEnd('/');
        private static readonly XNamespace W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly XNamespace X="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        private OfficePackage(Package zip,string style,string prompt) { this.zip=zip; this.style=style; this.prompt=prompt; }
        private static XAttribute A(XName key, object value) => new XAttribute(key,value);
        private static XElement E(XName name, params object[] children) => new XElement(name,children);
        private PackagePart Part(string path,string type,XElement xml)
        {
            var part=zip.CreatePart(new Uri("/"+path,UriKind.Relative),
                "application/vnd.openxmlformats-officedocument."+type+"+xml",CompressionOption.Normal);
            using (var stream=part.GetStream(FileMode.Create,FileAccess.Write))
                xml.Save(stream,SaveOptions.DisableFormatting);
            return part;
        }
        private static void Link(PackagePart source,PackagePart target,string kind,int id)
        {
            source.CreateRelationship(PackUriHelper.GetRelativeUri(source.Uri,target.Uri),TargetMode.Internal,Rel+kind,"rId"+id);
        }
        internal static byte[] Render(string ext,string text,CancellationToken token,string style,string prompt)
        {
            var md=new ChatMarkdown(text,ext=="xlsx");
            using(var data=new MemoryStream())
            {
                using(var zip=Package.Open(data,FileMode.Create,FileAccess.ReadWrite))
                {
                    var writer=new OfficePackage(zip,style,prompt);
                    var main=ext=="xlsx" ? writer.Excel(md,token) : ext=="pptx" ? writer.Slides(md,token) : writer.Word(md,token);
                    zip.CreateRelationship(main.Uri,TargetMode.Internal,Rel+"officeDocument","rId1");
                }
                return data.ToArray();
            }
        }

        private static XElement Paragraph(ChatMarkdown.Block b,bool header=false)
        {
            var p=E(W+"p");
            if (b.Level>0)
                p.Add(E(W+"pPr",E(W+"keepNext"),E(W+"outlineLvl",A(W+"val",b.Level-1))));
            foreach (var span in b.Runs)
            {
                var props=E(W+"rPr");
                if (span.Code) props.Add(E(W+"rFonts",A(W+"ascii","Consolas"),A(W+"hAnsi","Consolas")));
                if (span.Bold || b.Level>0 || header) props.Add(E(W+"b"));
                if (span.Italic || b.Quote) props.Add(E(W+"i"));
                if (b.Level>0 || header) props.Add(E(W+"color",A(W+"val","135E5B")));
                props.Add(E(W+"sz",A(W+"val",b.Level==1 ? 36 : b.Level>0 ? 28 : 22)));
                p.Add(E(W+"r",props,E(W+"t",A(XNamespace.Xml+"space","preserve"),span.Text)));
            }
            return p;
        }
        private PackagePart Word(ChatMarkdown md,CancellationToken token)
        {
            var body=E(W+"body");
            foreach(var b in md.Blocks)
            {
                token.ThrowIfCancellationRequested();
                if (b.Table==null)
                {
                    if (!body.HasElements && b.Level==0 && b.Text.Length<85 && !b.Code && !b.List) b.Level=1;
                    body.Add(Paragraph(b));
                    continue;
                }
                int n=b.Table.Max(row=>row.Length);
                if(n>63) throw new InvalidDataException();
                var table=E(W+"tbl",E(W+"tblPr",E(W+"tblW",A(W+"w",5000),A(W+"type","pct"))),
                    E(W+"tblGrid",Enumerable.Range(0,n).Select(j=>E(W+"gridCol",A(W+"w",9000/n)))));
                for(int i=0;i<b.Table.Length;i++)
                {
                    var row=E(W+"tr");
                    if (i==0) row.Add(E(W+"trPr",E(W+"tblHeader")));
                    for(int j=0;j<n;j++)
                    {
                        string value=b.Table[i].ElementAtOrDefault(j)??"";
                        row.Add(E(W+"tc",E(W+"tcPr",E(W+"shd",A(W+"val","clear"),A(W+"fill",i==0?"CDEDE7":i%2==0?"EDF6F5":"FFFFFF"))),
                            Paragraph(new ChatMarkdown.Block {Runs=ChatMarkdown.ParseRuns(value)},i==0)));
                    }
                    table.Add(row);
                }
                body.Add(table);
            }
            return Part("word/document.xml","wordprocessingml.document.main",
                E(W+"document",A(XNamespace.Xmlns+"w",W),body));
        }

        private static string Column(int n)
        {
            string result="";
            while(n>0) { n--; result=(char)('A'+n%26)+result; n/=26; }
            return result;
        }
        private static XElement Cell(string value,int i,int j)
        {
            var cell=E(X+"c",A("r",Column(j+1)+(i+1)));
            bool percent=value.EndsWith("%",StringComparison.Ordinal);
            string number=percent ? value.Substring(0,value.Length-1) : value;
            // Formula validation runs after the entire worksheet is available.
            if (i>0 && Regex.IsMatch(number,@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?$") &&
                number.Count(char.IsDigit)<=15 && decimal.TryParse(number,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,Inv,out var d))
                cell.Add(A("s",percent?3:2),E(X+"v",(percent?d/100:d).ToString(Inv)));
            else
            {
                if (value.Length>32767) throw new InvalidDataException();
                cell.Add(A("s",i==0?1:0),A("t","inlineStr"),E(X+"is",E(X+"t",A(XNamespace.Xml+"space","preserve"),value)));
            }
            return cell;
        }
        private static XElement ExcelStyles()
        {
            var fonts=E(X+"fonts",A("count",2));
            for(int i=0;i<2;i++) fonts.Add(E(X+"font",i==1?E(X+"b"):null,E(X+"sz",A("val",11)),
                E(X+"color",A("rgb",i==1?"FFFFFFFF":"FF17344A")),E(X+"name",A("val","Calibri"))));
            var fills=E(X+"fills",A("count",3),E(X+"fill",E(X+"patternFill",A("patternType","none"))),
                E(X+"fill",E(X+"patternFill",A("patternType","gray125"))),
                E(X+"fill",E(X+"patternFill",A("patternType","solid"),E(X+"fgColor",A("rgb","FF155C5A")))));
            var formats=E(X+"cellXfs",A("count",4));
            for(int i=0;i<4;i++) formats.Add(E(X+"xf",A("numFmtId",i==3?10:0),A("fontId",i==1?1:0),
                A("fillId",i==1?2:0),A("borderId",0),A("xfId",0),A("applyAlignment",1),A("applyNumberFormat",1),
                E(X+"alignment",A("horizontal",i==1?"center":i==0?"left":"right"),A("vertical","center"),A("wrapText",1))));
            return E(X+"styleSheet",fonts,fills,E(X+"borders",A("count",1),E(X+"border")),
                E(X+"cellStyleXfs",A("count",1),E(X+"xf",A("numFmtId",0),A("fontId",0),A("fillId",0),A("borderId",0))),
                formats,E(X+"cellStyles",A("count",1),E(X+"cellStyle",A("name","Normal"),A("xfId",0),A("builtinId",0))));
        }
        private PackagePart Excel(ChatMarkdown md,CancellationToken token)
        {
            var sheets=E(X+"sheets");
            var parts=new List<PackagePart>();
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string title=null;
            if (!md.Blocks.Any(b=>b.Table!=null))
            {
                var single=md.Blocks.Where(b=>!string.IsNullOrWhiteSpace(b.Text)).Select(b=>new[]{b.Text}).ToArray();
                md.Blocks.Add(new ChatMarkdown.Block {Table=single});
            }
            foreach(var block in md.Blocks)
            {
                if(block.Table==null) { if(block.Level>0) title=block.Text; continue; }
                token.ThrowIfCancellationRequested();
                int id=parts.Count+1;
                var rows=block.Table;
                if(rows.Length==0 || id>64) throw new InvalidDataException();
                string name=Regex.Replace(title??"",@"[\\/:?*\[\]]"," ").Trim(' ','\'');
                if (name.Length>31) name=name.Substring(0,char.IsHighSurrogate(name[30])?30:31).TrimEnd('\'');
                if (name.Length==0 || name.EndsWith(" ",StringComparison.Ordinal) || name.Equals("History",StringComparison.OrdinalIgnoreCase) || !names.Add(name))
                {
                    int suffix=id;
                    do { name="Sheet"+suffix++; } while(!names.Add(name));
                }
                title=null;
                sheets.Add(E(X+"sheet",A("name",name),A("sheetId",id),A(R+"id","rId"+id)));
                int n=rows.Max(row=>row.Length);
                if(n>16384) throw new InvalidDataException();
                var widths=new int[n];
                var data=E(X+"sheetData");
                for(int i=0;i<rows.Length;i++)
                {
                    token.ThrowIfCancellationRequested();
                    var row=E(X+"row",A("r",i+1));
                    for(int j=0;j<rows[i].Length;j++)
                    {
                        string raw=rows[i][j];
                        string value=raw.StartsWith("=",StringComparison.Ordinal) ? raw : ChatMarkdown.Plain(raw);
                        widths[j]=Math.Max(widths[j],value.Sum(c=>c>255?2:1)+5);
                        row.Add(Cell(value,i,j));
                    }
                    data.Add(row);
                }
                var cols=E(X+"cols",widths.Select((w,j)=>E(X+"col",A("min",j+1),A("max",j+1),A("width",Math.Min(60,Math.Max(14,w))),A("customWidth",1))));
                var view=E(X+"sheetViews",E(X+"sheetView",A("workbookViewId",0),E(X+"pane",A("ySplit",1),A("topLeftCell","A2"),A("activePane","bottomLeft"),A("state","frozen"))));
                new Calculation(data).Evaluate(token);
                var chart=Chart(data,name,style,prompt);
                var part=Part("xl/worksheets/sheet"+id+".xml","spreadsheetml.worksheet",E(X+"worksheet",view,cols,data,
                    rows.Length>1?E(X+"autoFilter",A("ref","A1:"+Column(n)+rows.Length)):null,
                    chart==null?null:E(X+"drawing",A(R+"id","rId1"))));
                if(chart!=null) AttachChart(part,chart,id,n,rows.Length);
                parts.Add(part);
            }
            var book=Part("xl/workbook.xml","spreadsheetml.sheet.main",E(X+"workbook",A(XNamespace.Xmlns+"r",R),sheets,
                E(X+"calcPr",A("calcId",191029),A("calcMode","auto"),A("fullCalcOnLoad",1))));
            for(int i=0;i<parts.Count;i++) Link(book,parts[i],"worksheet",i+1);
            Link(book,Part("xl/styles.xml","spreadsheetml.styles",ExcelStyles()),"styles",parts.Count+1);
            return book;
        }
    }
}
