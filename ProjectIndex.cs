using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Data.Sqlite;

namespace Your_Maid
{
    // Disposable project data lives outside the chat database. One file per project.
    internal sealed class ProjectIndex
    {
        internal sealed class Item
        {
            public string Path { get; set; }
            public string Relative { get; set; }
            public long Size { get; set; }
            public long Modified { get; set; }
            public long Cached { get; set; }
            public string Date => new DateTime(Modified, DateTimeKind.Utc).ToLocalTime().ToString("g");
        }

        internal readonly string Root, Database;
        internal readonly bool Recursive, Watch;
        internal const long MaxCache = 64L * 1024 * 1024;
        private static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".docx",".doc",".xlsx",".xls",".xlsm",".xlsb",".pdf",".txt",".csv",".tsv",".md" };

        internal ProjectIndex(string database, ChatHistory.Project project)
        {
            Database = database;
            Root = project.Folder;
            Recursive = project.IncludeSubs;
            Watch = project.Watch;
        }

        private SqliteConnection Open()
        {
            var db = new SqliteConnection(new SqliteConnectionStringBuilder {
                DataSource=Database, Pooling=false, DefaultTimeout=3
            }.ToString());
            try
            {
                db.Open();
                using (var cmd = db.CreateCommand())
                {
                    cmd.CommandText = @"PRAGMA auto_vacuum=FULL;
CREATE TABLE IF NOT EXISTS Documents(
 Path TEXT PRIMARY KEY, Size INTEGER NOT NULL, Modified INTEGER NOT NULL,
 Digest TEXT, Body TEXT, Bytes INTEGER NOT NULL DEFAULT 0, Used INTEGER NOT NULL DEFAULT 0);
CREATE INDEX IF NOT EXISTS CachedByUse ON Documents(Used,Bytes) WHERE Bytes>0;
CREATE TABLE IF NOT EXISTS Scope(Root TEXT, Recursive INTEGER);";
                    cmd.ExecuteNonQuery();
                }
                return db;
            }
            catch { db.Dispose(); throw; }
        }

        internal static bool Supported(FileInfo file) => Extensions.Contains(file.Extension);

        internal static bool Skipped(FileSystemInfo info) =>
            (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden |
                FileAttributes.System | FileAttributes.Offline)) != 0 || info.Name.StartsWith("~$");

        internal static bool FileError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is System.Security.SecurityException || ex is ArgumentException || ex is NotSupportedException;

        private bool Collect(DirectoryInfo folder, Dictionary<string, Item> found,
            CancellationToken token, Action<int> progress)
        {
            var stack = new Stack<DirectoryInfo>();
            stack.Push(folder);
            bool complete = true;
            while (stack.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var dir = stack.Pop();
                try
                {
                    if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    foreach (var info in dir.EnumerateFileSystemInfos())
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            if (Skipped(info)) continue;
                            if (info is DirectoryInfo child)
                            {
                                if (Recursive) stack.Push(child);
                                continue;
                            }
                            var file = (FileInfo)info;
                            if (!Extensions.Contains(file.Extension)) continue;
                            found[file.FullName] = new Item { Path=file.FullName, Size=file.Length,
                                Modified=file.LastWriteTimeUtc.Ticks };
                            if (found.Count % 100 == 0) progress?.Invoke(found.Count);
                        }
                        catch (Exception ex) when (FileError(ex)) { complete = false; }
                    }
                }
                catch (Exception ex) when (FileError(ex))
                {
                    if (dir == folder) throw;
                    complete = false;
                }
            }
            return complete;
        }

        // Enumerate without holding a database lock. Only changed metadata is written.
        internal bool Scan(CancellationToken token, Action<int> progress, string[] changed)
        {
            token.ThrowIfCancellationRequested();
            using (var db = Open())
            using (var cmd = db.CreateCommand())
            {
                token.ThrowIfCancellationRequested();
                cmd.CommandText = @"BEGIN IMMEDIATE;
DELETE FROM Documents WHERE NOT EXISTS (SELECT 1 FROM Scope WHERE Root=$root AND Recursive=$recursive);
DELETE FROM Scope;
INSERT INTO Scope VALUES($root,$recursive);
COMMIT;";
                cmd.Parameters.AddWithValue("$root", Root);
                cmd.Parameters.AddWithValue("$recursive", Recursive);
                cmd.ExecuteNonQuery();
                cmd.Parameters.Clear();
                var found = new Dictionary<string,Item>(StringComparer.Ordinal);
                var folder = new DirectoryInfo(Root);
                if (!folder.Exists || (folder.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new DirectoryNotFoundException();
                // Directory moves and missing watcher events require a full reconciliation.
                // For ordinary edits, stat only the changed paths, including both sides of a rename.
                if (changed != null)
                {
                    foreach (string path in changed)
                    {
                        token.ThrowIfCancellationRequested();
                        var file = new FileInfo(path);
                        if (file.Name.StartsWith("~$")) continue;
                        if (!Extensions.Contains(file.Extension) || Directory.Exists(path))
                        {
                            changed = null;
                            found.Clear();
                            break;
                        }
                        if (!file.Exists || Skipped(file)) continue;
                        var parent = file.Directory;
                        while (parent != null && !string.Equals(parent.FullName.TrimEnd('\\'),
                            folder.FullName.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        {
                            if (!Recursive || Skipped(parent)) { parent = null; break; }
                            parent = parent.Parent;
                        }
                        if (parent != null) found[path] = new Item { Path=path, Size=file.Length,
                            Modified=file.LastWriteTimeUtc.Ticks };
                    }
                }
                bool complete = changed != null || Collect(folder, found, token, progress);
                if (!Directory.Exists(Root)) throw new DirectoryNotFoundException();
                var removed = new List<string>();
                cmd.CommandText = "SELECT Path,Size,Modified FROM Documents";
                if (changed != null)
                {
                    var keys = new List<string>();
                    foreach (string path in changed)
                    {
                        string parameter = "$p" + keys.Count;
                        keys.Add(parameter);
                        cmd.Parameters.AddWithValue(parameter, path);
                    }
                    cmd.CommandText += " WHERE Path IN (" + string.Join(",", keys) + ")";
                }
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        token.ThrowIfCancellationRequested();
                        string path = r.GetString(0);
                        if (!found.TryGetValue(path, out var file)) removed.Add(path);
                        else if (file.Size == r.GetInt64(1) && file.Modified == r.GetInt64(2)) found.Remove(path);
                    }
                cmd.Parameters.Clear();
                token.ThrowIfCancellationRequested();
                using (var tx = db.BeginTransaction())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "DELETE FROM Documents WHERE Path=$path";
                    var key = cmd.Parameters.Add("$path",SqliteType.Text);
                    foreach (string path in removed)
                    {
                        token.ThrowIfCancellationRequested();
                        key.Value = path;
                        cmd.ExecuteNonQuery();
                    }
                    cmd.CommandText = "INSERT OR REPLACE INTO Documents(Path,Size,Modified) VALUES($path,$size,$modified)";
                    var size = cmd.Parameters.Add("$size",SqliteType.Integer);
                    var modified = cmd.Parameters.Add("$modified",SqliteType.Integer);
                    foreach (var file in found.Values)
                    {
                        token.ThrowIfCancellationRequested();
                        key.Value = file.Path;
                        size.Value = file.Size;
                        modified.Value = file.Modified;
                        cmd.ExecuteNonQuery();
                    }
                    token.ThrowIfCancellationRequested();
                    tx.Commit();
                }
                return complete;
            }
        }

        internal List<Item> Items()
        {
            var result = new List<Item>();
            using (var db = Open())
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = "SELECT Path,Size,Modified,Bytes FROM Documents ORDER BY Path COLLATE NOCASE";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var path = r.GetString(0);
                        result.Add(new Item { Path=path, Relative=path.Substring(Root.Length).TrimStart('\\','/'),
                            Size=r.GetInt64(1), Modified=r.GetInt64(2), Cached=r.GetInt64(3) });
                    }
            }
            return result;
        }

        internal void Clear()
        {
            using (var db = Open())
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = "UPDATE Documents SET Digest=NULL,Body=NULL,Bytes=0,Used=0 WHERE Bytes>0";
                cmd.ExecuteNonQuery();
            }
        }

        // Read manual attachments or scoped search candidates. Verify the fingerprint even if a program preserved timestamps.
        internal string Read(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!Preferences.CacheText) return DocumentReader.Read(path, token);
            string parsed = null;
            try
            {
                var info = new FileInfo(path);
                if (info.Length > 32L * 1024 * 1024 || Skipped(info))
                    return DocumentReader.Read(path, token);
                using (var db = Open())
                using (var cmd = db.CreateCommand())
                {
                    cmd.Parameters.AddWithValue("$path", info.FullName);
                    cmd.Parameters.AddWithValue("$size", info.Length);
                    cmd.Parameters.AddWithValue("$modified", info.LastWriteTimeUtc.Ticks);
                    const string match = " WHERE Path=$path AND Size=$size AND Modified=$modified";
                    cmd.CommandText = "SELECT 1 FROM Documents" + match;
                    if (cmd.ExecuteScalar() == null) return DocumentReader.Read(path, token);
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var sha = SHA256.Create())
                    {
                        string digest = Convert.ToBase64String(sha.ComputeHash(stream));
                        token.ThrowIfCancellationRequested();
                        cmd.Parameters.AddWithValue("$digest", digest);
                        cmd.CommandText = "SELECT Body,Used FROM Documents" + match + " AND Digest=$digest";
                        using (var row = cmd.ExecuteReader())
                        {
                            if (row.Read() && !row.IsDBNull(0))
                            {
                                parsed = row.GetString(0);
                                // Keep verifying the content digest but coalesce LRU touches for hot files.
                                long age = DateTime.UtcNow.Ticks - row.GetInt64(1);
                                if (age >= 0 && age < TimeSpan.TicksPerMinute) return parsed;
                            }
                        }
                        bool hit = parsed != null;
                        if (!hit) parsed = DocumentReader.Read(path, token);
                        token.ThrowIfCancellationRequested();
                        cmd.Parameters.AddWithValue("$time", DateTime.UtcNow.Ticks);
                        using (var tx = db.BeginTransaction())
                        {
                            cmd.Transaction = tx;
                            if (hit) cmd.CommandText = "UPDATE Documents SET Used=$time" + match;
                            else
                            {
                                cmd.Parameters.AddWithValue("$body", parsed);
                                cmd.Parameters.AddWithValue("$bytes", System.Text.Encoding.UTF8.GetByteCount(parsed));
                                cmd.CommandText = "UPDATE Documents SET Used=$time,Body=$body,Bytes=$bytes,Digest=$digest" + match;
                            }
                            cmd.ExecuteNonQuery();
                            if (hit) { tx.Commit(); return parsed; }
                            cmd.Parameters.Clear();
                            cmd.CommandText = "SELECT coalesce(sum(Bytes),0) FROM Documents WHERE Bytes>0";
                            while ((long)cmd.ExecuteScalar() > MaxCache)
                            {
                                cmd.CommandText = @"UPDATE Documents SET Body=NULL,Digest=NULL,Bytes=0,Used=0
                                    WHERE Path=(SELECT Path FROM Documents WHERE Bytes>0 ORDER BY Used LIMIT 1)";
                                cmd.ExecuteNonQuery();
                                cmd.CommandText = "SELECT coalesce(sum(Bytes),0) FROM Documents WHERE Bytes>0";
                            }
                            tx.Commit();
                        }
                    }
                }
                return parsed;
            }
            catch (Exception ex) when (ex is SqliteException || ex is IOException || ex is UnauthorizedAccessException)
            {
                // Files already open for editing may not allow a stable snapshot. Bypass the cache.
                return parsed ?? DocumentReader.Read(path, token);
            }
        }
    }
}
