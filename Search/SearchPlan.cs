using System.Text.RegularExpressions;

namespace Your_Maid.Search
{
    // Deterministic local routing. No model startup and no history in outbound queries.
    internal enum SearchIntent { Local, FollowUp, Lookup }

    internal sealed class SearchPlan
    {
        internal readonly SearchIntent Intent;
        internal readonly string Keywords;

        private SearchPlan(SearchIntent intent, string keywords = "")
        {
            Intent = intent;
            Keywords = keywords;
        }

        private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex Offline = new Regex(
            @"(?:不要|不用|无需|禁止|别|不允许|不必|不能|请勿)(?:再|进行|使用)?(?:联网|上网|搜索|网络|网上)|仅用本地|离线回答|オフラインで|(?:検索|接続|ネット利用)しな(?:い|く)|ネットを使わず|\b(?:offline|without (?:using )?(?:the )?(?:internet|web|search)|(?:do not|don['’]t|never|no) (?:use (?:the )?)?(?:go online|browse|search|internet|web|online)|sin (?:usar )?(?:internet|conexión|buscar)|no (?:busques|uses internet)|hors ligne|sans (?:internet|connexion|recherche)|ne (?:cherche\w*|recherche\w*) pas)\b", Flags);
        private static readonly Regex Fresh = new Regex(
            @"联网|上网|搜一下|搜索|查一下|重新查|最新|今天|实时|现在|ニュース|検索|調べ|今日|現在|\b(search|look up|online|latest|today|current|now|buscar?|busca|actual|hoy|últim[oa]s?|recherche[rz]?|cherche[rz]?|aujourd.hui|actuel\w*|récent\w*)\b", Flags);
        private static readonly Regex Follow = new Regex(
            @"刚才|上面|上述|上一个|之前的|其中|第[一二三四五六七八\d]+[个项篇条点]|这些|它们?|那[个么]|继续|展开说|详细点|再解释|再说|简短点|上次来源|引用的|总结一下|それ|これら|先ほど|さっき|詳しく|続け|出典|要約|[1-8]番目|\[[1-8]\]|\b(it|that|those|them|these|its|their|above|previous|continue|elaborate|more details|tell me more|what about|your sources?|summari[sz]e|the (first|second|third)|eso|esto|anterior|continúa|más detalles|tus fuentes?|res[uú]me\w*|el primero|la segunda|cela|ça|précédent\w*|continuez|plus de détails|détaille\w*|le premier|la deuxième)\b", Flags);
        private static readonly Regex Local = new Regex(
            @"^(你好|您好|嗨|早上好|谢谢|多谢|再见|こんにちは|ありがとう(ございます)?|おはよう|さようなら|hello|hi|thanks|thank you|bye|hola|gracias|adiós|bonjour|salut|merci|au revoir)[\s!！,.，。?？]*$|^(?:请|帮我|请帮我)?(?:翻译|润色|改写|起草|写一|写封|总结|计算|讲个笑话)|翻訳して|書き直して|作成して|計算して|^\s*[\d.+*/×÷() =-]+$|^(?:please |por favor |veuillez )?(?:translate|rewrite|draft|write|calculate|summari[sz]e|traduce|redacta|escribe|calcula|traduire|traduis|rédige|écris|calcule|résume)\b",Flags);
        private static readonly Regex Prefix = new Regex(
            @"^(?:(?:请问|请帮我|麻烦帮我|帮我|请|联网|搜索一下|搜索|查询一下|查一下|搜一下|告诉我|我想知道|什么是|教えてください|please|can you|could you|search for|look up|what is|tell me about|por favor|busca|qué es|s.il vous plaît|recherche|cherche|qu.est-ce que)(?=\s|[\u3000-\u9fff])[\s:：]*)+", Flags);

        internal static SearchPlan Decide(string text, bool hasPages)
        {
            text = text.Trim();
            if (text.Length == 0 || Offline.IsMatch(text) || text.Contains("\n") || text.Contains("\r"))
                return new SearchPlan(SearchIntent.Local);
            bool fresh = Fresh.IsMatch(text);
            if (!fresh && hasPages && Follow.IsMatch(text)) return new SearchPlan(SearchIntent.FollowUp);
            // Editing and arithmetic stay local even when the supplied text mentions dates.
            if (Local.IsMatch(text)) return new SearchPlan(SearchIntent.Local);
            if (!fresh && hasPages && Regex.IsMatch(text,
                @"^(来源|引用|sources?|fuentes?|还有呢|为什么呢|然后呢|再详细一点|どうして|なぜ|他には|why|how so|and then|¿?por qué|¿?y luego|pourquoi|et ensuite)[？?。!！\s]*$",Flags))
            {
                return new SearchPlan(SearchIntent.FollowUp);
            }
            string query = Regex.Replace(text,@"\s+"," ").Trim('¿','?','？','。','!','！',' ');
            query = Prefix.Replace(query,"");
            query = Regex.Replace(query,@"^(?:请帮我|请问|帮我|请)?(?:联网)?(?:搜索一下|搜一下|查一下|搜索|查询|什么是|告诉我|联网查找)\s*","").Trim();
            query = Regex.Replace(query,@"(について教えてください|を検索してください|を教えて|是什么|有哪些|吗)$","").Trim();
            if (query.Length == 0) query = text;
            return new SearchPlan(SearchIntent.Lookup,query);
        }
    }
}
