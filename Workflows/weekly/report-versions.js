'use strict';

// Standalone functions are embedded by build-drafts.js. No filesystem or network in Code nodes.
function validDraft(value, schema) {
    if (!value || typeof value !== 'object' || Array.isArray(value) ||
        Object.keys(value).length !== schema.required.length ||
        !schema.required.every(k => Object.hasOwn(value,k))) return false;
    const list = schema.properties.observations;
    const rule = schema.properties.summary;
    const text = new RegExp(rule.pattern, 'u');
    // Heuristics supplement the schema. Unsupported causal claims still need human review.
    const risky = /\b(?:because|due to|caused by|driven by|resulted from|guarantee\w*|promise\w*|will|percent\w*|zero|one|two|three|four|five|six|seven|eight|nine|ten|hundred|thousand|million)\b|https?:|[$€£¥]|[\r\n\u2028\u2029]/iu;
    const safe = s => typeof s === 'string' && s.trim() !== '' && s.length <= rule.maxLength &&
        text.test(s) && !risky.test(s);
    return safe(value.summary) && safe(value.suggested_action) && Array.isArray(value.observations) &&
        value.observations.length >= list.minItems && value.observations.length <= list.maxItems &&
        value.observations.every(safe);
}

function canonical(value) {
    if (Array.isArray(value)) return '[' + value.map(canonical).join(',') + ']';
    if (value && typeof value === 'object')
        return '{' + Object.keys(value).sort().map(k => JSON.stringify(k) + ':' + canonical(value[k])).join(',') + '}';
    return JSON.stringify(value);
}

function historyIndex(rows, week) {
    const latest = new Map();
    const seen = new Set();
    for (const row of rows) {
        if (!Object.keys(row).some(k => k !== 'row_number')) continue;
        const key = row.report_key;
        const revision = Number(row.revision);
        if (typeof key !== 'string' || !/^[^|]+\|\d{4}-\d\d-\d\d$/.test(key) ||
            !/^[1-9]\d*$/.test(String(row.revision)) || revision > 2147483647 ||
            typeof row.batch_id !== 'string' || !row.batch_id.trim() || typeof row.payload_json !== 'string')
            throw new Error('INVALID_REPORT_ROW');
        if (!key.endsWith('|' + week)) continue;
        const unique = key + '|' + revision;
        if (seen.has(unique)) throw new Error('DUPLICATE_REPORT_VERSION');
        seen.add(unique);
        let payload;
        try { payload = JSON.parse(row.payload_json); } catch { throw new Error('INVALID_PAYLOAD'); }
        const report = payload?.report;
        if (!report || report.client_id + '|' + week !== key || report.revision !== revision ||
            !['ready','data_error','draft_error'].includes(report.status) || !payload.meta)
            throw new Error('INVALID_PAYLOAD');
        if (!latest.has(key) || revision > latest.get(key).report.revision)
            latest.set(key, { report, meta: payload.meta, batch: row.batch_id });
    }
    return latest;
}

function planBatch(input, rows, config, schema) {
    const latest = historyIndex(rows, input.week_start);
    if (!input.reports.length || input.reports.length > 5000) throw new Error('INVALID_BATCH_SIZE');
    const { rules, prompt, mode, model } = config;
    if (!rules || !prompt || !mode || !model) throw new Error('MISSING_CONFIG');
    return input.reports.map(source => {
        const key = source.client_id + '|' + input.week_start;
        const old = latest.get(key);
        const revision = old?.report.revision || 0;
        const bad = source.status === 'data_error';
        const meta = { rules, prompt, mode, model };
        const report = { ...source, flags: [...source.flags].sort(), errors: [...source.errors].sort(),
            status: bad ? 'data_error' : 'ready', revision, draft: null };
        const reusable = old && canonical(old.meta) === canonical(meta) &&
            canonical({ ...old.report, draft: null }) === canonical(report) &&
            (bad ? old.report.draft === null : validDraft(old.report.draft, schema));
        if (reusable) return { key, meta, report: old.report, write:false, attempts:0, needsAI:false };
        const next = { key, meta, report, write:true, attempts:0, needsAI:!bad };
        if (old?.report.status === 'draft_error') next.failure = { meta:old.meta, report:old.report };
        if (bad) return finish(next, null, null);
        report.status = 'calculated';
        return next;
    });
}

function finish(job, draft, error) {
    const report = { ...job.report, draft };
    if (draft) report.status = 'ready';
    if (error) {
        report.status = 'draft_error';
        report.errors = [error];
    }
    const write = canonical(job.failure) !== canonical({ meta:job.meta, report });
    if (write) report.revision++;
    if (report.revision > 2147483647) throw new Error('REVISION_OVERFLOW');
    return { key:job.key, meta:job.meta, report, attempts:job.attempts, needsAI:false, write };
}

function requestBody(job, prompt) {
    const { metrics, flags } = job.report;
    return { model:job.meta.model, messages:[
        { role:'system', content:prompt },
        { role:'user', content:JSON.stringify({ metrics, flags }) }
    ] };
}

function mockResponse(body) {
    const { flags, metrics } = JSON.parse(body.messages[1].content);
    const summary = flags.includes('ZERO_LEADS') ? 'No leads were recorded.' :
        flags.includes('NO_BASELINE') ? 'A comparison with the prior week is unavailable.' :
        metrics.leads_change_pct === null ? 'Lead volume cannot be compared against the prior week.' :
        metrics.leads_change_pct > 0 ? 'Lead volume increased.' :
        metrics.leads_change_pct < 0 ? 'Lead volume declined.' : 'Lead volume was unchanged.';
    const draft = { summary, observations:[metrics.close_rate_pct === null ?
        'The close rate is unavailable.' : 'A close rate is available for this period.'],
        suggested_action:'Review the lead records before planning follow-up.' };
    return { statusCode:200, body:JSON.stringify({ choices:[{ message:{ content:JSON.stringify(draft) } }] }) };
}

function resolveAttempt(job, response, schema) {
    const next = { ...job, attempts: job.attempts + 1 };
    const code = Number(response.statusCode);
    const detail = typeof response.error === 'string' ? response.error :
        [response.error?.code, response.error?.message].join(' ');
    const timeout = code === 408 || code === 504 || (!code && /timeout|timed out|ETIMEDOUT|ECONNABORTED/i.test(detail));
    const transient = timeout || [429,500,502,503].includes(code) || (!code && /ECONNRESET|EAI_AGAIN/i.test(detail));
    if (transient && next.attempts < 3) return next;
    if (!(code >= 200 && code < 300)) {
        const error = timeout ? 'DRAFT_TIMEOUT' : code === 429 ? 'DRAFT_RATE_LIMIT' :
            [401,403].includes(code) ? 'DRAFT_AUTH' : 'DRAFT_SERVICE';
        return finish(next,null,error);
    }
    let draft;
    try {
        const body = typeof response.body === 'string' ? JSON.parse(response.body) : response.body;
        const choice = body.choices[0];
        if (choice.finish_reason && choice.finish_reason !== 'stop') throw new Error();
        if (typeof choice.message.content !== 'string' || choice.message.content.length > 8192) throw new Error();
        draft = JSON.parse(choice.message.content);
    } catch { return finish(next,null,'INVALID_DRAFT'); }
    return validDraft(draft,schema) ? finish(next,draft,null) : finish(next,null,'INVALID_DRAFT');
}

function assemble(input, jobs, id) {
    const week = input.week_start;
    const pending = new Set(input.reports.map(r => r.client_id + '|' + week));
    const writes = [];
    const manifest = [];
    const reports = [];
    const stats = { attempts:0, reused:0, added:0, ready:0, data_error:0, draft_error:0, issues:input.issues.length };
    for (const j of jobs) {
        if (j.needsAI || !pending.delete(j.key) || j.key !== j.report.client_id + '|' + week ||
            !['ready','data_error','draft_error'].includes(j.report.status) || !j.report.revision)
            throw new Error('INCOMPLETE_BATCH');
        const ref = { report_key:j.key, revision:j.report.revision };
        if (j.write) {
            const payload_json = canonical({ meta:j.meta, report:j.report });
            if (payload_json.length > 49000) throw new Error('PAYLOAD_TOO_LARGE');
            writes.push({ ...ref, batch_id:id, payload_json });
        }
        manifest.push(ref);
        reports.push(j.report);
        stats.attempts += j.attempts;
        stats[j.report.status]++;
    }
    if (pending.size || !reports.length) throw new Error('INCOMPLETE_BATCH');
    stats.added = writes.length;
    stats.reused = reports.length - writes.length;
    const manifest_json = JSON.stringify(manifest);
    if (manifest_json.length > 49000) throw new Error('MANIFEST_TOO_LARGE');
    const batch = { schema_version:1, batch_id:id, week_start:week, reports };
    const encoded = encodeURIComponent(JSON.stringify(batch)).replace(/%[0-9A-F]{2}/g, '.');
    if (encoded.length + 128 > 5*1024*1024) throw new Error('BATCH_TOO_LARGE');
    return { batch, writes, manifest_json, stats, issues:input.issues, versions:jobs.map(j => j.meta) };
}

// Every reference must still be the latest row, including those reused from older runs.
function completion(plan, rows, completed_at_utc) {
    const { batch_id, week_start, reports } = plan.batch;
    const latest = historyIndex(rows,week_start);
    const written = new Set(plan.writes.map(r => r.report_key));
    reports.forEach((report,i) => {
        const key = report.client_id + '|' + week_start;
        const row = latest.get(key);
        if (!row || (written.has(key) && row.batch !== batch_id) ||
            canonical(row.report) !== canonical(report) || canonical(row.meta) !== canonical(plan.versions[i]))
            throw new Error('REPORT_READBACK_FAILED');
    });
    return { batch_id, week_start, completed_at_utc, manifest_json:plan.manifest_json };
}

module.exports = { validDraft, canonical, historyIndex, planBatch, finish, requestBody, mockResponse,
    resolveAttempt, assemble, completion };
