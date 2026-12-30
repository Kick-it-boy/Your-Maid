using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Your_Maid
{
    internal sealed class SyncSettings
    {
        public string Address, Key, Last, Result;
        public int Added, Skipped;

        internal static SyncSettings Load(string file)
        {
            if (!File.Exists(file)) return new SyncSettings();
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
            return new JavaScriptSerializer().Deserialize<SyncSettings>(Encoding.UTF8.GetString(bytes));
        }

        internal void Save(string file)
        {
            var bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
                if (File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal Uri Endpoint()
        {
            Uri uri;
            if (!Uri.TryCreate(Address,UriKind.Absolute,out uri) || !uri.IsWellFormedOriginalString() ||
                uri.UserInfo.Length != 0 || Address.IndexOfAny(new[]{'?','#','\\'}) >= 0 ||
                !(uri.Scheme == "https" || (uri.Scheme == "http" &&
                    (uri.Host == "127.0.0.1" || uri.Host == "[::1]" || uri.Host == "localhost"))) ||
                string.IsNullOrEmpty(Key) || !Regex.IsMatch(Key,@"\A[!-~]{1,512}\z"))
                throw new InvalidDataException("Config");
            return uri;
        }
    }

    internal static class ReportSync
    {
        internal static async Task<ReportBatch> Fetch(SyncSettings settings, string week, CancellationToken cancel)
        {
            DateTime monday;
            if (!DateTime.TryParseExact(week,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out monday)
                || monday.DayOfWeek != DayOfWeek.Monday) throw new InvalidDataException("Week");
            var url = new UriBuilder(settings.Endpoint()) { Query = "week_start=" + week }.Uri;
            for (int attempt = 0; ; attempt++)
            {
                cancel.ThrowIfCancellationRequested();
                string error = "Network";
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                {
                    timeout.CancelAfter(15000);
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.AllowAutoRedirect = false;
                    req.Method = "GET";
                    req.Accept = "application/json";
                    req.Headers["X-Your-Maid-Key"] = settings.Key;
                    if (url.IsLoopback) req.Proxy = null;
                    using (timeout.Token.Register(req.Abort))
                    try
                    {
                        using (var response = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                        using (var body = response.GetResponseStream())
                        using (var output = new MemoryStream())
                        {
                            if ((int)response.StatusCode != 200 ||
                                !response.ContentType.Split(';')[0].Trim().Equals("application/json",StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("Invalid");
                            if (response.ContentLength > ReportBatch.Limit) throw new InvalidDataException("TooBig");
                            var buffer = new byte[16384];
                            int n;
                            while ((n = await body.ReadAsync(buffer,0,buffer.Length,timeout.Token).ConfigureAwait(false)) > 0)
                            {
                                if (output.Length+n > ReportBatch.Limit) throw new InvalidDataException("TooBig");
                                output.Write(buffer,0,n);
                            }
                            if (response.ContentLength >= 0 && output.Length != response.ContentLength)
                                throw new InvalidDataException("Invalid");
                            timeout.Token.ThrowIfCancellationRequested();
                            ReportBatch batch;
                            try { batch = ReportBatch.Parse(output.ToArray()); }
                            catch (Exception) { throw new InvalidDataException("Invalid"); }
                            if (batch.Week != week) throw new InvalidDataException("Week");
                            cancel.ThrowIfCancellationRequested();
                            return batch;
                        }
                    }
                    catch (WebException ex)
                    {
                        using (var res = ex.Response as HttpWebResponse)
                        {
                            int code = res == null ? 0 : (int)res.StatusCode;
                            if (code == 401 || code == 403) throw new InvalidDataException("Auth"+code);
                            if (code == 404) throw new InvalidDataException("NotReady");
                            if (code == 409) throw new InvalidDataException("Incomplete");
                            if (code == 429) error = "RateLimit";
                            else if (code == 408 || code == 504 || ex.Status == WebExceptionStatus.Timeout ||
                                     timeout.IsCancellationRequested) error = "Timeout";
                            else if (code != 502 && code != 503 && code != 500 &&
                                ex.Status != WebExceptionStatus.ConnectFailure &&
                                ex.Status != WebExceptionStatus.ConnectionClosed &&
                                ex.Status != WebExceptionStatus.ReceiveFailure)
                                throw new InvalidDataException("Network");
                            int seconds;
                            if (res != null && res.Headers["Retry-After"] != null &&
                                (!int.TryParse(res.Headers["Retry-After"],out seconds) || seconds > 1))
                                throw new InvalidDataException(error);
                        }
                    }
                    catch (Exception ex) when (timeout.IsCancellationRequested &&
                        (ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException))
                    { error = "Timeout"; }
                    catch (IOException) { error = "Network"; }
                }
                cancel.ThrowIfCancellationRequested();
                if (attempt >= 1) throw new InvalidDataException(error);
                await Task.Delay(1000,cancel).ConfigureAwait(false);
            }
        }
    }
}

