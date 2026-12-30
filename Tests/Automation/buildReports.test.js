'use strict';

// Offline assertions only. No Sheets, n8n, network, or AI calls.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { buildReports } = require('./buildReports.js');
const fixture = name => fs.readFileSync(path.join(__dirname, 'Fixtures', name), 'utf8').replace(/^\uFEFF/, '');
const expected = JSON.parse(fixture('expected.json'));
const baseline = JSON.parse(fixture('batch.json')).reports;
const cases = JSON.parse(fixture('cases.json'));
const week = expected.week_start;
const rawKeys = ['spend_cents', 'leads', 'closes', 'revenue_cents'];

// Only the supplied, unquoted fixture CSV dialect is supported. Leave cell text intact.
function row(header, line) {
    assert.ok(!line.includes('"'), 'Use the original unquoted fixtures');
    const values = line.split(',');
    assert.equal(values.length, header.length, 'Fixture column count');
    return Object.fromEntries(header.map((name, i) => [name, values[i]]));
}
function csv(name) {
    const [head, ...lines] = fixture(name).trimEnd().split(/\r?\n/);
    const header = head.split(',');
    return lines.map(line => row(header, line));
}
const perfHeader = ['client_id', 'week_start', ...rawKeys];
const perfRow = line => row(perfHeader, line);
const input = () => [csv('Clients.csv'), csv('Performance.csv')];
const isA = item => item.client_id === 'A' && item.week_start === week;
const emptyMetrics = Object.fromEntries(expected.metric_order.map(key => [key, null]));

function run([clients, performance] = input(), date = week) {
    const before = structuredClone([clients, performance]);
    const result = buildReports(clients, performance, date);
    assert.deepEqual([clients, performance], before, 'Do not mutate source rows');
    assert.equal(result?.week_start, date, 'Return the requested week_start');
    assert.ok(Array.isArray(result.reports), 'reports must be an array');
    assert.ok(Array.isArray(result.issues), 'issues must be an array, even when empty');
    const byId = new Map();
    for (const r of result.reports) {
        assert.equal(typeof r.client_id, 'string', 'Keep IDs as text');
        assert.ok(!byId.has(r.client_id), 'Duplicate report for ' + r.client_id);
        assert.ok(['calculated', 'data_error'].includes(r.status), 'No ready status before AI drafting');
        assert.ok(r.draft === undefined || r.draft === null, 'No generated draft in stage 3');
        assert.ok(Array.isArray(r.errors) && Array.isArray(r.flags), 'errors and flags must be arrays');
        byId.set(r.client_id, r);
    }
    return { byId, issues: result.issues };
}

function checkRow(byId, id) {
    const actual = byId.get(id);
    assert.ok(actual, 'Missing report ' + id);
    const original = baseline.find(r => r.client_id === id);
    const [values, flags, code] = expected.rows[id];
    for (const key of ['client_name', 'manager', 'current', 'previous'])
        assert.deepEqual(actual[key], original[key], id + '.' + key);
    assert.equal(actual.status, code ? 'data_error' : 'calculated', id + '.status');
    assert.deepEqual(actual.errors, code ? [code] : [], id + '.errors');
    assert.deepEqual([...actual.flags].sort(), [...flags].sort(), id + '.flags');
    assert.deepEqual(actual.metrics, Object.fromEntries(expected.metric_order.map((key, i) => [key, values[i]])),
        id + '.metrics (numbers or null, not display strings)');
}

function checkBaseline(result) {
    assert.deepEqual([...result.byId.keys()].sort(), Object.keys(expected.rows));
    assert.deepEqual(result.issues, []);
    for (const id of Object.keys(expected.rows)) checkRow(result.byId, id);
}

test('01 shape and active clients', () => {
    const { byId, issues } = run();
    assert.deepEqual([...byId.keys()].sort(), ['A','B','C','D','E']);
    assert.deepEqual(issues, []);
});
for (const id of Object.keys(expected.rows))
    test('02 ' + id + ' fields, KPI, flags and errors', () => checkRow(run().byId, id));

test('03 typed Sheets input, extra row_number and independent order', () => {
    const [clients, perf] = input();
    clients.forEach((r, i) => { r.active = r.active === 'TRUE'; r.row_number = i + 2; });
    perf.forEach((r, i) => { for (const k of rawKeys) r[k] = Number(r[k]); r.row_number = i + 2; });
    checkBaseline(run([clients.reverse(), perf.slice(3).concat(perf.slice(0, 3))]));
});

test('04 leading zeros, unrelated weeks and requested date', () => {
    const [clients, perf] = input();
    for (const r of [...clients, ...perf]) {
        if (r.client_id === 'A') r.client_id = '007';
        if (r.client_id === 'B') r.client_id = '7';
    }
    for (const r of perf) r.week_start = r.week_start === week ? '2027-01-04' : '2026-12-28';
    perf.push(perfRow('007,2026-12-21,1,1,0,0'));
    const { byId, issues } = run([clients, perf], '2027-01-04');
    assert.deepEqual(issues, []);
    assert.deepEqual([...byId.keys()].sort(), ['007','7','C','D','E']);
    assert.equal(byId.get('007').metrics.leads_change_pct, 37.5);
    assert.equal(byId.get('7').metrics.leads_change_pct, -30);
});

function checkFault(data, code) {
    const { byId, issues } = run(data);
    assert.deepEqual([...byId.keys()].sort(), ['A','B','C','D','E']);
    assert.deepEqual(issues, []);
    const bad = byId.get('A');
    assert.equal(bad.status, 'data_error');
    assert.deepEqual(bad.errors, [code]);
    assert.deepEqual(bad.metrics, emptyMetrics);
    for (const id of ['B','C','D','E']) checkRow(byId, id);
}
for (const [line, code] of cases.performance_replace_A_current) {
    test('05 isolate ' + code, () => {
        const data = input();
        data[1][data[1].findIndex(isA)] = perfRow(line);
        checkFault(data, code);
    });
}
for (const value of ['   ', null, undefined]) {
    test('05 empty spend ' + JSON.stringify(value), () => {
        const data = input();
        const r = data[1].find(isA);
        if (value === undefined) delete r.spend_cents;
        else r.spend_cents = value;
        checkFault(data, 'EMPTY_CELL');
    });
}
for (const [line, code] of cases.performance_add) {
    test('06 isolate ' + code, () => {
        const data = input();
        data[1].push(perfRow(line));
        if (code === 'DUPLICATE_WEEK') return checkFault(data, code);
        const { byId, issues } = run(data);
        assert.deepEqual(issues, [{ client_id: 'X', week_start: week, code }]);
        checkBaseline({ byId, issues: [] });
    });
}
test('07 rounded -30.00 is above the raw alert threshold', () => {
    const data = input();
    data[1].find(isA).leads = '7001';
    data[1].find(r => r.client_id === 'A' && !isA(r)).leads = '10001';
    const a = run(data).byId.get('A');
    assert.equal(a.metrics.leads_change_pct, -30);
    assert.deepEqual(a.flags, []);
});
test('08 zero spend and real zero baseline', () => {
    const data = input();
    data[1].find(isA).spend_cents = '0';
    Object.assign(data[1].find(r => r.client_id === 'A' && !isA(r)), { leads: '0', closes: '0' });
    const a = run(data).byId.get('A');
    assert.equal(a.status, 'calculated');
    assert.deepEqual(a.metrics, { cpl_cents: 0, close_rate_pct: 21.82, roas: null, leads_change_pct: null });
    assert.deepEqual(a.flags, []);
});
