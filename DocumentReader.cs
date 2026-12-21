using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Xml;
using DocSharp.Binary.DocFileFormat;
using DocSharp.Binary.StructuredStorage.Reader;
using ExcelDataReader;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Your_Maid
{
    internal sealed class DocumentReader
    {
        private readonly StringBuilder text = new StringBuilder();
        private readonly CancellationToken cancel;
        private const int MaxChars = 1000000;
        private DocumentReader(CancellationToken token) { cancel = token; }

        private void CheckSize()
        {
            cancel.ThrowIfCancellationRequested();
            if (text.Length > MaxChars)
                throw new InvalidDataException("文字超过 100 万字符，请拆分文件。");
        }

        internal static string Read(string path, CancellationToken token)
        {
            var parser = new DocumentReader(token);
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (file.Length > 32L * 1024 * 1024) throw new InvalidDataException("文件超过 32 MB，请先拆分。");
                if (file.Length == 0) throw new InvalidDataException("文件为空。");
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".docx" || ext == ".xlsx" || ext == ".xlsm" || ext == ".xlsb")
                {
                    using (var zip = new ZipArchive(file, ZipArchiveMode.Read, true))
                    {
                        long remaining = 128L * 1024 * 1024;
                        foreach (var entry in zip.Entries)
                            if ((remaining -= entry.Length) < 0) throw new InvalidDataException("解压后内容过大，请拆分文件。");
                        if (ext == ".docx") parser.WordXml(zip);
                    }
                    file.Position = 0;
                }
                switch (ext)
                {
                    case ".docx": break;
                    case ".doc":
                        using (var storage = new StructuredStorageReader(file))
                        {
                            var doc = new WordDocument(storage, 0);
                            foreach (char c in doc.Text)
                            {
                                parser.CheckSize();
                                if (c == '\r' || c == '\v' || c == '\f') parser.text.AppendLine();
                                else if (c == '\a' || c == '\t') parser.text.Append('\t');
                                else if (!char.IsControl(c)) parser.text.Append(c);
                            }
                        }
                        break;
                    case ".xls": case ".xlsx": case ".xlsm": case ".xlsb":
                        parser.Excel(file);
                        break;
                    case ".pdf": parser.Pdf(file); break;
                    case ".txt": case ".csv": case ".tsv": case ".md":
                        parser.Plain(file);
                        break;
                    default: throw new InvalidDataException("请添加 Word、Excel、PDF 或文本文件。");
                }
            }
            parser.CheckSize();
            var result = parser.text.ToString().Trim();
            if (result.Length == 0) throw new InvalidDataException("没有可读取的文字。");
            return result;
        }

        private void WordXml(ZipArchive zip)
        {
            var part = zip.GetEntry("word/document.xml");
            if (part == null) throw new InvalidDataException("未找到 Word 正文。");
            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null, MaxCharactersInDocument = 32000000 };
            using (var data = part.Open())
            using (var xml = XmlReader.Create(data, options))
            {
                while (xml.Read())
                {
                    CheckSize();
                    if (xml.NodeType == XmlNodeType.Element)
                    {
                        if (xml.LocalName == "t") text.Append(xml.ReadString());
                        else if (xml.LocalName == "tab") text.Append('\t');
                        else if (xml.LocalName == "br") text.AppendLine();
                    }
                    else if (xml.NodeType == XmlNodeType.EndElement)
                    {
                        if (xml.LocalName == "tc") text.Append('\t');
                        if (xml.LocalName == "p" || xml.LocalName == "tr") text.AppendLine();
                    }
                }
            }
        }

        private void Excel(Stream file)
        {
            using (var book = ExcelReaderFactory.CreateReader(file))
            {
                do
                {
                    if (book.VisibleState != "visible" && !string.IsNullOrEmpty(book.VisibleState)) continue;
                    bool header = false;
                    while (book.Read())
                    {
                        CheckSize();
                        var row = new StringBuilder();
                        for (int col = 0; col < book.FieldCount; col++)
                        {
                            var value = book.GetValue(col);
                            if (col > 0) row.Append('\t');
                            if (value is DateTime date) row.Append(date.ToString("yyyy-MM-dd HH:mm:ss"));
                            else row.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                            if (row.Length > MaxChars) throw new InvalidDataException("单行过长，请拆分表格。");
                        }
                        var line = row.ToString().TrimEnd();
                        if (line.Length == 0) continue;
                        if (!header) text.AppendLine("【工作表 " + book.Name + "】");
                        header = true;
                        text.Append(book.Depth + 1).Append("行\t").AppendLine(line);
                    }
                } while (book.NextResult());
            }
        }

        private void Pdf(Stream file)
        {
            using (var pdf = PdfDocument.Open(file))
            {
                foreach (var page in pdf.GetPages())
                {
                    CheckSize();
                    var content = ContentOrderTextExtractor.GetText(page);
                    if (!string.IsNullOrWhiteSpace(content))
                        text.AppendLine("【第 " + page.Number + " 页】").AppendLine(content);
                }
                if (text.Length == 0) throw new InvalidDataException("PDF 无文字层，扫描件请先进行 OCR 识别。");
            }
        }

        private void Plain(Stream file)
        {
            if (file.Length > MaxChars * 4) throw new InvalidDataException("文本过长，请拆分文件。");
            string value;
            try
            {
                using (var reader = new StreamReader(file, new UTF8Encoding(false, true), true, 4096, true))
                    value = reader.ReadToEnd();
            }
            catch (DecoderFallbackException)
            {
                file.Position = 0;
                using (var reader = new StreamReader(file, Encoding.GetEncoding("GB18030")))
                    value = reader.ReadToEnd();
            }
            if (value.Contains("\0")) throw new InvalidDataException("无法识别文本编码，请另存为 UTF-8。");
            using (var lines = new StringReader(value))
            {
                int number = 0;
                string line;
                while ((line = lines.ReadLine()) != null)
                {
                    CheckSize();
                    number++;
                    if (!string.IsNullOrWhiteSpace(line))
                        text.Append("第").Append(number).Append("行\t").AppendLine(line);
                }
            }
        }
    }
}
