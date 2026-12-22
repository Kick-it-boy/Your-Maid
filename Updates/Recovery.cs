using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Your_Maid.Updates
{
    internal static partial class Updater
    {
        private const string Pending = ".maid-pending";
        private static readonly string[] Recovered = {
            "上次更新意外中断，已恢复到原版本。", "The interrupted update was rolled back.",
            "更新が中断されたため、以前のバージョンを復元しました。",
            "Se restauró la versión anterior tras una actualización interrumpida.",
            "La version précédente a été restaurée après une mise à jour interrompue." };
        private static void Durable(string path, byte[] data)
        {
            using (var f = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                f.Write(data,0,data.Length);
                f.Flush(true);
            }
        }

        private static string DigestFile(string path)
        {
            if (!File.Exists(path)) return "-";
            using (var f = File.OpenRead(path))
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }

        private sealed partial class Transaction
        {
            private bool pending;
            internal Transaction(string folder = null)
            {
                Folder = folder ?? Path.Combine(Root,".maid-rollback-" + Guid.NewGuid().ToString("N"));
            }

            private void Journal(UpdateManifest old, UpdateManifest next, byte[] installed, byte[] target)
            {
                var rows = new List<string>();
                foreach (var c in changes)
                {
                    string path = c.Destination.Substring(Root.Length).Replace('\\','/');
                    string before = c.Backup == null ? "-" : path == Baseline ? UpdateFormat.Digest(installed) : old.Files[path].Sha256;
                    string after = c.Prepared == null ? "-" : path == Baseline ? UpdateFormat.Digest(target) : next.Files[path].Sha256;
                    rows.Add(before + "\t" + after + "\t" + path);
                }
                byte[] bytes = Encoding.UTF8.GetBytes(string.Join("\n",rows));
                Durable(Path.Combine(Folder,"backup.tsv"),bytes);
                string temp = Path.Combine(Folder,"marker");
                Durable(temp,Encoding.ASCII.GetBytes(Path.GetFileName(Folder) + "\n" + UpdateFormat.Digest(bytes)));
                File.Move(temp,Destination(Pending));
                pending = true;
            }

            internal void Complete()
            {
                if (!pending) return;
                File.Move(Destination(Pending),Path.Combine(Folder,"marker"));
                pending = false;
            }

            // A power loss during recovery can leave any suffix of this list already restored.
            internal static void Recover()
            {
                var marker = Encoding.ASCII.GetString(Read(Destination(Pending),128)).Split('\n');
                if (marker.Length != 2 || !System.Text.RegularExpressions.Regex.IsMatch(marker[0],
                    @"\A\.maid-rollback-[0-9a-f]{32}\z")) throw new InvalidDataException();
                var tx = new Transaction(Destination(marker[0]));
                var bytes = Read(Destination(marker[0]+"/backup.tsv"),2*1024*1024);
                if (UpdateFormat.Digest(bytes) != marker[1]) throw new InvalidDataException();
                var lines = Encoding.UTF8.GetString(bytes).Split('\n');
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i=0;i<lines.Length;i++)
                {
                    var row = lines[i].Split('\t');
                    if (row.Length != 3 || !seen.Add(row[2])) throw new InvalidDataException();
                    string path = row[2];
                    if (path != Baseline && UpdateFormat.Component(path) == "updater") throw new InvalidDataException();
                    string before = row[0], after = row[1];
                    if (before == after || ((path == App || path == Baseline) && (before == "-" || after == "-")))
                        throw new InvalidDataException();
                    var c = new Change {
                        Destination = Destination(path),
                        Backup = before == "-" ? null : Destination(marker[0]+"/"+i+".old"),
                        Prepared = after == "-" ? null : Destination(marker[0]+"/"+i+".new")
                    };
                    string current = DigestFile(c.Destination);
                    if (current != before) {
                        if (current != after && current != "-") throw new InvalidDataException();
                        if (c.Backup != null && DigestFile(c.Backup) != before) throw new InvalidDataException();
                        c.Applied = true;
                    }
                    tx.changes.Add(c);
                }
                if (!seen.Contains(App) || !seen.Contains(Baseline)) throw new InvalidDataException();
                tx.pending = true;
                if (!tx.Rollback()) throw new IOException();
                tx.Cleanup();
            }
        }
    }
}
