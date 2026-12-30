using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

internal static class WordPackage
{
    private static void Part(ZipArchive archive,string path,string text)
    {
        using (var writer=new StreamWriter(archive.CreateEntry(path).Open(),new UTF8Encoding(false)))
            writer.Write(text);
    }

    internal static byte[] Render(string text, params int[] headings)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length>64000) throw new FormatException();
        const string ns="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        using (var memory=new MemoryStream())
        {
            using (var zip=new ZipArchive(memory,ZipArchiveMode.Create,true))
            {
                Part(zip,"[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
                Part(zip,"_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
                using (var stream=zip.CreateEntry("word/document.xml").Open())
                using (var x=XmlWriter.Create(stream,new XmlWriterSettings { Encoding=new UTF8Encoding(false) }))
                {
                    x.WriteStartElement("w","document",ns);
                    x.WriteStartElement("w","body",ns);
                    int index=0;
                    foreach (string line in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n'))
                    {
                        bool weekly=headings.Length!=0;
                        bool heading=weekly ? Array.IndexOf(headings,index)>=0 :
                            line.StartsWith("#") || (index==0 && line.Length<85);
                        x.WriteStartElement("w","p",ns);
                        if (weekly)
                        {
                            x.WriteStartElement("w","pPr",ns);
                            if (heading) x.WriteElementString("w","keepNext",ns,"");
                            x.WriteStartElement("w","spacing",ns);
                            x.WriteAttributeString("w","before",ns,heading && index>0 ? "240" : "0");
                            x.WriteAttributeString("w","after",ns,heading ? "140" : "70");
                            x.WriteEndElement(); x.WriteEndElement();
                        }
                        x.WriteStartElement("w","r",ns);
                        x.WriteStartElement("w","rPr",ns);
                        if (heading) x.WriteElementString("w","b",ns,"");
                        if (weekly)
                        {
                            x.WriteStartElement("w","color",ns);
                            x.WriteAttributeString("w","val",ns,heading ? "812348" : "233445");
                            x.WriteEndElement();
                        }
                        x.WriteStartElement("w","sz",ns);
                        x.WriteAttributeString("w","val",ns,heading ? (index==0 ? "32" : "26") : "22");
                        x.WriteEndElement(); x.WriteEndElement();
                        x.WriteStartElement("w","t",ns);
                        x.WriteAttributeString("xml","space",null,"preserve");
                        x.WriteString(line);
                        x.WriteEndElement(); x.WriteEndElement(); x.WriteEndElement();
                        index++;
                    }
                    x.WriteEndElement(); x.WriteEndElement();
                }
            }
            return memory.ToArray();
        }
    }
}
