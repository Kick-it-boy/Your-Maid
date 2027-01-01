using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Threading;
using System.Xml.Linq;

namespace Your_Maid
{
    internal sealed partial class OfficePackage
    {
        private static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main";
        private static readonly XNamespace D="http://schemas.openxmlformats.org/drawingml/2006/main";
        private static XElement Color(string rgb) => E(D+"srgbClr",A("val",rgb));
        private static XElement Solid(string rgb) => E(D+"solidFill",Color(rgb));
        private static XElement Theme()
        {
            var colors=E(D+"clrScheme",A("name","Ocean"));
            string[] keys={"dk1","lt1","dk2","lt2","accent1","accent2","accent3","accent4","accent5","accent6","hlink","folHlink"};
            string[] palette={"10283B","FFFFFF","174950","F0F7F5","00796B","2563AA","B24C29","692D84","245560","C38327","1260AC","64377F"};
            for(int i=0;i<keys.Length;i++) colors.Add(E(D+keys[i],Color(palette[i])));
            var fonts=E(D+"fontScheme",A("name","Office"));
            foreach(var key in new[]{"majorFont","minorFont"})
                fonts.Add(E(D+key,E(D+"latin",A("typeface","Calibri")),E(D+"ea",A("typeface","")),E(D+"cs",A("typeface",""))));
            var format=E(D+"fmtScheme",A("name","Office"),
                E(D+"fillStyleLst",palette.Take(3).Select(Solid)),
                E(D+"lnStyleLst",Enumerable.Range(1,3).Select(i=>E(D+"ln",A("w",12700*i),Solid("00796B")))),
                E(D+"effectStyleLst",Enumerable.Range(1,3).Select(i=>E(D+"effectStyle",E(D+"effectLst")))),
                E(D+"bgFillStyleLst",palette.Take(3).Select(Solid)));
            return E(D+"theme",A(XNamespace.Xmlns+"a",D),A("name","Your-Maid"),E(D+"themeElements",colors,fonts,format));
        }
        private static XElement Tree()
        {
            return E(P+"spTree",E(P+"nvGrpSpPr",E(P+"cNvPr",A("id",1),A("name","")),E(P+"cNvGrpSpPr"),E(P+"nvPr")),E(P+"grpSpPr"));
        }
        private static XElement Shape(int id,string name,int x,int y,int w,int h,string text,int size,string color,bool bold=false,string fill=null)
        {
            var shape=E(P+"sp",E(P+"nvSpPr",E(P+"cNvPr",A("id",id),A("name",name)),E(P+"cNvSpPr",A("txBox",1)),E(P+"nvPr")),
                E(P+"spPr",E(D+"xfrm",E(D+"off",A("x",x*12700),A("y",y*12700)),E(D+"ext",A("cx",w*12700),A("cy",h*12700))),
                    E(D+"prstGeom",A("prst","rect"),E(D+"avLst")),fill==null?E(D+"noFill"):Solid(fill)));
            if(text!=null)
            {
                var body=E(P+"txBody",E(D+"bodyPr",A("lIns",0),A("tIns",0),A("rIns",0),A("bIns",0),A("anchor","ctr"),E(D+"normAutofit")),E(D+"lstStyle"));
                foreach(string line in text.Split('\n'))
                    body.Add(E(D+"p",E(D+"r",E(D+"rPr",A("sz",size*100),A("b",bold?1:0),Solid(color),
                        E(D+"latin",A("typeface","Calibri")),E(D+"ea",A("typeface","Microsoft YaHei"))),E(D+"t",line))));
                shape.Add(body);
            }
            return shape;
        }
        private XElement SlideXml(string title,List<string> lines,int index,int total)
        {
            bool tech=style=="tech",minimal=style=="minimal",cover=index==1;
            bool dark=tech || (cover && !minimal);
            string ink=dark?"F3F7FF":minimal?"362F29":"10283B";
            string accent=tech?"64E4F7":minimal?"AA452F":dark?"69E5BF":"087568";
            string paper=tech?"141631":minimal?"FFFAF2":dark?"10283B":"F7FAFC";
            string soft=tech?"37376D":minimal?"F2E3D1":dark?"1D4356":"D8ECEB";
            string highlight=tech?"AC89FF":minimal?"E5A437":"F9B647";
            bool left=tech ? index%2==0 : minimal;
            int x=left?410:53, artX=left?42:594;
            var tree=Tree();
            tree.Add(Shape(2,"Accent",52,42,cover?95:51,5,null,0,null,false,accent));
            tree.Add(Shape(3,"Page",836,27,104,32,index.ToString("00",Inv)+"  /  "+total.ToString("00",Inv),14,ink,true));
            int titleSize=title.Sum(c=>c>255?2:1)>62 ? 24 : cover?38:32;
            tree.Add(Shape(4,"Title",x,lines.Count==0?135:68,495,lines.Count==0?240:103,title,titleSize,ink,true));
            tree.Add(Shape(7,"Progress track",52,492,856,3,null,0,null,false,soft));
            tree.Add(Shape(8,"Progress",52,492,856*index/total,3,null,0,null,false,accent));
            if(tech) tree.Add(Shape(9,"Circuit",left?383:568,110,2,321,null,0,null,false,soft));
            var art=new Art(tree,artX,ink,paper,accent,soft,highlight);
            art.Paint(Art.Topic(title)??Art.Topic(string.Join(" ",lines)));
            int height=Math.Min(90,300/Math.Max(1,lines.Count));
            for(int i=0;i<lines.Count;i++)
            {
                int y=175+i*height;
                int size=lines[i].Sum(c=>c>255?2:1)>44 ? 17 : 20;
                tree.Add(Shape(10+i*2,"Marker",x,y+height/2-14,37,28,(i+1).ToString("00",Inv),14,accent,true));
                tree.Add(Shape(11+i*2,"Point "+(i+1),x+42,y,455,height-2,lines[i],size,ink));
                if(i>0 && !minimal) tree.Add(Shape(40+i,"Divider",x,y,496,1,null,0,null,false,soft));
            }
            return E(P+"sld",A(XNamespace.Xmlns+"p",P),A(XNamespace.Xmlns+"a",D),
                E(P+"cSld",E(P+"bg",E(P+"bgPr",Solid(paper))),tree),
                E(P+"clrMapOvr",E(D+"masterClrMapping")));
        }

        private sealed class Slide
        {
            internal string Title;
            internal List<string> Lines=new List<string>();
        }
        internal static string[] SlideTitles(string text) => Paginate(new ChatMarkdown(text)).Select(s=>s.Title).ToArray();
        private static List<Slide> Paginate(ChatMarkdown md)
        {
            var pages=new List<Slide>();
            Slide page=null;
            foreach(var b in md.Lines())
            {
                if(b.Rule) { page=null; continue; }
                string line=b.Text.Trim();
                if(line.Length==0) continue;
                if(b.List) line=line.Substring(1).TrimStart();
                if(page==null || b.Level==1 || b.Level==2)
                {
                    page=new Slide {Title=line.Length<=60 ? line : ""};
                    pages.Add(page);
                    if(page.Title.Length>0) continue;
                }
                int offset=0;
                while(offset<line.Length)
                {
                    int end=offset,units=0,space=-1;
                    while(end<line.Length && units<62)
                    {
                        if(line[end]==' ') space=end;
                        units+=line[end]>255 ? 2 : 1;
                        end++;
                    }
                    if(end<line.Length && space>offset+15) end=space+1;
                    if(char.IsHighSurrogate(line[end-1]) && end<line.Length) end++;
                    if(page.Lines.Count>=5)
                    {
                        page=new Slide {Title=page.Title};
                        pages.Add(page);
                    }
                    page.Lines.Add(line.Substring(offset,end-offset).Trim());
                    offset=end;
                }
            }
            if(pages.Count==0 || pages.Count>200) throw new InvalidDataException();
            return pages;
        }

        private PackagePart Slides(ChatMarkdown md,CancellationToken token)
        {
            var slides=Paginate(md);
            var masterXml=E(P+"sldMaster",A(XNamespace.Xmlns+"r",R),E(P+"cSld",Tree()),
                E(P+"clrMap",A("bg1","lt1"),A("tx1","dk1"),A("bg2","lt2"),A("tx2","dk2"),
                    Enumerable.Range(1,6).Select(i=>A("accent"+i,"accent"+i)),A("hlink","hlink"),A("folHlink","folHlink")),
                E(P+"sldLayoutIdLst",E(P+"sldLayoutId",A("id",2147483649U),A(R+"id","rId1"))));
            var master=Part("ppt/slideMasters/slideMaster1.xml","presentationml.slideMaster",masterXml);
            var layout=Part("ppt/slideLayouts/slideLayout1.xml","presentationml.slideLayout",
                E(P+"sldLayout",A("type","blank"),A("preserve",1),E(P+"cSld",Tree()),E(P+"clrMapOvr",E(D+"masterClrMapping"))));
            Link(master,layout,"slideLayout",1);
            Link(master,Part("ppt/theme/theme1.xml","theme",Theme()),"theme",2);
            Link(layout,master,"slideMaster",1);
            var ids=E(P+"sldIdLst",Enumerable.Range(0,slides.Count).Select(i=>E(P+"sldId",A("id",256+i),A(R+"id","rId"+(i+2)))));
            var main=Part("ppt/presentation.xml","presentationml.presentation.main",E(P+"presentation",A(XNamespace.Xmlns+"r",R),
                E(P+"sldMasterIdLst",E(P+"sldMasterId",A("id",2147483648U),A(R+"id","rId1"))),ids,
                E(P+"sldSz",A("cx",12192000),A("cy",6858000)),E(P+"notesSz",A("cx",6858000),A("cy",9144000))));
            Link(main,master,"slideMaster",1);
            for(int i=0;i<slides.Count;i++)
            {
                token.ThrowIfCancellationRequested();
                var part=Part("ppt/slides/slide"+(i+1)+".xml","presentationml.slide",SlideXml(slides[i].Title,slides[i].Lines,i+1,slides.Count));
                Link(main,part,"slide",i+2);
                Link(part,layout,"slideLayout",1);
            }
            return main;
        }
    }
}
