'use strict';
const test=require('node:test');
const assert=require('node:assert/strict');
const {lab,run}=require('./weekly-lab');
const {selectBatch,project}=require('../../Workflows/weekly/build-query');
const {inspect}=require('./inspect-export');

test('generation to query: interrupted writes never replace the published revisions',()=>{
    const db=lab();
    const first=run(db);
    const week=first.batch.week_start;
    const get=()=>project(selectBatch(week,db.Batches),db.Reports);
    assert.deepEqual(get().body,first.batch);
    db.Performance.find(r=>r.week_start===week && r.client_id==='A').revenue_cents='1250000';
    assert.throws(()=>run(db,{fail:'Append Batches'}),/SHEET_FAILURE/);
    assert.equal(db.Reports.length,6);
    assert.deepEqual(get().body,first.batch);
    const recovered=run(db);
    assert.equal(recovered.stats.attempts,0);
    assert.deepEqual(get().body,recovered.batch);
    assert.deepEqual(get().body.reports.map(r=>r.revision),[2,1,1,1,1]);
});

test('development exports contain only the documented test settings',()=>{
    for (const suffix of ['03','04','04-Mock','05']) {
        const flow=require('../../Workflows/weekly/Your-Maid-Weekly-'+suffix+'.json');
        const expected=suffix==='05'?['webhook']:suffix==='04'?['fixed-week','url']:['fixed-week'];
        assert.deepEqual(inspect(flow),expected);
        assert.equal(flow.active,false);
        assert.equal(flow.settings.saveDataSuccessExecution,'none');
        assert.equal(flow.settings.saveDataErrorExecution,'none');
        assert.equal(flow.settings.saveManualExecutions,false);
    }
});

test('export inspection flags sensitive metadata without printing values',()=>{
    assert.deepEqual(inspect({nodes:[{credentials:{},parameters:{documentId:{value:'dummy'}}}],
        pinData:{},staticData:{},webhookId:'dummy',meta:{instanceId:'dummy'}}),
        ['credentials','document','execution','instance','webhook']);
});
