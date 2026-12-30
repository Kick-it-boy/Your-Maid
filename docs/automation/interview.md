# Your-Maid | Weekly reporting demo

## Architecture

```mermaid
flowchart TD
  A["Manual run or planned Toronto schedule"] --> B["n8n generation workflow"]
  C[("Google Sheets · Clients and Performance")] -->|Read| B
  B --> D["Join by client and week · Validate · Calculate KPIs"]
  D --> E{"Valid input and no reusable draft?"}
  E -->|Yes · metrics and flags only| F["Local model or mock provider"]
  F --> G["Validate English JSON · isolate errors"]
  E -->|Reuse or data error| H["Assemble revisions"]
  G --> H
  H -->|Append changed versions and verify| I[("Reports")]
  I -->|After verification| J[("Batches · completion manifests")]
  K["WPF sidebar"] -->|Authenticated GET · week_start| L["n8n read-only workflow"]
  J -->|Latest complete manifest| L
  I -->|Exact referenced versions| L
  L --> M["Validate batch · transactional import"]
  N["Offline JSON file"] --> M
  M --> O[("Local SQLite · versions and audit events")]
  O --> K
  K --> P["Edit · return · resubmit · approve"]
  P -->|Save locally| O
  O --> Q{"Latest revision and approved text match?"}
  Q -->|Yes| R["DOCX at user-selected path"]
  Q -->|No| P
```

The desktop never triggers generation. A completed batch may include client-level errors. Google Sheets is not a transactional database. A single writer publishes a manifest last, and readers resolve only the versions it names.

## Field dictionary

|Location|Fields|Meaning and checks|
|---|---|---|
|Clients|client_id, client_name, manager, active|Unique case-sensitive text ID, display name, owner and TRUE/FALSE switch. Keep leading zeros. Inactive clients are excluded.|
|Performance|client_id, week_start|Unique client and Toronto Monday, YYYY-MM-DD. Match the prior week by date.|
|Performance|spend_cents, revenue_cents, leads, closes|Nonnegative integers. Currency is CAD cents. Closes cannot exceed leads.|
|Report|current, previous|Raw performance fields. A missing prior week has no comparison baseline.|
|metrics|cpl_cents, close_rate_pct|Spend divided by leads, rounded to cents. Closes divided by leads times 100. Undefined ratios are null.|
|metrics|roas, leads_change_pct|Revenue divided by spend. Change in leads divided by prior leads times 100. Display null as N/A.|
|Report|flags, errors|LEADS_DOWN uses the unrounded decline of at least 30%. ZERO_LEADS and NO_BASELINE describe distinct cases. Errors are codes.|
|Report|status, draft|ready, data_error or draft_error. Only ready contains summary, one to three observations and suggested_action.|
|Reports|report_key, revision, batch_id, payload_json|Client ID plus pipe plus Monday. Revision starts at 1. First writing batch ID is retained. Payload contains report and meta with rules, prompt, mode and model.|
|Batches|batch_id, week_start, completed_at_utc, manifest_json|Completion time in UTC and every report_key/revision pair, including reused rows.|
|GET response|schema_version, batch_id, week_start, generated_at_utc, reports|Version 1, one week, 1–5000 unique clients, UTF-8, at most 5 MiB. The API projects report only.|
|SQLite|Reports.review, ReviewEvents|Local state, UTC timestamp, action, edited text and return reason. Approval is bound to a specific version and text.|
|Run statistics|attempts, added, reused, ready, data_error, draft_error|Attempts include retries and simulated responses. Count real model calls separately. Reused rows differ from desktop import skips.|

## Access boundaries

|Actor|Allowed action|Boundary|
|---|---|---|
|Generation workflow|Read both source tabs and prior reports, append and verify Reports, append Batches|Grant access to a test workbook only. Run one writer at a time.|
|Draft provider|Receive instructions, metrics and flags|No client name, manager, raw rows, chat or files. No approval or export authority.|
|Query workflow|Read Batches and Reports|Use a viewer account where possible. Header authentication is shared access, not per-client authorization.|
|Desktop user|Initiate GET or import offline JSON, edit, approve and choose a new DOCX path|DPAPI protects connection settings for the current Windows account. Local review is not team authentication. SQLite and DOCX require normal file access controls.|
|Chat tools|Use existing skill and MCP permissions|No model-selected endpoint, automatic delivery or approval tool.|

## Six-minute recording plan

|Time|Screen and action|Suggested narration|
|---|---|---|
|00:00–00:40|Show the diagram and identify your contribution.|“This is a personal reporting prototype built with AI-assisted development. I’ll distinguish the workflow design, the generated implementation and what I verified myself.”|
|00:40–01:20|Show synthetic A–F and the two weeks. Point out inactive F and missing D.|“A missing row and zero leads require different decisions. A bad client record should not block the rest of the batch.”|
|01:20–02:50|Show Build Reports, Plan Versions, Draft Provider and Complete Manifest. Identify mock or real model on screen.|“The join uses client and date. B moves from twenty to fourteen leads. I compare the raw ratio before rounding. A completion manifest names every version a reader may use.”|
|02:50–04:20|Open the sidebar with connection settings collapsed. Return, edit, resubmit and approve A. Open a new DOCX.|“The source draft is preserved. The export service checks the latest version and the exact approved text again. Here I compare the close rate with the source counts.”|
|04:20–05:20|Show D, a rejected draft and an unchanged rerun. Show a new revision if available.|“Data errors bypass generation. Invalid model output cannot enter review. I check the attempts counter and the number of new rows separately.”|
|05:20–06:00|Show your measured runs, limitations and next experiment.|“These are my measured results for this test setup. The workflow assumes one writer. Human review still matters because valid JSON cannot establish factual accuracy.”|

Use only footage and claims supported by your own run. If no real run exists, label the evidence “Offline simulation” and omit timing and savings claims. Do not claim sole authorship of generated JavaScript. Replace the introduction with your actual configuration, debugging and validation contributions.

## Evidence checklist

- Crop out connection panels, browser profiles, sheet IDs, request headers, execution payloads and local paths. Use synthetic clients throughout.
- Capture the generation graph, a safe KPI example, a blocked report, the approved revision, the English DOCX and replay counts. Use the [worksheet](measurements.csv) for actual observations.
- Practice explaining why row order is unsafe, how a crash affects visibility, and why desktop shutdown does not stop a separately hosted scheduler. For the local setup the host, n8n and the model process must still be running.
- Only after measuring a comparable manual baseline and assisted run should you discuss a time saving. Report the sample size, environment and whether the cache was warm.
