using System.Collections.Generic;

namespace Your_Maid
{
    internal static partial class L10n
    {
        static L10n()
        {
            AddMcpStrings();
            AddUpdateStrings();
            AddSearchStrings();
            AddReportStrings();
            var labels = new Dictionary<string, string[]>
            {
                { "PrivateChat", new[] { "临时聊天", "Temporary chat", "一時チャット", "Chat temporal", "Discussion temporaire" } },
                { "ExitPrivate", new[] { "退出临时聊天", "Leave temporary chat", "一時チャットを終了", "Salir del chat temporal", "Quitter le mode temporaire" } },
                { "PrivateInfo", new[] { "消息和附件仅在本次窗口中使用，不保存历史或正文缓存。项目检索已暂停。关闭或退出后无法恢复。", "Messages and attachments stay in this window. No history, document caching or project search. Closing or leaving discards this chat.", "履歴と本文キャッシュは保存せず、プロジェクト検索を停止します。終了すると会話と添付は復元できません。", "Sin historial, caché de texto ni búsqueda de proyecto. Al cerrar o salir se pierde este chat y sus adjuntos.", "Aucun historique, cache de texte ni recherche de projet. Fermer ou quitter efface cette discussion et ses pièces jointes." } },
                { "DiscardPrivate", new[] { "放弃当前临时聊天及附件？此操作无法撤销。", "Discard this temporary chat and its attachments? This cannot be undone.", "一時チャットと添付を破棄しますか？元に戻せません。", "¿Descartar el chat temporal y sus adjuntos? No se puede deshacer.", "Abandonner cette discussion et ses pièces jointes ? Cette action est irréversible." } },
                { "BasicTab", new[] { "常规", "General", "一般", "General", "Général" } },
                { "PrivacyTab", new[] { "存储与隐私", "Storage & privacy", "ストレージとプライバシー", "Almacenamiento y privacidad", "Stockage et confidentialité" } },
                { "PrivateDefault", new[] { "默认使用临时聊天", "Start in temporary chat", "一時チャットで開始", "Iniciar con chat temporal", "Démarrer en mode temporaire" } },
                { "CacheEnabled", new[] { "允许缓存项目文档正文", "Cache project document text", "文書の本文をキャッシュする", "Guardar texto de documentos en caché", "Mettre le texte des documents en cache" } },
                { "LocalNotice", new[] { "普通聊天和项目索引保存在本机，未加密。关闭正文缓存不会删除已有缓存。", "Regular chats and file indexes are stored locally without encryption. Turning off caching keeps existing copies.", "通常の会話と索引は端末に暗号化せず保存します。無効にしても既存のキャッシュは残ります。", "Los chats normales y los índices se guardan sin cifrar en este equipo. Desactivar la caché no borra los datos existentes.", "Les discussions et index sont stockés localement sans chiffrement. Désactiver le cache ne supprime pas son contenu actuel." } },
                { "Usage", new[] { "{0} 个会话 · {1} 条消息\n聊天和项目数据库  {2:N2} MiB\n项目索引与缓存  {3:N2} MiB（其中正文 {4:N2} MiB）", "{0} chats · {1} messages\nChat and project database  {2:N2} MiB\nIndexes and cache  {3:N2} MiB (text: {4:N2} MiB)", "{0} 件の会話 · {1} 件のメッセージ\n会話とプロジェクト  {2:N2} MiB\n索引とキャッシュ  {3:N2} MiB（本文 {4:N2} MiB）", "{0} chats · {1} mensajes\nBase de datos  {2:N2} MiB\nÍndices y caché  {3:N2} MiB (texto: {4:N2} MiB)", "{0} discussions · {1} messages\nBase de données  {2:N2} Mio\nIndex et cache  {3:N2} Mio (texte : {4:N2} Mio)" } },
                { "ExportLabel", new[] { "导出聊天记录", "Export chat history", "履歴のエクスポート", "Exportar historial", "Exporter l’historique" } },
                { "Export", new[] { "导出", "Export", "書き出す", "Exportar", "Exporter" } },
                { "ThisChat", new[] { "当前会话", "Current chat", "現在の会話", "Chat actual", "Discussion actuelle" } },
                { "ThisProject", new[] { "当前分组或项目", "Current group or project", "現在のグループまたはプロジェクト", "Grupo o proyecto actual", "Groupe ou projet actuel" } },
                { "AllChats", new[] { "全部会话（含所有项目）", "All chats across all projects", "全プロジェクトと通常の会話", "Todos los chats y proyectos", "Toutes les discussions et projets" } },
                { "ExportNotice", new[] { "TXT / JSON 文件包含消息及来源名称，未加密。下方清理操作立即生效，与导出范围无关。", "TXT / JSON includes messages and source names without encryption. Cleanup applies immediately to all projects, regardless of export scope.", "TXT / JSON は本文と資料名を含み、暗号化されません。下の削除操作は出力範囲に関係なく全体に即時適用されます。", "TXT / JSON incluye mensajes y fuentes sin cifrar. La limpieza se aplica de inmediato a todos los proyectos, sin importar el alcance de exportación.", "Le fichier TXT / JSON contient les messages et sources sans chiffrement. Le nettoyage est immédiat et indépendant de la sélection d’export." } },
                { "ClearAllCache", new[] { "清理全部正文缓存", "Clear all text caches", "全本文キャッシュ削除", "Vaciar toda la caché", "Vider les caches de texte" } },
                { "EraseAll", new[] { "清空全部聊天记录", "Erase all chats", "全履歴を削除", "Borrar todos los chats", "Effacer les discussions" } },
                { "ConfirmCache", new[] { "清理所有项目的正文缓存？保留原文件、索引和聊天记录。", "Clear cached text for every project? Original files, indexes and chats are kept.", "全プロジェクトの本文キャッシュを削除しますか？元のファイル、索引、会話は残ります。", "¿Vaciar la caché de texto de todos los proyectos? Se conservan originales, índices y chats.", "Vider le cache de texte de tous les projets ? Les fichiers, index et discussions seront conservés." } },
                { "ConfirmHistory", new[] { "永久删除普通聊天、所有项目的聊天记录和当前草稿？项目、原文件和缓存会保留。此操作无法撤销。", "Erase all regular and project chats and drafts? Projects, files and caches are kept. This cannot be undone.", "通常の会話、全プロジェクトの履歴と下書きを削除しますか？プロジェクト、ファイルとキャッシュは残ります。元に戻せません。", "¿Eliminar todos los chats y borradores de todos los proyectos? Se conservan proyectos, archivos y cachés. No se puede deshacer.", "Effacer toutes les discussions et tous les brouillons ? Les projets, fichiers et caches seront conservés. Cette action est irréversible." } },
                { "StorageUnavailable", new[] { "请退出临时聊天或等待任务结束后，在普通窗口管理历史和缓存。", "Manage history and caches in a regular chat when no task is running.", "通常の会話で処理が終了してから履歴とキャッシュを管理できます。", "Gestiona el historial y la caché en un chat normal sin tareas activas.", "Gérez l’historique et le cache dans une discussion normale sans tâche en cours." } },
                { "Working", new[] { "正在处理…", "Working…", "処理中…", "Procesando…", "Traitement…" } },
                { "StorageError", new[] { "操作未完全完成，请检查文件权限和剩余空间。", "Operation incomplete. Check permissions and disk space.", "操作が完了しませんでした。権限と空き容量を確認してください。", "Operación incompleta. Comprueba los permisos y el espacio.", "Opération incomplète. Vérifiez les droits et l’espace libre." } },
                { "NothingExport", new[] { "所选范围内没有聊天记录。", "No chats to export in this selection.", "対象の履歴はありません。", "No hay chats en esta selección.", "Aucune discussion dans cette sélection." } },
                { "ExportDone", new[] { "聊天记录已导出。", "Chat history exported.", "履歴を書き出しました。", "Historial exportado.", "Historique exporté." } },
                { "CleanDone", new[] { "清理完成。", "Cleanup complete.", "削除が完了しました。", "Limpieza terminada.", "Nettoyage terminé." } },
                { "You", new[] { "你", "You", "あなた", "Tú", "Vous" } },
            };
            foreach (var label in labels) Text.Add(label.Key, label.Value);
        }
    }
}
