using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace Your_Maid
{
    // Data only: no type deserialization, command expansion or script discovery.
    internal sealed class SkillDefinition
    {
        internal string Id { get; private set; }
        internal bool BuiltIn { get; private set; }
        internal IReadOnlyList<string> Tools { get; private set; }
        internal string ToolSummary => string.Join(" · ", Tools.Select(t =>
            L10n.Get(OfficeTools.Label(t))));
        internal string Details => Description + (Tools.Count==0 ? "" : "\nMCP · " + ToolSummary);

        private static IReadOnlyList<string> ParseTools(Dictionary<string,string> fields)
        {
            if (!fields.TryGetValue("allowed-tools",out var value)) return Array.Empty<string>();
            var tools=value.Split(new[]{' ','\t','\n'},StringSplitOptions.RemoveEmptyEntries);
            if (tools.Length==0 || tools.Length>OfficeTools.Names.Length || tools.Distinct().Count()!=tools.Length ||
                tools.Except(OfficeTools.Names).Any())
                throw new InvalidDataException();
            return Array.AsReadOnly(tools);
        }

        private string description, body;
        private Dictionary<string,string> metadata;

        private static string Code => new[] { "zh", "en", "ja", "es", "fr" }[
            (int)L10n.Resolve(Preferences.Language, CultureInfo.CurrentUICulture) - 1];

        private string Local(string key, string fallback)
        {
            if (metadata.TryGetValue(key + "-" + Code, out var value)) return value;
            return metadata.TryGetValue(key + "-en", out value) ? value : fallback;
        }

        internal string Title => Local("title", Id);
        internal string Description => Local("description", description);
        internal string Request => Local("request", L10n.Get("SkillRequest") + " " + Title);
        internal string Instructions => body + "\n" + Local("format", "");

        private static string ScalarText(IParser parser)
        {
            var scalar = parser.Consume<Scalar>();
            if (!scalar.Anchor.IsEmpty || !scalar.Tag.IsEmpty) throw new InvalidDataException();
            return scalar.Value.Trim();
        }

        private static void ReadMap(IParser parser, Dictionary<string,string> fields,
            Dictionary<string,string> metadata)
        {
            var map = parser.Consume<MappingStart>();
            if (!map.Anchor.IsEmpty || !map.Tag.IsEmpty) throw new InvalidDataException();
            while (!parser.TryConsume<MappingEnd>(out _))
            {
                string key = ScalarText(parser);
                if (key.Length == 0 || fields.ContainsKey(key) || fields.Count >= 64)
                    throw new InvalidDataException();
                if (key == "metadata" && metadata != null)
                {
                    fields.Add(key, "");
                    ReadMap(parser, metadata, null);
                }
                else fields.Add(key, ScalarText(parser));
            }
        }

        internal static SkillDefinition Parse(string folder, string markdown, bool builtIn)
        {
            string input = markdown.TrimStart('\uFEFF').Replace("\r\n","\n").Replace('\r','\n');
            int end = input.IndexOf("\n---\n", StringComparison.Ordinal);
            if (!input.StartsWith("---\n",StringComparison.Ordinal) || end < 5 || end > 8192 ||
                input.IndexOf('\0') >= 0) throw new InvalidDataException();
            var fields = new Dictionary<string,string>(StringComparer.Ordinal);
            var meta = new Dictionary<string,string>(StringComparer.Ordinal);
            var parser = new Parser(new StringReader(input.Substring(4,end-4)));
            parser.Consume<StreamStart>();
            parser.Consume<DocumentStart>();
            ReadMap(parser, fields, meta);
            parser.Consume<DocumentEnd>();
            parser.Consume<StreamEnd>();
            string instructions = input.Substring(end+5).Trim();
            if (!fields.TryGetValue("name",out var id) || id != folder || id.Length > 64 ||
                !Regex.IsMatch(id, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z") ||
                Regex.IsMatch(id, @"\A(?:con|prn|aux|nul|com[1-9]|lpt[1-9])\z") ||
                !fields.TryGetValue("description",out var desc) || desc.Length == 0 || desc.Length > 1024 ||
                instructions.Length == 0 || instructions.Length > 8192 ||
                fields.ContainsKey("dependencies") || fields.ContainsKey("required-tools"))
                throw new InvalidDataException();
            foreach (var pair in meta)
                if (pair.Value.Length == 0 || pair.Value.Length > 1024 ||
                    (pair.Key.StartsWith("title-",StringComparison.Ordinal) &&
                    (pair.Value.Length > 64 || pair.Value.Any(char.IsControl)))) throw new InvalidDataException();
            return new SkillDefinition { Id=id, Tools=ParseTools(fields), description=desc, metadata=meta, body=instructions, BuiltIn=builtIn };
        }
    }

    internal sealed class SkillCatalog
    {
        private readonly Dictionary<string,SkillDefinition> entries =
            new Dictionary<string,SkillDefinition>(StringComparer.OrdinalIgnoreCase);
        internal IEnumerable<SkillDefinition> Entries => entries.Values.OrderByDescending(s=>s.BuiltIn).ThenBy(s=>s.Id);
        internal int Skipped { get; private set; }

        internal static SkillCatalog Load()
        {
            return Discover(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Skills","BuiltIn"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Your-Maid","Skills"));
        }

        internal static SkillCatalog Discover(string builtIn, string local)
        {
            var catalog = new SkillCatalog { localRoot = local };
            catalog.Scan(builtIn,true);
            catalog.Scan(local,false);
            return catalog;
        }

        private string localRoot;
        private string Marker(SkillDefinition skill) =>
            Path.Combine(Path.GetDirectoryName(localRoot), "DisabledSkills", skill.Id + ".off");

        internal bool Enabled(SkillDefinition skill) => !File.Exists(Marker(skill));

        internal void SetEnabled(SkillDefinition skill, bool enabled)
        {
            string marker = Marker(skill);
            if (enabled)
            {
                if (File.Exists(marker)) File.Delete(marker);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(marker));
            if (!File.Exists(marker)) File.Create(marker).Dispose();
        }

        internal static string Featured()
        {
            using (var reader = new StreamReader(typeof(SkillCatalog).Assembly.GetManifestResourceStream("weekly-report.md")))
                return reader.ReadToEnd();
        }

        internal static string ImportText(string path)
        {
            if (!String.Equals(Path.GetFileName(path),"SKILL.md",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            var folder = new DirectoryInfo(Path.GetDirectoryName(path));
            if ((folder.Attributes & FileAttributes.ReparsePoint)!=0) throw new InvalidDataException();
            CheckManifest(folder.FullName, folder.Name);
            var text = Read(path);
            SkillDefinition.Parse(folder.Name,text,false);
            return text;
        }

        internal SkillDefinition Install(string folder, string text)
        {
            var skill = SkillDefinition.Parse(folder,text,false);
            var root = Directory.CreateDirectory(localRoot);
            if ((root.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException();
            var destination = Path.Combine(localRoot,skill.Id);
            if (entries.ContainsKey(skill.Id) || Directory.Exists(destination))
                throw new InvalidDataException("DuplicateSkill");
            if (root.EnumerateDirectories().Take(128).Count() >= 128)
                throw new InvalidDataException("SkillLimit");

            // Publish an entire validated folder without overwriting existing skills.
            string staging = Path.Combine(root.Parent.FullName, "skill-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            string file = Path.Combine(staging,"SKILL.md");
            try
            {
                File.WriteAllText(file,text,new UTF8Encoding(false));
                Directory.Move(staging,destination);
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    File.Delete(file);
                    Directory.Delete(staging);
                }
            }
            entries.Add(skill.Id,skill);
            return skill;
        }

        private static string Read(string path)
        {
            const int maxBytes = 32768;
            var file = new FileInfo(path);
            if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > maxBytes)
                throw new InvalidDataException();
            using (var stream = file.OpenRead())
            {
                if (stream.Length > maxBytes) throw new InvalidDataException();
                using (var reader = new StreamReader(stream,new UTF8Encoding(false,true),false))
                    return reader.ReadToEnd().TrimStart('\uFEFF');
            }
        }

        private static void CheckManifest(string folder, string id)
        {
            var path = Path.Combine(folder,"manifest.json");
            if (!File.Exists(path)) return;
            var json = new JavaScriptSerializer { MaxJsonLength=32768, RecursionLimit=8 };
            var manifest = json.DeserializeObject(Read(path)) as Dictionary<string,object>;
            if (manifest == null || manifest.Keys.Any(k=>new[]{"command","script","args","executable"}.Contains(k,StringComparer.OrdinalIgnoreCase)) || !manifest.TryGetValue("id",out object declared) || !id.Equals(declared) ||
                (manifest.TryGetValue("entry",out object entry) && !"SKILL.md".Equals(entry)) ||
                (manifest.TryGetValue("offline",out object offline) && !true.Equals(offline)))
                throw new InvalidDataException();
            foreach (string key in new[]{"dependencies","permissions","tools"})
                if (manifest.TryGetValue(key,out object value) && (!(value is object[] list) || list.Length != 0))
                    throw new InvalidDataException();
        }

        private void Scan(string root, bool builtIn)
        {
            try
            {
                var dir = new DirectoryInfo(root);
                if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint) != 0) return;
                int count = 0;
                foreach (var folder in dir.EnumerateDirectories())
                {
                    if (++count > 128) { Skipped++; break; }
                    try
                    {
                        if ((folder.Attributes & FileAttributes.ReparsePoint) != 0 || entries.ContainsKey(folder.Name))
                            throw new InvalidDataException();
                        CheckManifest(folder.FullName,folder.Name);
                        var skill = SkillDefinition.Parse(folder.Name,Read(Path.Combine(folder.FullName,"SKILL.md")),builtIn);
                        entries.Add(skill.Id,skill);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                        ex is InvalidDataException || ex is ArgumentException || ex is YamlException ||
                        ex is InvalidOperationException || ex is FormatException || ex is OverflowException)
                    {
                        Skipped++;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { Skipped++; }
        }
    }
}
