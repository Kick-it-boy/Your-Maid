using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Data.Sqlite;

namespace Your_Maid
{
    internal sealed partial class ChatHistory
    {
        internal sealed class Usage
        {
            internal long Chats, Messages, Database, Indexes, Cached;
        }

        // Storage operations never use the live window's SQLite connection on worker threads.
        private static SqliteConnection Connect(string path, bool writable)
        {
            var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource = path, Pooling = false, DefaultTimeout = 4,
                Mode = writable ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly
            }.ToString());
            try { connection.Open(); return connection; }
            catch { connection.Dispose(); throw; }
        }

        internal Usage Measure(bool clearCache)
        {
            var usage = new Usage { Database = new FileInfo(databasePath).Length };
            var paths = new List<string>();
            using (var storage = Connect(databasePath,false))
            using (var cmd = storage.CreateCommand())
            {
                cmd.CommandText = "SELECT count(*) FROM Conversations";
                usage.Chats = (long)cmd.ExecuteScalar();
                cmd.CommandText = "SELECT count(*) FROM Messages";
                usage.Messages = (long)cmd.ExecuteScalar();
                cmd.CommandText = "SELECT Id FROM Projects WHERE Id>0";
                using (var rows = cmd.ExecuteReader())
                    while (rows.Read()) paths.Add(databasePath + ".files." + rows.GetInt64(0));
            }
            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;
                using (var storage = Connect(path,clearCache))
                using (var cmd = storage.CreateCommand())
                {
                    if (clearCache)
                    {
                        cmd.CommandText = "UPDATE Documents SET Digest=NULL,Body=NULL,Bytes=0,Used=0 WHERE Bytes>0";
                        cmd.ExecuteNonQuery();
                    }
                    cmd.CommandText = "SELECT COALESCE(sum(Bytes),0) FROM Documents";
                    usage.Cached += (long)cmd.ExecuteScalar();
                }
                usage.Indexes += new FileInfo(path).Length;
            }
            return usage;
        }

        internal void EraseHistory()
        {
            using (var cmd = db.CreateCommand())
            using (var tx = db.BeginTransaction())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"DELETE FROM Messages; DELETE FROM Conversations; UPDATE Projects SET ActiveId=0;";
                cmd.ExecuteNonQuery();
                tx.Commit();
                conversation = 0;
            }
        }

        internal void Compact()
        {
            using (var storage = Connect(databasePath,true))
            using (var cmd = storage.CreateCommand())
            {
                cmd.CommandText = "VACUUM";
                cmd.ExecuteNonQuery();
            }
        }

        internal enum ExportScope { Current, Project, All }

        internal void Export(string destination, ExportScope scope, bool json)
        {
            string target = Path.GetFullPath(destination);
            if (!string.Equals(Path.GetExtension(target),json ? ".json" : ".txt",StringComparison.OrdinalIgnoreCase)
                || string.Equals(target,databasePath,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(target, Preferences.FileName, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Invalid export path");
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None),
                    new UTF8Encoding(!json)))
                using (var storage = Connect(databasePath,false))
                using (var cmd = storage.CreateCommand())
                {
                    cmd.CommandText = @"SELECT p.Name,c.Id,c.Title,m.CreatedUtc,m.Role,m.Content,m.DisplayText,m.State
 FROM Conversations c JOIN Projects p ON p.Id=c.ProjectId JOIN Messages m ON m.ConversationId=c.Id
 WHERE $scope=2 OR (c.ProjectId=$project AND ($scope=1 OR c.Id=$id))
 ORDER BY p.Id,c.Id,m.Id";
                    cmd.Parameters.AddWithValue("$scope",(int)scope);
                    cmd.Parameters.AddWithValue("$project",ProjectId);
                    cmd.Parameters.AddWithValue("$id",Current);
                    var serializer = new JavaScriptSerializer();
                    long last = -1;
                    if (json) output.WriteLine("[");
                    using (var row = cmd.ExecuteReader())
                    while (row.Read())
                    {
                        string project = row.GetString(0);
                        if (project.Length == 0) project = L10n.Get("General");
                        long id = row.GetInt64(1);
                        string title = row.GetString(2), time = row.GetString(3), role = row.GetString(4);
                        string content = row.GetString(5), display = row.IsDBNull(6) ? null : row.GetString(6);
                        string state = row.GetString(7);
                        if (state == "pending") state = "interrupted";
                        var evidence = role == "assistant" ? ChatWindow.Decode(display) : null;
                        string text = role == "user" ? display ?? content : content;
                        if (json)
                        {
                            if (last != -1) output.WriteLine(",");
                            output.Write(serializer.Serialize(new { project, conversationId=id, title,
                                utc=time.Replace(' ','T')+"Z", role, text, state, sources=evidence }));
                        }
                        else
                        {
                            if (last != id) output.WriteLine("\n=== " + project + " / " + title + " ===");
                            output.WriteLine("\n" + time + " UTC · " + L10n.Get(role == "user" ? "You" : "Title"));
                            output.WriteLine(text);
                            if (state == "interrupted" || state == "stopped" || state == "timeout")
                                output.WriteLine(L10n.Get(state == "stopped" ? "Stopped" :
                                    state == "timeout" ? "Timeout" : "Interrupted"));
                            if (evidence != null)
                            {
                                output.WriteLine(L10n.Get(evidence.WebUrls != null ? "WebReferences" : evidence.Names.Length == 0 ? "NoSources" :
                                    evidence.Manual ? "AttachmentSources" : "ProjectSources"));
                                for (int i=0; i<evidence.Names.Length; i++)
                                    output.WriteLine($"[{i+1}] " + evidence.Names[i] + " · " +
                                        (evidence.WebUrls?[i] ?? L10n.Get(evidence.Excerpts[i] ? "SourcePart" : "SourceFull")));
                                if (evidence.Partial) output.WriteLine(L10n.Get("LimitedSearch"));
                            }
                        }
                        last = id;
                    }
                    if (last == -1) throw new InvalidOperationException(L10n.Get("NothingExport"));
                    if (json) output.WriteLine("\n]");
                }
                if (File.Exists(target)) File.Replace(temp,target,null);
                else File.Move(temp,target);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
