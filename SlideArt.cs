using System;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Your_Maid
{
    internal sealed partial class OfficePackage
    {
        // A 320 point illustration canvas. Each primitive remains an editable PowerPoint shape.
        private sealed class Art
        {
            private readonly XElement tree;
            private readonly int origin;
            private readonly string ink,paper,accent,soft,highlight;
            private int id=100;

            internal Art(XElement tree,int x,string ink,string paper,string accent,string soft,string highlight)
            {
                this.tree=tree; origin=x; this.ink=ink; this.paper=paper;
                this.accent=accent; this.soft=soft; this.highlight=highlight;
            }
            private void Draw(int x,int y,int w,int h,string color,string geometry="rect",int angle=0)
            {
                var shape=Shape(id,"Illustration "+id,origin+x,108+y,w,h,null,0,null,false,color);
                id++;
                shape.Element(P+"spPr").Element(D+"prstGeom").SetAttributeValue("prst",geometry);
                if(angle!=0) shape.Element(P+"spPr").Element(D+"xfrm").SetAttributeValue("rot",angle*60000);
                tree.Add(shape);
            }
            private void Dot(int x,int y,int d,string color) => Draw(x,y,d,d,color,"ellipse");
            private void Card(int x,int y,int w,int h,string color) => Draw(x,y,w,h,color,"roundRect");
            internal static string Topic(string text)
            {
                const RegexOptions flags=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
                if(Regex.IsMatch(text,@"自动化|自動化|automat|n8n",flags)) return "tech";
                if(Regex.IsMatch(text,@"审批|审核|文档|清单|草稿|报告|周报|承認|審査|報告|下書き|report|review|approval|draft|audit|informe|revisión|aprob|rapport|validat|brouillon",flags)) return "review";
                if(Regex.IsMatch(text,@"数据|业绩|分析|营收|增长|销售|指标|预算|売上|データ|収益|予算|data|sales|revenu|kpi|growth|analys|budget|ventas|datos|análisis|presupuesto|données|ventes|croissance",flags)) return "data";
                if(Regex.IsMatch(text,@"自动化|技术|模型|系统|智能|开发|自動化|技術|システム|モデル|automat|tech|tecnología|inteligencia|\b(ai|api|ia)\b|model|n8n|software|logiciel",flags)) return "tech";
                if(Regex.IsMatch(text,@"团队|客户|用户|会议|同事|チーム|会議|顧客|team|people|client|meeting|equipo|reunión|équipe|réunion|customer",flags)) return "people";
                if(Regex.IsMatch(text,@"学习|课程|教育|阅读|培训|学習|研修|learn|training|book|study|educa|curso|libro|formation|cours|livre",flags)) return "study";
                return null;
            }
            internal void Paint(string topic)
            {
                Dot(13,13,294,soft);
                Dot(251,9,35,highlight);
                Dot(15,254,19,accent);
                if(topic=="data")
                {
                    Card(39,59,242,190,paper);
                    Card(60,79,69,9,ink);
                    Card(60,97,42,5,soft);
                    int[] heights={39,72,53,107,129};
                    for(int i=0;i<heights.Length;i++) Draw(64+i*40,222-heights[i],24,heights[i],i==4?highlight:i==2?ink:accent);
                    Draw(57,222,199,3,ink);
                    Card(121,255,78,7,ink);
                }
                else if(topic=="review")
                {
                    Card(82,54,171,226,accent);
                    Card(67,38,171,226,paper);
                    Card(91,64,83,12,ink);
                    for(int i=0;i<4;i++)
                    {
                        Dot(92,102+31*i,12,accent);
                        Card(116,105+31*i,i==3?47:90,6,ink);
                    }
                    Dot(173,177,94,highlight);
                    Draw(194,224,24,8,ink,angle:45);
                    Draw(207,216,46,8,ink,angle:-45);
                }
                else if(topic=="tech")
                {
                    for(int i=0;i<5;i++)
                    {
                        int t=98+i*29;
                        Card(t,39,8,242,ink);
                        Card(39,t,242,8,ink);
                    }
                    Card(66,66,188,188,accent);
                    Card(81,81,158,158,paper);
                    Card(103,103,114,114,ink);
                    Draw(127,141,66,38,highlight,"leftRightArrow");
                    Dot(189,115,12,accent);
                }
                else if(topic=="people")
                {
                    for(int i=0;i<3;i++)
                    {
                        int x=i==0?20:i==1?184:102;
                        string c=i==0?accent:i==1?highlight:ink;
                        int y=i==2?67:97;
                        Dot(x+25,y,66,c);
                        Draw(x,y+76,116,94,c,"round2SameRect");
                    }
                    Card(129,165,62,7,paper);
                    Card(140,184,40,6,paper);
                    Draw(20,237,280,30,soft);
                }
                else if(topic=="study")
                {
                    for(int i=0;i<3;i++)
                    {
                        int x=52+(i%2)*28, y=84+i*54;
                        Card(x,y,191,51,i==1?accent:ink);
                        Card(x+14,y+10,167,31,paper);
                        Draw(x+123,y+10,15,40,highlight);
                    }
                }
                else
                {
                    Dot(162,58,80,highlight);
                    Draw(39,76,156,159,ink,"triangle");
                    Draw(109,110,183,125,accent,"triangle");
                    Card(82,249,164,7,paper);
                    Card(123,265,83,6,paper);
                }
            }
        }
    }
}
