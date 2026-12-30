'use strict';
// Loopback only, synthetic fixture and public dummy key. Never use real credentials.
const http=require('node:http');
function generatedBatch() {
    const {lab,run}=require('./weekly-lab');
    const {selectBatch,project}=require('../../Workflows/weekly/build-query');
    const db=lab();
    const first=run(db);
    const replay=run(db);
    const result=project(selectBatch(first.batch.week_start,db.Batches),db.Reports);
    require('node:assert/strict').deepEqual(result.body,replay.batch);
    return result.body;
}
const batch=process.argv.includes('--test') ? generatedBatch() : require('./Fixtures/batch.json');
const counts={};
const server=http.createServer((req,res)=>{
    const url=new URL(req.url,'http://127.0.0.1');
    const route=url.pathname;
    counts[route]=(counts[route]||0)+1;
    function send(status,body={}) {
        res.writeHead(status,{'Content-Type':'application/json'});
        res.end(JSON.stringify(body));
    }
    if (req.headers['x-your-maid-key']!=='mock-only') return send(401);
    if (req.method!=='GET'||url.search!=='?week_start=2026-12-21') return send(400);
    if (route==='/slow') return;
    if (route==='/redirect') { res.setHeader('Location','/ok'); return send(302); }
    if (route==='/retry' && counts[route]===1) return send(503);
    if (route==='/wrong') return send(200,{...batch,week_start:'2026-12-14'});
    if (route==='/large') { res.setHeader('Content-Length',6000000);return send(200); }
    if (route==='/invalid') return send(200,{});
    if (/^\/[45]\d\d$/.test(route)) return send(Number(route.slice(1)));
    send(200,batch);
});
if (process.argv.includes('--test')) {
    server.listen(0,'127.0.0.1',()=>{
        const ps=require('node:child_process').spawn('powershell.exe',['-NoProfile','-STA','-ExecutionPolicy','Bypass',
            '-File',require('node:path').join(__dirname,'../Test-Automation.ps1'),'-MockPort',String(server.address().port)],
            {stdio:'inherit',windowsHide:true});
        ps.on('exit',code=>{
            server.close();
            server.closeAllConnections();
            process.exitCode=code??1;
            if (!code && (counts['/retry']!==2 || counts['/429']!==2 || counts['/403']!==1 ||
                counts['/slow']!==2 || counts['/invalid']!==1)) throw Error('retry counts');
        });
    });
} else server.listen(18085,'127.0.0.1',()=>console.log('http://127.0.0.1:18085/ok'));

