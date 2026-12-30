using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Your_Maid
{
    internal sealed class ReviewSnapshot
    {
        internal WeeklyReport Report;
        internal string Week, State, Body, ApprovedBody;
        internal long Token;
        internal bool Exported;
        internal readonly List<int> Versions = new List<int>();
        internal readonly List<string[]> Events = new List<string[]>();
        internal bool Current => Versions[0] == Report.Revision;
        internal bool CanExport => Current && Report.Status == "ready" && State == "approved" && ApprovedBody == Body;
    }

    internal sealed partial class ReportStore
    {
        private const string Match = " WHERE client=@p0 AND week=@p1 AND revision=@p2";

        internal ReviewSnapshot Review(string client, string week, int revision)
        {
            using (var db = Open())
            using (var tx = db.BeginTransaction(deferred:true))
                return Snapshot(tx,client,week,revision);
        }

        private static ReviewSnapshot Snapshot(SqliteTransaction tx,string client,string week,int revision)
        {
            var s = new ReviewSnapshot { Week = week };
            using (var cmd = Command(tx,"SELECT revision FROM Reports WHERE client=@p0 AND week=@p1 ORDER BY revision DESC",client,week))
            using (var rows = cmd.ExecuteReader())
                while (rows.Read()) s.Versions.Add(rows.GetInt32(0));
            if (!s.Versions.Contains(revision)) throw new InvalidDataException();
            var r = s.Report = WeeklyReport.Restore((string)One(tx,"SELECT payload FROM Reports"+Match,client,week,revision));
            s.State = One(tx,"SELECT review FROM Reports"+Match,client,week,revision) as string ?? r.Status;
            if (r.Status != "ready") return s;
            s.Body = r.Summary + "\r\n\r\n" + string.Join("\r\n",r.Observations.Select(o=>"• "+o)) +
                "\r\n\r\n" + r.Action;
            using (var cmd = Command(tx,"SELECT id,created,action,body,reason FROM ReviewEvents"+Match+" ORDER BY id",client,week,revision))
            using (var rows = cmd.ExecuteReader())
                while (rows.Read())
                {
                    s.Token = rows.GetInt64(0);
                    string action = rows.GetString(2);
                    s.Body = rows.GetString(3);
                    if (action=="Approve") s.ApprovedBody = s.Body;
                    else if (action=="Export") s.Exported = true;
                    else s.ApprovedBody = null;
                    s.Events.Add(new[]{rows.GetString(1),action,rows.IsDBNull(4) ? null : rows.GetString(4)});
                }
            return s;
        }

        // Acquire the write lock before checking freshness and keep it through file creation.
        internal void ApplyReview(ReviewSnapshot seen,string action,string body,string reason,string destination,bool confirmed)
        {
            using (var db = Open())
            using (var tx = db.BeginTransaction())
            {
                var r = seen.Report;
                var s = Snapshot(tx,r.Id,seen.Week,r.Revision);
                if (!s.Current || s.Report.Status!="ready" || s.Token!=seen.Token || s.State!=seen.State ||
                    r.Canonical()!=s.Report.Canonical() || string.IsNullOrWhiteSpace(body) || body.Length>12000 ||
                    (action!="Edit" && body!=s.Body)) throw new InvalidDataException();
                System.Xml.XmlConvert.VerifyXmlChars(body);
                string state = s.State;
                switch (action)
                {
                    case "Edit":
                        if (body==s.Body) throw new InvalidDataException();
                        state = state=="returned" || state=="revised" ? "revised" : "pending_review";
                        break;
                    case "Submit":
                        if (state!="revised") throw new InvalidDataException();
                        state="pending_review";
                        break;
                    case "Approve":
                    case "Return":
                        if (state!="pending_review") throw new InvalidDataException();
                        if (action=="Return" && (string.IsNullOrWhiteSpace(reason) || reason.Length>500))
                            throw new InvalidDataException();
                        state=action=="Approve" ? "approved" : "returned";
                        break;
                    case "Export":
                        if (!s.CanExport || (s.Exported && !confirmed) || string.IsNullOrWhiteSpace(destination) ||
                            !Path.IsPathRooted(destination) || !".docx".Equals(Path.GetExtension(destination),StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException();
                        break;
                    default: throw new InvalidDataException();
                }
                Execute(tx,"UPDATE Reports SET review=@p3"+Match,r.Id,s.Week,r.Revision,state);
                Execute(tx,@"INSERT INTO ReviewEvents(client,week,revision,action,body,reason)
                    VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",r.Id,s.Week,r.Revision,action,body,action=="Return"?reason.Trim():null);
                if (action=="Export")
                {
                    var bytes = Document(s);
                    var temp=Path.Combine(Path.GetDirectoryName(destination),Guid.NewGuid().ToString("N")+".tmp");
                    try
                    {
                        using (var stream = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        {
                            stream.Write(bytes,0,bytes.Length);
                            stream.Flush(true);
                        }
                        File.Move(temp,destination);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                }
                tx.Commit();
            }
        }

        private static byte[] Document(ReviewSnapshot s)
        {
            var r=s.Report;
            var m=r.Metrics;
            var inv=CultureInfo.InvariantCulture;
            Func<decimal?,string,string> number=(v,unit)=>v.HasValue?v.Value.ToString("F2",inv)+unit:"N/A";
            string end=DateTime.ParseExact(s.Week,"yyyy-MM-dd",inv).AddDays(6).ToString("yyyy-MM-dd",inv);
            var lines=new[]{
                "Weekly performance report",
                r.Name+" ("+r.Id+")   |   "+s.Week+" – "+end+"   |   v"+r.Revision,
                "Manager: "+r.Manager,
                "Performance",
                "Spend: "+number(r.Current[0]/100m," CAD")+"     Revenue: "+number(r.Current[3]/100m," CAD"),
                "Leads: "+r.Current[1]+"     Closes: "+r.Current[2],
                "Cost per lead: "+number(m[0]/100m," CAD")+"     Close rate: "+number(m[1],"%"),
                "ROAS: "+number(m[2],"")+"     Lead change: "+number(m[3],"%"),
                "Risk flags: "+(r.Flags.Length==0?"None":string.Join(", ",r.Flags)),
                "Reviewed commentary",s.Body
            };
            return WordPackage.Render(string.Join("\n",lines),0,3,9);
        }
    }
}
