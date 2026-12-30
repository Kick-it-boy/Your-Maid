'use strict';

// node Workflows/weekly/validate-draft.js [draft.json]
const fs = require('node:fs');
const path = require('node:path');
const { validDraft } = require('./report-versions');
const schema = require('./draft.schema.json');

function check(file) {
    if (fs.statSync(file).size > 65536) throw new Error('DRAFT_TOO_LARGE');
    return JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/, ''));
}

if (process.argv[2]) {
    let valid = false;
    try { valid = validDraft(check(process.argv[2]),schema); } catch { /* no raw text in logs */ }
    console.log(valid ? 'VALID_DRAFT' : 'INVALID_DRAFT');
    if (!valid) process.exitCode = 1;
} else {
    const dir = path.join(__dirname,'../../Tests/Automation/Fixtures');
    const ok = validDraft(check(path.join(dir,'draft-valid.json')),schema);
    const cases = check(path.join(dir,'draft-rejected.json'));
    const rejected = cases.filter(item => !validDraft(item.draft,schema)).length;
    console.log('Valid sample:',ok,'Rejected samples:',rejected,'/',cases.length);
    if (!ok || !cases.length || rejected !== cases.length) process.exitCode = 1;
}
