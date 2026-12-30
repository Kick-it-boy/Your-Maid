using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Microsoft.Data.Sqlite;

namespace Your_Maid
{
    internal sealed class ReportPage
    {
        internal readonly List<string> Weeks = new List<string>();
        internal readonly List<WeeklyReport> Rows = new List<WeeklyReport>();
        internal readonly Dictionary<string,string> States = new Dictionary<string,string>();
        internal string Week;
        internal bool HasDemo;
    }

    internal sealed class ImportResult
    {
        internal string Week, Error;
        internal int Added, Skipped;
    }

    internal sealed partial class ReportStore
    {
        private readonly string path;
        internal static ReportStore ForChat(string chatPath)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(chatPath));
            string name = chatPath == ChatHistory.DefaultPath ? "automation.db" : Path.GetFileName(chatPath) + ".automation.db";
            return new ReportStore(Path.Combine(folder,name));
        }

        internal ReportStore(string databasePath)
        {
            path = databasePath;
        }

        // Every operation owns its connection, including reads on background threads.
        private SqliteConnection Open()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var db = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource = path, Pooling = false, DefaultTimeout = 4, ForeignKeys = true
            }.ToString());
            try
            {
                db.Open();
                using (var command = db.CreateCommand())
                {
                    command.CommandText = "PRAGMA user_version";
                    long version = (long)command.ExecuteScalar();
                    if (version > 2) throw new InvalidDataException("Database");
                    if (version == 0)
                    {
                        using (var tx = db.BeginTransaction())
                        {
                            Execute(tx,@"CREATE TABLE IF NOT EXISTS Batches(
                                id TEXT PRIMARY KEY, week TEXT NOT NULL, generated TEXT NOT NULL, demo INTEGER NOT NULL);
                            CREATE TABLE IF NOT EXISTS Reports(
                                client TEXT NOT NULL, week TEXT NOT NULL, revision INTEGER NOT NULL,
                                payload TEXT NOT NULL, review TEXT, PRIMARY KEY(client,week,revision));
                            CREATE INDEX IF NOT EXISTS ByWeek ON Reports(week,client,revision);
                            CREATE TABLE IF NOT EXISTS Members(
                                batch TEXT NOT NULL REFERENCES Batches(id) ON DELETE CASCADE,
                                client TEXT NOT NULL, week TEXT NOT NULL, revision INTEGER NOT NULL,
                                PRIMARY KEY(batch,client),
                                FOREIGN KEY(client,week,revision) REFERENCES Reports(client,week,revision));
                            CREATE INDEX IF NOT EXISTS ByVersion ON Members(client,week,revision);
                            CREATE TABLE IF NOT EXISTS Imports(
                                id INTEGER PRIMARY KEY, created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                                batch TEXT, demo INTEGER NOT NULL, result TEXT NOT NULL, added INTEGER NOT NULL, skipped INTEGER NOT NULL);
                            PRAGMA user_version=1;");
                            tx.Commit();
                        }
                    }
                    if (version < 2)
                    using (var tx = db.BeginTransaction())
                    {
                        Execute(tx,@"CREATE TABLE IF NOT EXISTS ReviewEvents(
                            id INTEGER PRIMARY KEY AUTOINCREMENT, client TEXT NOT NULL, week TEXT NOT NULL,
                            revision INTEGER NOT NULL, created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                            action TEXT NOT NULL, body TEXT NOT NULL, reason TEXT,
                            FOREIGN KEY(client,week,revision) REFERENCES Reports(client,week,revision) ON DELETE CASCADE);
                            CREATE INDEX IF NOT EXISTS ReviewHistory ON ReviewEvents(client,week,revision,id);
                            PRAGMA user_version=2;");
                        tx.Commit();
                    }
                }
                return db;
            }
            catch { db.Dispose(); throw; }
        }

        private static SqliteCommand Command(SqliteTransaction tx, string sql, params object[] values)
        {
            var cmd = tx.Connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("@p"+i, values[i] ?? DBNull.Value);
            return cmd;
        }

        private static void Execute(SqliteTransaction tx, string sql, params object[] values)
        {
            using (var cmd = Command(tx,sql,values)) cmd.ExecuteNonQuery();
        }

        private static object One(SqliteTransaction tx, string sql, params object[] values)
        {
            using (var cmd = Command(tx,sql,values)) return cmd.ExecuteScalar();
        }

        internal ImportResult Import(string file, bool demo)
            => ImportCore(() => ReportBatch.Load(file),demo);

        internal ImportResult ImportRemote(ReportBatch incoming)
            => ImportCore(() => incoming,false);

        private ImportResult ImportCore(Func<ReportBatch> load, bool demo)
        {
            using (var db = Open())
            {
                ReportBatch batch = null;
                string error;
                try
                {
                    batch = load();
                    using (var tx = db.BeginTransaction())
                    {
                        var result = Save(tx,batch,demo);
                        Log(tx,batch.Id,demo,"OK",result.Added,result.Skipped);
                        tx.Commit();
                        return result;
                    }
                }
                catch (InvalidDataException ex)
                {
                    switch (ex.Message)
                    {
                        case "Schema": case "TooBig": case "Week": case "Duplicate":
                        case "Conflict": case "Metrics": case "Batch": error = ex.Message; break;
                        default: error = "Invalid"; break;
                    }
                }
                catch (XmlException) { error = "Invalid"; }
                catch (DecoderFallbackException) { error = "Invalid"; }
                catch (IOException) { error = "File"; }
                catch (UnauthorizedAccessException) { error = "File"; }
                // Record a safe failure code only after the write transaction has rolled back.
                using (var tx = db.BeginTransaction())
                {
                    Log(tx,batch?.Id,demo,error,0,0);
                    tx.Commit();
                }
                return new ImportResult { Error = error };
            }
        }

        private static void Log(SqliteTransaction tx, string id, bool demo, string result, int added, int skipped) =>
            Execute(tx,"INSERT INTO Imports(batch,demo,result,added,skipped) VALUES(@p0,@p1,@p2,@p3,@p4)",
                id,demo,result,added,skipped);

        private static ImportResult Save(SqliteTransaction tx, ReportBatch batch, bool demo)
        {
            var result = new ImportResult { Week = batch.Week };
            var week = (string)One(tx,"SELECT week FROM Batches WHERE id=@p0",batch.Id);
            if (week == null)
                Execute(tx,"INSERT INTO Batches VALUES(@p0,@p1,@p2,@p3)",batch.Id,batch.Week,batch.Generated,demo);
            else
            {
                if (week != batch.Week) throw new InvalidDataException("Week");
                if ((long)One(tx,"SELECT COUNT(*) FROM Members WHERE batch=@p0",batch.Id) != batch.Reports.Count)
                    throw new InvalidDataException("Batch");
                // Ordinary imports are never demoted to disposable demo data.
                if (!demo) Execute(tx,"UPDATE Batches SET demo=0 WHERE id=@p0",batch.Id);
            }

            foreach (var r in batch.Reports)
            {
                if (week != null && One(tx,"SELECT 1 FROM Members WHERE batch=@p0 AND client=@p1 AND revision=@p2",
                    batch.Id,r.Id,r.Revision) == null) throw new InvalidDataException("Batch");
                var saved = (string)One(tx,"SELECT payload FROM Reports WHERE client=@p0 AND week=@p1 AND revision=@p2",
                    r.Id,batch.Week,r.Revision);
                var payload = r.Canonical();
                if (saved != null)
                {
                    if (saved != payload) throw new InvalidDataException("Conflict");
                    result.Skipped++;
                }
                else
                {
                    Execute(tx,"INSERT INTO Reports VALUES(@p0,@p1,@p2,@p3,@p4)",
                        r.Id,batch.Week,r.Revision,payload,r.Status == "ready" ? "pending_review" : null);
                    result.Added++;
                }
                if (week == null) Execute(tx,"INSERT INTO Members VALUES(@p0,@p1,@p2,@p3)",
                    batch.Id,r.Id,batch.Week,r.Revision);
            }
            return result;
        }

        internal ReportPage Read(string week)
        {
            using (var db = Open())
            using (var tx = db.BeginTransaction(deferred:true))
            {
                var page = new ReportPage { HasDemo = One(tx,"SELECT 1 FROM Imports WHERE demo=1 LIMIT 1") != null };
                using (var cmd = Command(tx,"SELECT DISTINCT week FROM Reports ORDER BY week DESC"))
                using (var reader = cmd.ExecuteReader())
                    while (reader.Read()) page.Weeks.Add(reader.GetString(0));
                page.Week = page.Weeks.Contains(week) ? week : page.Weeks.FirstOrDefault();
                if (page.Week != null)
                {
                    using (var cmd = Command(tx,@"SELECT payload,review FROM Reports r WHERE week=@p0 AND revision=(
                        SELECT MAX(revision) FROM Reports WHERE week=r.week AND client=r.client) ORDER BY client",page.Week))
                    using (var reader = cmd.ExecuteReader())
                        while (reader.Read())
                        {
                            var row = WeeklyReport.Restore(reader.GetString(0));
                            page.Rows.Add(row);
                            page.States[row.Id] = reader.IsDBNull(1) ? row.Status : reader.GetString(1);
                        }
                }
                tx.Commit();
                return page;
            }
        }

        internal void ClearDemo()
        {
            using (var db = Open())
            using (var tx = db.BeginTransaction())
            {
                Execute(tx,@"DELETE FROM Batches WHERE demo=1;
                    DELETE FROM Reports WHERE NOT EXISTS (SELECT 1 FROM Members m WHERE
                        m.client=Reports.client AND m.week=Reports.week AND m.revision=Reports.revision);
                    DELETE FROM Imports WHERE demo=1;");
                tx.Commit();
            }
        }
    }
}
