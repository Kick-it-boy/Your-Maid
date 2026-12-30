'use strict';

// Extend the third-stage workflow without changing the read-only export.
const fs = require('node:fs');
const path = require('node:path');
const { createWorkflow } = require('./build-workflow');
const lib = require('./report-versions');
const schema = require('./draft.schema.json');
const prompt = fs.readFileSync(path.join(__dirname,'draft-prompt.txt'),'utf8').trim().replace(/\r\n/g,'\n');

function createDraftWorkflow(mock) {
    const flow = createWorkflow();
    flow.name = 'Your-Maid | Weekly Lab 04 | ' + (mock ? 'Mock drafts' : 'AI drafts');
    const reader = flow.nodes.find(n => n.name === 'Read Clients');
    flow.nodes.at(-1).notes = 'Compute and isolate customer errors before drafting.';
    const id = () => 'cb973738-50ba-4e9e-805b-' + String(flow.nodes.length + 1).padStart(12,'0');
    function add(name, type, typeVersion, position, parameters, notes, extra = {}) {
        flow.nodes.push({ id:id(), name, type:'n8n-nodes-base.' + type, typeVersion,
            position, parameters, notes, ...extra });
    }
    function connect(from, ...outputs) {
        flow.connections[from] = { main:outputs.map(node => [{ node, type:'main', index:0 }]) };
    }
    function code(name, position, helpers, source, notes) {
        const jsCode = [...helpers.map(key => lib[key].toString()),source].join('\n\n').replace(/\r\n/g,'\n');
        add(name,'code',2,position,{mode:'runOnceForAllItems',language:'javaScript',jsCode},notes);
    }
    function branch(name, position, condition) {
        add(name,'if',2.2,position,{conditions:{
            options:{ caseSensitive:true, leftValue:'', typeValidation:'strict', version:2 },
            conditions:[{id:id(),leftValue:'={{ ' + condition + ' }}',rightValue:'',
                operator:{ type:'boolean', operation:'true', singleValue:true }}],combinator:'and'
        },options:{}},condition);
    }
    function sheets(name, tab, position, append = false) {
        const params = structuredClone(reader.parameters);
        params.sheetName.value = tab;
        if (append) {
            params.operation = 'append';
            params.columns = {mappingMode:'autoMapInputData',value:{},matchingColumns:[],schema:[]};
            params.options = {cellFormat:'RAW', useAppend:true, handlingExtraData:'error'};
        }
        add(name,'googleSheets',reader.typeVersion,position,params,
            'Use the same test workbook. ' + (append ? 'Append only. Do not enable automatic retries.' : 'Read all versions.'),
            append ? {} : {alwaysOutputData:true});
    }
    const schemaLine = 'const schema = ' + JSON.stringify(schema) + ';';
    sheets('Read Reports','Reports',[1230,300]);
    const config = {rules:'kpi-1',prompt:'en-1',mode:mock?'mock':'chat-completions',model:mock?'mock-v1':'your-maid-weekly'};
    code('Plan Versions',[1450,300],['canonical','validDraft','historyIndex','finish','planBatch'],[
        'const config = ' + JSON.stringify(config) + ';',
        schemaLine,
        "const source = $('Build Reports').first().json;",
        'return planBatch(source, $input.all().map(i => i.json), config, schema).map(json => ({json}));'
    ].join('\n'), mock ? 'Mock response only. Writes to Sheets are real.' : 'Local model alias. Bump prompt/rules when changing behavior.');
    add('One Client','splitInBatches',3,[1680,300],{batchSize:1,options:{}},'One client per iteration. Only the done output may write.');
    branch('Needs Draft',[1900,640],'$json.needsAI');
    code('Request Context',[2110,580],['requestBody'],[
        'const job = $input.first().json;',
        'return [{json:{job, request:requestBody(job,' + JSON.stringify(prompt) + ')}}];'
    ].join('\n'),'Only request is sent. No customer identity or raw rows in the model messages.');
    if (mock) {
        code('Draft Provider',[2330,580],['mockResponse'],
            'return [{json:mockResponse($input.first().json.request)}];','Offline AI simulation. No provider credentials needed.');
    } else {
        add('Draft Provider','httpRequest',4.5,[2330,580],{
            method:'POST', url:'http://127.0.0.1:18084/v1/chat/completions',
            authentication:'genericCredentialType', genericAuthType:'httpHeaderAuth',
            sendBody:true,contentType:'json',specifyBody:'json',jsonBody:'={{ $json.request }}',
            options:{timeout:180000,redirect:{redirect:{followRedirects:false}},
                response:{response:{fullResponse:true,neverError:true,responseFormat:'text',outputPropertyName:'body'}}}
        },'Set a trusted Chat Completions URL and Header Auth credential. Do not send the whole input.',
        {onError:'continueRegularOutput',retryOnFail:false});
    }
    code('Check Draft',[2550,580],['validDraft','canonical','finish','resolveAttempt'],[
        schemaLine,
        "const job = $('Request Context').first(0, $runIndex).json.job;",
        'return [{json:resolveAttempt(job,$input.first().json,schema)}];'
    ].join('\n'),'Every Request Context run corresponds to exactly one Check Draft run.');
    branch('Retry Temporary',[2770,580],'$json.needsAI');
    add('Backoff','wait',1.1,[2540,860],{
        resume:'timeInterval',amount:'={{ $json.attempts === 1 ? 2 : 4 }}',unit:'seconds'
    },'Only transient errors. Two retries maximum.');
    code('Assemble Batch',[1910,80],['canonical','assemble'],[
        "const source = $('Build Reports').first().json;",
        "const id = 'weekly-' + Date.now() + '-' + $execution.id;",
        'return [{json:assemble(source,$input.all().map(i => i.json),id)}];'
    ].join('\n'),'Includes reused versions. Reject incomplete or oversized sets before any write.');
    branch('New Versions',[2130,80],'$json.writes.length > 0');
    code('Report Rows',[2350,-100],[], 'return $input.first().json.writes.map(json => ({json}));','Only fresh rows.');
    sheets('Append Reports','Reports',[2570,-100],true);
    code('Read Once',[2790,80],[], 'return [{json:{}}];','Collapse append outputs to a single read.');
    sheets('Verify Reports','Reports',[3010,80]);
    code('Complete Manifest',[3230,80],['canonical','historyIndex','completion'],[
        "const plan = $('Assemble Batch').first().json;",
        'return [{json:completion(plan,$input.all().map(i => i.json),new Date().toISOString())}];'
    ].join('\n'),'Re-read and compare all persisted versions. Throw before appending if any differ.');
    sheets('Append Batches','Batches',[3450,80],true);
    code('Completed Batch',[3670,80],[],[
        "const plan = $('Assemble Batch').first().json;",
        "const entry = $('Complete Manifest').first().json;",
        'return [{json:{batch:{...plan.batch,generated_at_utc:entry.completed_at_utc},',
        '    stats:plan.stats,issues:plan.issues,mode:plan.versions[0].mode}}];'
    ].join('\n'),'Only the batch object matches the desktop import contract. stats.attempts counts provider attempts.');
    connect('Build Reports','Read Reports');
    connect('Read Reports','Plan Versions');
    connect('Plan Versions','One Client');
    connect('One Client','Assemble Batch','Needs Draft');
    connect('Needs Draft','Request Context','One Client');
    connect('Request Context','Draft Provider');
    connect('Draft Provider','Check Draft');
    connect('Check Draft','Retry Temporary');
    connect('Retry Temporary','Backoff','One Client');
    connect('Backoff','Request Context');
    connect('Assemble Batch','New Versions');
    connect('New Versions','Report Rows','Read Once');
    connect('Report Rows','Append Reports');
    connect('Append Reports','Read Once');
    connect('Read Once','Verify Reports');
    connect('Verify Reports','Complete Manifest');
    connect('Complete Manifest','Append Batches');
    connect('Append Batches','Completed Batch');
    return flow;
}

if (require.main === module) {
    for (const mock of [false,true]) {
        const name = 'Your-Maid-Weekly-04' + (mock ? '-Mock' : '') + '.json';
        fs.writeFileSync(path.join(__dirname,name),JSON.stringify(createDraftWorkflow(mock),null,2) + '\n');
    }
}
module.exports = { createDraftWorkflow };
