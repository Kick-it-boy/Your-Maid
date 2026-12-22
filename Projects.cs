using System.Collections.Generic;
using System.IO;

namespace Your_Maid
{
    internal sealed partial class ChatHistory
    {
        internal sealed class Project
        {
            public long Id { get; set; }
            public string Name { get; set; }
            public string Folder { get; set; }
            public string Instructions { get; set; }
            public bool IncludeSubs { get; set; }
            public bool Watch { get; set; }
            public string Label => Id == 0 ? L10n.Get("General") : Name;
        }

        internal string IndexPath => databasePath + ".files." + ProjectId;
        internal Project ActiveProject { get; private set; }
        internal long ProjectId => ActiveProject.Id;

        private void MigrateProjects()
        {
            using (var cmd = db.CreateCommand())
            {
                // Project zero owns all pre-existing chats and remembers their last selection.
                cmd.CommandText = @"
BEGIN IMMEDIATE;
CREATE TABLE Projects(Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Folder TEXT NOT NULL,
 Instructions TEXT NOT NULL, ActiveId INTEGER NOT NULL DEFAULT 0);
INSERT INTO Projects SELECT 0,'','','',ActiveId FROM ChatSelection WHERE Slot=1;
ALTER TABLE Conversations ADD COLUMN ProjectId INTEGER NOT NULL DEFAULT 0;
CREATE INDEX ChatsByProject ON Conversations(ProjectId, UpdatedUtc DESC, Id DESC);
CREATE TABLE CurrentProject(Slot INTEGER PRIMARY KEY CHECK(Slot=1), ProjectId INTEGER NOT NULL);
INSERT INTO CurrentProject VALUES(1,0);
DROP TABLE ChatSelection;
PRAGMA user_version=3;
COMMIT;";
                cmd.ExecuteNonQuery();
            }
        }

        internal List<Project> Projects()
        {
            var list = new List<Project>();
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = "SELECT Id,Name,Folder,Instructions FROM Projects ORDER BY Id";
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) list.Add(new Project { Id = r.GetInt64(0), Name = r.GetString(1),
                        Folder = r.GetString(2), Instructions = r.GetString(3) });
            }
            return list;
        }

        internal void LoadProject(long id)
        {
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = @"SELECT Name,Folder,Instructions,IncludeSubs,Watch,COALESCE(
                    (SELECT Id FROM Conversations WHERE Id=p.ActiveId AND ProjectId=p.Id),0)
                    FROM Projects p WHERE p.Id=$id";
                cmd.Parameters.AddWithValue("$id", id);
                Project project;
                long selected;
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) throw new InvalidDataException("Project missing");
                    project = new Project { Id=id, Name=r.GetString(0), Folder=r.GetString(1), Instructions=r.GetString(2),
                        IncludeSubs=r.GetBoolean(3), Watch=r.GetBoolean(4) };
                    selected = r.GetInt64(5);
                }
                cmd.CommandText = "UPDATE CurrentProject SET ProjectId=$id WHERE Slot=1 AND ProjectId<>$id";
                cmd.ExecuteNonQuery();
                ActiveProject = project;
                conversation = selected;
            }
        }

        internal long SaveProject(long id, string name, string folder, string instructions, bool subs, bool watch)
        {
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = id == 0
                    ? @"INSERT INTO Projects(Name,Folder,Instructions,IncludeSubs,Watch) VALUES($name,$folder,$instructions,$subs,$watch);
                        SELECT last_insert_rowid();"
                    : @"UPDATE Projects SET Name=$name,Folder=$folder,Instructions=$instructions,IncludeSubs=$subs,Watch=$watch WHERE Id=$id;
                        SELECT $id;";
                if (id != 0) cmd.Parameters.AddWithValue("$id", id);
                cmd.Parameters.AddWithValue("$subs", subs);
                cmd.Parameters.AddWithValue("$watch", watch);
                cmd.Parameters.AddWithValue("$name", name.Trim());
                cmd.Parameters.AddWithValue("$folder", folder);
                cmd.Parameters.AddWithValue("$instructions", instructions.Trim());
                return (long)cmd.ExecuteScalar();
            }
        }
    }
}
