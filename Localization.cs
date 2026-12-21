using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    internal static class L10n
    {
        // Column order follows AppLanguage, excluding System.
        private static readonly Dictionary<string, string[]> Text = new Dictionary<string, string[]>
        {
            { "Pet", new[] { "需要帮忙吗，主人？", "Need a hand, Master?", "ご主人様、お手伝いしましょうか？", "¿Le ayudo, amo?", "Besoin d’aide, Maître ?" } },
            { "Title", new[] { "小悠助手", "Xiaoyou", "シャオヨウ", "Xiaoyou", "Xiaoyou" } },
            { "Settings", new[] { "⚙ 设置", "⚙ Settings", "⚙ 設定", "⚙ Ajustes", "⚙ Paramètres" } },
            { "Min", new[] { "最小化", "Minimize", "最小化", "Minimizar", "Réduire" } },
            { "Close", new[] { "关闭聊天", "Close chat", "チャットを閉じる", "Cerrar chat", "Fermer la discussion" } },
            { "Actions", new[] { "添加文件 / 更多 ▴", "Files & more ▴", "ファイル・その他 ▴", "Archivos y más ▴", "Fichiers et plus ▴" } },
            { "Add", new[] { "添加文件", "Add files", "ファイルを追加", "Añadir archivos", "Ajouter des fichiers" } },
            { "Skill", new[] { "使用技能", "Use a skill", "スキルを使う", "Usar habilidad", "Utiliser une compétence" } },
            { "Mcp", new[] { "部署 MCP", "Deploy MCP", "MCP を導入", "Implementar MCP", "Déployer MCP" } },
            { "Welcome", new[] { "您好，需要我帮您做什么？", "Hi! How can I help you?", "こんにちは。何をお手伝いしましょうか？", "¡Hola! ¿En qué puedo ayudarte?", "Bonjour ! Comment puis-je vous aider ?" } },
            { "Send", new[] { "发送", "Send", "送信", "Enviar", "Envoyer" } },
            { "Hint", new[] { "输入消息，或拖入文件…", "Type a message or drop files here…", "メッセージを入力、またはファイルをドロップ…", "Escribe un mensaje o arrastra archivos…", "Écrivez un message ou déposez des fichiers…" } },
            { "FileHint", new[] { "输入问题，或直接发送以总结附件", "Ask a question or send to summarize", "質問を入力、またはそのまま送信して要約", "Pregunta o pulsa Enviar para resumir", "Posez une question ou envoyez pour résumer" } },
            { "SettingsTitle", new[] { "设置 · Your-Maid", "Settings · Your-Maid", "設定 · Your-Maid", "Ajustes · Your-Maid", "Paramètres · Your-Maid" } },
            { "Language", new[] { "应用语言", "App language", "アプリの言語", "Idioma de la aplicación", "Langue de l’application" } },
            { "Auto", new[] { "跟随系统", "System default", "システムに合わせる", "Idioma del sistema", "Langue du système" } },
            { "Performance", new[] { "推理性能", "Performance", "パフォーマンス", "Rendimiento", "Performances" } },
            { "Eco", new[] { "节能　减少资源占用，适合边办公边聊", "Eco · Leave more resources for other apps", "省電力　ほかの作業を優先", "Ahorro · Usa menos recursos", "Économie · Réduit les ressources utilisées" } },
            { "Balanced", new[] { "均衡　兼顾速度与占用，推荐日常使用", "Balanced · Recommended for everyday use", "バランス　普段使いにおすすめ", "Equilibrado · Para el día a día", "Équilibré · Recommandé au quotidien" } },
            { "High", new[] { "高性能　优先处理长文档，占用更高", "High · More resources for long documents", "高性能　長文向け、メモリ使用量が増えます", "Alto · Más recursos para textos largos", "Élevé · Plus de ressources pour les longs textes" } },
            { "Reload", new[] { "切换档位后，下次提问时重新加载模型。当前回答不受影响。", "Changing performance reloads the model on your next question without interrupting the current reply.", "性能を変更すると次の質問でモデルを再読み込みします。現在の回答は中断されません。", "Al cambiar el rendimiento, el modelo se recargará con la siguiente pregunta sin interrumpir la respuesta actual.", "Après un changement de performances, le modèle se recharge à la prochaine question sans interrompre la réponse en cours." } },
            { "Large", new[] { "使用大号聊天文字", "Larger chat text", "チャットの文字を大きくする", "Texto del chat más grande", "Agrandir le texte de la discussion" } },
            { "Cancel", new[] { "取消", "Cancel", "キャンセル", "Cancelar", "Annuler" } },
            { "Save", new[] { "保存", "Save", "保存", "Guardar", "Enregistrer" } },
            { "SaveError", new[] { "无法保存设置，请检查个人文件夹的写入权限和磁盘空间。", "Cannot save settings. Check folder permissions and free disk space.", "保存できません。フォルダーの書き込み権限と空き容量を確認してください。", "No se pudo guardar. Comprueba los permisos y el espacio libre.", "Enregistrement impossible. Vérifiez les droits d’écriture et l’espace libre." } },
            { "Exit", new[] { "退出桌宠", "Quit Your-Maid", "終了", "Salir de Your-Maid", "Quitter Your-Maid" } },
            { "Walk", new[] { "桌面闲逛", "Roam on desktop", "デスクトップを歩く", "Pasear por el escritorio", "Se promener sur le bureau" } },
            { "Distance", new[] { "鼠标避让距离", "Distance from pointer", "カーソルとの距離", "Distancia al cursor", "Distance du pointeur" } },
            { "Gpu", new[] { "本地 GPU 加速 · Vulkan", "Local GPU · Vulkan", "ローカル GPU · Vulkan", "GPU local · Vulkan", "GPU local · Vulkan" } },
            { "Low", new[] { "本地 CPU · 低内存模式", "Local CPU · Low memory", "ローカル CPU · 低メモリ", "CPU local · Memoria reducida", "CPU local · Mémoire réduite" } },
            { "Cpu", new[] { "本地 CPU", "Local CPU", "ローカル CPU", "CPU local", "CPU local" } },
            { "Unloaded", new[] { "已休眠", "Asleep", "スリープ中", "En reposo", "En veille" } },
            { "Loading", new[] { "加载中", "Loading", "読み込み中", "Cargando", "Chargement" } },
            { "Ready", new[] { "已就绪", "Ready", "準備完了", "Listo", "Prêt" } },
            { "Generating", new[] { "思考中", "Thinking", "考え中", "Pensando", "Réflexion" } },
            { "Unloading", new[] { "释放中", "Unloading", "解放中", "Liberando memoria", "Libération de mémoire" } },
            { "Error", new[] { "发送可重试", "Send to retry", "再送信してください", "Envía para reintentar", "Renvoyez pour réessayer" } },
            { "Summary", new[] { "请逐份概括附件内容，列出关键信息及需要注意的事项。", "Summarize each attachment, highlighting key facts and points to watch.", "添付ファイルごとに要点と注意点をまとめてください。", "Resume cada archivo adjunto y destaca los datos clave y los puntos que requieren atención.", "Résumez chaque pièce jointe en indiquant les informations clés et les points à surveiller." } },
            { "Stop", new[] { "停止", "Stop", "停止", "Detener", "Arrêter" } },
            { "StopTip", new[] { "停止生成 (Esc)", "Stop generating (Esc)", "生成を停止 (Esc)", "Detener respuesta (Esc)", "Arrêter la réponse (Échap)" } },
            { "Thinking", new[] { "正在思考…", "Thinking…", "考え中…", "Pensando…", "Réflexion en cours…" } },
            { "EmptyReply", new[] { "没有收到有效回复，请重试。", "No reply received. Please try again.", "応答がありません。もう一度お試しください。", "Sin respuesta. Vuelve a intentarlo.", "Aucune réponse. Réessayez." } },
            { "Stopped", new[] { "已停止生成", "Generation stopped", "生成を停止しました", "Respuesta detenida", "Réponse interrompue" } },
            { "Timeout", new[] { "等待超时，请稍后重试。", "Request timed out. Try again later.", "時間切れです。後でもう一度お試しください。", "Tiempo de espera agotado. Inténtalo más tarde.", "Délai dépassé. Réessayez plus tard." } },
            { "Busy", new[] { "请等待当前任务完成后再添加文件。", "Wait for the current task to finish before adding files.", "処理が終わってから追加してください。", "Espera a que termine la tarea para añadir archivos.", "Attendez la fin de la tâche pour ajouter des fichiers." } },
            { "Supported", new[] { "支持的文件", "Supported files", "対応ファイル", "Archivos compatibles", "Fichiers pris en charge" } },
            { "All", new[] { "所有文件", "All files", "すべてのファイル", "Todos los archivos", "Tous les fichiers" } },
            { "Limit", new[] { "最多同时添加 5 份文件。", "Add up to 5 files at a time.", "最大5件まで追加できます。", "Puedes añadir hasta 5 archivos.", "Ajoutez jusqu’à 5 fichiers." } },
            { "Duplicate", new[] { "已添加。", "Already added.", "追加済みです。", "Ya añadido.", "Déjà ajouté." } },
            { "Reading", new[] { "本地读取中…", "Reading locally…", "読み込み中…", "Leyendo localmente…", "Lecture locale…" } },
            { "ReadError", new[] { "读取失败，请检查格式、访问权限或密码保护。", "Check the format, access permissions or password protection.", "形式、アクセス権、パスワード保護を確認してください。", "Comprueba el formato, los permisos o la protección con contraseña.", "Vérifiez le format, les autorisations ou la protection par mot de passe." } },
            { "Check", new[] { "请检查上述文件后再添加其余文件。", "Check these files before adding more.", "上記のファイルを確認してから追加してください。", "Revisa los archivos anteriores antes de añadir más.", "Vérifiez ces fichiers avant d’en ajouter d’autres." } },
            { "Remove", new[] { "移除附件", "Remove attachment", "添付を削除", "Quitar archivo", "Retirer la pièce jointe" } },
            { "Chars", new[] { "已读取 {0} 个字符，随本次对话保留", "{0} characters read, kept for this chat", "{0} 文字をこのチャットに保持", "{0} caracteres leídos, guardados en este chat", "{0} caractères lus, conservés pour cette discussion" } },
            { "Disconnected", new[] { "本地模型连接中断，请重新发送。", "Model disconnected. Send again.", "接続が切れました。再送信してください。", "Se perdió la conexión con el modelo. Vuelve a enviar.", "Connexion au modèle perdue. Renvoyez le message." } },
            { "Excerpts", new[] { "（长文件仅分析选段）", " (Excerpts only for long files)", "（長いファイルは抜粋のみ）", " (Solo fragmentos de archivos largos)", " (Extraits uniquement pour les fichiers longs)" } },
            { "Capacity", new[] { "附件或问题超出模型容量，请减少附件或缩短问题。", "Use fewer attachments or shorten the question.", "添付を減らすか質問を短くしてください。", "Reduce los adjuntos o acorta la pregunta.", "Réduisez le nombre de pièces jointes ou raccourcissez la question." } },
            { "Million", new[] { "文字超过 100 万字符，请拆分文件。", "Over one million characters. Split the file.", "100万文字を超えています。分割してください。", "Más de un millón de caracteres. Divide el archivo.", "Plus d’un million de caractères. Divisez le fichier." } },
            { "Size", new[] { "文件超过 32 MB，请先拆分。", "File exceeds 32 MB. Split it first.", "32 MB を超えています。分割してください。", "El archivo supera los 32 MB. Divídelo.", "Le fichier dépasse 32 Mo. Divisez-le." } },
            { "Empty", new[] { "文件为空。", "File is empty.", "空のファイルです。", "Archivo vacío.", "Fichier vide." } },
            { "Unzip", new[] { "解压后内容过大，请拆分文件。", "Unpacked data is too large. Split the file.", "展開後のサイズが大きすぎます。分割してください。", "Contenido descomprimido demasiado grande. Divide el archivo.", "Contenu décompressé trop volumineux. Divisez le fichier." } },
            { "Format", new[] { "请添加 Word、Excel、PDF 或文本文件。", "Add a Word, Excel, PDF or text file.", "Word、Excel、PDF またはテキストを追加してください。", "Añade un archivo de Word, Excel, PDF o texto.", "Ajoutez un fichier Word, Excel, PDF ou texte." } },
            { "NoText", new[] { "没有可读取的文字。", "No readable text.", "読み取れる文字がありません。", "No hay texto legible.", "Aucun texte lisible." } },
            { "Word", new[] { "未找到 Word 正文。", "Word document body not found.", "Word の本文がありません。", "No se encontró el cuerpo del documento Word.", "Corps du document Word introuvable." } },
            { "Row", new[] { "单行过长，请拆分表格。", "Row too long. Split the sheet.", "行が長すぎます。表を分割してください。", "Fila demasiado larga. Divide la hoja.", "Ligne trop longue. Divisez la feuille." } },
            { "Ocr", new[] { "PDF 无文字层，扫描件请先进行 OCR 识别。", "No text layer. Run OCR on the scanned PDF first.", "文字情報がありません。先に OCR を実行してください。", "PDF sin capa de texto. Aplica OCR primero.", "PDF sans couche de texte. Effectuez d’abord une reconnaissance OCR." } },
            { "Long", new[] { "文本过长，请拆分文件。", "Text too long. Split the file.", "長すぎます。ファイルを分割してください。", "Texto demasiado largo. Divide el archivo.", "Texte trop long. Divisez le fichier." } },
            { "Encoding", new[] { "无法识别文本编码，请另存为 UTF-8。", "Unknown encoding. Save as UTF-8.", "文字コードが不明です。UTF-8 で保存してください。", "Codificación desconocida. Guarda como UTF-8.", "Encodage inconnu. Enregistrez en UTF-8." } },
            { "Model", new[] { "找不到本地模型。", "Local model not found.", "モデルがありません。", "Modelo local no encontrado.", "Modèle local introuvable." } },
            { "Engine", new[] { "找不到本地引擎。", "Local engine not found.", "エンジンがありません。", "Motor local no encontrado.", "Moteur local introuvable." } },
            { "StartError", new[] { "本地引擎启动失败。", "Local engine failed to start.", "起動できませんでした。", "Error al iniciar el motor local.", "Échec du démarrage du moteur local." } },
            { "NotReady", new[] { "本地引擎尚未就绪，请重试。", "Engine not ready. Try again.", "準備中です。再試行してください。", "Motor no disponible. Inténtalo de nuevo.", "Moteur en cours de préparation. Réessayez." } },
            { "TooLong", new[] { "输入或对话过长，请缩短内容或重新打开聊天。", "Shorten your message or reopen the chat.", "入力を短くするかチャットを開き直してください。", "Acorta el mensaje o vuelve a abrir el chat.", "Raccourcissez le message ou rouvrez la discussion." } },
            { "Unavailable", new[] { "本地引擎暂不可用，请检查模型和运行库后重试。", "Local engine unavailable. Check the model and runtime, then retry.", "モデルとランタイムを確認して再試行してください。", "Motor local no disponible. Comprueba el modelo y el entorno de ejecución.", "Moteur local indisponible. Vérifiez le modèle et les bibliothèques, puis réessayez." } },
            { "ReplyLanguage", new[] { "简体中文", "English", "日本語", "español", "français" } },
        };

        internal static AppLanguage Resolve(AppLanguage choice, CultureInfo culture)
        {
            if (choice != AppLanguage.System) return choice;
            switch (culture.TwoLetterISOLanguageName)
            {
                case "zh": return AppLanguage.Chinese;
                case "ja": return AppLanguage.Japanese;
                case "es": return AppLanguage.Spanish;
                case "fr": return AppLanguage.French;
                default: return AppLanguage.English;
            }
        }

        internal static string Get(string key, AppLanguage choice) =>
            Text[key][(int)Resolve(choice, CultureInfo.CurrentUICulture) - 1];

        internal static string Get(string key) => Get(key, Preferences.Language);

        // Popup menus are detached from the window's resource tree.
        internal static void UpdateMenu(ContextMenu menu)
        {
            foreach (var entry in menu.Items)
                if (entry is MenuItem item && item.Tag is string key)
                    item.Header = Get(key);
        }

        internal static void Refresh()
        {
            foreach (var key in Text.Keys)
                Application.Current.Resources["Ui." + key] = Get(key);
        }
    }
}
