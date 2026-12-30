'use strict';
const test=require('node:test');
const assert=require('node:assert/strict');
const {createQuery,validate,selectBatch,project}=require('../../Workflows/weekly/build-query');
const flow=require('../../Workflows/weekly/Your-Maid-Weekly-05.json');
const batch=require('./Fixtures/batch.json');
const week=batch.week_start;
const rows=batch.reports.map(report=>({report_key:report.client_id+'|'+week,revision:report.revision,
    batch_id:'original',payload_json:JSON.stringify({report,meta:{mode:'mock'}})}));
const marker={week_start:week,batch_id:batch.batch_id,completed_at_utc:batch.generated_at_utc,
    manifest_json:JSON.stringify(rows.map(({report_key,revision})=>({report_key,revision})))};
test('authenticated GET only, no writes, no credentials, reproducible export',()=>{
    assert.deepEqual(flow,createQuery());
    assert.equal(flow.nodes[0].parameters.authentication,'headerAuth');
    assert.equal(flow.nodes[0].parameters.httpMethod,'GET');
    assert.ok(flow.nodes.every(n=>!n.credentials));
    assert.deepEqual(flow.nodes.filter(n=>n.type.endsWith('.googleSheets')).map(n=>n.parameters.operation),['read','read']);
});
test('reject missing, non-Monday, malformed, duplicate and impossible weeks',()=>{
    for (const value of [undefined,'2026-12-22','2026-02-30','2026-12-21T00:00Z',[week,week]])
        assert.equal(validate(value).status,400);
    assert.deepEqual(validate(week),{week});
});
test('latest completed manifest across reordered rows, ignoring orphan versions',()=>{
    const plan=selectBatch(week,[marker,{...marker,batch_id:'old',completed_at_utc:'2026-12-27T00:00:00Z'}]);
    assert.deepEqual(project(plan,[{...rows[0],revision:99},...rows].reverse()),{status:200,body:batch});
});
test('missing, duplicated or damaged references fail closed',()=>{
    const plan=selectBatch(week,[marker]);
    assert.equal(selectBatch(week,[{}]).status,404);
    for (const broken of ['','[]','null','[{}]']) assert.equal(selectBatch(week,[{...marker,manifest_json:broken}]).status,409);
    for (const data of [rows.slice(1),[...rows,rows[0]],[{...rows[0],payload_json:'{}'},...rows.slice(1)]])
        assert.equal(project(plan,data).status,409);
});
