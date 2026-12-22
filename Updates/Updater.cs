using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace Your_Maid.Updates
{
    // Runs beside the installed application. No command line argument specifies a destination.
    internal static partial class Updater
    {
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private const string App = "Your-Maid.exe", Baseline = "update-manifest.json";
        private static readonly string[] Incomplete = {
            "本地文件缺失或损坏，未安装更新。请使用完整安装包修复。",
            "Local files are missing or damaged. The update was not installed. Repair with the full installer.",
            "ファイルが見つからないか破損しているため、更新できません。完全版インストーラーで修復してください。",
            "Faltan archivos locales o están dañados. No se instaló la actualización. Usa el instalador completo.",
            "Des fichiers sont absents ou endommagés. Mise à jour annulée. Utilisez le programme d’installation complet." };
        private static readonly string[] RolledBack = {
            "更新失败，已恢复原版本。", "Update failed. The previous version was restored.",
            "更新に失敗したため、以前のバージョンに戻しました。",
            "La actualización falló. Se restauró la versión anterior.",
            "Échec de la mise à jour. La version précédente a été restaurée." };
        private static readonly string[] Repair = {
            "无法自动恢复。请使用完整安装包修复。备份位置：", "Recovery failed. Repair with the full installer. Backup location:",
            "復元できません。完全版インストーラーで修復してください。バックアップ先：",
            "La recuperación falló. Usa el instalador completo. Copia de seguridad:",
            "Restauration impossible. Utilisez le programme complet. Sauvegarde :" };
        private static readonly string[] TimeoutText = {
            "应用未及时退出，更新已取消。", "Update cancelled because the app did not exit.",
            "アプリが終了しなかったため更新を中止しました。", "La aplicación no se cerró. Se canceló la actualización.",
            "Mise à jour annulée car l’application ne s’est pas fermée." };

        private static string Destination(string relative)
        {
            var path = Root;
            foreach (string part in relative.Split('/'))
            {
                path = Path.Combine(path, part);
                try {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException();
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
            return path;
        }

        private static byte[] Read(string path, int limit)
        {
            using (var stream = File.OpenRead(path))
            using (var reader = new BinaryReader(stream))
            {
                if (stream.Length > limit) throw new InvalidDataException();
                return reader.ReadBytes((int)stream.Length);
            }
        }

        private static void VerifyFile(string path, UpdateFile entry)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                if (stream.Length != entry.Size || !BitConverter.ToString(sha.ComputeHash(stream))
                    .Replace("-", "").Equals(entry.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
        }

        private sealed class Change
        {
            internal string Destination, Backup, Prepared;
            internal bool Applied;
            internal void Apply()
            {
                if (Prepared == null) File.Move(Destination, Backup);
                else if (Backup == null) File.Move(Prepared, Destination);
                else File.Replace(Prepared, Destination, Backup);
                Applied = true;
            }

            internal void Undo()
            {
                if (!Applied) return;
                if (Backup == null) File.Delete(Destination);
                else if (File.Exists(Destination)) File.Replace(Backup, Destination, null);
                else File.Move(Backup, Destination);
            }
        }

        private sealed partial class Transaction
        {
            internal readonly string Folder;
            private readonly List<Change> changes = new List<Change>();
            private string cache;
            private UpdatePlan plan;
            internal bool CheckingRetainedFiles { get; private set; }

            private string Prepare(string path, bool exists, bool remove = false)
            {
                var file = Path.Combine(Folder, changes.Count.ToString());
                var change = new Change { Destination = Destination(path),
                    Prepared = remove ? null : file + ".new", Backup = exists ? file + ".old" : null };
                changes.Add(change);
                return change.Prepared;
            }

            internal void Install(string hash)
            {
                cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Your-Maid", "Updates", hash);
                byte[] index = Read(Path.Combine(cache,"latest.signed"),66000);
                byte[] target = Read(Path.Combine(cache,"manifest.json"),UpdateFormat.MaxBytes);
                byte[] installed = Read(Destination(Baseline),UpdateFormat.MaxBytes);
                plan = SignedRelease.Preview(index, installed, target, new Version(1,0,0), DateTimeOffset.UtcNow);
                if (plan.Status != UpdateStatus.Available || plan.Release.ManifestHash != hash ||
                    !plan.Changed.Any(f => f.Path == App)) throw new InvalidDataException();

                var old = new UpdateManifest(installed);
                var next = new UpdateManifest(target);
                if (next.Files.Values.Any(f=>f.Component=="updater") ||
                    old.Files.Values.Any(f=>f.Component=="updater")) throw new InvalidDataException();
                // A baseline describes the original install, not the bytes still on disk.
                CheckingRetainedFiles = true;
                var changed = new HashSet<string>(plan.Changed.Select(f => f.Path),StringComparer.OrdinalIgnoreCase);
                foreach (var file in next.Files.Values)
                    if (!changed.Contains(file.Path)) VerifyFile(Destination(file.Path),file);
                CheckingRetainedFiles = false;
                Directory.CreateDirectory(Folder);
                foreach (var entry in plan.Changed)
                {
                    string path = Destination(entry.Path);
                    bool exists = File.Exists(path);
                    if (exists) {
                        if (!old.Files.TryGetValue(entry.Path,out var previous)) throw new InvalidDataException();
                        VerifyFile(path,previous);
                    }
                    string prepared = Prepare(entry.Path,exists);
                    using (var input = File.OpenRead(Path.Combine(cache,entry.Sha256)))
                    using (var output = new FileStream(prepared, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                        if (input.Length != entry.Size) throw new InvalidDataException();
                        input.CopyTo(output);
                        output.Flush(true);
                    }
                    VerifyFile(prepared,entry);
                    if (entry.Path == App && FileVersionInfo.GetVersionInfo(prepared).ProductVersion != plan.Release.Version.ToString())
                        throw new InvalidDataException();
                }
                foreach (var entry in plan.Obsolete)
                {
                    string path = Destination(entry.Path);
                    if (!File.Exists(path)) continue;
                    VerifyFile(path,entry);
                    Prepare(entry.Path,true,true);
                }
                Durable(Prepare(Baseline,true),target);
                Journal(old,next,installed,target);
                if (DateTimeOffset.UtcNow >= plan.Release.ExpiresUtc) throw new InvalidDataException();
                foreach (var change in changes)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(change.Destination));
                    change.Apply();
                }
            }

            internal bool Rollback()
            {
                bool restored = true;
                for (int i = changes.Count - 1; i >= 0; i--)
                {
                    try { changes[i].Undo(); }
                    catch { restored = false; }
                }
                if (restored) try { Complete(); } catch { restored = false; }
                return restored;
            }

            internal void Cleanup(bool committed = false)
            {
                foreach (var change in changes)
                    foreach (var path in new[] { change.Prepared, change.Backup })
                        if (path != null) try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                try {
                    File.Delete(Path.Combine(Folder,"backup.tsv"));
                    File.Delete(Path.Combine(Folder,"marker"));
                    Directory.Delete(Folder);
                } catch (IOException) { } catch (UnauthorizedAccessException) { }
                if (!committed) return;
                try {
                    var directory = new DirectoryInfo(cache);
                    for (int i = 0; i < 3; i++, directory = directory.Parent)
                        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) return;
                    foreach (string name in plan.Changed.Select(file => file.Sha256).Distinct()
                        .Concat(new[]{"manifest.json","latest.signed"}))
                        File.Delete(Path.Combine(cache,name));
                    Directory.Delete(cache);
                } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static Process Launch(string args) => Process.Start(new ProcessStartInfo(Destination(App),args) {
            UseShellExecute = false, WorkingDirectory = Root
        });

        private static bool Healthy()
        {
            string id = Guid.NewGuid().ToString("N");
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, "YourMaid.Started." + id))
            using (var app = Launch("--update-start " + id))
            {
                var clock = Stopwatch.StartNew();
                while (!app.HasExited && clock.Elapsed < TimeSpan.FromSeconds(60))
                    if (ready.WaitOne(200)) return !app.WaitForExit(1000);
                if (!app.HasExited) {
                    app.Kill();
                    if (!app.WaitForExit(10000)) throw new IOException();
                }
                return false;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length != 4 || !int.TryParse(args[0],out int pid) ||
                !Guid.TryParseExact(args[1],"N",out _) ||
                !System.Text.RegularExpressions.Regex.IsMatch(args[2],@"\A(?:[a-f0-9]{64}|recover)\z") ||
                !int.TryParse(args[3],out int lang) || lang < 0 || lang >= 5) return 2;
            try {
                using (var gate = new Mutex(true,"YourMaid.Update." + UpdateFormat.Digest(
                    System.Text.Encoding.UTF8.GetBytes(Root.ToUpperInvariant())),out bool owned))
                {
                    if (!owned) return 2;
                    if (File.Exists(Destination(Pending)) != (args[2] == "recover")) return 2;
                    using (var parent = Process.GetProcessById(pid))
                    using (var ready = EventWaitHandle.OpenExisting("YourMaid.Prepared." + args[1]))
                    {
                        if (!Destination(App).Equals(parent.MainModule.FileName,StringComparison.OrdinalIgnoreCase)) return 2;
                        ready.Set();
                        if (!parent.WaitForExit(90000)) {
                            Notify(TimeoutText[lang]);
                            return 2;
                        }
                    }
                    if (args[2] == "recover") {
                        try {
                            Transaction.Recover();
                            using (Launch("")) { }
                            Notify(Recovered[lang]);
                            return 0;
                        } catch {
                            Notify(Repair[lang] + Environment.NewLine + Root);
                            return 3;
                        }
                    }
                    var tx = new Transaction();
                    try {
                        tx.Install(args[2]);
                        if (!Healthy()) throw new IOException();
                    }
                    catch {
                        bool restored = tx.Rollback();
                        if (restored) {
                            tx.Cleanup();
                            try { using (Launch("")) { } } catch { restored = false; }
                        }
                        Notify(restored ? (tx.CheckingRetainedFiles ? Incomplete[lang] : RolledBack[lang])
                            : Repair[lang] + Environment.NewLine + tx.Folder);
                        return restored ? 1 : 3;
                    }
                    // The new process is running. Never start a second copy or replace live files
                    // if the commit marker is temporarily locked. Recovery remains armed.
                    try { tx.Complete(); }
                    catch {
                        Notify(Repair[lang] + Environment.NewLine + tx.Folder);
                        return 3;
                    }
                    tx.Cleanup(true);
                    return 0;
                }
            }
            catch { return 2; }
        }

        private static void Notify(string text)
        {
            MessageBox.Show(text,"Your-Maid",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
}
