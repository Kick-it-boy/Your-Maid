'use strict';

// Traverse the exported graph offline. Only external I/O, IF, Wait and loop mechanics are simulated.
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs');
const { createDraftWorkflow } = require('../../Workflows/weekly/build-drafts');
const {mockResponse}=require('../../Workflows/weekly/report-versions');
const live = require('../../Workflows/weekly/Your-Maid-Weekly-04.json');
const mock = require('../../Workflows/weekly/Your-Maid-Weekly-04-Mock.json');

function csv(name) {
    const lines = fs.readFileSync(path.join(__dirname,'Fixtures',name+'.csv'),'utf8').trim().split(/\r?\n/);
    const keys = lines.shift().split(',');
    return lines.map(line => Object.fromEntries(line.split(',').map((v,i) => [keys[i],v])));
}
const lab = () => ({Clients:csv('Clients'), Performance:csv('Performance'), Reports:[], Batches:[]});
let number = 0;
const reply = draft => ({statusCode:200,body:JSON.stringify({choices:[{message:{content:JSON.stringify(draft)}}]})});

function run(db, opts = {}) {
    const flow = opts.live ? live : mock;
    assert.deepEqual(flow, createDraftWorkflow(!opts.live));
    const nodes = new Map(flow.nodes.map(n => [n.name,n]));
    const history = new Map();
    const item = json => ({json});
    const view = items => ({ first:() => items[0], all:() => items });
    const $ = name => ({
        first: (index = 0, run = 0) => history.get(name)[run][0],
        all: () => history.get(name).at(-1)
    });
    const execution = {id:String(++number)};
    const requests = [];
    let items = [item({})], queue, completed = [], name = 'Report Week';
    for (let step = 0; step < 500; step++) {
        const n = nodes.get(name);
        const p = n.parameters;
        if (!history.has(name)) history.set(name,[]);
        const runs = history.get(name);
        let port = 0;
        if (name === 'Draft Provider') {
            const request = items[0].json.request;
            requests.push(request);
            if (opts.live) items = [item((opts.response || mockResponse)(request, requests.length))];
        }
        if (n.type.endsWith('.code')) {
            const source = p.jsCode
                .replace('"prompt":"en-1"', '"prompt":"' + (opts.prompt || 'en-1') + '"')
                .replace('"rules":"kpi-1"', '"rules":"' + (opts.rules || 'kpi-1') + '"');
            items = new Function('$input','$','$runIndex','$execution',source)(view(items),$,runs.length,execution);
        } else if (n.type.endsWith('.googleSheets')) {
            const rows = db[p.sheetName.value];
            if (p.operation === 'read') {
                assert.equal(items.length,1);
                if (name === 'Verify Reports' && opts.beforeReadback) opts.beforeReadback(rows);
                items = rows.length ? structuredClone(rows).map(item) : [item({})];
            } else {
                assert.equal(p.operation,'append');
                assert.equal(p.options.cellFormat,'RAW');
                if (opts.fail === name) throw new Error('SHEET_FAILURE');
                rows.push(...items.map(i => structuredClone(i.json)));
            }
        } else if (n.type.endsWith('.splitInBatches')) {
            if (!queue) queue = [...items];
            else completed.push(...items);
            port = queue.length ? 1 : 0;
            items = port ? [queue.shift()] : completed;
        } else if (n.type.endsWith('.if')) {
            const condition = p.conditions.conditions[0].leftValue;
            const yes = new Function('$json','return ' + condition.slice(3,-2))(items[0].json);
            port = yes ? 0 : 1;
        } else if (n.type.endsWith('.merge')) {
            items = [...$('Read Clients').all(),...$('Read Performance').all()];
        } else assert.ok(['Draft Provider','Backoff'].includes(name));
        runs.push(structuredClone(items));
        if (name === 'Completed Batch') return { ...items[0].json, requests };
        if (name === 'Report Week') {
            // The two disjoint reads finish before Merge, regardless of order.
            history.set('Read Clients',[db.Clients.map(item)]);
            history.set('Read Performance',[db.Performance.map(item)]);
            name = 'Wait For Both';
        } else name = flow.connections[name].main[port][0].node;
    }
    throw new Error('LOOP_LIMIT');
}

module.exports={lab,run,reply};
