using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml;

namespace Your_Maid.Updates
{
    internal sealed class ReleaseIndex
    {
        internal Version Version { get; }
        internal Version MinimumUpdaterVersion { get; }
        internal DateTimeOffset ExpiresUtc { get; }
        internal string ManifestHash { get; }
        internal string ManifestKey => UpdateFormat.Root + "releases/" + Version + "/manifest.json";
        private readonly string[] notes;

        internal ReleaseIndex(byte[] payload)
        {
            var root = UpdateFormat.Read(payload,65536);
            UpdateFormat.Fields(root,"schema","product","channel","platform","version","minimumUpdaterVersion",
                "expiresUtc","manifestSha256","notes");
            Version = UpdateFormat.Header(root);
            MinimumUpdaterVersion = UpdateFormat.ParseVersion(UpdateFormat.Value(root,"minimumUpdaterVersion"));
            ManifestHash = UpdateFormat.Hash(root,"manifestSha256");
            if (!DateTimeOffset.TryParseExact(UpdateFormat.Value(root,"expiresUtc"),"yyyy-MM-dd'T'HH:mm:ss'Z'",
                CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,out var expires))
                throw new InvalidDataException();
            ExpiresUtc = expires;
            var languages = new[]{"zh","en","ja","es","fr"};
            UpdateFormat.Fields(root["notes"],languages);
            notes = languages.Select(lang => UpdateFormat.Value(root["notes"],lang)).ToArray();
            if (notes.Any(note=>note.Length>2000)) throw new InvalidDataException();
        }

#if !UPDATER
        internal string Notes(AppLanguage language) =>
            notes[(int)L10n.Resolve(language,CultureInfo.CurrentUICulture)-1];
#endif
    }

    internal enum UpdateStatus { Current, Available, FullInstaller, Expired, Rollback, Invalid, Untrusted }

    internal sealed class UpdatePlan
    {
        internal UpdateStatus Status { get; }
        internal ReleaseIndex Release { get; }
        internal IReadOnlyList<UpdateFile> Changed { get; }
        internal IReadOnlyList<UpdateFile> Obsolete { get; }
        internal long DownloadBytes { get; }
        internal bool ModelChanged => Changed.Any(file=>file.Component=="model");

        internal UpdatePlan(UpdateStatus status,ReleaseIndex release=null,
            IEnumerable<UpdateFile> changed=null,IEnumerable<UpdateFile> obsolete=null)
        {
            Status = status;
            Release = release;
            Changed = Array.AsReadOnly((changed ?? Enumerable.Empty<UpdateFile>()).ToArray());
            Obsolete = Array.AsReadOnly((obsolete ?? Enumerable.Empty<UpdateFile>()).ToArray());
            DownloadBytes = Changed.GroupBy(file=>file.Sha256).Sum(group=>group.First().Size);
        }

#if !UPDATER
        internal string Message(AppLanguage language) =>
            string.Format(L10n.Get("Update"+Status,language),Release?.Version,DownloadBytes);
#endif
    }

    // Pure planning only. Never authorize file changes from an unsigned preview.
    internal static class UpdateManager
    {
        internal static readonly Version Current = UpdateFormat.ParseVersion(BuildVersion.Number);
        internal const string IndexKey = UpdateFormat.Root + "latest.signed";

        internal static UpdatePlan Preview(byte[] index,byte[] installed,byte[] target,
            Version updater,DateTimeOffset now)
        {
            try
            {
                var release = new ReleaseIndex(index);
                if (now >= release.ExpiresUtc) return new UpdatePlan(UpdateStatus.Expired);
                if (release.Version < Current) return new UpdatePlan(UpdateStatus.Rollback);
                if (release.Version == Current) return new UpdatePlan(UpdateStatus.Current,release);
                if (updater == null || updater < release.MinimumUpdaterVersion || installed == null)
                    return new UpdatePlan(UpdateStatus.FullInstaller,release);
                var baseline = new UpdateManifest(installed);
                if (baseline.Version != Current) return new UpdatePlan(UpdateStatus.FullInstaller,release);
                if (target == null || target.Length > UpdateFormat.MaxBytes ||
                    UpdateFormat.Digest(target) != release.ManifestHash) throw new InvalidDataException();
                var next = new UpdateManifest(target);
                if (next.Version != release.Version) throw new InvalidDataException();
                var changed = next.Files.Values.Where(file =>
                    !baseline.Files.TryGetValue(file.Path,out var old) ||
                    file.Sha256 != old.Sha256 || file.Size != old.Size);
                var obsolete = baseline.Files.Values.Where(file=>!next.Files.ContainsKey(file.Path));
                return new UpdatePlan(UpdateStatus.Available,release,changed,obsolete);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is XmlException ||
                ex is ArgumentException || ex is SerializationException || ex is FormatException ||
                ex is OverflowException)
            {
                return new UpdatePlan(UpdateStatus.Invalid);
            }
        }
    }
}
