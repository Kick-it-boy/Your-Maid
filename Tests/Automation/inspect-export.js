'use strict';
// Parse external copies as data only. Never print embedded values or execute exported code.
function inspect(flow) {
    const flags=new Set();
    function visit(value,key='') {
        if (/^(credentials|apiKey|accessToken|secret|password|authorization|headers|headerParameters)$/i.test(key))
            flags.add('credentials');
        if (/^(pinData|staticData|executionData|runData|executions|pairedItem)$/i.test(key)) flags.add('execution');
        if (/^(instanceId|versionId|shared|owner|projectId)$/i.test(key)) flags.add('instance');
        if (key==='webhookId' || (value?.type==='n8n-nodes-base.webhook' && value.parameters?.path)) flags.add('webhook');
        if (key==='documentId' && (value?.value ?? value)) flags.add('document');
        if (typeof value==='string') {
            if (/https?:\/\//i.test(value.replaceAll('"$schema":"https://json-schema.org/draft/2020-12/schema"',''))) flags.add('url');
            if (/\b\d{4}-\d\d-\d\d\b/.test(value)) flags.add('fixed-week');
            if (/Bearer\s+\S+|sk-[\w-]{18,}|BEGIN .*PRIVATE KEY/i.test(value)) flags.add('credentials');
            if (/Demo [A-F]\b|@[\w.-]+\.\w+/.test(value)) flags.add('sample-or-email');
        } else if (value && typeof value==='object') {
            for (const [k,v] of Object.entries(value)) visit(v,k);
        }
    }
    visit(flow);
    return [...flags].sort();
}
if (require.main===module) {
    if (!process.argv[2]) throw Error('Expected a local JSON export path');
    try {
        const flow=JSON.parse(require('node:fs').readFileSync(process.argv[2],'utf8').replace(/^\uFEFF/,''));
        if (!Array.isArray(flow.nodes)) throw Error();
        const flags=inspect(flow);
        console.log(flags.length?'REVIEW '+flags.join(', '):'No known markers. Manual review still required.');
        if (flags.length) process.exitCode=1;
    } catch { console.error('Cannot inspect workflow JSON'); process.exitCode=2; }
}
module.exports={inspect};
