using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using GlyphTypeface = System.Windows.Media.GlyphTypeface;
using FontEmbeddingRight = System.Windows.Media.FontEmbeddingRight;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace Your_Maid
{
    internal static class ChatPdf
    {
        private const int Width = 595, Height = 842, Margin = 54;
        private const int Body = Width - 2 * Margin;

        internal static byte[] Render(string text, CancellationToken token)
        {
            text = text.Replace("\r\n","\n").Replace('\r','\n').Replace("\t","    ").Trim();
            var blocks=new ChatMarkdown(text).Lines().ToList();
            text=string.Join("\n",blocks.Select(b=>b.Text));
            var characters = new HashSet<char>(text.Where(c => c != '\n'));
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            foreach (var file in new[] {"segoeui.ttf","Deng.ttf","NotoSansSC-VF.ttf","simhei.ttf"})
            {
                token.ThrowIfCancellationRequested();
                string path = Path.Combine(folder,file);
                if (!File.Exists(path)) continue;
                var face = new GlyphTypeface(new Uri(path));
                if (face.EmbeddingRights != FontEmbeddingRight.Installable &&
                    face.EmbeddingRights != FontEmbeddingRight.Editable &&
                    face.EmbeddingRights != FontEmbeddingRight.PreviewAndPrint) continue;
                if (characters.All(c => face.CharacterToGlyphMap.ContainsKey(c)))
                    return Typeset(blocks,face,File.ReadAllBytes(path),token);
            }
            // Windows can supply glyphs from a collection or several fallback fonts.
            return ImagePages(text,token);
        }

        private static byte[] Typeset(List<ChatMarkdown.Block> blocks,GlyphTypeface face,byte[] bytes,CancellationToken token)
        {
            using (var pdf = new PdfDocumentBuilder())
            {
                var page = pdf.AddPage(Width,Height);
                var font = pdf.AddTrueTypeFont(bytes);
                var subset = new HashSet<char>();
                double y = Height - Margin;
                bool first = true;
                foreach (var block in blocks)
                {
                    string paragraph=block.Text;
                    double size = block.Level==1 || first && paragraph.Length < 85 ? 18 : block.Level>0 ? 15 : 12;
                    first = false;
                    for (int start = 0; start < paragraph.Length;)
                    {
                        token.ThrowIfCancellationRequested();
                        double width = 0;
                        int end = start, space = -1;
                        for (; end < paragraph.Length; end++)
                        {
                            char c = paragraph[end];
                            width += size * face.AdvanceWidths[face.CharacterToGlyphMap[c]];
                            if (width > Body && end > start) break;
                            if (c == ' ') space = end;
                        }
                        if (end < paragraph.Length && space > start && paragraph[end] < 128) end = space + 1;
                        string line = paragraph.Substring(start,end-start);
                        start = end;
                        if (y - size < Margin)
                        {
                            page = pdf.AddPage(Width,Height);
                            y = Height - Margin;
                        }
                        // PdfPig simple TrueType fonts have a single-byte character map.
                        subset.UnionWith(line);
                        if (subset.Count > 245)
                        {
                            font = pdf.AddTrueTypeFont(bytes);
                            subset = new HashSet<char>(line);
                        }
                        page.AddText(line,size,new PdfPoint(Margin,y-size),font);
                        y -= size * 1.55;
                    }
                    y -= paragraph.Length == 0 ? 12 : 5;
                }
                return pdf.Build();
            }
        }

        private static byte[] ImagePages(string text,CancellationToken token)
        {
            using (var pdf = new PdfDocumentBuilder())
            using (var bitmap = new Bitmap(Width*2,Height*2,PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(bitmap))
            using (var font = new Font("Segoe UI Emoji",25,GraphicsUnit.Pixel))
            using (var layout = new StringFormat(StringFormatFlags.LineLimit))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                var box = new RectangleF(Margin*2,Margin*2,Body*2,(Height-2*Margin)*2);
                while (text.Length > 0)
                {
                    token.ThrowIfCancellationRequested();
                    g.MeasureString(text,font,box.Size,layout,out int count,out int lines);
                    if (count == 0) throw new InvalidDataException();
                    g.Clear(System.Drawing.Color.White);
                    g.DrawString(text.Substring(0,count),font,System.Drawing.Brushes.Black,box,layout);
                    using (var stream = new MemoryStream())
                    {
                        bitmap.Save(stream,ImageFormat.Png);
                        pdf.AddPage(Width,Height).AddPng(stream.ToArray(),new PdfRectangle(0,0,Width,Height));
                    }
                    text = text.Substring(count);
                }
                return pdf.Build();
            }
        }
    }
}
