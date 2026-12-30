'use strict';
const {createDraftWorkflow} = require('./build-drafts');

function validate(week) {
    const date = new Date(week+'T00:00:00Z');
    return typeof week==='string' && /^\d{4}-\d\d-\d\d$/.test(week) &&
        date.getUTCDay()===1 && date.toISOString().slice(0,10)===week ?
        {week} : {status:400,body:{error:'INVALID_WEEK'}};
}

function selectBatch(week, rows) {
    const batches = rows.filter(b => b.week_start===week);
    if (!batches.length) return {status:404,body:{error:'NOT_READY'}};
    try {
        let last;
        for (const b of batches) {
            if (!b.batch_id || !/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d+)?Z$/.test(b.completed_at_utc) ||
                !Number.isFinite(Date.parse(b.completed_at_utc))) throw Error();
            if (!last || Date.parse(b.completed_at_utc)>=Date.parse(last.completed_at_utc)) last=b;
        }
        const refs=JSON.parse(last.manifest_json);
        if (!Array.isArray(refs) || !refs.length || refs.length>5000) throw Error();
        const keys=new Set();
        for (const r of refs) {
            if (typeof r.report_key!=='string' || !r.report_key.endsWith('|'+week) ||
                r.report_key.split('|').length!==2 || !r.report_key.split('|')[0] ||
                keys.has(r.report_key) || !Number.isInteger(r.revision) || r.revision<1) throw Error();
            keys.add(r.report_key);
        }
        return {week,refs,id:last.batch_id,time:last.completed_at_utc};
    } catch { return {status:409,body:{error:'INCOMPLETE_BATCH'}}; }
}

function project(plan,rows) {
    try {
        const wanted=new Map(plan.refs.map(r=>[r.report_key,r.revision]));
        const found=new Map();
        for (const row of rows) {
            const key=row.report_key;
            if (!wanted.has(key) || String(wanted.get(key))!==String(row.revision)) continue;
            const {report}=JSON.parse(row.payload_json);
            if (found.has(key) || !row.batch_id || report.client_id+'|'+plan.week!==key ||
                report.revision!==wanted.get(key) || !['ready','draft_error','data_error'].includes(report.status)) throw Error();
            found.set(key,report);
        }
        if (found.size!==wanted.size) throw Error();
        return {status:200,body:{schema_version:1,batch_id:plan.id,week_start:plan.week,
            generated_at_utc:plan.time,reports:plan.refs.map(r=>found.get(r.report_key))}};
    } catch { return {status:409,body:{error:'INCOMPLETE_BATCH'}}; }
}

function createQuery() {
    const base=createDraftWorkflow(true);
    const nodes=[], connections={};
    const add=(name,type,typeVersion,parameters,x,y=0,extra={})=>nodes.push({
        id:'e8cc883c-d398-423e-8526-'+String(nodes.length+1).padStart(12,'0'),
        name,type:'n8n-nodes-base.'+type,typeVersion,parameters,position:[x,y],...extra});
    function link(from,...targets) {
        connections[from]={main:targets.map(node=>[{node,type:'main',index:0}])};
    }
    function branch(name,x) {
        const p=structuredClone(base.nodes.find(n=>n.name==='Needs Draft').parameters);
        p.conditions.conditions[0].leftValue='={{ !$json.status }}';
        add(name,'if',2.2,p,x);
    }
    function read(tab,x) {
        const p=structuredClone(base.nodes.find(n=>n.name==='Read Reports').parameters);
        p.sheetName.value=tab;
        add('Read '+tab,'googleSheets',4.7,p,x,0,{alwaysOutputData:true});
    }
    function code(name,fn,args,x) {
        add(name,'code',2,{mode:'runOnceForAllItems',language:'javaScript',
            jsCode:fn.toString().replace(/\r\n/g,'\n')+'\nreturn [{json:'+fn.name+'('+args+')}];'},x);
    }
    add('Weekly GET','webhook',2.1,{httpMethod:'GET',path:'your-maid-weekly',authentication:'headerAuth',
        responseMode:'responseNode',options:{}},0);
    code('Validate Week',validate,'$input.first().json.query?.week_start',220);
    branch('Monday',440);
    read('Batches',660);
    code('Select Manifest',selectBatch,"$('Validate Week').first().json.week,$input.all().map(i=>i.json)",880);
    branch('Has Manifest',1100);
    read('Reports',1320);
    code('Project Batch',project,"$('Select Manifest').first().json,$input.all().map(i=>i.json)",1540);
    add('Return JSON','respondToWebhook',1.4,{respondWith:'json',responseBody:'={{ $json.body }}',
        options:{responseCode:'={{ $json.status }}',responseHeaders:{entries:[{name:'Cache-Control',value:'no-store'}]}}},1760,200);
    link('Weekly GET','Validate Week');
    link('Validate Week','Monday');
    link('Monday','Read Batches','Return JSON');
    link('Read Batches','Select Manifest');
    link('Select Manifest','Has Manifest');
    link('Has Manifest','Read Reports','Return JSON');
    link('Read Reports','Project Batch');
    link('Project Batch','Return JSON');
    return {name:'Your-Maid | Weekly 05 | Read only',nodes,connections,active:false,
        settings:{executionOrder:'v1',saveDataSuccessExecution:'none',saveDataErrorExecution:'none',
            saveManualExecutions:false,saveExecutionProgress:false}};
}
if (require.main===module) require('fs').writeFileSync(require('path').join(__dirname,'Your-Maid-Weekly-05.json'),
    JSON.stringify(createQuery(),null,2)+'\n');
module.exports={createQuery,validate,selectBatch,project};
