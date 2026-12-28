using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    internal static partial class L10n
    {
        // Column order follows AppLanguage, excluding System.
        private static readonly Dictionary<string, string[]> Text = new Dictionary<string, string[]>
        {
            { "PasteChat", new[] { "粘贴文字、截图或文件 (Ctrl+V)", "Paste text, screenshots or files (Ctrl+V)", "テキスト、画像、ファイルを貼り付け (Ctrl+V)", "Pegar texto, capturas o archivos (Ctrl+V)", "Coller du texte, une capture ou des fichiers (Ctrl+V)" } },
            { "PasteUnavailable", new[] { "无法读取剪贴板，请重新复制文字、截图或文件后重试。", "Clipboard unavailable. Copy text, a screenshot or files and retry.", "クリップボードを読み取れません。再度コピーしてください。", "No se puede leer el portapapeles. Vuelve a copiar el contenido.", "Presse-papiers inaccessible. Copiez à nouveau le contenu." } },
            { "PasteLimit", new[] { "粘贴后将超过 3000 字符，请分段粘贴或添加文本文件。", "Over 3,000 characters. Paste less or attach a text file.", "3000文字を超えます。分割するかテキストファイルを添付してください。", "Supera los 3000 caracteres. Pega menos texto o adjunta un archivo.", "Limite de 3 000 caractères dépassée. Collez moins de texte ou joignez un fichier." } },
            { "OfficeAutomation", new[] { "办公自动化", "Office Automation", "業務自動化", "Automatización", "Automatisation" } },
            { "ImageSize", new[] { "图片过大，请裁剪后重试。", "Image too large. Crop it and try again.", "画像が大きすぎます。切り抜いて再試行してください。", "Imagen demasiado grande. Recórtala e inténtalo de nuevo.", "Image trop grande. Recadrez-la et réessayez." } },
            { "NoOcr", new[] { "请先安装 Windows 文字识别语言包。", "Install a Windows OCR language pack first.", "Windows の OCR 言語パックをインストールしてください。", "Instala un paquete de idioma de OCR de Windows.", "Installez un module linguistique OCR de Windows." } },
            { "NoImageText", new[] { "未识别到文字，请尝试更清晰的截图。", "No text detected. Try a clearer screenshot.", "文字を検出できません。より鮮明な画像をお試しください。", "No se detectó texto. Prueba con una captura más clara.", "Aucun texte détecté. Essayez une capture plus nette." } },
            { "ImageHint", new[] { "Ctrl+V 粘贴截图，或拖入图片以在本机识别文字", "Paste a screenshot (Ctrl+V) or drop an image for local OCR", "Ctrl+V でスクリーンショットを貼り付けるか、画像をドロップして端末上で文字を認識", "Pega una captura (Ctrl+V) o arrastra una imagen para reconocer texto localmente", "Collez une capture (Ctrl+V) ou déposez une image pour reconnaître le texte en local" } },
            { "FoldAutomation", new[] { "收起办公侧栏", "Close automation sidebar", "自動化サイドバーを閉じる", "Cerrar la barra de automatización", "Fermer le volet d’automatisation" } },
            { "ClientWeeklyReports", new[] { "客户周报", "Weekly client reports", "顧客別週次レポート", "Informes semanales de clientes", "Rapports hebdomadaires clients" } },
            { "ReportsPreview", new[] { "周报功能尚未开放。后续可在这里导入、审核并导出客户周报。", "Weekly reports are coming soon. You’ll be able to import, review and export them here.", "週次レポート機能は準備中です。今後、ここでレポートの取り込み、確認、書き出しができます。", "Próximamente podrás importar, revisar y exportar informes semanales aquí.", "Vous pourrez bientôt importer, vérifier et exporter vos rapports hebdomadaires ici." } },
            { "SkillRequest", new[] { "请用以下技能处理附件", "Process the attachments using", "添付資料に次のスキルを適用してください", "Procesa los adjuntos con", "Traiter les pièces jointes avec" } },
            { "LocalSkill", new[] { "本地", "Local", "ローカル", "Local", "Local" } },
            { "NoSkills", new[] { "暂无可用技能", "No skills available", "利用できるスキルがありません", "No hay habilidades disponibles", "Aucune compétence disponible" } },
            { "SkippedSkills", new[] { "已跳过无效或不兼容的技能", "Invalid or incompatible skills skipped", "無効または非対応のスキルを除外しました", "Habilidades no válidas o incompatibles omitidas", "Compétences non valides ou incompatibles ignorées" } },
            { "RemoveSkill", new[] { "点击取消使用技能", "Click to remove skill", "クリックしてスキルを解除", "Haz clic para quitar la habilidad", "Cliquer pour retirer la compétence" } },
            { "SkillTooLong", new[] { "内容过长，请缩短输入或取消技能。", "Shorten the message or remove the skill.", "入力を短くするか、スキルを解除してください。", "Acorta el mensaje o quita la habilidad.", "Raccourcissez le message ou retirez la compétence." } },
            { "SkillOn", new[] { "已启用", "Enabled", "有効", "Activa", "Activée" } },
            { "SkillOff", new[] { "已停用", "Disabled", "無効", "Inactiva", "Désactivée" } },
            { "SkillCenter", new[] { "技能管理中心", "Skill center", "スキル管理", "Centro de habilidades", "Gestion des compétences" } },
            { "ImportSkill", new[] { "导入 SKILL.md", "Import SKILL.md", "SKILL.md を取り込む", "Importar SKILL.md", "Importer SKILL.md" } },
            { "SkillHelp", new[] { "离线安装后，点击「使用」即可在当前聊天中生效。只导入可信的文本技能。", "Install offline, then click Use for this chat. Only import trusted text skills.", "オフラインでインストールし、「使う」で現在のチャットに適用します。信頼できるテキストスキルのみ取り込んでください。", "Instala sin conexión y pulsa Usar en este chat. Importa solo habilidades de texto fiables.", "Installez hors ligne puis cliquez sur Utiliser pour cette discussion. Importez uniquement des compétences textuelles fiables." } },
            { "SearchSkills", new[] { "搜索技能", "Search skills", "スキルを検索", "Buscar habilidades", "Rechercher" } },
            { "NoSkillMatch", new[] { "未找到匹配的技能", "No matching skills", "該当するスキルがありません", "Sin coincidencias", "Aucun résultat" } },
            { "InstallSkill", new[] { "安装", "Install", "インストール", "Instalar", "Installer" } },
            { "DisableSkill", new[] { "停用", "Disable", "無効にする", "Desactivar", "Désactiver" } },
            { "EnableSkill", new[] { "启用", "Enable", "有効にする", "Activar", "Activer" } },
            { "UseNow", new[] { "使用", "Use", "使う", "Usar", "Utiliser" } },
            { "AvailableSkill", new[] { "可离线安装", "Available offline", "オフラインで導入可能", "Disponible sin conexión", "Disponible hors ligne" } },
            { "BuiltInSkill", new[] { "内置", "Built-in", "標準", "Integrada", "Intégrée" } },
            { "InstalledSkill", new[] { "安装成功", "Installed", "インストール完了", "Instalada", "Installation réussie" } },
            { "DuplicateSkill", new[] { "已存在同名技能或目录，未覆盖。", "Skill or folder already exists. Nothing was overwritten.", "同名のスキルまたはフォルダーがあります。上書きしませんでした。", "Ya existe la habilidad o carpeta. No se sobrescribió nada.", "La compétence ou le dossier existe déjà. Aucun remplacement." } },
            { "SkillLimit", new[] { "本地技能目录已达 128 个上限。", "Limit of 128 local skill folders reached.", "ローカルスキルの上限は128フォルダーです。", "Límite de 128 carpetas alcanzado.", "Limite de 128 dossiers atteinte." } },
            { "InvalidSkill", new[] { "技能格式不兼容。请检查 SKILL.md 及其所在文件夹名称。", "Unsupported skill. Check SKILL.md and its folder name.", "形式に対応していません。SKILL.md とフォルダー名を確認してください。", "Formato no compatible. Revisa SKILL.md y el nombre de la carpeta.", "Format incompatible. Vérifiez SKILL.md et le nom du dossier." } },
            { "SkillAccess", new[] { "无法读写技能文件，请检查文件权限。", "Cannot access skill files. Check permissions.", "スキルファイルのアクセス権を確認してください。", "Comprueba los permisos de los archivos de habilidades.", "Vérifiez les droits d’accès aux fichiers de compétences." } },
            { "OfficialLibrary", new[] { "官方技能库", "Official library", "公式ライブラリ", "Biblioteca oficial", "Bibliothèque officielle" } },
            { "LocalLibrary", new[] { "返回本地技能", "Back to local skills", "ローカルに戻る", "Volver a locales", "Retour aux compétences locales" } },
            { "OnlineHelp", new[] { "在线目录只下载技能，不上传聊天或文件。安装后可离线使用。", "Downloads skills only. No chats or files are uploaded. Installed skills work offline.", "チャットやファイルを送信せずにスキルを取得します。導入後はオフラインで使えます。", "No se suben chats ni archivos. Las habilidades instaladas funcionan sin conexión.", "Aucun fichier ni discussion envoyé. Les compétences installées fonctionnent hors ligne." } },
            { "LibraryOffline", new[] { "无法连接官方技能库，请稍后重试。本地技能仍可用。", "Library unavailable. Retry later. Local skills still work.", "接続できません。後で再試行してください。ローカルスキルは利用できます。", "Biblioteca no disponible. Inténtalo más tarde. Puedes usar habilidades locales.", "Bibliothèque indisponible. Réessayez plus tard. Les compétences locales restent disponibles." } },
            { "LibraryInvalid", new[] { "技能库或文件校验失败，已取消操作。", "Library or file verification failed. Operation cancelled.", "検証に失敗したため操作を中止しました。", "Verificación fallida. Operación cancelada.", "Échec de la vérification. Opération annulée." } },
            { "DownloadSkill", new[] { "下载安装", "Download & install", "ダウンロードして導入", "Descargar e instalar", "Télécharger et installer" } },
            { "OfficialSource", new[] { "官方精选", "Curated", "公式セレクション", "Selección oficial", "Sélection officielle" } },
            { "PetSize", new[] { "桌宠大小", "Desktop pet size", "デスクトップペットのサイズ", "Tamaño de la mascota", "Taille du compagnon" } },
            { "PetSmall", new[] { "小 · 96 × 96（默认）", "Small · 96 × 96 (default)", "小 · 96 × 96（標準）", "Pequeño · 96 × 96 (predeterminado)", "Petit · 96 × 96 (par défaut)" } },
            { "PetMedium", new[] { "中 · 144 × 144", "Medium · 144 × 144", "中 · 144 × 144", "Mediano · 144 × 144", "Moyen · 144 × 144" } },
            { "PetLarge", new[] { "大 · 192 × 192（原尺寸）", "Large · 192 × 192 (original)", "大 · 192 × 192（元のサイズ）", "Grande · 192 × 192 (original)", "Grand · 192 × 192 (taille initiale)" } },
            { "General", new[] { "普通聊天", "General chats", "通常のチャット", "Chats generales", "Discussions générales" } },
            { "Project", new[] { "切换项目", "Switch project", "プロジェクト切替", "Cambiar de proyecto", "Changer de projet" } },
            { "NewProject", new[] { "＋ 新建项目", "＋ New project", "＋ 新規プロジェクト", "＋ Nuevo proyecto", "＋ Nouveau projet" } },
            { "EditProject", new[] { "项目设置", "Project settings", "プロジェクト設定", "Ajustes del proyecto", "Paramètres du projet" } },
            { "ProjectName", new[] { "项目名称", "Project name", "プロジェクト名", "Nombre del proyecto", "Nom du projet" } },
            { "Folder", new[] { "关联本地文件夹", "Link a local folder", "ローカルフォルダーを関連付ける", "Vincular carpeta local", "Associer un dossier local" } },
            { "Browse", new[] { "浏览…", "Browse…", "参照…", "Examinar…", "Parcourir…" } },
            { "AutoSearch", new[] { "自动检索", "Auto search", "自動検索", "Buscar en archivos", "Recherche auto" } },
            { "SearchHelp", new[] { "从当前项目读取并缓存候选文件，手动添加附件时仅分析附件。", "Search and cache files in this project. Manual attachments take priority.", "このプロジェクトの資料を検索・保存します。添付時は添付のみを使用します。", "Busca y almacena documentos del proyecto. Si adjuntas archivos, solo se usan estos.", "Recherche et mise en cache dans ce projet. Les pièces jointes manuelles sont prioritaires." } },
            { "FindingSources", new[] { "正在检索项目资料…", "Searching project files…", "プロジェクト内を検索中…", "Buscando en el proyecto…", "Recherche dans le projet…" } },
            { "ProjectSources", new[] { "本次提供给模型的项目资料", "Project sources sent to the model", "モデルに渡したプロジェクト資料", "Fuentes del proyecto enviadas al modelo", "Sources du projet transmises au modèle" } },
            { "AttachmentSources", new[] { "本次提供给模型的附件", "Attachments sent to the model", "モデルに渡した添付ファイル", "Adjuntos enviados al modelo", "Pièces jointes transmises au modèle" } },
            { "SourcePart", new[] { "选段", "Excerpts", "抜粋", "Fragmentos", "Extraits" } },
            { "SourceFull", new[] { "全部提取文本", "All extracted text", "抽出した全文", "Todo el texto extraído", "Tout le texte extrait" } },
            { "SearchAdvice", new[] { "请换个关键词、指定文件名或手动添加附件。要进行普通问答，请关闭上方的自动检索。", "Try another keyword, name a file or attach it. For general questions, turn off Auto search above.", "検索語を変えるか、ファイル名を指定するか、資料を添付してください。通常の質問は上の自動検索をオフにしてください。", "Prueba otra palabra, indica el nombre del archivo o adjúntalo. Para preguntas generales, desactiva la búsqueda en archivos.", "Essayez un autre mot-clé, précisez le nom du fichier ou joignez-le. Pour les questions générales, désactivez la recherche auto." } },
            { "NoSources", new[] { "未找到匹配的项目资料。本次未提供文件。", "No matching project sources. No files supplied.", "一致する資料がないため、ファイルは渡していません。", "Sin coincidencias. No se enviaron archivos.", "Aucune correspondance. Aucun fichier transmis." } },
            { "LimitedSearch", new[] { "仅检索或使用了部分资料，可手动添加指定文件。", "Coverage is limited. Attach specific files for more detail.", "資料の一部のみが対象です。必要なファイルを添付してください。", "Cobertura parcial. Puedes adjuntar archivos concretos.", "Couverture partielle. Vous pouvez joindre des fichiers précis." } },
            { "FolderHelp", new[] { "自动检索开启时，提问会在本地读取并缓存候选文档。可在聊天顶部关闭。", "Auto search reads and caches candidate files locally when you ask. Turn it off above the chat.", "自動検索時は候補の文書を端末で読み取り、保存します。チャット上部でオフにできます。", "La búsqueda automática lee y guarda archivos candidatos en caché local. Puedes desactivarla encima del chat.", "La recherche automatique lit et met en cache les fichiers candidats localement. Désactivez-la en haut de la discussion." } },
            { "Subfolders", new[] { "包含子文件夹", "Include subfolders", "サブフォルダーを含める", "Incluir subcarpetas", "Inclure les sous-dossiers" } },
            { "WatchChanges", new[] { "自动检测文件变化", "Watch for changes", "変更を自動検出", "Detectar cambios automáticamente", "Détecter les modifications" } },
            { "ProjectFiles", new[] { "项目文件", "Files", "ファイル", "Archivos", "Fichiers" } },
            { "Rescan", new[] { "重新扫描", "Rescan", "再スキャン", "Volver a buscar", "Réanalyser" } },
            { "ClearCache", new[] { "清理缓存", "Clear cache", "キャッシュを削除", "Vaciar caché", "Vider le cache" } },
            { "CacheHelp", new[] { "每个项目最多缓存 64 MiB 正文。清理缓存不会删除原文件、聊天记录或当前附件。", "Up to 64 MiB of text per project. Clearing the cache keeps originals, chats and current attachments.", "各プロジェクトの本文キャッシュは最大 64 MiB です。削除しても元のファイル、会話、現在の添付は残ります。", "Hasta 64 MiB de texto por proyecto. Vaciar la caché conserva originales, chats y adjuntos actuales.", "Limite de 64 Mio de texte par projet. Vider le cache conserve les originaux, les discussions et les pièces jointes en cours." } },
            { "Cached", new[] { "已缓存", "Cached", "保存済み", "En caché", "En cache" } },
            { "FileStats", new[] { "{0} 个文件 · 正文缓存 {1:N2} MiB", "Files: {0} · Cached text: {1:N2} MiB", "{0} 件 · キャッシュ {1:N2} MiB", "Archivos: {0} · Caché: {1:N2} MiB", "Fichiers : {0} · Cache : {1:N2} Mio" } },
            { "Scanning", new[] { "正在扫描…", "Scanning…", "スキャン中…", "Analizando…", "Analyse en cours…" } },
            { "ScanPaused", new[] { "已暂停，点击重新扫描可继续。", "Paused. Rescan to resume.", "一時停止中です。再スキャンで再開します。", "En pausa. Vuelve a buscar para continuar.", "En pause. Relancez l’analyse pour reprendre." } },
            { "ScanSkipped", new[] { "部分文件或目录无法访问，已跳过。", "Some files or folders could not be accessed.", "一部のファイルまたはフォルダーにアクセスできません。", "Se omitieron archivos o carpetas inaccesibles.", "Certains fichiers ou dossiers sont inaccessibles." } },
            { "WatchFallback", new[] { "实时监听不可用，将定期检查。", "Live updates unavailable. Checking periodically.", "リアルタイム監視ができないため定期的に確認します。", "Se comprobarán los cambios periódicamente.", "Les modifications seront vérifiées périodiquement." } },
            { "ScanFailed", new[] { "扫描失败，请检查文件夹权限和磁盘空间后重试。", "Scan failed. Check folder permissions and disk space, then retry.", "スキャンできません。権限と空き容量を確認してください。", "Error de análisis. Comprueba permisos y espacio libre.", "Échec de l’analyse. Vérifiez les droits et l’espace libre." } },
            { "Instructions", new[] { "项目说明（可选，最多 300 字）", "Project instructions (optional, up to 300 characters)", "プロジェクトの指示（任意、300文字まで）", "Instrucciones opcionales (máx. 300 caracteres)", "Consignes facultatives (300 caractères max.)" } },
            { "InvalidProject", new[] { "请输入未使用的项目名称。", "Enter a unique project name.", "未使用のプロジェクト名を入力してください。", "Escribe un nombre de proyecto único.", "Saisissez un nom de projet unique." } },
            { "MissingFolder", new[] { "文件夹不可用，请重新选择。", "Folder unavailable. Choose another folder.", "フォルダーを選び直してください。", "Carpeta no disponible. Selecciona otra.", "Dossier indisponible. Sélectionnez-en un autre." } },
            { "NewChat", new[] { "＋ 新建聊天", "＋ New chat", "＋ 新しいチャット", "＋ Nuevo chat", "＋ Nouvelle discussion" } },
            { "ChatList", new[] { "历史会话", "Chat history", "チャット履歴", "Historial de chats", "Historique" } },
            { "SearchChats", new[] { "搜索标题或内容", "Search chats", "チャットを検索", "Buscar chats", "Rechercher" } },
            { "ClearSearch", new[] { "清空搜索", "Clear search", "検索をクリア", "Borrar búsqueda", "Effacer la recherche" } },
            { "ChatOptions", new[] { "会话选项", "Chat options", "チャットの操作", "Opciones del chat", "Options de discussion" } },
            { "NoChats", new[] { "发送第一条消息后，会话会显示在这里。", "Your chats will appear here after you send a message.", "メッセージを送信すると、ここに履歴が表示されます。", "Tus chats aparecerán aquí al enviar un mensaje.", "Vos discussions apparaîtront ici après votre premier message." } },
            { "NoResults", new[] { "没有找到匹配的会话", "No matching chats", "一致するチャットはありません", "No se encontraron chats", "Aucune discussion trouvée" } },
            { "RenameChat", new[] { "重命名", "Rename", "名前を変更", "Renombrar", "Renommer" } },
            { "DeleteChat", new[] { "删除", "Delete", "削除", "Eliminar", "Supprimer" } },
            { "ConfirmDelete", new[] { "删除此会话及全部消息？此操作无法撤销。", "Delete this chat and all its messages? This cannot be undone.", "このチャットとすべてのメッセージを削除しますか？元に戻せません。", "¿Eliminar este chat y todos sus mensajes? No se puede deshacer.", "Supprimer cette discussion et tous ses messages ? Cette action est irréversible." } },
            { "ChatBusy", new[] { "请先停止生成或等待读取完成。", "Stop generation or wait for file reading to finish.", "生成を停止するか、読み込みの完了をお待ちください。", "Detén la respuesta o espera a que termine la lectura.", "Arrêtez la réponse ou attendez la fin de la lecture." } },
            { "SearchFailed", new[] { "搜索失败，请重试。", "Search failed. Try again.", "検索に失敗しました。再試行してください。", "No se pudo buscar. Inténtalo de nuevo.", "Échec de la recherche. Réessayez." } },
            { "Older", new[] { "加载更早的消息", "Load earlier messages", "以前のメッセージを表示", "Ver mensajes anteriores", "Voir les messages précédents" } },
            { "Interrupted", new[] { "回复已中断", "Reply interrupted", "回答が中断されました", "Respuesta interrumpida", "Réponse interrompue" } },
            { "SaveWarning", new[] { "聊天记录不可用。本窗口的新消息不会保存，请检查磁盘空间和权限后重新打开聊天。", "History unavailable. New messages won’t be saved. Check disk space and permissions, then reopen the chat.", "履歴を利用できません。新しいメッセージは保存されません。空き容量と権限を確認し、チャットを開き直してください。", "Historial no disponible. No se guardarán los mensajes nuevos. Comprueba el espacio y los permisos y vuelve a abrir el chat.", "Historique indisponible. Les nouveaux messages ne seront pas enregistrés. Vérifiez l’espace disque et les autorisations, puis rouvrez la discussion." } },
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
            { "TooLong", new[] { "输入过长，请缩短内容后重试。", "Shorten your message and try again.", "入力を短くして再試行してください。", "Acorta el mensaje y vuelve a intentarlo.", "Raccourcissez le message et réessayez." } },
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
