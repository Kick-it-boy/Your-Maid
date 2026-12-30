using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using Json = Your_Maid.Updates.UpdateFormat;

namespace Your_Maid
{
    internal sealed class WeeklyReport
    {
        public string Id, Name, Manager, Status, Summary, Action;
        public int Revision;
        public long?[] Current, Previous;
        public decimal?[] Metrics;
        public string[] Flags, Errors, Observations;

        internal string Canonical() => new JavaScriptSerializer().Serialize(this);
        internal static WeeklyReport Restore(string json) => new JavaScriptSerializer().Deserialize<WeeklyReport>(json);
    }

    internal sealed class ReportBatch
    {
        internal string Id, Week, Generated;
        internal readonly List<WeeklyReport> Reports = new List<WeeklyReport>();
        internal const int Limit = 5 * 1024 * 1024;
        private static readonly string[] RawKeys = { "spend_cents", "leads", "closes", "revenue_cents" };
        private static readonly string[] MetricKeys = { "cpl_cents", "close_rate_pct", "roas", "leads_change_pct" };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static void Require(bool valid, string code = "Invalid")
        {
            if (!valid) throw new InvalidDataException(code);
        }

        internal static ReportBatch Load(string path)
        {
            using (var file = File.OpenRead(path))
            {
                Require(file.Length <= Limit, "TooBig");
                using (var reader = new BinaryReader(file))
                    return Parse(reader.ReadBytes((int)file.Length));
            }
        }

        internal static ReportBatch Parse(byte[] bytes)
        {
            Require(bytes.Length <= Limit, "TooBig");
            if (bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191)
                bytes = bytes.Skip(3).ToArray();
            CheckSeparators(bytes);
            var root = Json.Read(bytes, Limit);
            Json.Fields(root, "schema_version", "batch_id", "week_start", "generated_at_utc", "reports");
            Require(Json.Value(root,"schema_version","number") == "1", "Schema");
            var batch = new ReportBatch {
                Id = Text(root,"batch_id",128), Week = Json.Value(root,"week_start"),
                Generated = Json.Value(root,"generated_at_utc")
            };
            Require(DateTime.TryParseExact(batch.Week,"yyyy-MM-dd",Inv,DateTimeStyles.None,out var week)
                && week.DayOfWeek == DayOfWeek.Monday, "Week");
            Require(DateTime.TryParseExact(batch.Generated, new[] { "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'" },
                Inv, DateTimeStyles.None, out _));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in Items(root["reports"], 1, 5000))
            {
                var report = ReadReport(node);
                Require(ids.Add(report.Id), "Duplicate");
                batch.Reports.Add(report);
            }
            return batch;
        }

        // The framework JSON reader accepts trailing commas. Reject them outside
        // quoted text without touching commas or escaped quotes in draft content.
        private static void CheckSeparators(byte[] bytes)
        {
            bool quoted = false, afterComma = false;
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                if (quoted)
                {
                    if (b == '\\') i++;
                    else if (b == '"') quoted = false;
                    else Require(b >= 32);
                    continue;
                }
                if (b == ' ' || b == '\t' || b == '\r' || b == '\n') continue;
                if (afterComma) Require(b != '}' && b != ']');
                afterComma = b == ',';
                quoted = b == '"';
            }
        }

        private static string Text(XmlElement node, string key, int max)
        {
            var text = Json.Value(node,key);
            Require(text.Length <= max && !text.Any(char.IsControl));
            return text;
        }

        private static IEnumerable<XmlElement> Items(XmlElement node, int min, int max)
        {
            Require(node.GetAttribute("type") == "array" && node.ChildNodes.Count >= min && node.ChildNodes.Count <= max);
            return node.ChildNodes.Cast<XmlElement>();
        }

        private static string[] Strings(XmlElement node, bool codes)
        {
            var values = Items(node,codes ? 0 : 1,codes ? 32 : 3).Select(item => {
                var value = item.InnerText;
                Require(item.GetAttribute("type") == "string" && !string.IsNullOrWhiteSpace(value)
                    && value.Length <= 1000 && !value.Any(char.IsControl));
                if (codes) Require(Regex.IsMatch(value, @"\A[A-Z][A-Z0-9_]{0,63}\z"));
                return value;
            }).ToArray();
            if (codes)
            {
                Require(values.Distinct().Count() == values.Length);
                Array.Sort(values, StringComparer.Ordinal);
            }
            return values;
        }

        private static bool Missing(XmlElement node) => node.GetAttribute("type") == "null";

        private static long?[] Raw(XmlElement node, bool error)
        {
            if (Missing(node)) return null;
            Json.Fields(node,RawKeys);
            var result = new long?[4];
            for (int i = 0; i < 4; i++)
            {
                string key = RawKeys[i];
                if (error && Missing(node[key])) continue;
                Require(long.TryParse(Json.Value(node,key,"number"),NumberStyles.None,Inv,out var value)
                    && value <= 9007199254740991L);
                result[i] = value;
            }
            Require(error || result[2] <= result[1]);
            return result;
        }

        private static WeeklyReport ReadReport(XmlElement node)
        {
            Json.Fields(node,"client_id","client_name","manager","revision","status","current","previous",
                "metrics","flags","draft","errors");
            var r = new WeeklyReport {
                Id = Text(node,"client_id",128), Name = Text(node,"client_name",256), Manager = Text(node,"manager",256),
                Status = Json.Value(node,"status"), Flags = Strings(node["flags"],true), Errors = Strings(node["errors"],true),
                Metrics = new decimal?[4]
            };
            Require(!r.Id.Contains("|") && r.Id == r.Id.Trim());
            Require(int.TryParse(Json.Value(node,"revision","number"),NumberStyles.None,Inv,out r.Revision) && r.Revision > 0);
            bool error = r.Status == "data_error", ready = r.Status == "ready";
            Require(ready || error || r.Status == "draft_error");
            Require(ready == (r.Errors.Length == 0) && ready != Missing(node["draft"]));
            r.Current = Raw(node["current"],error);
            r.Previous = Raw(node["previous"],error);
            var metrics = node["metrics"];
            Json.Fields(metrics,MetricKeys);
            for (int i = 0; i < 4; i++)
            {
                string key = MetricKeys[i];
                if (Missing(metrics[key])) continue;
                Require(decimal.TryParse(Json.Value(metrics,key,"number"),NumberStyles.Float,Inv,out var value));
                Require(value == decimal.Round(value,i == 0 ? 0 : 2));
                r.Metrics[i] = decimal.Parse(value.ToString("G29",Inv),NumberStyles.Float,Inv);
            }
            if (error)
            {
                Require(r.Metrics.All(x => !x.HasValue));
                return r;
            }
            Require(r.Current != null);
            // Independently check supplied numbers. Generation stays in the author's n8n workflow.
            decimal spend = r.Current[0].Value, leads = r.Current[1].Value;
            decimal? baseline = r.Previous?[1];
            var expected = new decimal?[] {
                Ratio(spend,leads,0), Ratio(100m*r.Current[2],leads,2),
                Ratio(r.Current[3],spend,2), Ratio(100m*(leads-baseline),baseline,2)
            };
            Require(expected.SequenceEqual(r.Metrics),"Metrics");
            var flags = new List<string>();
            if (baseline > 0 && leads*10 <= baseline*7) flags.Add("LEADS_DOWN");
            if (leads == 0) flags.Add("ZERO_LEADS");
            if (!baseline.HasValue) flags.Add("NO_BASELINE");
            Require(new HashSet<string>(flags).SetEquals(r.Flags),"Metrics");
            if (ready)
            {
                var draft = node["draft"];
                Json.Fields(draft,"summary","observations","suggested_action");
                r.Summary = Text(draft,"summary",2000);
                r.Action = Text(draft,"suggested_action",1000);
                r.Observations = Strings(draft["observations"],false);
            }
            return r;
        }

        private static decimal? Ratio(decimal? numerator, decimal? denominator, int places) =>
            denominator > 0 ? Math.Round(numerator.Value / denominator.Value, places, MidpointRounding.AwayFromZero) : (decimal?)null;
    }
}
