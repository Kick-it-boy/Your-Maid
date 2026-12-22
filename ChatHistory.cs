using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace Your_Maid
{
    // SQLite is provided by Windows. Keep one connection per open chat window.
    internal sealed partial class ChatHistory : IDisposable
    {
        internal static readonly string DefaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Your-Maid", "Data", "YourMaid.db");

        internal sealed class Turn
        {
            internal long Id;
            internal string Question, Display, Answer, State, Evidence;
            internal bool HasFiles;
        }

        private readonly SqliteConnection db;
        private readonly string databasePath;
        private long conversation;
        internal long Current => conversation;

        internal sealed class Entry
        {
            public long Id { get; set; }
            public string Title { get; set; }
            public bool Active { get; set; }
        }

        internal ChatHistory(string path)
        {
            databasePath = path;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            db = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource = path, Pooling = false, DefaultTimeout = 1
            }.ToString());
            try
            {
                db.Open();
                using (var cmd = db.CreateCommand())
                {
                    cmd.CommandText = "PRAGMA user_version";
                    long version = (long)cmd.ExecuteScalar();
                    if (version > 4) throw new InvalidDataException("Unsupported history version");
                    if (version == 0)
                    {
                        cmd.CommandText = @"
BEGIN IMMEDIATE;
CREATE TABLE IF NOT EXISTS Conversations(
 Id INTEGER PRIMARY KEY, Title TEXT NOT NULL, UpdatedUtc TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS Messages(
 Id INTEGER PRIMARY KEY, ConversationId INTEGER NOT NULL REFERENCES Conversations(Id),
 Role TEXT NOT NULL CHECK(Role IN ('user','assistant')),
 Content TEXT NOT NULL, DisplayText TEXT, HasFiles INTEGER NOT NULL DEFAULT 0,
 QuestionId INTEGER UNIQUE REFERENCES Messages(Id), State TEXT NOT NULL,
 CreatedUtc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
CREATE INDEX IF NOT EXISTS HistoryPage ON Messages(ConversationId,Role,Id);
PRAGMA user_version=1;
COMMIT;";
                        cmd.ExecuteNonQuery();
                    }
                    if (version < 2)
                    {
                        cmd.CommandText = @"
BEGIN IMMEDIATE;
CREATE TABLE IF NOT EXISTS ChatSelection (Slot INTEGER PRIMARY KEY CHECK(Slot=1), ActiveId INTEGER NOT NULL);
INSERT OR IGNORE INTO ChatSelection VALUES(1,COALESCE((SELECT Id FROM Conversations ORDER BY UpdatedUtc DESC,Id DESC LIMIT 1),0));
CREATE INDEX IF NOT EXISTS ConversationMessages ON Messages(ConversationId,Id);
PRAGMA user_version=2;
COMMIT;";
                        cmd.ExecuteNonQuery();
                    }
                    if (version < 3) MigrateProjects();
                    if (version < 4)
                    {
                        cmd.CommandText = @"BEGIN IMMEDIATE;
ALTER TABLE Projects ADD COLUMN IncludeSubs INTEGER NOT NULL DEFAULT 1;
ALTER TABLE Projects ADD COLUMN Watch INTEGER NOT NULL DEFAULT 1;
PRAGMA user_version=4;
COMMIT;";
                        cmd.ExecuteNonQuery();
                    }
                    cmd.CommandText = "SELECT ProjectId FROM CurrentProject WHERE Slot=1";
                    LoadProject((long)cmd.ExecuteScalar());
                }
            }
            catch { db.Dispose(); throw; }
        }

        // Commit the question and pending reply together, before starting inference.
        internal long Begin(string question, string display, bool hasFiles)
        {
            using (var tx = db.BeginTransaction())
            using (var cmd = db.CreateCommand())
            {
                cmd.Transaction = tx;
                long id = conversation;
                if (id == 0)
                {
                    cmd.CommandText = @"INSERT INTO Conversations(Title,UpdatedUtc,ProjectId)
                        VALUES(substr($text,1,20),CURRENT_TIMESTAMP,$project); SELECT last_insert_rowid();";
                    cmd.Parameters.AddWithValue("$project", ProjectId);
                    cmd.Parameters.AddWithValue("$text", question);
                    id = (long)cmd.ExecuteScalar();
                }
                cmd.Parameters.Clear();
                cmd.CommandText = "SELECT 1 FROM Conversations WHERE Id=$id AND ProjectId=$project";
                cmd.Parameters.AddWithValue("$id", id);
                cmd.Parameters.AddWithValue("$project", ProjectId);
                if (cmd.ExecuteScalar() == null) throw new InvalidDataException("Conversation missing");
                cmd.Parameters.Clear();
                cmd.CommandText = @"
UPDATE Projects SET ActiveId=$id WHERE Id=$project;
UPDATE Conversations SET UpdatedUtc=strftime('%Y-%m-%d %H:%M:%f','now') WHERE Id=$id;
INSERT INTO Messages(ConversationId,Role,Content,DisplayText,HasFiles,State)
 VALUES($id,'user',$text,$display,$files,'complete');
INSERT INTO Messages(ConversationId,Role,Content,QuestionId,State)
 VALUES($id,'assistant','',last_insert_rowid(),'pending');
SELECT last_insert_rowid();";
                cmd.Parameters.AddWithValue("$id", id);
                cmd.Parameters.AddWithValue("$project", ProjectId);
                cmd.Parameters.AddWithValue("$text", question);
                cmd.Parameters.AddWithValue("$display", display);
                cmd.Parameters.AddWithValue("$files", hasFiles);
                var reply = (long)cmd.ExecuteScalar();
                tx.Commit();
                conversation = id;
                return reply;
            }
        }

        internal void Save(long reply, string display, string answer, string state) =>
            SaveWithEvidence(reply, display, answer, state, null);

        internal void SaveWithEvidence(long reply, string display, string answer, string state, string evidence)
        {
            using (var cmd = db.CreateCommand())
            {
                // Update the attachment description as soon as excerpt selection is known.
                cmd.CommandText = @"UPDATE Messages SET DisplayText=$display
 WHERE Id=(SELECT QuestionId FROM Messages WHERE Id=$reply AND ConversationId=$current) AND DisplayText<>$display;
UPDATE Messages SET Content=$answer, State=$state, DisplayText=$evidence WHERE Id=$reply AND ConversationId=$current AND State='pending';";
                cmd.Parameters.AddWithValue("$current", conversation);
                cmd.Parameters.AddWithValue("$evidence", (object)evidence ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$reply", reply);
                cmd.Parameters.AddWithValue("$display", display);
                cmd.Parameters.AddWithValue("$answer", answer);
                cmd.Parameters.AddWithValue("$state", state);
                cmd.ExecuteNonQuery();
            }
        }

        internal List<Turn> Read(long before, int count, bool contextOnly = false)
        {
            var result = new List<Turn>();
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = @"SELECT q.Id,q.Content,q.DisplayText,q.HasFiles,a.Content,a.State,a.DisplayText
 FROM Messages q JOIN Messages a ON a.QuestionId=q.Id
 WHERE q.ConversationId=$id AND EXISTS(SELECT 1 FROM Conversations WHERE Id=$id AND ProjectId=$project) AND q.Role='user' AND q.Id<$before
 AND ($all OR (q.HasFiles=0 AND a.State='complete'))
 ORDER BY q.Id DESC LIMIT $count";
                cmd.Parameters.AddWithValue("$project", ProjectId);
                cmd.Parameters.AddWithValue("$id", conversation);
                cmd.Parameters.AddWithValue("$before", before);
                cmd.Parameters.AddWithValue("$count", count);
                cmd.Parameters.AddWithValue("$all", !contextOnly);
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) result.Add(new Turn {
                        Id = r.GetInt64(0), Question = r.GetString(1), Display = r.GetString(2),
                        HasFiles = r.GetBoolean(3), Answer = r.GetString(4), State = r.GetString(5),
                        Evidence = r.IsDBNull(6) ? null : r.GetString(6)
                    });
            }
            result.Reverse();
            return result;
        }

        internal void Select(long id)
        {
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = @"UPDATE Projects SET ActiveId=$id WHERE Id=$project
                    AND ($id=0 OR EXISTS(SELECT 1 FROM Conversations WHERE Id=$id AND ProjectId=$project))";
                cmd.Parameters.AddWithValue("$project", ProjectId);
                cmd.Parameters.AddWithValue("$id", id);
                if (cmd.ExecuteNonQuery() != 1) return;
                conversation = id;
            }
        }

        internal void Rename(long id, string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return;
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = "UPDATE Conversations SET Title=$title WHERE Id=$id AND ProjectId=$project";
                cmd.Parameters.AddWithValue("$project", ProjectId);
                cmd.Parameters.AddWithValue("$title", title.Trim());
                cmd.Parameters.AddWithValue("$id", id);
                cmd.ExecuteNonQuery();
            }
        }

        internal void Delete(long id)
        {
            using (var tx = db.BeginTransaction())
            using (var cmd = db.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"DELETE FROM Messages WHERE ConversationId=$id AND EXISTS(
                        SELECT 1 FROM Conversations WHERE Id=$id AND ProjectId=$project);
                    DELETE FROM Conversations WHERE Id=$id AND ProjectId=$project;
                    UPDATE Projects SET ActiveId=0 WHERE Id=$project AND ActiveId=$id;";
                cmd.Parameters.AddWithValue("$project", ProjectId);
                cmd.Parameters.AddWithValue("$id", id);
                cmd.ExecuteNonQuery();
                tx.Commit();
                if (conversation == id) conversation = 0;
            }
        }

        internal List<Entry> ListChats() => Query(db, ProjectId, conversation, "", default(System.Threading.CancellationToken));

        // Use a separate read connection so a long full-text scan never blocks the dispatcher.
        internal List<Entry> Search(string text, System.Threading.CancellationToken cancel)
        {
            var options = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false, Mode = SqliteOpenMode.ReadOnly, DefaultTimeout = 1 };
            using (var reader = new SqliteConnection(options.ToString()))
            {
                reader.Open();
                reader.CreateFunction<string, bool>("matches", value => cancel.IsCancellationRequested ||
                    (value != null && value.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0));
                return Query(reader, ProjectId, conversation, text, cancel);
            }
        }

        private static List<Entry> Query(SqliteConnection connection, long project, long current, string text,
            System.Threading.CancellationToken cancel)
        {
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT Id,Title FROM Conversations c WHERE c.ProjectId=$project " +
                    (text.Length == 0 ? "" : @"AND (matches(Title) OR EXISTS(
                        SELECT 1 FROM Messages m WHERE m.ConversationId=c.Id AND (matches(m.Content) OR matches(m.DisplayText)))) ") +
                    "ORDER BY UpdatedUtc DESC, Id DESC";
                cmd.Parameters.AddWithValue("$project", project);
                var result = new List<Entry>();
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        cancel.ThrowIfCancellationRequested();
                        long id = r.GetInt64(0);
                        result.Add(new Entry { Id = id, Title = r.GetString(1), Active = id == current });
                    }
                return result;
            }
        }

        public void Dispose() => db.Dispose();
    }
}
