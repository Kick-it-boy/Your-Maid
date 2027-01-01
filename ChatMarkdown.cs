using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Your_Maid
{
    // Keep Markdown as the source for history and exports. No HTML, remote images or links are executed.
    internal sealed class ChatMarkdown
    {
        internal sealed class Span
        {
            internal string Text;
            internal bool Bold, Italic, Code;
        }

        internal sealed class Block
        {
            internal int Level;
            internal bool Code, Quote, Rule, List;
            internal string[][] Table;
            internal List<Span> Runs;
            internal string Text => string.Concat(Runs.Select(r=>r.Text));
        }

        private static readonly Regex Heading = new Regex(@"^(#{1,6})\s+(.+)$");
        private static readonly Regex Bullet = new Regex(@"^[-+*]\s+");
        private static readonly Regex Divider = new Regex(@"^:?-{3,}:?$");
        private static readonly Regex Inline = new Regex(
            @"\x60([^\x60]+)\x60|\*\*([^*]+)\*\*|__([^_]+)__|(?<!\*)\*([^*]+)\*(?!\*)|(?<!\w)_([^_]+)_(?!\w)");
        internal static List<Span> ParseRuns(string input)
        {
            int offset=0;
            var result=new List<Span>();
            foreach (Match m in Inline.Matches(input))
            {
                if (m.Index>offset) result.Add(new Span { Text=input.Substring(offset,m.Index-offset) });
                var g=m.Groups;
                result.Add(new Span {
                    Text=m.Groups.Cast<Group>().Skip(1).First(x=>x.Success).Value,
                    Code=g[1].Success, Bold=g[2].Success || g[3].Success, Italic=g[4].Success || g[5].Success
                });
                offset=m.Index+m.Length;
            }
            if (offset<input.Length || result.Count==0) result.Add(new Span {Text=input.Substring(offset)});
            return result;
        }

        private static string[] Cells(string line, char sep)
        {
            string s=line.Trim(' ');
            if (sep=='|' && s.StartsWith("|")) s=s.Substring(1);
            if (sep=='|' && s.EndsWith("|") && !s.EndsWith("\\|")) s=s.Substring(0,s.Length-1);
            return (sep=='|' ? Regex.Split(s,@"(?<!\\)\|") : s.Split(sep))
                .Select(x=>x.Trim().Replace("\\|","|")).ToArray();
        }

        internal readonly List<Block> Blocks=new List<Block>();
        internal ChatMarkdown(string source, bool spreadsheet=false)
        {
            var lines=source.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            bool code=false;
            for(int i=0;i<lines.Length;i++)
            {
                string s=lines[i], trim=s.Trim();
                if (trim.StartsWith("\x60\x60\x60",StringComparison.Ordinal))
                {
                    code=!code;
                    continue;
                }
                if (!code || spreadsheet)
                {
                    char sep=spreadsheet && s.Contains("\t") ? '\t' : '|';
                    if (i+1<lines.Length && s.Contains(sep) && lines[i+1].Contains(sep))
                    {
                        var header=Cells(s,sep);
                        var next=Cells(lines[i+1],sep);
                        bool divider=sep=='|' && next.All(x=>Divider.IsMatch(x));
                        if ((header.Length>=2 || trim.StartsWith("|") && divider) && (divider || spreadsheet))
                        {
                            var table=new List<string[]> { header };
                            if (divider) i++;
                            while (i+1<lines.Length && lines[i+1].Contains(sep))
                                table.Add(Cells(lines[++i],sep));
                            Blocks.Add(new Block {Table=table.ToArray()});
                            continue;
                        }
                    }
                }
                var b=new Block {Code=code};
                if (!code)
                {
                    var h=Heading.Match(trim);
                    if (h.Success) { b.Level=h.Groups[1].Length; s=h.Groups[2].Value; }
                    else if (trim=="---" || trim=="***") { b.Rule=true; s=""; }
                    else if (trim.StartsWith("> ")) { b.Quote=true; s=trim.Substring(2); }
                    else if (Bullet.IsMatch(trim)) { b.List=true; s="• "+Bullet.Replace(trim,"",1); }
                }
                b.Runs=code ? new List<Span>{new Span{Text=s,Code=true}} : ParseRuns(s);
                Blocks.Add(b);
            }
        }

        internal static string Plain(string s) => string.Concat(ParseRuns(s).Select(x=>x.Text));
        internal IEnumerable<Block> Lines()
        {
            foreach (var b in Blocks)
                if (b.Table==null) yield return b;
                else for (int i=0;i<b.Table.Length;i++)
                {
                    var spans=new List<Span>();
                    foreach(var cell in b.Table[i])
                    {
                        if(spans.Count>0) spans.Add(new Span { Text="    |    " });
                        if(cell.StartsWith("=",StringComparison.Ordinal)) spans.Add(new Span { Text=cell });
                        else spans.AddRange(ParseRuns(cell));
                    }
                    if (i==0) foreach (var span in spans) span.Bold=true;
                    yield return new Block {Runs=spans};
                }
        }

        internal static void Display(TextBlock target,string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length>64000) return;
            var md=new ChatMarkdown(raw);
            if (md.Blocks.Count>1500) return;
            if (!md.Blocks.Any(b=>b.Table!=null || b.Level>0 || b.List || b.Quote || b.Rule || b.Code ||
                b.Runs.Any(r=>r.Bold || r.Italic || r.Code))) return;
            target.Tag=raw;
            target.Inlines.Clear();
            bool first=true;
            foreach (var b in md.Lines())
            {
                if (!first) target.Inlines.Add(new LineBreak());
                first=false;
                if (b.Rule) target.Inlines.Add(new Run("────────────"));
                if (b.Quote) target.Inlines.Add(new Run("│ "));
                foreach (var span in b.Runs)
                {
                    var run=new Run(span.Text);
                    if (b.Level>0 || span.Bold) run.FontWeight=FontWeights.Bold;
                    if (b.Level>0) run.FontSize=target.FontSize*(b.Level==1 ? 1.35 : 1.15);
                    if (b.Quote || span.Italic) run.FontStyle=FontStyles.Italic;
                    if (span.Code) { run.FontFamily=new FontFamily("Consolas"); run.Background=Brushes.WhiteSmoke; }
                    target.Inlines.Add(run);
                }
            }
        }
    }
}
