using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Your_Maid.Search
{
    // Only plain text leaves the parser. Do not load resources or interpret page instructions.
    internal static class PageText
    {
        private static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "head","script","style","iframe","object","embed","svg","canvas","noscript","template","nav",
            "header","footer","aside","dialog","form","input","button","select","textarea","video","audio"
        };
        private static readonly HashSet<string> Blocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "p","br","div","section","article","main","tr","li","ul","ol","blockquote","pre",
            "h1","h2","h3","h4","h5","h6","dt","dd","title","jats:p","jats:title"
        };
        private static readonly Regex Noise = new Regex(
            @"(?:^|[\s_-])(?:ad|ads|advertisement|banner|breadcrumb|cookie|feedback|pagination|sidebar|social|toolbar|toc|share|visually-hidden|sr-only)(?:$|[\s_-])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Hidden = new Regex(@"(?:display\s*:\s*none|visibility\s*:\s*hidden)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Whitespace = new Regex(@"\s+");
        private static readonly Regex Controls = new Regex(@"[\p{Cf}\p{Cc}]");
        private static readonly Regex Heading = new Regex(@"^=+\s*|\s*=+$");

        private static bool Exclude(HtmlNode node)
        {
            if (Skip.Contains(node.Name) || node.Attributes["hidden"] != null ||
                node.GetAttributeValue("aria-hidden","").Equals("true",StringComparison.OrdinalIgnoreCase)) return true;
            string role = node.GetAttributeValue("role","");
            if (role == "navigation" || role == "complementary" || role == "contentinfo" ||
                Hidden.IsMatch(node.GetAttributeValue("style",""))) return true;
            // Site-wide layout flags such as "show-breadcrumb" are not navigation elements.
            if (node.Name == "html" || node.Name == "body" || node.Name == "main" ||
                node.Name == "article" || role == "main") return false;
            return Noise.IsMatch(node.GetAttributeValue("id","") + " " + node.GetAttributeValue("class",""));
        }

        private static void Append(HtmlNode node, StringBuilder text)
        {
            if (text.Length >= 48000 || node.NodeType == HtmlNodeType.Comment) return;
            if (node.NodeType == HtmlNodeType.Text) {
                text.Append(Whitespace.Replace(WebUtility.HtmlDecode(((HtmlTextNode)node).Text)," "));
                return;
            }
            if (Exclude(node)) return;
            bool block = Blocks.Contains(node.Name);
            if (block) text.AppendLine();
            foreach (var child in node.ChildNodes) Append(child,text);
            if (block) text.AppendLine();
            else if (node.Name=="td" || node.Name=="th") text.Append(' ');
        }

        internal static string Extract(string html)
        {
            if (string.IsNullOrWhiteSpace(html) || html.Length > 524288) return "";
            var doc = new HtmlDocument { OptionMaxNestedChildNodes = 100, OptionReadEncoding = false };
            doc.LoadHtml(html);
            var root = doc.DocumentNode;
            var body = root.SelectSingleNode("//main") ?? root.SelectSingleNode("//article")
                ?? root.SelectSingleNode("//*[@role='main']") ?? root.SelectSingleNode("//body") ?? root;
            if (body.Ancestors().Any(Exclude)) return "";
            var text = new StringBuilder();
            // Learn renders its heading and article in separate content blocks.
            var sections = body.SelectNodes(".//div[contains(concat(' ',normalize-space(@class),' '),' content ')]");
            if (sections != null)
            {
                foreach (var section in sections.Take(32))
                {
                    if (section.Ancestors().Any(n => Exclude(n) || n.Name == "div" && n.HasClass("content"))) continue;
                    Append(section,text);
                }
                string article = Clean(text.ToString());
                if (article.Length > 0) return article;
                text.Clear();
            }
            Append(body,text);
            return Clean(text.ToString());
        }

        internal static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var paragraphs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new StringBuilder();
            foreach (var line in text.Split('\n','\r'))
            {
                var part = Whitespace.Replace(Controls.Replace(line," ")," ").Trim();
                if (part.StartsWith("==")) part = Heading.Replace(part,"").Trim();
                if (part.Length == 0 || !paragraphs.Add(part)) continue;
                if (result.Length != 0) result.Append('\n');
                result.Append(part);
                if (result.Length >= 6000) {
                    result.Length = char.IsHighSurrogate(result[5999]) ? 5999 : 6000;
                    break;
                }
            }
            return result.Length < 40 ? "" : result.ToString();
        }
    }
}
