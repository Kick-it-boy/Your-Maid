using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

// Compiled into the stdio child only. No paths, shell commands or formula evaluation.
internal static class OfficeFunctions
{
    private static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;

    internal static object Schema(string name,string description,int limit=3000) =>
        new { name,description,inputSchema=new { type="object",
            properties=new { text=new { type="string",maxLength=limit } },
            required=new[]{"text"},additionalProperties=false } };

    internal static string Compute(string name,string input)
    {
        switch (name)
        {
            case "calculator": return new Expression(input).Evaluate().ToString("G29",Invariant);
            case "date_math": return Dates(input);
            case "excel_stats": return Statistics(input);
            case "word_document": return Word(input);
            default: throw new ArgumentException();
        }
    }

    private sealed class Expression
    {
        private readonly string s;
        private int pos;
        internal Expression(string value)
        {
            if (value.Length>512) throw new FormatException();
            s=value.Replace('×','*').Replace('÷','/').Replace('−','-').Replace('（','(').Replace('）',')');
        }
        private bool Take(char c)
        {
            while (pos<s.Length && char.IsWhiteSpace(s[pos])) pos++;
            if (pos>=s.Length || s[pos]!=c) return false;
            pos++; return true;
        }
        internal decimal Evaluate()
        {
            decimal n=Sum(0);
            if (pos!=s.Length) throw new FormatException();
            return n;
        }
        private decimal Sum(int depth)
        {
            decimal n=Product(depth);
            while (true)
                if (Take('+')) n+=Product(depth);
                else if (Take('-')) n-=Product(depth);
                else return n;
        }
        private decimal Product(int depth)
        {
            decimal n=Factor(depth);
            while (true)
                if (Take('*')) n*=Factor(depth);
                else if (Take('/')) n/=Factor(depth);
                else return n;
        }
        private decimal Factor(int depth)
        {
            if (depth>32) throw new FormatException();
            if (Take('-')) return -Factor(depth+1);
            if (Take('+')) return Factor(depth+1);
            decimal n;
            if (Take('('))
            {
                n=Sum(depth+1);
                if (!Take(')')) throw new FormatException();
            }
            else
            {
                int start=pos;
                while (pos<s.Length && (char.IsDigit(s[pos]) || s[pos]=='.')) pos++;
                n=decimal.Parse(s.Substring(start,pos-start),NumberStyles.AllowDecimalPoint,Invariant);
            }
            return Take('%') ? n/100 : n;
        }
    }

    private static DateTime Date(string s) =>
        DateTime.ParseExact(s,"yyyy-MM-dd",Invariant,DateTimeStyles.None);

    private static string Dates(string input)
    {
        if (input.Length>100) throw new FormatException();
        var m=Regex.Match(input.Trim(),@"^(\d{4}-\d\d-\d\d)\s*(?:([+-])\s*(\d{1,7})|(?:\.\.|/|→|至|到|\s+)\s*(\d{4}-\d\d-\d\d))$");
        if (!m.Success) throw new FormatException();
        var start=Date(m.Groups[1].Value);
        if (m.Groups[4].Success) return (Date(m.Groups[4].Value)-start).Days.ToString(Invariant);
        int days=int.Parse(m.Groups[3].Value,Invariant);
        return start.AddDays(m.Groups[2].Value=="-" ? -days : days).ToString("yyyy-MM-dd",Invariant);
    }

    // One line per numeric column; names and workbook paths stay in the host.
    private static string Statistics(string input)
    {
        if (input.Length>3200000) throw new FormatException();
        var result=new StringBuilder();
        foreach (string column in input.Split('\n'))
        {
            decimal sum=0,low=decimal.MaxValue,high=decimal.MinValue;
            int count=0;
            foreach (string item in column.Split(','))
            {
                decimal n=decimal.Parse(item,NumberStyles.Float,Invariant);
                low=Math.Min(low,n); high=Math.Max(high,n); sum+=n; count++;
            }
            result.AppendFormat(Invariant,"{0}|{1:G29}|{2:G12}|{3:G29}|{4:G29}\n",count,sum,sum/count,low,high);
        }
        return result.ToString().TrimEnd();
    }

    private static string Word(string text) => Convert.ToBase64String(WordPackage.Render(text));
}
