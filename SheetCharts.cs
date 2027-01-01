using System;
using System.Linq;
using System.IO.Packaging;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Your_Maid
{
    internal sealed partial class OfficePackage
    {
        private static readonly XNamespace C="http://schemas.openxmlformats.org/drawingml/2006/chart";
        private static readonly XNamespace S="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        private static XElement Val(string key,object value) => E(C+key,A("val",value));
        private static XElement Reference(string range,string[] values,bool numeric)
        {
            string kind=numeric?"num":"str";
            return E(C+(kind+"Ref"),E(C+"f",range),E(C+(kind+"Cache"),
                numeric?E(C+"formatCode","General"):null,Val("ptCount",values.Length),
                values.Select((v,i)=>E(C+"pt",A("idx",i),E(C+"v",v)))));
        }
        private static XElement Axis(bool category)
        {
            return E(C+(category?"catAx":"valAx"),Val("axId",category?1:2),
                E(C+"scaling",Val("orientation","minMax")),Val("delete",0),Val("axPos",category?"b":"l"),
                category?null:E(C+"majorGridlines",E(C+"spPr",E(D+"ln",Solid("DFE8EC")))),
                Val("tickLblPos","nextTo"),Val("crossAx",category?2:1),Val("crosses","autoZero"));
        }

        private static XElement Chart(XElement data,string name,string kind,string prompt)
        {
            var rows=data.Elements(X+"row").Select(row=>row.Elements(X+"c").ToArray()).ToList();
            if(rows.Count<3 || kind=="none") return null;
            var header=rows[0];
            rows.RemoveAt(0);
            // The model sometimes appends notes below a total. Keep those cells, but chart detail rows only.
            int summary=rows.FindIndex(r=>Regex.IsMatch(r[0].Value.Trim(),
                @"^(总计|合计|总和|平均值?|合計|総計|平均|total|grand total|average|sum|promedio|moyenne|somme)[：:]?$",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant));
            if(summary>=0) rows.RemoveRange(summary,rows.Count-summary);
            while(rows.Count>0 && rows.Last().Skip(1).All(cell=>string.IsNullOrWhiteSpace(cell.Value)))
                rows.RemoveAt(rows.Count-1);
            if(rows.Count<2 || rows.Any(r=>string.IsNullOrWhiteSpace(r[0].Value))) return null;

            // Never combine columns with unrelated units on one axis.
            int col=-1,match=-1;
            for(int j=1;j<header.Length;j++)
            {
                if(rows.Any(r=>j>=r.Length || r[j].Element(X+"v")==null)) continue;
                if(col<0) col=j;
                if(header[j].Value.Length==0) continue;
                int mention=prompt.LastIndexOf(header[j].Value,StringComparison.OrdinalIgnoreCase);
                if(mention>match) { match=mention; col=j; }
            }
            if(col<0) return null;
            string[] labels=rows.Select(row=>(string)row[0].Element(X+"v")??row[0].Value).ToArray();
            string[] values=rows.Select(row=>row[col].Element(X+"v").Value).ToArray();
            bool pie=kind=="pie" && values.All(x=>!x.StartsWith("-")) && values.Any(x=>decimal.Parse(x,Inv)>0);
            bool line=kind=="line";
            string sheet="'"+name.Replace("'","''")+"'!";
            string column="$"+Column(col+1);
            var series=E(C+"ser",Val("idx",0),Val("order",0),
                E(C+"tx",Reference(sheet+column+"$1",new[]{header[col].Value},false)),
                pie?null:E(C+"spPr",line?E(D+"ln",A("w",32000),Solid("00796B")):Solid("167B76")),
                line?E(C+"marker",Val("symbol","circle"),Val("size",6)):null,
                E(C+"cat",Reference(sheet+"$A$2:$A$"+(rows.Count+1),labels,false)),
                E(C+"val",Reference(sheet+column+"$2:"+column+"$"+(rows.Count+1),values,true)));
            var graph=E(C+(pie?"pieChart":line?"lineChart":"barChart"));
            if(!pie && !line) graph.Add(Val("barDir","col"));
            if(!pie) graph.Add(Val("grouping",line?"standard":"clustered"));
            graph.Add(Val("varyColors",pie?1:0),series);
            if(!pie) graph.Add(Val("axId",1),Val("axId",2));
            var plot=E(C+"plotArea",E(C+"layout"),graph);
            if(!pie) plot.Add(Axis(true),Axis(false));
            return E(C+"chartSpace",A(XNamespace.Xmlns+"c",C),A(XNamespace.Xmlns+"a",D),
                E(C+"chart",E(C+"title",E(C+"tx",Reference(sheet+column+"$1",new[]{header[col].Value},false)),Val("overlay",0)),
                    plot,pie?E(C+"legend",Val("legendPos","r"),Val("overlay",0)):null,Val("plotVisOnly",1)));
        }

        private void AttachChart(PackagePart sheet,XElement chart,int id,int columns,int rowCount)
        {
            int col=columns<=6?columns+1:0;
            var anchor=E(S+"oneCellAnchor",
                E(S+"from",E(S+"col",col),E(S+"colOff",0),E(S+"row",col==0?rowCount+1:0),E(S+"rowOff",0)),
                E(S+"ext",A("cx",5400000),A("cy",3200000)),
                E(S+"graphicFrame",A("macro",""),E(S+"nvGraphicFramePr",
                    E(S+"cNvPr",A("id",2),A("name","Chart "+id)),E(S+"cNvGraphicFramePr")),
                    E(S+"xfrm",E(D+"off",A("x",0),A("y",0)),E(D+"ext",A("cx",0),A("cy",0))),
                    E(D+"graphic",E(D+"graphicData",A("uri",C.NamespaceName),E(C+"chart",A(R+"id","rId1"))))),
                E(S+"clientData"));
            var drawing=Part("xl/drawings/drawing"+id+".xml","drawing",
                E(S+"wsDr",A(XNamespace.Xmlns+"xdr",S),A(XNamespace.Xmlns+"a",D),A(XNamespace.Xmlns+"r",R),anchor));
            Link(sheet,drawing,"drawing",1);
            Link(drawing,Part("xl/charts/chart"+id+".xml","drawingml.chart",chart),"chart",1);
        }
    }
}
