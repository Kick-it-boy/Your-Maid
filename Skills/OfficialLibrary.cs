using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Your_Maid
{
    internal static class OfficialLibrary
    {
        private const string BaseUrl = "https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/skills/v1/";
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect=false, UseCookies=false
        });
        private static readonly Encoding Utf8 = new UTF8Encoding(false,true);

        private static async Task<byte[]> Fetch(string file, int limit, CancellationToken cancel)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(18));
                using (var response = await Client.GetAsync(BaseUrl+file,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var memory = new MemoryStream())
                    using (timeout.Token.Register(response.Dispose))
                    {
                        byte[] chunk = new byte[8192];
                        int count;
                        while ((count = await stream.ReadAsync(chunk,0,chunk.Length,timeout.Token).ConfigureAwait(false)) != 0)
                        {
                            if (memory.Length + count > limit) throw new InvalidDataException();
                            memory.Write(chunk,0,count);
                        }
                        timeout.Token.ThrowIfCancellationRequested();
                        return memory.ToArray();
                    }
                }
            }
        }

        internal static async Task<Dictionary<SkillDefinition,string>> Browse(CancellationToken cancel)
        {
            var bytes = await Fetch("index.txt",262144,cancel).ConfigureAwait(false);
            return VerifyIndex(bytes);
        }

        internal static Dictionary<SkillDefinition,string> VerifyIndex(byte[] bytes)
        {
            var parts = Utf8.GetString(bytes).Split('.');
            if (parts.Length != 2) throw new InvalidDataException();
            var data = Convert.FromBase64String(parts[1]);
            using (var reader = new StreamReader(typeof(OfficialLibrary).Assembly.GetManifestResourceStream("LibraryPublic.xml")))
            using (var rsa = new RSACryptoServiceProvider(new CspParameters(24)))
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(reader.ReadToEnd());
                if (!rsa.VerifyData(data,"SHA256",Convert.FromBase64String(parts[0]))) throw new InvalidDataException();
            }
            var entries = new JavaScriptSerializer().Deserialize<Dictionary<string,string>[]>(Utf8.GetString(data));
            var result = new Dictionary<SkillDefinition,string>();
            var names = new HashSet<string>();
            if (entries == null || entries.Length > 128) throw new InvalidDataException();
            foreach (var entry in entries)
            {
                if (entry==null || string.IsNullOrWhiteSpace(entry["hash"]) ||
                    string.IsNullOrWhiteSpace(entry["preview"])) throw new InvalidDataException();
                var skill = SkillDefinition.Parse(entry["id"],entry["preview"] + "Preview",false);
                if (!names.Add(skill.Id) || !Regex.IsMatch(entry["hash"],@"\A[a-f0-9]{64}\z")) throw new InvalidDataException();
                result.Add(skill,entry["hash"]);
            }
            return result;
        }

        internal static async Task<string> Download(string hash,CancellationToken cancel)
        {
            return VerifyFile(hash,await Fetch(hash+".md",32768,cancel).ConfigureAwait(false));
        }

        internal static string VerifyFile(string hash,byte[] bytes)
        {
            using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant() != hash)
                    throw new InvalidDataException();
            return Utf8.GetString(bytes);
        }
    }
}
