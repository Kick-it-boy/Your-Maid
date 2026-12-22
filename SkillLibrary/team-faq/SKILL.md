---
name: team-faq
description: Group repeated questions and flag missing answers.
license: Apache-2.0
metadata:
  source: https://github.com/anthropics/skills/blob/main/skills/internal-comms/examples/faq-answers.md
  attribution: Anthropic internal-comms, rewritten and localized for offline use by Your-Maid
  title-zh: "常见问题整理"
  description-zh: "合并重复提问，整理已有答复和待确认事项。"
  request-zh: "请根据附件整理常见问题。"
  format-zh: "按主题列出问题和回答，缺少依据时写待确认。"
  title-en: "Team FAQ"
  description-en: "Group repeated questions and flag missing answers."
  request-en: "Create an FAQ from the attachments."
  format-en: "Use question and answer pairs by topic. Mark unanswered items Pending."
  title-ja: "よくある質問"
  description-ja: "重複する質問をまとめ、未解決の項目を示します。"
  request-ja: "添付資料からよくある質問を作成してください。"
  format-ja: "テーマ別の一問一答形式で、不明点は要確認としてください。"
  title-es: "Preguntas frecuentes"
  description-es: "Agrupa preguntas similares y señala respuestas pendientes."
  request-es: "Crea preguntas frecuentes con los adjuntos."
  format-es: "Agrupa preguntas y respuestas por tema. Marca lo desconocido como pendiente."
  title-fr: "Questions fréquentes"
  description-fr: "Regrouper les questions similaires et signaler les réponses manquantes."
  request-fr: "Prépare une FAQ à partir des pièces jointes."
  format-fr: "Groupe les questions et réponses par thème. Indique les points à confirmer."
---
Turn supplied team questions and notes into a concise FAQ. Merge equivalent questions, prioritize repeated topics, and answer only from the supplied evidence. Explicitly flag unresolved questions. Omit names of questioners and personal details.
