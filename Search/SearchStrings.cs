namespace Your_Maid
{
    internal static partial class L10n
    {
        private static void AddSearchStrings()
        {
            Text.Add("WebBadCitation", new[] { "部分引用无法匹配，请核对来源。", "Some citations could not be matched. Check the sources.", "一部の引用に対応する出典がありません。ご確認ください。", "Algunas citas no coinciden. Comprueba las fuentes.", "Certaines citations ne correspondent pas. Vérifiez les sources." });
            Text.Add("WebReplyRule", new[] { "请务必用简体中文回答，即使问题和资料使用英文。", "Answer in English even when the question and sources use another language.", "質問と資料が英語でも、必ず日本語で回答してください。", "Responde siempre en español, aunque la pregunta y las fuentes estén en inglés.", "Réponds en français, même si la question et les sources sont en anglais." });
            Text.Add("WebAnswering", new[] { "正在根据网页资料回答…", "Answering from web sources…", "ウェブ資料を基に回答中…", "Preparando la respuesta con fuentes web…", "Rédaction à partir des sources web…" });
            Text.Add("WebAnswerFailed", new[] { "无法生成回答，请查看搜索结果或重试。", "Couldn’t generate an answer. Check the results or retry.", "回答を生成できません。検索結果を確認するか再試行してください。", "No se pudo responder. Revisa los resultados o inténtalo de nuevo.", "Réponse impossible. Consultez les résultats ou réessayez." });
            Text.Add("WebOpenFailed", new[] { "无法打开链接", "Couldn’t open link", "リンクを開けません", "No se pudo abrir el enlace", "Impossible d’ouvrir le lien" });
            Text.Add("WebUnverified", new[] { "未提供有效引用，请核对下方资料。", "No valid citations. Check the sources below.", "有効な引用がありません。以下の資料をご確認ください。", "Sin citas válidas. Consulta las fuentes.", "Aucune citation valide. Vérifiez les sources ci-dessous." });
            Text.Add("WebReading", new[] { "正在提取网页正文…", "Reading pages…", "本文を取得しています…", "Leyendo páginas…", "Lecture des pages…" });
            Text.Add("WebExcerpt", new[] { "查看正文摘录", "Page excerpt", "本文の抜粋", "Ver extracto", "Voir l’extrait" });
            Text.Add("WebExcerptCached", new[] { "查看正文摘录（已缓存）", "Page excerpt (cached)", "本文の抜粋（キャッシュ）", "Extracto en caché", "Extrait en cache" });
            Text.Add("WebAbstract", new[] { "查看论文摘要", "Research abstract", "論文要旨", "Resumen del artículo", "Résumé de l’article" });
            Text.Add("WebAbstractCached", new[] { "查看论文摘要（已缓存）", "Research abstract (cached)", "論文要旨（キャッシュ）", "Resumen en caché", "Résumé en cache" });
            Text.Add("WebSnippetOnly", new[] { "未取得正文，仅显示搜索结果。", "Page text unavailable. Showing the search result only.", "本文を取得できないため、検索結果のみ表示します。", "No se pudo leer la página. Solo se muestra el resultado.", "Texte indisponible. Seul le résultat de recherche est affiché." });
            Text.Add("WebModeHint", new[] { "按需向多个平台发送关键词，请勿输入机密。", "Keywords may go to multiple sites. Avoid secrets.", "必要に応じて複数のサイトに検索語を送信します。機密情報は入力しないでください。", "Se pueden enviar términos a varios sitios. Evita datos confidenciales.", "Des mots-clés peuvent être envoyés à plusieurs sites. Évitez les données sensibles." });
            Text.Add("WebLocal", new[] { "本轮本地回答，未联网", "Local reply · no web request", "今回はローカルで回答", "Respuesta local sin conexión", "Réponse locale hors ligne" });
            Text.Add("WebFollowing", new[] { "正在根据上次资料回答，未联网…", "Using earlier sources offline…", "前の資料を使ってオフラインで回答中…", "Usando fuentes anteriores sin conexión…", "Réutilisation des sources hors ligne…" });
            Text.Add("WebReferences", new[] { "网页来源", "Web sources", "ウェブの出典", "Fuentes web", "Sources web" });
            Text.Add("WebInputHint", new[] { "提问或追问，按需联网", "Ask or follow up · automatic search", "質問や追加の質問を入力", "Pregunta o continúa la conversación", "Posez une question ou poursuivez la discussion" });
            Text.Add("WebSubmit", new[] { "发送", "Send", "送信", "Enviar", "Envoyer" });
            Text.Add("WebStop", new[] { "取消搜索", "Cancel search", "検索を中止", "Cancelar búsqueda", "Annuler la recherche" });
            Text.Add("WebSensitive", new[] { "关键词可能包含敏感信息。仍要发送到外部搜索服务吗？", "These keywords may contain sensitive information. Send them to external search services?", "機密情報が含まれる可能性があります。外部の検索サービスに送信しますか？", "La consulta puede contener datos confidenciales. ¿Quieres enviarla a servicios externos?", "Cette recherche peut contenir des données sensibles. Voulez-vous l’envoyer à des services externes ?" });
            Text.Add("WebFound", new[] { "网页搜索结果（{0} 条）", "Web results ({0})", "ウェブ検索結果（{0} 件）", "Resultados web ({0})", "Résultats web ({0})" });
            Text.Add("WebSourceMicrosoftLearn", new[] { "微软文档", "Microsoft Learn", "Microsoft Learn", "Microsoft Learn", "Microsoft Learn" });
            Text.Add("WebSourceWikipedia", new[] { "维基百科", "Wikipedia", "ウィキペディア", "Wikipedia", "Wikipédia" });
            Text.Add("WebSourceCrossref", new[] { "Crossref 学术文献", "Crossref publications", "Crossref 学術文献", "Publicaciones de Crossref", "Publications Crossref" });
            Text.Add("WebSearchDisclosure", new[] {
                "按需向 Microsoft Learn、维基百科或 Crossref 中的两个平台发送当前问题提炼的关键词和语言。追问可复用已有资料。问题、回答及来源保存在本机。",
                "Keywords from this question and language go to two of Microsoft Learn, Wikipedia and Crossref when needed. Follow-ups can reuse sources. Questions, answers and links are saved locally.",
                "必要時に質問から抽出した検索語と言語を Microsoft Learn、ウィキペディア、Crossref のうち2つに送信します。追加質問には既存の資料を再利用できます。質問、回答と出典は端末に保存されます。",
                "Si hace falta, se envían palabras clave e idioma a dos servicios entre Microsoft Learn, Wikipedia y Crossref. Se pueden reutilizar fuentes. Las preguntas, respuestas y fuentes se guardan localmente.",
                "Si nécessaire, les mots-clés et la langue sont envoyés à deux services parmi Microsoft Learn, Wikipédia et Crossref. Les sources peuvent être réutilisées. Questions, réponses et sources sont enregistrées localement." });
            Text.Add("WebSearchTitle", new[] { "联网搜索", "Web search", "ウェブ検索", "Búsqueda web", "Recherche web" });
            Text.Add("WebSearchSearching", new[] { "正在搜索网页…", "Searching the web…", "ウェブを検索しています…", "Buscando en la web…", "Recherche sur le Web…" });
            Text.Add("WebSearchDisabled", new[] { "此会话未开启联网搜索。", "Web search is off for this chat.", "このチャットではウェブ検索がオフです。", "La búsqueda web está desactivada en este chat.", "La recherche web est désactivée pour cette discussion." });
            Text.Add("WebSearchPrivate", new[] { "临时聊天中不使用联网搜索。", "Web search is disabled in temporary chats.", "一時チャットではウェブ検索を利用できません。", "Las búsquedas web no están disponibles en chats temporales.", "La recherche web est désactivée dans les discussions temporaires." });
            Text.Add("WebSearchUnavailable", new[] { "尚未接入搜索服务，可以继续离线聊天。", "No search service is connected. You can still chat offline.", "検索サービスに未接続です。オフラインで会話を続けられます。", "No hay un servicio de búsqueda conectado. Puedes seguir chateando sin conexión.", "Aucun service de recherche connecté. Vous pouvez continuer hors ligne." });
            Text.Add("WebSearchInvalidQuery", new[] { "请输入 1 至 256 个字符的单行关键词。", "Enter 1–256 characters on one line.", "検索語を1～256文字で1行に入力してください。", "Escribe de 1 a 256 caracteres en una sola línea.", "Saisissez entre 1 et 256 caractères sur une seule ligne." });
            Text.Add("WebSearchBusy", new[] { "上一次搜索还没结束，请稍候。", "A search is already in progress. Please wait.", "検索中です。しばらくお待ちください。", "Ya hay una búsqueda en curso. Espera un momento.", "Une recherche est déjà en cours. Veuillez patienter." });
            Text.Add("WebSearchSuccess", new[] { "搜索完成。", "Search complete.", "検索が完了しました。", "Búsqueda completada.", "Recherche terminée." });
            Text.Add("WebSearchEmpty", new[] { "没有找到可用的网页，请换个关键词。", "No usable results. Try different keywords.", "結果がありません。別の検索語をお試しください。", "No hay resultados útiles. Prueba otras palabras clave.", "Aucun résultat utilisable. Essayez d’autres mots-clés." });
            Text.Add("WebSearchTimeout", new[] { "搜索超时，请稍后重试。", "Search timed out. Try again later.", "検索がタイムアウトしました。後でもう一度お試しください。", "Se agotó el tiempo de búsqueda. Inténtalo más tarde.", "Le délai de recherche a expiré. Réessayez plus tard." });
            Text.Add("WebSearchCancelled", new[] { "搜索已取消。", "Search cancelled.", "検索をキャンセルしました。", "Búsqueda cancelada.", "Recherche annulée." });
            Text.Add("WebSearchFailed", new[] { "联网搜索失败，可以继续离线聊天。", "Web search failed. You can still chat offline.", "検索に失敗しました。オフラインで会話を続けられます。", "La búsqueda falló. Puedes seguir chateando sin conexión.", "La recherche a échoué. Vous pouvez continuer hors ligne." });
        }
    }
}
