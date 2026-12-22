using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Controls;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private void RememberTurn(object question,string answer)
        {
            turns.Add(question);
            turns.Add(new { role="assistant",content=answer });
            if (turns.Count>13) turns.RemoveRange(1,2);
        }

        private const RegexOptions MatchOptions=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        private static readonly Regex TimeHint=new Regex(
            @"几点|幾點|时间|日期|几号|今天几|何時|何日|時刻|日付|\b(time|clock|date|hora|fecha|heure|jour)\b",MatchOptions);
        private static readonly Regex CountHint=new Regex(
            @"统计文字|字数|字符|几个字|多少字|多少个字|几行|行数|多少行|文字数|何文字|何行|\b(characters?|letters?|lines?|caracteres?|letras?|líneas?|caractères?|lettres?|lignes?)\b",MatchOptions);
        private static readonly Regex DirectTime=new Regex(
            @"^(?:请问[，, ]*)?(?:现在几点(?:了|钟)?|现在是什么时间|当前时间|今天几号|今天的日期|今何時(?:ですか)?|今日は何日(?:ですか)?|what time is it(?: now)?|what(?:'s| is) the (?:current |local )?(?:time|date)|current time|qué hora es(?: ahora)?|quelle heure est-il(?: maintenant)?)[ ?？!！。.]*$",MatchOptions);
        private static readonly Regex DirectCount=new Regex(
            @"^(?:(?:请|帮我|请帮我)?(?:统计|计算|数一下)(?:一下)?(?:以下|下面|这段)?(?:文本|文字)?(?:的)?(?:字符数?|字数|行数|文字)|(?:有)?(?:几个字|多少字|多少个字符|多少个字|几行)|文字数を数え(?:る|て(?:ください)?)|何文字(?:ですか)?|(?:please )?count (?:the )?(?:characters|lines)|how many characters(?: are)? in|contar (?:caracteres|líneas)|cuántos caracteres tiene|compter les (?:caractères|lignes)|combien de caractères dans)[ ?？!！。.]*$",MatchOptions);
        private static readonly Regex Quoted=new Regex(
            "[“「『«\"‘]([^”」』»\"’]+)[”」』»\"’]",MatchOptions);

        // Extract only literal user text. The model cannot invent arguments or select executable names.
        internal static string Candidate(string input,out string payload)
        {
            payload=null;
            string intent=input.Trim().TrimStart('¿');
            int split=intent.IndexOfAny(new[]{':','：','\n','\r'});
            var quote=Quoted.Match(intent);
            if (quote.Success && (split<0 || quote.Index<split))
            {
                if (quote.NextMatch().Success) return null;
                payload=quote.Groups[1].Value;
                intent=intent.Remove(quote.Index,quote.Length).Trim();
            }
            else if (split>=0)
            {
                payload=intent.Substring(split+1).Trim();
                intent=intent.Substring(0,split).Trim();
            }
            if (intent.Length>240 || intent.Length==0) return null;
            if (CountHint.IsMatch(intent))
                return DirectCount.IsMatch(intent) ? "count" : "check-count";
            if (payload!=null || !TimeHint.IsMatch(intent)) return null;
            return DirectTime.IsMatch(intent) ? "time" : "check-time";
        }

        private async Task<bool> ConfirmIntent(string input,bool count,CancellationToken token)
        {
            // Separate, bounded classification. No history, tools, projects or system prompts from skills.
            var body=new JavaScriptSerializer().Serialize(new {
                messages=new[] {
                    new { role="system",content="Classify the request. Output A for asking what time or date it is now locally, B for counting characters or lines in supplied text, C for anything else such as translation, creative writing or other time zones. Output one letter."},
                    new {role="user",content=input}
                },
                stream=true,temperature=0,max_tokens=8,
                grammar="root ::= \"A\" | \"B\" | \"C\"",chat_template_kwargs=new { enable_thinking=false }
            });
            var decision=new StringBuilder();
            try { await engine.RunAsync(body,piece=>decision.Append(piece),token); }
            catch (InvalidOperationException) { return false; }
            catch (ArgumentException) { return false; }
            token.ThrowIfCancellationRequested();
            return decision.ToString().Trim()==(count ? "B" : "A");
        }

        private async Task<string> TryOfficeAsync(string input,TextBlock reply,CancellationToken token)
        {
            if (!office.Automatic) return null;
            var calculation=OfficeTools.Match(input);
            if (calculation!=null)
            {
                if (!office.Installed) return L10n.Get("ToolSetup");
                reply.Text=L10n.Get(OfficeTools.Label(calculation))+" · MCP";
                try
                {
                    var answer=await OfficeTools.Calculate(office,calculation,input,token);
                    token.ThrowIfCancellationRequested();
                    if (activeQuestion!=null) activeQuestion.Text="MCP · "+L10n.Get(OfficeTools.Label(calculation))+"\n"+activeQuestion.Text;
                    return answer;
                }
                catch (ArgumentException) { throw; }
                catch (Exception)
                {
                    token.ThrowIfCancellationRequested();
                    throw new InvalidOperationException(L10n.Get("OfficeFail"));
                }
            }
            string candidate=Candidate(input,out string payload);
            if (candidate==null) return null;
            bool count=candidate.EndsWith("count",StringComparison.Ordinal);
            if (candidate.StartsWith("check-",StringComparison.Ordinal))
            {
                // Bound the classifier input independently of the length of the selected passage.
                string query=input;
                if (count && !string.IsNullOrEmpty(payload))
                {
                    int start=input.LastIndexOf(payload,StringComparison.Ordinal);
                    query=input.Remove(start,payload.Length).Insert(start,"[sample text]");
                }
                if (query.Length>600 || !await ConfirmIntent(query,count,token)) return null;
            }
            if (count && string.IsNullOrEmpty(payload)) return L10n.Get("ToolNeedText");
            if (!office.Installed) return L10n.Get("ToolSetup");
            reply.Text=L10n.Get(count ? "OfficeCount" : "OfficeTime")+" · MCP";
            try
            {
                string value=await office.Execute(count ? "text_count" : "local_time",payload ?? "",token);
                token.ThrowIfCancellationRequested();
                string result;
                if (count)
                {
                    var numbers=value.Split(',');
                    result=string.Format(L10n.Get("OfficeStats"),int.Parse(numbers[0]),int.Parse(numbers[1]));
                }
                else result=L10n.Get("ToolClock")+" "+value;
                if (activeQuestion!=null) activeQuestion.Text="MCP · "+L10n.Get(count ? "OfficeCount" : "OfficeTime")+"\n"+activeQuestion.Text;
                return result;
            }
            catch (Exception)
            {
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException(L10n.Get("OfficeFail"));
            }
        }
    }
}
