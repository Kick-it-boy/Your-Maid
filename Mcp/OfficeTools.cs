using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ExcelDataReader;
using Microsoft.Win32;

namespace Your_Maid
{
    internal static class OfficeTools
    {
        internal static readonly string[] Names={"local_time","text_count","calculator","date_math","excel_stats","word_document"};
        private static readonly string[] Labels={"OfficeTime","OfficeCount","Calc","DateCalc","XlStats","WordSave"};
        private static readonly string[] Scopes={"ScopeTime","ScopeCount","ScopeCalc","ScopeDate","ScopeExcel","ScopeWord"};
        internal static string Label(string name) => Labels[Array.IndexOf(Names,name)];
        internal static string Scope(string name) => Scopes[Array.IndexOf(Names,name)];
        private static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
        private static readonly Regex Prefix=new Regex(
            @"^(?:请帮我|帮我|请|please\s+)?(?:计算一下|计算|算一下|算算|calculate|what is|計算して|計算|calcula(?:r)?|calculer?|combien font)\s*[:：]?\s*",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        private static readonly Regex Iso=new Regex(@"^\d{4}-\d{2}-\d{2}");
        private static string Normalize(string text)
        {
            string value=Prefix.Replace(text.Trim(),"").TrimEnd(' ','=','?','？','。');
            var language=L10n.Resolve(Preferences.Language,CultureInfo.CurrentUICulture);
            if (language==AppLanguage.French || language==AppLanguage.Spanish) value=value.Replace(',','.');
            if (Iso.IsMatch(value))
            {
                value=Regex.Replace(value,@"\s*(?:days?|días?|jours?|天|日)$","",RegexOptions.IgnoreCase);
                value=Regex.Replace(value,@"\s+(?:to|au|a)\s+"," .. ",RegexOptions.IgnoreCase);
            }
            return value;
        }

        internal static string Match(string text)
        {
            if (text.Length>512) return null;
            var value=Normalize(text);
            if (Iso.IsMatch(value))
                return Regex.IsMatch(value,@"^\d{4}-\d\d-\d\d\s*(?:[+-]\s*\d{1,7}|(?:\.\.|/|→|至|到|\s+)\s*\d{4}-\d\d-\d\d)$") ? "date_math" : null;
            if (Regex.IsMatch(value,@"^[\d.()（）+*/×÷% −-]+$") &&
                Regex.IsMatch(value,@"\d") && Regex.IsMatch(value,@"[+*/×÷%−-]") &&
                !Regex.IsMatch(value,@"^\d+(?:-\d+){2,}$")) return "calculator";
            return null;
        }

        internal static async Task<string> Calculate(OfficeDeployment service,string tool,string text,CancellationToken token)
        {
            var value=Normalize(text);
            try
            {
                if (tool=="calculator" && Iso.IsMatch(value)) throw new FormatException();
                string result=await service.Execute(tool,value,token);
                if (tool=="date_math" && !Iso.IsMatch(result)) result=string.Format(L10n.Get("DayCount"),result);
                return L10n.Get(Label(tool))+" · "+result;
            }
            catch (FormatException) { throw new ArgumentException(L10n.Get(tool=="calculator" ? "BadCalc" : "BadDate")); }
        }

        private static bool Workbook(string path) =>
            new[]{".xlsx",".xls",".xlsm",".xlsb"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
        internal static string SingleWorkbook(IEnumerable<string> paths)
        {
            var selected=paths.Where(Workbook).ToArray();
            if (selected.Length!=1) throw new ArgumentException(L10n.Get("NeedExcel"));
            return selected[0];
        }

        private static string Letter(int index)
        {
            string result="";
            for (int i=index+1;i>0;i=(i-1)/26) result=(char)('A'+(i-1)%26)+result;
            return result;
        }

        private static string Columns(string path,List<string> labels,CancellationToken token)
        {
            var values=new List<StringBuilder>();
            using (var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if (!Workbook(path) || file.Length>32L*1024*1024) throw new InvalidDataException();
                if (!path.EndsWith(".xls",StringComparison.OrdinalIgnoreCase))
                {
                    using (var zip=new ZipArchive(file,ZipArchiveMode.Read,true))
                        if (zip.Entries.Sum(e=>e.Length)>128L*1024*1024) throw new InvalidDataException();
                    file.Position=0;
                }
                using (var book=ExcelReaderFactory.CreateReader(file, new ExcelReaderConfiguration { SinglePassMode = true }))
                {
                    int cells=0, sheet=0, scanned=0;
                    do
                    {
                        sheet++;
                        var columns=new Dictionary<int,StringBuilder>();
                        while (book.Read())
                        {
                            token.ThrowIfCancellationRequested();
                            if ((scanned+=Math.Max(1,book.FieldCount))>4000000) throw new InvalidDataException();
                            for (int i=0;i<book.FieldCount;i++)
                            {
                                var cell=book.GetValue(i);
                                if (!(cell is double || cell is int || cell is decimal)) continue;
                                if (++cells>100000) throw new InvalidDataException();
                                if (!columns.TryGetValue(i,out var column))
                                {
                                    if (values.Count>=128) throw new InvalidDataException();
                                    columns[i]=column=new StringBuilder();
                                    values.Add(column);
                                    labels.Add(sheet+" · "+Letter(i));
                                }
                                if (column.Length>0) column.Append(',');
                                column.Append(Convert.ToString(cell,Invariant));
                            }
                        }
                    } while (book.NextResult());
                }
            }
            if (values.Count==0) throw new InvalidDataException();
            return string.Join("\n",values);
        }

        internal static async Task<string> Excel(OfficeDeployment service,string path,CancellationToken token)
        {
            try
            {
                var labels=new List<string>();
                var columns=await Task.Run(()=>Columns(path,labels,token),token);
                var result=await service.Execute("excel_stats",columns,token);
                var rows=result.Split('\n');
                if (rows.Length!=labels.Count) throw new InvalidDataException();
                var output=new StringBuilder(L10n.Get("StatsHeader"));
                for (int i=0;i<rows.Length;i++)
                    output.AppendLine().Append(labels[i]).Append(" · ").Append(rows[i].Replace("|"," · "));
                return output.ToString();
            }
            catch (Exception) { token.ThrowIfCancellationRequested(); throw new ArgumentException(L10n.Get("BadExcel")); }
        }

        internal static async Task<bool> SaveWord(Window owner,OfficeDeployment service,string text,CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length>64000) throw new ArgumentException(L10n.Get("BadWord"));
            var dialog=new SaveFileDialog { Filter="Word (*.docx)|*.docx",DefaultExt=".docx",
                FileName="Your-Maid-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),OverwritePrompt=true };
            if (dialog.ShowDialog(owner)!=true) return false;
            if (!dialog.FileName.EndsWith(".docx",StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(L10n.Get("BadWord"));
            await WriteWord(service,text,dialog.FileName,token);
            return true;
        }

        internal static async Task WriteWord(OfficeDeployment service,string text,string path,CancellationToken token)
        {
            try
            {
                var data=Convert.FromBase64String(await service.Execute("word_document",text,token));
                token.ThrowIfCancellationRequested();
                string temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
                bool replace=File.Exists(path);
                try
                {
                    File.WriteAllBytes(temp,data);
                    if (replace) File.Replace(temp,path,null);
                    else File.Move(temp,path);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            catch (Exception) { token.ThrowIfCancellationRequested(); throw new ArgumentException(L10n.Get("BadWord")); }
        }
    }
}
