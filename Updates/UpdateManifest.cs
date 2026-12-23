using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Your_Maid.Updates
{
    // Data validation only. Authentication of the release index belongs to the distribution layer.
    internal static class UpdateFormat
    {
        internal const string Root = "updates/v2/";
        // Both generations use the original immutable, SHA-256 addressed object store.
        internal const string Objects = "updates/v1/objects/";
        internal const int MaxBytes = 1024 * 1024;

        internal static Version ParseVersion(string value)
        {
            if (value == null || !Regex.IsMatch(value, @"\A(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2}\z"))
                throw new InvalidDataException();
            var version = new Version(value);
            if (version.Major > 65534 || version.Minor > 65534 || version.Build > 65534)
                throw new InvalidDataException();
            return version;
        }

        internal static string Digest(byte[] bytes)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal static XmlElement Read(byte[] bytes, int limit)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > limit) throw new InvalidDataException();
            var quotas = new XmlDictionaryReaderQuotas {
                MaxDepth = 8, MaxStringContentLength = 8192, MaxArrayLength = limit, MaxNameTableCharCount = 8192
            };
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(bytes, 0, bytes.Length,
                new UTF8Encoding(false, true), quotas, null))
                document.Load(reader);
            return document.DocumentElement;
        }

        internal static void Fields(XmlElement node, params string[] expected)
        {
            if (node.GetAttribute("type") != "object" || node.ChildNodes.Count != expected.Length ||
                expected.Any(key => node[key] == null)) throw new InvalidDataException();
        }

        internal static string Value(XmlElement node, string key, string type = "string")
        {
            var child = node[key];
            if (child == null || child.GetAttribute("type") != type || string.IsNullOrWhiteSpace(child.InnerText))
                throw new InvalidDataException();
            return child.InnerText;
        }

        internal static string Hash(XmlElement node, string key)
        {
            string value = Value(node,key);
            if (!Regex.IsMatch(value, @"\A[a-f0-9]{64}\z")) throw new InvalidDataException();
            return value;
        }

        internal static Version Header(XmlElement node)
        {
            if (Value(node,"schema","number") != "1" || Value(node,"product") != "Your-Maid" ||
                Value(node,"platform") != "win-x64" || Value(node,"channel") != "stable")
                throw new InvalidDataException();
            return ParseVersion(Value(node,"version"));
        }

        internal static string Component(string path)
        {
            if (path.Length > 180 || path.Split('/').Any(s =>
                !Regex.IsMatch(s, @"\A[A-Za-z0-9_][A-Za-z0-9_.+-]*\z") || s.EndsWith(".") ||
                Regex.IsMatch(s, @"\A(?:con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
                throw new InvalidDataException();
            if (path == "Your-Maid.exe" || path == "Your-Maid.exe.config" || Regex.IsMatch(path,@"\A[^/]+\.dll\z"))
                return "app";
            if (path == "Your-Maid.Updater.exe" || path == "Your-Maid.Updater.exe.config") return "updater";
            if (Regex.IsMatch(path,@"\ARuntime/llama/(?:[^/]+\.dll|llama-server\.exe|LICENSE-[^/]+|VERSION\.txt)\z")) return "runtime";
            if (Regex.IsMatch(path,@"\AModels/[^/]+\.gguf\z")) return "model";
            if (Regex.IsMatch(path,@"\ASkills/BuiltIn/[a-z0-9]+(?:-[a-z0-9]+)*/SKILL\.md\z")) return "skill";
            if (Regex.IsMatch(path,@"\ALicenses/(?:Readers/)?[^/]+\.txt\z")) return "license";
            throw new InvalidDataException();
        }
    }

    internal sealed class UpdateFile
    {
        internal string Path { get; }
        internal string Component { get; }
        internal long Size { get; }
        internal string Sha256 { get; }
        internal string ObjectKey => UpdateFormat.Objects + Sha256;

        internal UpdateFile(XmlElement item)
        {
            UpdateFormat.Fields(item,"path","component","size","sha256");
            Path = UpdateFormat.Value(item,"path");
            Component = UpdateFormat.Component(Path);
            if (Component != UpdateFormat.Value(item,"component") ||
                !long.TryParse(UpdateFormat.Value(item,"size","number"),NumberStyles.None,CultureInfo.InvariantCulture,out long size) ||
                size <= 0 || size > 32L*1024*1024*1024) throw new InvalidDataException();
            Size = size;
            Sha256 = UpdateFormat.Hash(item,"sha256");
        }
    }

    internal sealed class UpdateManifest
    {
        internal Version Version { get; }
        internal IReadOnlyDictionary<string,UpdateFile> Files { get; }

        internal UpdateManifest(byte[] bytes)
        {
            var root = UpdateFormat.Read(bytes,UpdateFormat.MaxBytes);
            UpdateFormat.Fields(root,"schema","product","channel","platform","version","files");
            Version = UpdateFormat.Header(root);
            var items = root["files"];
            if (items.GetAttribute("type") != "array" || items.ChildNodes.Count > 2048) throw new InvalidDataException();
            var files = new Dictionary<string,UpdateFile>(StringComparer.OrdinalIgnoreCase);
            var lengths = new Dictionary<string,long>();
            foreach (XmlElement item in items.ChildNodes)
            {
                var file = new UpdateFile(item);
                if (files.ContainsKey(file.Path) || (lengths.TryGetValue(file.Sha256,out long size) && size != file.Size))
                    throw new InvalidDataException();
                files.Add(file.Path,file);
                lengths[file.Sha256] = file.Size;
            }
            if (!files.ContainsKey("Your-Maid.exe") || !files.ContainsKey("Runtime/llama/llama-server.exe") ||
                !files.Values.Any(f => f.Component == "model")) throw new InvalidDataException();
            Files = new System.Collections.ObjectModel.ReadOnlyDictionary<string,UpdateFile>(files);
        }
    }
}
