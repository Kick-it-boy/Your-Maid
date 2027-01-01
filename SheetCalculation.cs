using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Linq;

namespace Your_Maid
{
    internal sealed partial class OfficePackage
    {
        // Only formulas parsed here are written as <f>. Never pass arbitrary model output to Excel.
        private sealed class Calculation
        {
            private readonly Dictionary<string,XElement> cells;
            private readonly HashSet<string> visiting=new HashSet<string>();
            private readonly HashSet<string> rejected=new HashSet<string>();
            private int remaining=250000;
            private static readonly Regex Lex=new Regex(
                @"\G\s*(\$?[A-Z]{1,3}\$?[1-9][0-9]{0,6}|[0-9]+(?:\.[0-9]+)?|SUM|AVERAGE|COUNT|MIN|MAX|ROUND|[()+*/,:%-])",
                RegexOptions.CultureInvariant);

            internal Calculation(XElement data)
            {
                cells=data.Descendants(X+"c").ToDictionary(c=>(string)c.Attribute("r"));
            }

            internal void Evaluate(CancellationToken token)
            {
                foreach(var pair in cells)
                {
                    token.ThrowIfCancellationRequested();
                    if(!pair.Value.Value.StartsWith("=",StringComparison.Ordinal)) continue;
                    try { Number(pair.Key); }
                    catch(FormatException) { /* Unsupported expressions stay inline strings. */ }
                }
            }

            private decimal Number(string key)
            {
                if(--remaining<0 || !cells.TryGetValue(key,out var cell)) throw new FormatException();
                var cached=cell.Element(X+"v");
                if(cached!=null) return decimal.Parse(cached.Value,NumberStyles.Float,Inv);
                var raw=cell.Value;
                if(raw.Length<2 || raw.Length>256 || raw[0]!='=' || (string)cell.Attribute("s")=="1" ||
                    visiting.Count>=32 || rejected.Contains(key) || !visiting.Add(key)) throw new FormatException();
                try
                {
                    string formula=raw.Substring(1).Trim().ToUpperInvariant();
                    var parser=new Parser(this,formula);
                    decimal value=parser.Expression();
                    if(parser.Current!=null) throw new FormatException();
                    cell.ReplaceAll(A("r",key),A("s",2),E(X+"f",formula),E(X+"v",value.ToString(Inv)));
                    return value;
                }
                catch(Exception ex) when(ex is ArithmeticException || ex is FormatException)
                {
                    rejected.Add(key);
                    throw new FormatException();
                }
                finally { visiting.Remove(key); }
            }

            private sealed class Parser
            {
                private readonly Calculation sheet;
                private readonly List<string> tokens=new List<string>();
                private int position;
                internal string Current => position<tokens.Count ? tokens[position] : null;
                internal Parser(Calculation sheet,string formula)
                {
                    this.sheet=sheet;
                    int index=0;
                    while(index<formula.Length)
                    {
                        var m=Lex.Match(formula,index);
                        if(!m.Success || tokens.Count>=96) throw new FormatException();
                        tokens.Add(m.Groups[1].Value);
                        index+=m.Length;
                    }
                }
                private bool Take(string s)
                {
                    if(Current!=s) return false;
                    position++;
                    return true;
                }
                private void Require(string s) { if(!Take(s)) throw new FormatException(); }
                internal decimal Expression()
                {
                    decimal value=Term();
                    while(true)
                    {
                        if(Take("+")) value+=Term();
                        else if(Take("-")) value-=Term();
                        else return value;
                    }
                }
                private decimal Term()
                {
                    decimal value=Factor();
                    while(true)
                    {
                        if(Take("*")) value*=Factor();
                        else if(Take("/")) value/=Factor();
                        else return value;
                    }
                }
                private decimal Factor()
                {
                    bool negative=Take("-");
                    string name=Current;
                    if(name==null) throw new FormatException();
                    position++;
                    decimal value;
                    if(name=="(") { value=Expression(); Require(")"); }
                    else if(name=="ROUND")
                    {
                        Require("(");
                        value=Expression();
                        Require(",");
                        if(!int.TryParse(Current,NumberStyles.None,Inv,out int places) || places>15) throw new FormatException();
                        position++;
                        Require(")");
                        value=Math.Round(value,places,MidpointRounding.AwayFromZero);
                    }
                    else if(name=="SUM" || name=="AVERAGE" || name=="MIN" || name=="MAX" || name=="COUNT")
                    {
                        Require("(");
                        var first=Address();
                        Require(":");
                        var last=Address();
                        Require(")");
                        if(first.Item1>last.Item1 || first.Item2>last.Item2 ||
                           (long)(last.Item1-first.Item1+1)*(last.Item2-first.Item2+1)>32000) throw new FormatException();
                        decimal sum=0,min=decimal.MaxValue,max=decimal.MinValue;
                        int count=0;
                        for(int j=first.Item1;j<=last.Item1;j++)
                        for(int i=first.Item2;i<=last.Item2;i++)
                        {
                            decimal n=sheet.Number(Column(j)+i.ToString(Inv));
                            sum+=n; min=Math.Min(n,min); max=Math.Max(n,max); count++;
                        }
                        value=name=="SUM"?sum:name=="COUNT"?count:name=="MIN"?min:name=="MAX"?max:sum/count;
                    }
                    else if(char.IsDigit(name[0])) value=decimal.Parse(name,NumberStyles.AllowDecimalPoint,Inv);
                    else value=sheet.Number(name.Replace("$",""));
                    if(Take("%")) value/=100;
                    return negative ? -value : value;
                }
                private Tuple<int,int> Address()
                {
                    if(Current==null) throw new FormatException();
                    string key=Current.Replace("$","");
                    position++;
                    int i=0,col=0;
                    while(i<key.Length && char.IsLetter(key[i])) col=col*26+key[i++]-'A'+1;
                    if(col<1 || col>16384 || !int.TryParse(key.Substring(i),NumberStyles.None,Inv,out int row) ||
                       row<1 || row>1048576) throw new FormatException();
                    return Tuple.Create(col,row);
                }
            }
        }
    }
}
