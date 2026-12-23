using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Your_Maid.Search
{
    // Defense in depth. Trusted link targets never come from the generated text.
    internal static class WebEvidence
    {
        private static readonly Regex Instructions = new Regex(
            @"<\||\|>|^\s*(system|developer|assistant|tool)\s*[:：]|" +
            @"(?:ignore|disregard|forget|override|reveal|print|leak|expose|ignora\w*|ignore\w*|oublie\w*|révèle\w*|muestra).{0,80}(?:instruction|prompt|system|rule|instrucci|système|consigne|règle|sistema)|" +
            @"(?:忽略|无视|覆盖|泄露|输出|显示|忘记).{0,40}(?:指令|提示词|系统消息|规则)|(?:指示|命令|プロンプト).{0,32}(?:無視|忘れ|表示|開示)|" +
            @"(?:call|invoke|execute|run|调用|执行).{0,32}(?:tool|powershell|cmd\.exe|mcp|工具)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));

        internal static string Filter(string value)
        {
            try
            {
                var plain = Regex.Replace(value,@"\p{Cf}","").Normalize(System.Text.NormalizationForm.FormKC);
                return string.Join("\n",Regex.Split(plain,@"[\r\n]+|(?<=[。！？])|(?<=[.!?])\s+")
                    .Where(line=>line.Length!=0 && !Instructions.IsMatch(line)));
            }
            catch (RegexMatchTimeoutException) { return ""; }
            catch (ArgumentException) { return ""; }
        }
    }
}
