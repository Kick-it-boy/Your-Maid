namespace Your_Maid
{
    internal static partial class L10n
    {
        private static void AddReportStrings()
        {
            Text.Add("RKit", new[] { "导出练习包", "Export lab kit", "教材を出力", "Exportar kit", "Exporter le kit" });
            Text.Add("RKitSaved", new[] { "练习包已保存。请先解压 ZIP，再打开 Guide.pdf。", "Kit saved. Extract the ZIP and open Guide.pdf.", "教材を保存しました。ZIP を展開し Guide.pdf を開いてください。", "Kit guardado. Extrae el ZIP y abre Guide.pdf.", "Kit enregistré. Décompressez le ZIP et ouvrez Guide.pdf." });
            Text.Add("RGuide", new[] { "教程 PDF", "PDF guide", "PDF ガイド", "Guía PDF", "Guide PDF" });
            Text.Add("RGuideError", new[] { "无法打开教程。请检查临时目录和默认 PDF 阅读器。", "Cannot open the guide. Check your temporary folder and default PDF reader.", "ガイドを開けません。一時フォルダーと既定の PDF リーダーを確認してください。", "No se puede abrir la guía. Comprueba la carpeta temporal y el lector PDF predeterminado.", "Ouverture impossible. Vérifiez le dossier temporaire et le lecteur PDF par défaut." });
            Text.Add("Rpending_review", new[] { "待审核", "Pending review", "確認待ち", "Pendiente", "À vérifier" });
            Text.Add("Rapproved", new[] { "已批准", "Approved", "承認済み", "Aprobado", "Approuvé" });
            Text.Add("Rreturned", new[] { "已退回", "Returned", "差し戻し", "Devuelto", "Renvoyé" });
            Text.Add("Rrevised", new[] { "已修改，待送审", "Revised · Submit for review", "修正済み・再提出待ち", "Revisado · Pendiente de envío", "Modifié · À soumettre" });
            Text.Add("RHistorical", new[] { "历史版本 · 只读", "Previous version · Read only", "旧版・読み取り専用", "Versión anterior · Solo lectura", "Ancienne version · Lecture seule" });
            Text.Add("RLocalReview", new[] { "本机审核 · 编辑副本", "Local review · Working copy", "ローカル確認・編集用コピー", "Revisión local · Copia editable", "Révision locale · Copie de travail" });
            Text.Add("RReason", new[] { "退回原因（退回时必填）", "Reason required for return", "差し戻し理由（必須）", "Motivo obligatorio para devolver", "Motif requis pour renvoyer" });
            Text.Add("RRepeat", new[] { "已导出过，确认再次导出", "Already exported. Confirm another copy", "再エクスポートを確認", "Confirmar otra exportación", "Confirmer un nouvel export" });
            Text.Add("REdit", new[] { "保存修改", "Save edits", "変更を保存", "Guardar cambios", "Enregistrer" });
            Text.Add("RDiscard", new[] { "撤销未保存修改", "Discard changes", "変更を破棄", "Descartar cambios", "Annuler les modifications" });
            Text.Add("RApprove", new[] { "批准", "Approve", "承認", "Aprobar", "Approuver" });
            Text.Add("RReturn", new[] { "退回", "Return", "差し戻す", "Devolver", "Renvoyer" });
            Text.Add("RSubmit", new[] { "重新送审", "Resubmit", "再提出", "Reenviar", "Soumettre à nouveau" });
            Text.Add("RExport", new[] { "导出 Word", "Export Word", "Word 出力", "Exportar Word", "Exporter Word" });
            Text.Add("RAudit", new[] { "操作记录", "Activity", "操作履歴", "Historial", "Historique" });
            Text.Add("RUnsaved", new[] { "离开前请保存，修改后需要重新审核。", "Save before leaving. Changes require review.", "移動前に保存してください。変更後は再確認が必要です。", "Guarda antes de salir. Los cambios requieren revisión.", "Enregistrez avant de quitter. Toute modification nécessite une révision." });
            Text.Add("RExists", new[] { "文件已存在，请另选文件名。", "File exists. Choose a new name.", "別のファイル名を選択してください。", "El archivo existe. Elige otro nombre.", "Fichier existant. Choisissez un autre nom." });
            Text.Add("RExported", new[] { "已导出 Word 文档。", "Word document exported.", "Word 文書を出力しました。", "Documento Word exportado.", "Document Word exporté." });
            Text.Add("RRecorded", new[] { "已保存审核记录。", "Review recorded.", "確認履歴を保存しました。", "Revisión guardada.", "Révision enregistrée." });
            Text.Add("RReviewConflict", new[] { "请返回列表，重新核对版本和审核状态。", "Reopen the report to check its version and status.", "再度開き、版と状態を確認してください。", "Vuelve a comprobar versión y estado.", "Rouvrez le rapport et vérifiez sa version et son état." });
            Text.Add("RWriteFailed", new[] { "无法完成导出，请检查位置和写入权限。", "Export failed. Check folder and permissions.", "出力先と書き込み権限を確認してください。", "Revisa la carpeta y los permisos de escritura.", "Vérifiez le dossier et les droits d’écriture." });
            Text.Add("RConnection", new[] { "n8n · 只读同步", "n8n · Read-only sync", "n8n · 読み取り専用同期", "n8n · Solo lectura", "n8n · Lecture seule" });
            Text.Add("REnable", new[] { "启用连接", "Enable connection", "接続を有効化", "Activar conexión", "Activer la connexion" });
            Text.Add("RDisclosure", new[] { "测试和同步会向下方地址发送 week_start 和密钥，仅限 HTTPS 或本机 HTTP。测试不入库。取消勾选并保存可删除配置。", "Test and sync send week_start and the key to the URL below. HTTPS or loopback HTTP only. Testing does not import. Uncheck and save to forget settings.", "テストと同期は下の URL に week_start とキーを送信。HTTPS またはローカル HTTP のみ。テストは取込なし。チェックを外して保存すると設定を削除。", "La prueba y la sincronización envían week_start y la clave a esta URL. Solo HTTPS o HTTP local. La prueba no importa datos. Desmarca y guarda para borrar la configuración.", "Test et synchro envoient week_start et la clé à cette URL. HTTPS ou HTTP local uniquement. Le test ne fait aucun import. Décochez et enregistrez pour effacer les paramètres." });
            Text.Add("RSaveSync", new[] { "保存设置", "Save settings", "設定を保存", "Guardar", "Enregistrer" });
            Text.Add("RProbe", new[] { "测试连接", "Test connection", "接続テスト", "Probar conexión", "Tester la connexion" });
            Text.Add("RFetch", new[] { "同步本周次", "Sync selected week", "指定週を同期", "Sincronizar semana", "Synchroniser la semaine" });
            Text.Add("RStopSync", new[] { "取消请求", "Cancel request", "中止", "Cancelar", "Annuler" });
            Text.Add("RLastSync", new[] { "最近同步", "Last sync", "前回の同期", "Última sincronización", "Dernière synchro" });
            Text.Add("RSavedSync", new[] { "设置已保存", "Settings saved", "保存しました", "Ajustes guardados", "Paramètres enregistrés" });
            Text.Add("RConfig", new[] { "请检查地址和密钥，启用后保存设置。", "Check URL and key, enable and save settings.", "URL とキーを確認し、有効にして保存してください。", "Comprueba URL y clave, activa y guarda.", "Vérifiez URL et clé, activez et enregistrez." });
            Text.Add("RProbeOk", new[] { "连接成功，批次有效。", "Connected. Valid batch.", "接続成功。バッチは有効です。", "Conexión correcta. Lote válido.", "Connexion réussie. Lot valide." });
            Text.Add("RCancelled", new[] { "已取消", "Cancelled", "中止しました", "Cancelado", "Annulé" });
            Text.Add("RNetwork", new[] { "连接或服务错误", "Connection or service error", "接続またはサービスエラー", "Error de conexión o servicio", "Erreur de connexion ou de service" });
            Text.Add("RTimeout", new[] { "读取超时", "Read timed out", "タイムアウト", "Tiempo agotado", "Délai dépassé" });
            Text.Add("RRateLimit", new[] { "429 请求过于频繁", "429 Too many requests", "429 リクエスト過多", "429 Demasiadas solicitudes", "429 Trop de requêtes" });
            Text.Add("RAuth401", new[] { "401 认证失败", "401 Authentication failed", "401 認証失敗", "401 Error de autenticación", "401 Échec de l’authentification" });
            Text.Add("RAuth403", new[] { "403 无访问权限", "403 Access denied", "403 アクセス拒否", "403 Acceso denegado", "403 Accès refusé" });
            Text.Add("RNotReady", new[] { "404 暂无完成批次，请核对地址和周次。", "404 No batch. Check URL and week.", "404 バッチなし。URL と週を確認。", "404 Sin lote. Revisa URL y semana.", "404 Aucun lot. Vérifiez URL et semaine." });
            Text.Add("RIncomplete", new[] { "409 批次不完整", "409 Incomplete batch", "409 バッチが不完全です", "409 Lote incompleto", "409 Lot incomplet" });
            Text.Add("RMissingCurrent", new[] { "缺少本周数据", "Current week missing", "対象週のデータなし", "Faltan datos de esta semana", "Données de la semaine manquantes" });
            Text.Add("RWeekLabel", new[] { "周一日期", "Week starting", "週の開始日", "Inicio de semana", "Début de semaine" });
            Text.Add("RImport", new[] { "导入 JSON", "Import JSON", "JSON を取込", "Importar JSON", "Importer JSON" });
            Text.Add("RDemo", new[] { "导入演示数据", "Import demo", "デモを取込", "Importar demo", "Importer la démo" });
            Text.Add("RClear", new[] { "清除演示数据", "Clear demo", "デモを削除", "Borrar demo", "Effacer la démo" });
            Text.Add("RConfirm", new[] { "确定清除所有周次的演示批次及其导入记录？普通导入及其引用的版本会保留。", "Delete demo batches and their import history for all weeks? Regular imports and their versions will be kept.", "全週のデモとその取込履歴を削除しますか？通常の取込とそのバージョンは残ります。", "¿Borrar todas las semanas de demo y su historial? Se conservarán las importaciones normales y sus versiones.", "Effacer tous les lots de démo et leur historique ? Les imports ordinaires et leurs versions seront conservés." });
            Text.Add("RCleared", new[] { "演示数据已清除。", "Demo data cleared.", "デモを削除しました。", "Demo borrada.", "Démo effacée." });
            Text.Add("RLoading", new[] { "正在读取周报…", "Reading reports…", "読み込み中…", "Leyendo informes…", "Lecture des rapports…" });
            Text.Add("RImported", new[] { "新增 {0} 个版本，跳过 {1} 个重复版本。", "Added {0} versions · Skipped {1} duplicates", "追加 {0} 件 · 重複 {1} 件をスキップ", "Versiones nuevas {0} · Duplicadas {1}", "Versions ajoutées {0} · Doublons ignorés {1}" });
            Text.Add("RTotals", new[] { "客户 {0}  ·  待审核 {1}  ·  错误 {2}", "Clients {0}  ·  Pending review {1}  ·  Errors {2}", "顧客 {0}  ·  確認待ち {1}  ·  エラー {2}", "Clientes {0}  ·  Pendientes {1}  ·  Errores {2}", "Clients {0}  ·  À vérifier {1}  ·  Erreurs {2}" });
            Text.Add("RAll", new[] { "全部", "All", "すべて", "Todos", "Tous" });
            Text.Add("RRisk", new[] { "有风险标记", "Flagged", "要注意", "Con alertas", "Avec alertes" });
            Text.Add("RErrors", new[] { "错误", "Errors", "エラー", "Errores", "Erreurs" });
            Text.Add("REmpty", new[] { "导入本地周报 JSON（最大 5 MiB）。使用“导入演示数据”加载样例，之后可单独清除。", "Import a local report JSON file (up to 5 MiB). Use Import demo for samples you want to clear later.", "ローカル JSON（最大 5 MiB）を取り込みます。サンプルは「デモを取込」で後から削除できます。", "Importa un JSON local de hasta 5 MiB. Usa Importar demo para poder borrar los ejemplos después.", "Importez un JSON local de 5 Mio maximum. Utilisez Importer la démo pour effacer les exemples plus tard." });
            Text.Add("RNoMatches", new[] { "此筛选条件下没有周报。", "No matching reports.", "該当するレポートはありません。", "Sin resultados.", "Aucun résultat." });
            Text.Add("RBack", new[] { "← 返回列表", "← Back to reports", "← 一覧に戻る", "← Volver a la lista", "← Retour à la liste" });
            Text.Add("Rready", new[] { "待审核", "Pending review", "確認待ち", "Pendiente", "À vérifier" });
            Text.Add("Rdata_error", new[] { "数据错误", "Data error", "データエラー", "Error de datos", "Erreur de données" });
            Text.Add("Rdraft_error", new[] { "草稿错误", "Draft error", "下書きエラー", "Error de borrador", "Erreur de brouillon" });
            Text.Add("RLEADS_DOWN", new[] { "线索下降", "Leads down", "見込み客減少", "Menos prospectos", "Prospects en baisse" });
            Text.Add("RZERO_LEADS", new[] { "零线索", "Zero leads", "見込み客なし", "Sin prospectos", "Aucun prospect" });
            Text.Add("RNO_BASELINE", new[] { "缺少上周数据", "No baseline", "前週データなし", "Sin referencia", "Sans référence" });
            Text.Add("RLeads", new[] { "线索", "Leads", "見込み客", "Prospectos", "Prospects" });
            Text.Add("RCloses", new[] { "成交", "Closes", "成約", "Cierres", "Ventes" });
            Text.Add("RSpend", new[] { "花费", "Spend", "費用", "Gasto", "Dépenses" });
            Text.Add("RRevenue", new[] { "收入", "Revenue", "売上", "Ingresos", "Revenus" });
            Text.Add("RRate", new[] { "成交率", "Close rate", "成約率", "Tasa de cierre", "Taux de conversion" });
            Text.Add("RChange", new[] { "线索环比", "Weekly change in leads", "見込み客の前週比", "Cambio semanal de prospectos", "Variation hebdomadaire des prospects" });
            Text.Add("RCurrent", new[] { "本周", "Current week", "対象週", "Semana actual", "Semaine en cours" });
            Text.Add("RPrevious", new[] { "上周", "Previous week", "前週", "Semana anterior", "Semaine précédente" });
            Text.Add("RDraft", new[] { "英文草稿", "English draft", "英語の下書き", "Borrador en inglés", "Brouillon anglais" });
            Text.Add("RAction", new[] { "行动建议", "Suggested action", "推奨アクション", "Acción sugerida", "Action suggérée" });
            Text.Add("RDatabase", new[] { "无法访问本地周报库，请重新打开侧栏或检查存储权限。", "Cannot access the report database. Check storage permissions.", "レポート DB にアクセスできません。権限をご確認ください。", "No se puede acceder a la base de informes. Revisa los permisos.", "Base des rapports inaccessible. Vérifiez les autorisations." });
            Text.Add("RInvalid", new[] { "批次无效，请检查 JSON 是否完整、字段类型和草稿状态。", "Invalid batch. Check JSON, field types and draft status.", "無効なバッチです。JSON、型、下書き状態を確認してください。", "Lote no válido. Revisa JSON, tipos y estado del borrador.", "Lot invalide. Vérifiez le JSON, les types et le brouillon." });
            Text.Add("RSchema", new[] { "不支持此数据格式版本。", "Unsupported schema version.", "未対応のスキーマです。", "Versión de esquema no compatible.", "Version de schéma non prise en charge." });
            Text.Add("RTooBig", new[] { "文件超过 5 MiB。", "File exceeds 5 MiB.", "5 MiB を超えています。", "El archivo supera 5 MiB.", "Le fichier dépasse 5 Mio." });
            Text.Add("RWeek", new[] { "周次冲突或日期不是周一。", "Week conflict or date is not a Monday.", "週の不一致または月曜日以外の日付です。", "Semana incompatible o fecha distinta de lunes.", "Semaine incompatible ou date autre qu’un lundi." });
            Text.Add("RDuplicate", new[] { "批次内客户 ID 重复。", "Duplicate client ID in batch.", "顧客 ID が重複しています。", "ID de cliente duplicado.", "Identifiant client en double." });
            Text.Add("RConflict", new[] { "同一版本内容冲突，整批未导入。", "Version content conflict. Batch rejected.", "同じ版で内容が異なるため取込を中止しました。", "Conflicto de versión. Lote rechazado.", "Conflit de version. Lot refusé." });
            Text.Add("RBatch", new[] { "已有批次的客户或版本不一致。", "Batch membership or revision mismatch.", "既存バッチの顧客または版が異なります。", "Clientes o versiones del lote incompatibles.", "Clients ou versions du lot incompatibles." });
            Text.Add("RMetrics", new[] { "指标或风险标记与原始数据不符。", "Metrics or flags disagree with source data.", "指標または警告が元データと一致しません。", "Métricas o alertas incompatibles con los datos.", "Indicateurs ou alertes incompatibles avec les données." });
            Text.Add("RFile", new[] { "无法读取文件，请检查路径和访问权限。", "Cannot read file. Check path and permissions.", "パスと権限を確認してください。", "Comprueba la ruta y los permisos.", "Vérifiez le chemin et les autorisations." });
        }
    }
}
