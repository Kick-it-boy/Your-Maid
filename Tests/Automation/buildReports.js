'use strict';

// Self-contained so the same function can run offline and inside the n8n Code node.
function buildReports(clients, performance, weekStart) {
    const columns = ['spend_cents', 'leads', 'closes', 'revenue_cents'];
    const issues = [];
    const accounts = new Map();

    function monday(value) {
        if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000')) return null;
        const d = new Date(value + 'T00:00:00Z');
        return d.getUTCDay() === 1 && d.toISOString().slice(0, 10) === value ? d : null;
    }

    // These are calendar dates, not instants. DST never changes the number of calendar days.
    const previous = monday(weekStart);
    if (!previous) throw new Error('INVALID_WEEK');
    previous.setUTCDate(previous.getUTCDate() - 7);
    const prior = previous.toISOString().slice(0, 10);
    if (!Array.isArray(clients) || !clients.length) throw new Error('EMPTY_CLIENTS');
    if (!Array.isArray(performance)) throw new Error('INVALID_PERFORMANCE');

    function text(value, max) {
        return typeof value === 'string' && value.trim() !== '' && value.length <= max &&
            !/[\x00-\x1f\x7f-\x9f]/.test(value);
    }
    function validId(id) {
        return text(id, 128) && id.trim() === id && !id.includes('|');
    }

    for (const client of clients) {
        const { client_id: id, client_name, manager, active } = client;
        if (!validId(id)) throw new Error('INVALID_CLIENT_ID');
        if (accounts.has(id)) throw new Error('DUPLICATE_CLIENT');
        if (![true, false, 'TRUE', 'FALSE'].includes(active)) throw new Error('INVALID_ACTIVE');
        if (!text(client_name, 256) || !text(manager, 256)) throw new Error('INVALID_CLIENT');
        accounts.set(id, {
            identity: { client_id: id, client_name, manager },
            active: active === true || active === 'TRUE',
            current: [], previous: [], errors: new Set()
        });
    }

    for (const row of performance) {
        const { client_id: id, week_start: date } = row;
        const account = accounts.get(id);
        if (account && !account.active) continue;
        if (!monday(date)) {
            if (account) account.errors.add('INVALID_WEEK');
            else issues.push({ client_id: validId(id) ? id : null, week_start: null, code: 'INVALID_WEEK' });
            continue;
        }
        if (date !== weekStart && date !== prior) continue;
        if (!account) {
            const valid = validId(id);
            issues.push({ client_id: valid ? id : null, week_start: date,
                code: valid ? 'UNKNOWN_CLIENT' : 'INVALID_CLIENT_ID' });
            continue;
        }
        account[date === weekStart ? 'current' : 'previous'].push(row);
    }

    function read(rows, required, errors) {
        if (rows.length !== 1) {
            if (rows.length > 1) errors.add('DUPLICATE_WEEK');
            else if (required) errors.add('MISSING_CURRENT');
            return null;
        }
        const result = {};
        for (const key of columns) {
            const raw = rows[0][key];
            const value = typeof raw === 'string' ? raw.trim() : raw;
            let error;
            if (value == null || value === '') error = 'EMPTY_CELL';
            else if (typeof value !== 'number' && (typeof value !== 'string' || !/^-?\d+$/.test(value)))
                error = 'NON_INTEGER';
            else if (!Number.isSafeInteger(Number(value))) error = 'NON_INTEGER';
            else if (Number(value) < 0) error = 'NEGATIVE';
            if (error) errors.add(error);
            result[key] = error ? null : Number(value);
        }
        if (result.leads !== null && result.closes !== null && result.closes > result.leads)
            errors.add('CLOSES_EXCEED_LEADS');
        return result;
    }

    // Round exact integer ratios half away from zero. Never serialize BigInt.
    function ratio(n, d, percent = false, places = 2) {
        if (d === 0) return null;
        const scale = 10 ** places;
        const numerator = BigInt(Math.abs(n)) * BigInt(scale) * (percent ? 100n : 1n);
        const denominator = BigInt(d);
        const rounded = (2n * numerator + denominator) / (2n * denominator);
        if (rounded > BigInt(Number.MAX_SAFE_INTEGER)) throw new RangeError('METRIC_RANGE');
        return rounded === 0n ? 0 : (n < 0 ? -1 : 1) * Number(rounded) / scale;
    }

    const reports = [];
    for (const account of accounts.values()) {
        if (!account.active) continue;
        const errors = account.errors;
        const current = read(account.current, true, errors);
        const previous = read(account.previous, false, errors);
        const flags = [];
        let metrics = { cpl_cents: null, close_rate_pct: null, roas: null, leads_change_pct: null };
        if (!errors.size) {
            const { spend_cents, leads, closes, revenue_cents } = current;
            try {
                metrics = {
                    cpl_cents: ratio(spend_cents, leads, false, 0),
                    close_rate_pct: ratio(closes, leads, true),
                    roas: ratio(revenue_cents, spend_cents),
                    leads_change_pct: previous ? ratio(leads - previous.leads, previous.leads, true) : null
                };
                if (previous?.leads > 0 && BigInt(leads) * 10n <= BigInt(previous.leads) * 7n)
                    flags.push('LEADS_DOWN');
                if (leads === 0) flags.push('ZERO_LEADS');
                if (!previous) flags.push('NO_BASELINE');
            } catch (error) {
                if (error.message !== 'METRIC_RANGE') throw error;
                errors.add('METRIC_RANGE');
            }
        }
        reports.push({ ...account.identity, status: errors.size ? 'data_error' : 'calculated',
            current, previous, metrics, flags, errors: [...errors] });
    }
    return { week_start: weekStart, reports, issues };
}

module.exports = { buildReports };
