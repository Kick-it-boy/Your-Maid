'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { createWorkflow, previousTorontoMonday } = require('../../Workflows/weekly/build-workflow.js');
const flow = require('../../Workflows/weekly/Your-Maid-Weekly-03.json');
const { buildReports } = require('./buildReports.js');
const { metric_order, rows, week_start } = require('./Fixtures/expected.json');

const node = name => flow.nodes.find(n => n.name === name);
function fixture(name) {
    const lines = fs.readFileSync(path.join(__dirname,'Fixtures',name+'.csv'),'utf8').trim().split(/\r?\n/);
    const header = lines.shift().split(',');
    return lines.map(line => Object.fromEntries(line.split(',').map((v,i) => [header[i],v])));
}
const clients = fixture('Clients');
const performance = fixture('Performance');

// Only execute the checked-in code after comparing against the local source.
function execute(c, p) {
    assert.deepEqual(flow, createWorkflow());
    const week = new Function(node('Report Week').parameters.jsCode)();
    const lookup = {
        'Read Clients': c.map(json => ({ json })),
        'Read Performance': p.map(json => ({ json })),
        'Report Week': week
    };
    const $ = name => ({ all: () => lookup[name], first: () => lookup[name][0] });
    const output = new Function('$', node('Build Reports').parameters.jsCode)($);
    assert.equal(output.length, 1);
    return JSON.parse(JSON.stringify(output[0].json));
}

test('export is reproducible, manual, read-only and has no embedded connections', () => {
    assert.deepEqual(flow, createWorkflow());
    assert.equal(flow.active, false);
    assert.equal(flow.settings.timezone, 'America/Toronto');
    assert.ok(!flow.pinData && !flow.staticData);
    assert.equal(new Set(flow.nodes.map(n => n.id)).size, 6);
    assert.deepEqual(flow.nodes.map(n => n.type.split('.').pop()),
        ['manualTrigger', 'code', 'googleSheets', 'googleSheets', 'merge', 'code']);
    for (const n of flow.nodes) assert.ok(!n.credentials && !n.webhookId);
    for (const [index, sheet] of ['Clients','Performance'].entries()) {
        const name = 'Read ' + sheet;
        const n = node(name);
        assert.equal(n.parameters.operation, 'read');
        assert.equal(n.parameters.documentId.value, '');
        assert.equal(n.parameters.sheetName.value, sheet);
        assert.equal(n.alwaysOutputData, true);
        assert.equal(flow.connections['Report Week'].main[0][index].node, name);
        assert.deepEqual(flow.connections[name].main[0][0], { node: 'Wait For Both', index, type:'main' });
    }
    assert.equal(flow.connections['Manual Trigger'].main[0][0].node, 'Report Week');
    assert.equal(node('Wait For Both').parameters.mode, 'append');
    assert.equal(flow.connections['Wait For Both'].main[0][0].node, 'Build Reports');
    assert.equal(node('Build Reports').parameters.mode,'runOnceForAllItems');
});

test('execute both embedded Code bodies with the two original CSV inputs', () => {
    const result = execute(clients, performance);
    assert.equal(result.week_start, week_start);
    assert.deepEqual(result.stats,{ clients:6, performance:10, reports:5, calculated:4, data_error:1, issues:0 });
    assert.deepEqual(result.issues, []);
    assert.equal(result.reports.map(r => r.client_id).join(''), 'ABCDE');
    for (const report of result.reports) {
        const [values, flags] = rows[report.client_id];
        assert.deepEqual(metric_order.map(k => report.metrics[k]), values);
        assert.deepEqual(report.flags, flags);
        assert.ok(!('draft' in report) && report.status !== 'ready');
    }
});

test('empty Sheets placeholder is not a fake record', () => {
    assert.throws(() => execute([{}],performance), /EMPTY_CLIENTS/);
    const result = execute(clients,[{}]);
    assert.equal(result.stats.performance,0);
    assert.equal(result.stats.data_error,5);
    assert.ok(result.reports.every(r => r.errors[0] === 'MISSING_CURRENT'));
});

test('invalid master data and invalid report dates fail closed', () => {
    assert.throws(() => execute([...clients,clients[0]],performance),/DUPLICATE_CLIENT/);
    assert.throws(() => execute([{ ...clients[0], active:'yes' }],performance),/INVALID_ACTIVE/);
    assert.throws(() => execute([{ ...clients[0], client_id:7 }],performance),/INVALID_CLIENT_ID/);
    for (const bad of ['2026-12-22','2026-02-30','12/21/2026',null])
        assert.throws(() => buildReports(clients,performance,bad),/INVALID_WEEK/);
});

test('duplicates and bad cells in previous week only affect that client', () => {
    const result = execute(clients,[...performance,performance[0]]);
    assert.deepEqual(result.reports[0].errors,['DUPLICATE_WEEK']);
    assert.equal(result.stats.calculated,3);
    for (const bad of ['1e3', '0x10',false,NaN,Infinity,9007199254740992]) {
        const broken = [{ ...performance[0], leads:bad },...performance.slice(1)];
        assert.deepEqual(execute(clients,broken).reports[0].errors,['NON_INTEGER']);
    }
});

test('round .5 cents and .005 ROAS exactly; allow multiple risk flags', () => {
    const a = execute(clients, [performance[0],
        { ...performance[1], spend_cents:200, leads:16, closes:1, revenue_cents:201 }]).reports[0];
    assert.equal(a.metrics.cpl_cents,13);
    assert.equal(a.metrics.roas,1.01);
    assert.equal(a.metrics.close_rate_pct,6.25);
    const e = execute(clients,[{ ...performance.find(r => r.client_id === 'E'), leads:0, closes:0 }]).reports[4];
    assert.deepEqual(e.flags.sort(),['NO_BASELINE','ZERO_LEADS']);
});

test('Toronto calendar weeks across midnight, year change and both DST transitions', () => {
    const code = node('Report Week').parameters.jsCode.replace("const fixedWeek = '2026-12-21';","const fixedWeek = '';");
    const run = new Function('Date',code);
    for (const [instant,expected] of [
        ['2027-01-04T04:59:59Z','2026-12-21'], ['2027-01-04T05:00:00Z','2026-12-28'],
        ['2026-03-09T03:59:59Z','2026-02-23'], ['2026-03-09T04:00:00Z','2026-03-02'],
        ['2026-11-02T04:59:59Z','2026-10-19'], ['2026-11-02T05:00:00Z','2026-10-26']
    ]) {
        class MockDate extends Date { constructor(value = instant) { super(value); } }
        assert.equal(previousTorontoMonday(new Date(instant)),expected);
        assert.equal(run(MockDate)[0].json.week_start,expected);
    }
});
