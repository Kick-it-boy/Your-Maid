using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Your_Maid
{
    internal static class Retrieval
    {
        internal sealed class Document
        {
            internal string Name, Body;
            internal int Score;
        }

        internal sealed class Result
        {
            internal readonly List<Document> Documents = new List<Document>();
            internal bool Partial;
        }

        private static readonly HashSet<string> Ignore = new HashSet<string>(
            ("what when where who how are did was is the this these that those from with for can you please tell about and " +
             "which show find compare file files document documents project summarize summary data " +
             "los las del por una que qué cuál cómo para con en de el la archivo archivos proyecto " +
             "quel quelle quels est les des dans une du au sur pour fichier fichiers projet " +
             "帮我 请问 多少 什么 哪些 这个 那个 一下 资料 项目 文件 文档 分析 总结 内容 根据 里面 以及 是否 结果 对比 " +
             "して です ます くだ ださ さい につ つい いて 教え えて ファ ァイ イル").Split(' '),
            StringComparer.OrdinalIgnoreCase);

        internal static bool IsFollowUp(string text) => Regex.IsMatch(text,
            @"继续|再说|上面|刚才|这些|这份|其中|它|那份|还有|呢[？?]?$|それ|続き|もう少し|その|\b(it|these|those|more|above|continue|them|that|eso|estos|más|anterior|encore|ceci|cela|suite|précédent)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string[] Terms(string question)
        {
            var terms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(question, @"[\u3040-\u30ff\u3400-\u9fff]+|[0-9]+|[\p{L}\p{M}]+"))
            {
                string word = m.Value;
                if (word[0] >= '\u3040' && word[0] <= '\u9fff')
                {
                    if (word.Length <= 12) terms.Add(word);
                    for (int i = 0; i + 1 < word.Length && terms.Count < 48; i++)
                        terms.Add(word.Substring(i, 2));
                }
                else if (word.Length <= 48 && (word.Length > 1 || char.IsDigit(word[0]))) terms.Add(word);
                if (terms.Count >= 48) break;
            }
            return terms.Where(t => !Ignore.Contains(t)).ToArray();
        }

        private static int Score(string value, string[] terms)
        {
            int score = 0;
            foreach (string term in terms)
                if (value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    score += Math.Min(12,term.Length);
            return score;
        }

        // Recheck the entire path before automatic reads, including directories replaced by links.
        private static bool Allowed(ProjectIndex index, string path)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0 || file.Length > 32L*1024*1024 ||
                !ProjectIndex.Supported(file) || ProjectIndex.Skipped(file)) return false;
            var dir = file.Directory;
            var root = Path.GetFullPath(index.Root).TrimEnd('\\');
            while (dir != null)
            {
                if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                if (string.Equals(dir.FullName.TrimEnd('\\'),root,StringComparison.OrdinalIgnoreCase)) return true;
                if (!index.Recursive || ProjectIndex.Skipped(dir)) return false;
                dir = dir.Parent;
            }
            return false;
        }

        internal static Result Find(ProjectIndex index, List<ProjectIndex.Item> items, string question,
            string[] recent, int maxSources, CancellationToken token)
        {
            var result = new Result();
            var terms = Terms(question);
            // A named file takes priority over coincidental matches in unrelated documents.
            var explicitFiles = items.Where(item =>
            {
                token.ThrowIfCancellationRequested();
                return question.IndexOf(Path.GetFileName(item.Path),StringComparison.OrdinalIgnoreCase) >= 0;
            }).ToList();
            var candidates = explicitFiles.Count == 0 ? items : explicitFiles;
            if (terms.Length == 0 && explicitFiles.Count == 0 && recent.Length == 0) return result;
            var ranked = candidates.Select(item =>
            {
                token.ThrowIfCancellationRequested();
                string stem = Path.GetFileNameWithoutExtension(item.Path);
                int score = 5 * Score(stem,terms) + Score(item.Relative,terms);
                if (stem.Length > 1 && question.IndexOf(stem,StringComparison.OrdinalIgnoreCase) >= 0) score += 60;
                if (question.IndexOf(Path.GetFileName(item.Path),StringComparison.OrdinalIgnoreCase) >= 0) score += 100;
                if (recent.Contains(item.Relative, StringComparer.OrdinalIgnoreCase)) score += 8;
                return new { item, score };
            }).OrderByDescending(x => x.score).ThenByDescending(x => x.item.Cached > 0)
              .ThenByDescending(x => x.item.Modified);
            int checkedFiles = 0;
            long bytes = 0;
            foreach (var entry in ranked)
            {
                token.ThrowIfCancellationRequested();
                if (checkedFiles++ >= 48 || bytes >= 64L*1024*1024) { result.Partial = true; break; }
                try
                {
                    var item = entry.item;
                    if (!Allowed(index,item.Path)) { result.Partial = true; continue; }
                    long size = new FileInfo(item.Path).Length;
                    if (bytes + size > 64L*1024*1024) { result.Partial = true; continue; }
                    bytes += size;
                    string body = index.Read(item.Path,token);
                    int score = entry.score + Score(body,terms);
                    if (score == 0) continue;
                    result.Documents.Add(new Document { Name=item.Relative, Body=body, Score=score });
                    result.Documents.Sort((a,b) => b.Score.CompareTo(a.Score));
                    if (result.Documents.Count > maxSources)
                    {
                        result.Documents.RemoveAt(maxSources);
                        result.Partial = true;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) when (!(ex is OutOfMemoryException)) { result.Partial = true; }
            }
            return result;
        }
    }
}
