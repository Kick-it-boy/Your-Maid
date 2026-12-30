'use strict';

// Rebuild with: node Workflows/weekly/build-workflow.js
const fs = require('node:fs');
const path = require('node:path');
const { buildReports } = require('../../Tests/Automation/buildReports.js');

function previousTorontoMonday(now) {
    const parts = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'America/Toronto', year: 'numeric', month: '2-digit', day: '2-digit'
    }).formatToParts(now);
    const local = Object.fromEntries(parts.map(p => [p.type, p.value]));
    const day = new Date(local.year + '-' + local.month + '-' + local.day + 'T00:00:00Z');
    day.setUTCDate(day.getUTCDate() - ((day.getUTCDay() + 6) % 7) - 7);
    return day.toISOString().slice(0, 10);
}

function collect($) {
    // Always Output Data emits {} for an empty sheet; keep actual rows with missing fields.
    const rows = name => $(name).all().map(item => item.json)
        .filter(row => Object.keys(row).some(key => key !== 'row_number'));
    const clients = rows('Read Clients');
    const performance = rows('Read Performance');
    const weekStart = $('Report Week').first().json.week_start;
    const result = buildReports(clients, performance, weekStart);
    const stats = {
        clients: clients.length,
        performance: performance.length,
        reports: result.reports.length,
        calculated: result.reports.filter(r => r.status === 'calculated').length,
        data_error: result.reports.filter(r => r.status === 'data_error').length,
        issues: result.issues.length
    };
    return [{ json: { ...result, stats } }];
}

function createWorkflow() {
    function node(index, name, type, typeVersion, position, parameters, notes) {
        return { id: 'ae4010d9-06b4-4040-a94a-0774274f051' + index, name,
            type: 'n8n-nodes-base.' + type, typeVersion, position, parameters, notes };
    }
    function code(index, name, x, jsCode, notes) {
        return node(index, name, 'code', 2, [x, 300],
            { mode: 'runOnceForAllItems', language: 'javaScript', jsCode: jsCode.replace(/\r\n/g, '\n') }, notes);
    }
    function sheet(index, name, y) {
        return { ...node(index, 'Read ' + name, 'googleSheets', 4.7, [500, y], {
            authentication: 'oAuth2', resource: 'sheet', operation: 'read',
            documentId: { __rl: true, mode: 'list', value: '' },
            sheetName: { __rl: true, mode: 'name', value: name },
            options: { outputFormatting: { values: { general: 'UNFORMATTED_VALUE', date: 'FORMATTED_STRING' } } }
        }, 'Select your Google credential and the same test workbook in both readers. Check the tab name.'),
        alwaysOutputData: true };
    }
    const link = (name, index = 0) => ({ node: name, type: 'main', index });
    const weekCode = [
        "// Set fixedWeek to '' to use the last completed week in Toronto.",
        "const fixedWeek = '2026-12-21';",
        previousTorontoMonday.toString(),
        'return [{ json: { week_start: fixedWeek || previousTorontoMonday(new Date()) } }];'
    ].join('\n');
    const reportCode = [buildReports.toString(), collect.toString(), 'return collect($);'].join('\n\n');
    return {
        name: 'Your-Maid | Weekly Lab 03 | Sheets to KPI',
        active: false,
        settings: { executionOrder: 'v1', timezone: 'America/Toronto',
            saveDataSuccessExecution: 'none', saveDataErrorExecution: 'none', saveManualExecutions: false },
        nodes: [
            node(1, 'Manual Trigger', 'manualTrigger', 1, [20, 300], {}, 'Manual only. No writes.'),
            code(2, 'Report Week', 260, weekCode, 'Fixed sample date by default. Clear fixedWeek for Toronto calendar weeks.'),
            sheet(3, 'Clients', 180),
            sheet(4, 'Performance', 420),
            node(5, 'Wait For Both', 'merge', 3.3, [760, 300], { mode: 'append', numberInputs: 2 },
                'Wait for both reads. Do not join by row number.'),
            code(6, 'Build Reports', 1010, reportCode, 'Intermediate results only. No AI, writeback or approval.')
        ],
        connections: {
            'Manual Trigger': { main: [[link('Report Week')]] },
            'Report Week': { main: [[link('Read Clients'), link('Read Performance')]] },
            'Read Clients': { main: [[link('Wait For Both')]] },
            'Read Performance': { main: [[link('Wait For Both', 1)]] },
            'Wait For Both': { main: [[link('Build Reports')]] }
        }
    };
}

if (require.main === module) {
    fs.writeFileSync(path.join(__dirname, 'Your-Maid-Weekly-03.json'), JSON.stringify(createWorkflow(), null, 2) + '\n');
}
module.exports = { createWorkflow, previousTorontoMonday };
