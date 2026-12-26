const $ = id => document.getElementById(id);
const modes = {
    'mono': ['Mono Interpreter', '#de8835', 'Interpreter'],
    'mono-jiterpreter': ['Mono Jiterpreter', '#be5289', 'Jiterpreter'],
    'mono-aot': ['Mono AOT', '#2685d7'],
    'coreclr': ['CoreCLR', '#6654df'],
    'native-aot': ['Native AOT', '#0ba283']
};
const columns = {
    time: [['median_ms', 'Median, ms'], ['p95_ms', 'P95, ms'], ['max_ms', 'Max, ms'],
           ['allocated_per_op', 'Allocated, KiB/op', 1024], ['gc0', 'GC 0'], ['gc1', 'GC 1'], ['gc2', 'GC 2']],
    memory: [['allocated_per_op', 'KiB/op', 1024], ['managed_before', 'Before, MiB', 1048576],
             ['managed_peak', 'Sample max, MiB', 1048576], ['heap_rise', 'Rise, MiB', 1048576],
             ['retained_delta', 'After GC, Δ KiB', 1024], ['gc_committed', 'Committed, MiB', 1048576],
             ['gc_fragmented', 'Fragmented, MiB', 1048576]],
    wasm: [['wasm_before', 'Start, MiB', 1048576], ['wasm_after', 'End, MiB', 1048576],
           ['wasm_growth', 'Growth, MiB', 1048576], ['growth_steps', 'Growth steps'],
           ['first_growth_mib', 'First growth, MiB']],
    size: [['raw', 'Raw, KiB', 1024], ['gzip', 'Gzip, KiB', 1024],
           ['br', 'Brotli, KiB', 1024], ['zstd', 'Zstd, KiB', 1024], ['input_bytes', 'Input, KiB', 1024]]
};
const has = (r, key) => r[key] != null && r[key] !== '';
const unique = array => [...new Set(array)];
const number = new Intl.NumberFormat('en-US', {minimumFractionDigits: 3, maximumFractionDigits: 3});
const tfm = value => '.NET ' + value.slice(3).replace('.0', '');
const date = file => file.replace(/^(\d{4})(\d\d)(\d\d)-(\d\d)(\d\d)(\d\d).*$/, '$3.$2.$1 · $4:$5:$6');
let catalog, rows = [], tab = 'time', metric = 'median_ms', busy = false, liveReport;

function options(id, choices, selected) {
    $(id).replaceChildren(...choices.map(([value, name]) => new Option(name, value)));
    if (choices.some(([v]) => v === selected)) $(id).value = selected;
}

function status(message, error = false) {
    $('status').textContent = message;
    $('status').classList.toggle('error', error);
}

async function request(path, settings) {
    const response = await fetch(path, settings);
    if (!response.ok) throw new Error((await response.json()).error || 'Server error');
    return response.json();
}

function selectedWorkloads() {
    return [...$('workloads').querySelectorAll('input:checked')].map(box => box.value);
}

function setupWorkloads() {
    for (const name of unique(catalog.jobs.map(job => job[2]))) {
        const label = document.createElement('label');
        const box = document.createElement('input');
        box.type = 'checkbox';
        box.value = name;
        box.checked = name === 'GameLoop';
        label.append(box, name);
        $('workloads').append(label);
    }
}

function selectAll(checked) {
    for (const box of $('workloads').querySelectorAll('input')) box.checked = checked;
    updateStatus();
}

function selectedJobs() {
    const workloads = selectedWorkloads();
    return catalog.jobs.filter(([framework, mode, workload]) =>
        ['*', framework].includes($('framework').value) &&
        ['*', mode].includes($('mode').value) && workloads.includes(workload));
}

function updateMode() {
    const compatible = catalog.jobs.filter(([framework]) => ['*', framework].includes($('framework').value));
    const available = unique(compatible.map(job => job[1]));
    const choices = available.map(m => [m, modes[m][0]]);
    if (choices.length > 1) choices.unshift(['*', 'All compatible']);
    options('mode', choices, $('mode').value);
    updateStatus();
}

function updateStatus() {
    const loads = selectedWorkloads();
    const jobs = selectedJobs();
    $('selectedCount').textContent = loads.length + ' / ' + $('workloads').querySelectorAll('input').length;
    $('start').disabled = !jobs.length;
    $('runCount').textContent = jobs.length ? 'Run ' + jobs.length : 'Run';
    $('payload').hidden = !loads.includes('RequestLargeJsonAsString');
    $('json_mb').disabled = $('payload').hidden;
    const ramp = loads.length === 1 && loads[0] === 'HeapGrowth';
    for (const label of document.querySelectorAll('.repeat')) {
        label.hidden = ramp;
        label.querySelector('input').disabled = ramp;
    }
    const showGC = jobs.length && loads.every(w => catalog.memory.includes(w)) &&
        jobs.every(([, mode]) => ['coreclr', 'native-aot'].includes(mode));
    for (const label of document.querySelectorAll('.gc')) {
        label.hidden = !showGC;
        label.firstElementChild.disabled = !showGC;
    }
    const missing = jobs.filter(job => !catalog.ready.some(r => r.join() === job.join()));
    const count = $('rebuild').checked ? jobs.length : missing.length;
    const hints = [];
    if (!jobs.length) hints.push('Select at least one workload.');
    if (jobs.length && !ramp && !$('batch').value)
        hints.push('Auto uses 1 call per sample for Spine and memory workloads, 3 for all others.');
    if (loads.includes('HeapGrowth')) hints.push('HeapGrowth always runs 64 cold steps of 8 MiB.');
    if (count) hints.push('Builds to publish · ' + count);
    $('runHint').textContent = hints.join(' ');
}

function comparisonWarnings(data) {
    const warnings = [];
    if (unique(data.map(r => [r.warmup, r.samples, r.batch, r.json_mb].join('/'))).length > 1)
        warnings.push('Run settings differ.');
    else if (unique(data.map(r => r.checksum)).length > 1)
        warnings.push('Checksums differ.');
    if (unique(data.map(r => r.browser)).length > 1) warnings.push('Browser versions differ.');
    if (catalog.memory.includes(data[0]?.workload) && unique(data.map(r => r.wasm_before)).length > 1)
        warnings.push('Memory workloads start at different WASM capacities. Compare rows with matching starts.');
    return warnings;
}

function render() {
    const data = rows.filter(r => r.workload === $('loadName').textContent);
    const comparing = !!other;
    const params = unique(data.map(r => [r.warmup, r.samples, r.batch, r.json_mb].join('/')));
    const warnings = comparisonWarnings(data);
    if (comparing && unique(data.map(r => r.source)).length < 2)
        warnings.push('Only one report includes this workload.');
    $('detailWarning').textContent = warnings.join(' ');
    $('detailParams').textContent = params.map(p => {
        const [warm, count, batch, mb] = p.split('/');
        return 'Warmup ' + warm + ' · Samples ' + count + ' × ' + batch + (mb ? ' · ' + mb + ' MiB' : '');
    }).join(' / ');

    for (const button of $('tabs').children)
        button.setAttribute('aria-pressed', button.dataset.tab === tab);
    const visible = columns[tab].filter(([key]) => data.some(r => has(r, key)));
    if (!visible.some(([key]) => key === metric)) metric = visible[0][0];
    runtimeTable($('head'), $('details'), data, visible, metric, key => {
        metric = key;
        render();
    }, comparing);
    $('legend').textContent = (comparing ? $('summary').textContent + '. ' : '') +
        'Select a column heading to sort and compare that metric.' +
        (metric === 'retained_delta' ? ' Bar length shows the absolute change.' : '');
}

function runtimeTable(head, body, data, visible, metric, sortBy, comparing = false, format = number) {
    const header = document.createElement('tr');
    head.replaceChildren(header);
    for (const label of ['Version', 'Runtime']) {
        const th = document.createElement('th');
        th.textContent = label;
        header.append(th);
    }
    for (const [key, title] of visible) {
        const th = document.createElement('th');
        const button = document.createElement('button');
        button.textContent = title;
        button.onclick = () => sortBy(key);
        if (metric === key) {
            th.className = 'active';
            th.setAttribute('aria-sort', 'ascending');
        }
        th.append(button);
        header.append(th);
    }
    body.replaceChildren();
    const valueOf = r => has(r, metric) ? Number(r[metric]) : Infinity;
    const max = Math.max(...data.filter(r => has(r, metric)).map(r => Math.abs(r[metric])));
    for (const r of data.sort((a, b) => valueOf(a) - valueOf(b))) {
        const tr = body.insertRow();
        const [mode, color] = modes[r.mode] || [r.mode, '#7b869b'];
        tr.style.setProperty('--color', color);
        tr.title = [r.runtime, r.browser, r.growth_policy, has(r, 'checksum') && 'Checksum ' + r.checksum].filter(Boolean).join(' · ');
        const first = tr.insertCell();
        if (comparing) {
            const tag = document.createElement('span');
            tag.className = 'tag';
            tag.textContent = r.source;
            first.append(tag);
        }
        first.append(tfm(r.framework));
        const name = tr.insertCell();
        name.innerHTML = '<i class="dot"></i>';
        name.append(mode);
        for (const [key, , divisor = 1] of visible) {
            const cell = tr.insertCell();
            if (!has(r, key)) {
                cell.textContent = '—';
                continue;
            }
            const value = key === 'profiles' ? r[key] : format.format(r[key] / divisor);
            if (key !== metric) {
                cell.textContent = value;
                continue;
            }
            cell.className = 'active';
            cell.innerHTML = '<div class="plot"><div class="track"><div class="bar"></div></div><span></span></div>';
            cell.querySelector('.bar').style.width = (max ? 100 * Math.abs(r[key]) / max : 0) + '%';
            cell.querySelector('span').textContent = value;
        }
    }
}

const measures = [
    ['median_ms', 'Median', 'ms'], ['p95_ms', 'P95', 'ms'], ['max_ms', 'Max', 'ms'],
    ['allocated_per_op', 'Allocated', 'KiB/op', 1024],
    ['heap_rise', 'Heap rise', 'MiB', 1048576], ['retained_delta', 'Retained Δ', 'MiB', 1048576],
    ['wasm_before', 'WASM start', 'MiB', 1048576], ['wasm_after', 'WASM end', 'MiB', 1048576],
    ['wasm_growth', 'WASM growth', 'MiB', 1048576],
    ['gc_committed', 'GC committed', 'MiB', 1048576], ['gc_fragmented', 'GC fragmented', 'MiB', 1048576],
    ['gc2', 'GC 2', 'count'],
    ...columns.size.map(([key, title]) => [key, title.split(',')[0], 'KiB', 1024])
];
let report, other, measure = measures[0];

function button(text, action, selected) {
    const b = document.createElement('button');
    b.textContent = text;
    b.onclick = action;
    if (selected !== undefined) b.setAttribute('aria-pressed', selected);
    return b;
}

function historyList() {
    $('history').replaceChildren();
    for (const file of catalog.reports) {
        const meta = catalog.summary[file];
        const item = document.createElement('div');
        const label = meta.full ? 'Full run' : meta.title;
        const open = button(label + ' · ' + meta.count, () => showReport(file), file === report);
        const stamp = document.createElement('small');
        stamp.textContent = (file === report ? 'A · ' : file === other ? 'B · ' : '') + date(file);
        open.prepend(stamp);
        open.title = file;
        item.append(open);
        if (file !== report) {
            const compare = button(file === other ? '−' : '+',
                () => showReport(report, file === other ? null : file), file === other);
            compare.title = file === other ? 'Remove comparison' : 'Compare with ' + date(file);
            item.append(compare);
        }
        $('history').append(item);
    }
    const selected = $('history').querySelector('button:first-child[aria-pressed=true]');
    if (selected.offsetTop + selected.offsetHeight > $('history').clientHeight)
        $('history').scrollTop = selected.offsetTop - 16;
}

function matrix() {
    if (!rows.some(r => has(r, measure[0]))) measure = measures[0];
    const [key, , unit, scale = 1] = measure;
    for (const [i, b] of [...$('metrics').children].entries()) {
        b.hidden = !rows.some(r => has(r, measures[i][0]));
        b.setAttribute('aria-pressed', measures[i] === measure);
    }
    const configs = unique(catalog.jobs.map(([f, m]) => f + '/' + m))
        .filter(c => rows.some(r => r.framework + '/' + r.mode === c));
    const head = document.createElement('tr');
    $('matrixHead').replaceChildren(head);
    const first = document.createElement('th');
    first.textContent = measure[1] + ', ' + unit;
    head.append(first);
    for (const c of configs) {
        const [framework, mode] = c.split('/');
        const th = document.createElement('th');
        const [title, color, label = title] = modes[mode];
        th.style.setProperty('--color', color);
        th.append(tfm(framework), document.createElement('br'), label);
        th.title = title;
        head.append(th);
    }
    $('rows').replaceChildren();
    for (const load of unique(rows.map(r => r.workload)).sort()) {
        for (const source of other ? ['A', 'B'] : ['A']) {
            const data = rows.filter(r => r.workload === load && r.source === source);
            if (!data.length) continue;
            const tr = $('rows').insertRow();
            const link = button((other ? source + ' · ' : '') + load, () => {
                $('loadName').textContent = load;
                metric = key;
                tab = key === 'allocated_per_op' ? 'memory' : Object.keys(columns).find(t => columns[t].some(c => c[0] === key));
                render();
                $('detail').showModal();
            });
            tr.insertCell().append(link);
            tr.onclick = e => { if (!e.target.closest('button')) link.click(); };
            const values = data.filter(r => has(r, key)).map(r => Number(r[key]));
            const min = Math.min(...values);
            for (const config of configs) {
                const r = data.find(r => r.framework + '/' + r.mode === config);
                const td = tr.insertCell();
                td.textContent = r && has(r, key) ? number.format(r[key] / scale) : '—';
                if (!r || !has(r, key)) continue;
                td.title = [r.runtime, r.browser, r.growth_policy, r[key] + (scale === 1 ? ' ' + unit : ' B')].filter(Boolean).join(' · ');
                if (!catalog.memory.includes(load) && ['median_ms','p95_ms','max_ms','allocated_per_op','raw','gzip','br','zstd'].includes(key)
                    && +r[key] === min && min < Math.max(...values)) td.className = 'best';
            }
        }
    }
}

async function showReport(a, b = null) {
    if (!a) return;
    report = a;
    other = b;
    const files = [a, b].filter(Boolean);
    const results = await Promise.all(files.map(file => request('/rows/' + encodeURIComponent(file))));
    if (a !== report || b !== other) return;
    rows = results.flatMap((list, i) => list.map(r => ({
        ...r, source: i ? 'B' : 'A',
        wasm_growth: r.wasm_after - r.wasm_before,
        heap_rise: r.managed_peak - r.managed_before
    })));
    historyList();
    $('download').href = '/csv/' + encodeURIComponent(a);
    $('download').download = a;
    $('notes').hidden = !catalog.summary[a].notes;
    $('summary').textContent = results.map((list, i) => {
        const meta = catalog.summary[files[i]];
        return [b ? (i ? 'B' : 'A') : 'Results', meta.policy, list.length, meta.full && 'full suite']
            .filter(Boolean).join(' · ');
    }).join(' / ');
    $('parameters').textContent = unique(rows.map(r =>
        'Warmup ' + r.warmup + ' · Samples ' + r.samples + ' × ' + r.batch)).join(' / ');
    const warnings = [];
    if (files.some(f => f.endsWith('-partial.csv')))
        warnings.push('Partial results. More measurements may still be running.');
    for (const load of unique(rows.map(r => r.workload)))
        warnings.push(...comparisonWarnings(rows.filter(r => r.workload === load)));
    $('warning').textContent = unique(warnings).join(' ');
    matrix();
}

for (const m of measures)
    $('metrics').append(button(m[1], () => { measure = m; matrix(); }));

$('notes').onclick = async () => {
    const text = await request('/notes/' + encodeURIComponent(report));
    const article = $('analysis').querySelector('article');
    article.replaceChildren();
    for (const part of text.trim().split(/\r?\n\r?\n/)) {
        const el = document.createElement(part.startsWith('#') ? 'h2' : 'p');
        el.textContent = part.replace(/^#+ /, '');
        article.append(el);
    }
    $('analysis').showModal();
};

async function refresh(preferred, compare) {
    catalog = await request('/api');
    $('browser').textContent = {chrome:'Chrome', msedge:'Edge', chromium:'Chromium'}[catalog.browser] + ' · local';
    const frameworks = unique(catalog.jobs.map(j => j[0])).reverse();
    options('framework', [...frameworks.map(f => [f, tfm(f)]), ['*', 'All versions']], $('framework').value);
    if (!$('workloads').childElementCount) setupWorkloads();
    updateMode();
    const hasData = catalog.reports.length > 0;
    $('results').hidden = $('historyTitle').hidden = !hasData;
    if (!hasData && $('config').hidden) $('toggle').click();
    $('empty').hidden = hasData;
    const full = catalog.reports.find(file => catalog.summary[file].full);
    const primary = catalog.reports.includes(preferred) ? preferred : full || catalog.reports[0];
    await showReport(primary, compare !== primary && catalog.reports.includes(compare) ? compare : null);
    $('fields').disabled = busy;
}

$('config').onsubmit = async event => {
    event.preventDefault();
    if (busy) return;
    const args = {rebuild: $('rebuild').checked, workloads: selectedWorkloads(), batch: $('batch').value || null};
    for (const key of ['framework', 'mode', 'warmup', 'samples'])
        args[key] = $(key).value;
    args.json_mb = $('payload').hidden ? 1 : $('json_mb').value;
    if (!$('gc_conserve').disabled) {
        args.gc_conserve = $('gc_conserve').value;
        args.gc_segment_mib = $('gc_segment_mib').value;
    }
    busy = $('fields').disabled = $('refresh').disabled = true;
    status('Starting ' + selectedJobs().length + ' combinations…');
    try {
        await request('/run', {
            method:'POST', headers:{'Content-Type':'application/json'}, body: JSON.stringify(args)
        });
        await trackRun();
    } catch (error) {
        busy = $('fields').disabled = $('refresh').disabled = false;
        status(error.message, true);
    }
};

async function trackRun() {
    try {
        const run = await request('/progress');
        if (!run.running && !busy) return;
        busy = $('fields').disabled = $('refresh').disabled = run.running;
        $('progress').hidden = !busy;
        if (busy) {
            $('progress').max = run.total;
            $('progress').value = run.saved + run.failed;
            status(run.saved + ' / ' + run.total + ' saved · ' + (run.current || 'Starting…') +
                (run.failed ? ' · ' + run.failed + ' failed' : ''));
            if (run.saved && (liveReport !== run.report || catalog.summary[run.report]?.count !== run.saved)) {
                const primary = liveReport === run.report ? report : run.report;
                await refresh(primary, other);
                liveReport = run.report;
            }
        } else {
            await refresh(run.report);
            if (run.error) status(run.error, true);
            else if (run.failures.length) status('Failed · ' + run.failures.join(', '), true);
            else status('Report saved to history/' + run.report);
        }
    } catch (error) {
        status(error.message, true);
    }
    if (busy) setTimeout(trackRun, 3000);
}

$('toggle').onclick = () => {
    $('config').hidden = !$('config').hidden;
    $('toggle').setAttribute('aria-expanded', !$('config').hidden);
    $('toggle').textContent = $('config').hidden ? 'New run' : 'Hide settings';
};
$('framework').onchange = updateMode;
$('workloads').onchange = $('batch').oninput = updateStatus;
$('selectAll').onclick = () => selectAll(true);
$('clear').onclick = () => selectAll(false);
$('fullRun').onclick = () => {
    $('config').reset();
    $('framework').value = '*';
    updateMode();
    $('mode').value = '*';
    selectAll(true);
};
$('mode').onchange = $('rebuild').onchange = updateStatus;
$('refresh').onclick = () => refresh();
$('info').onclick = () => $('help').showModal();
for (const button of $('tabs').children) {
    button.onclick = () => {
        tab = button.dataset.tab;
        metric = columns[tab][0][0];
        render();
    };
}
const startupColumns = [
    ['startup_ms', 'Median total'], ['p95_ms', 'P95 total'], ['import_ms', 'Import'],
    ['create_ms', 'Create'], ['main_ms', 'Main'], ['profiles', 'Samples']
];
const startupFormat = new Intl.NumberFormat('en-US', {minimumFractionDigits: 1, maximumFractionDigits: 1});
let startupMetric = 'startup_ms';

function summarizeStartup(samples) {
    const groups = new Map();
    for (const row of samples) {
        const key = row.framework + '/' + row.mode;
        if (!groups.has(key)) groups.set(key, []);
        groups.get(key).push(row);
    }
    return [...groups.values()].map(group => {
        const {framework, mode, browser} = group[0];
        const n = group.length;
        const result = {framework, mode, browser, profiles: n};
        for (const key of ['import_ms', 'create_ms', 'main_ms', 'startup_ms']) {
            const values = group.map(row => Number(row[key])).sort((a, b) => a - b);
            result[key] = (values[Math.floor((n - 1) / 2)] + values[Math.floor(n / 2)]) / 2;
            if (key === 'startup_ms') result.p95_ms = values[Math.ceil(n * .95) - 1];
        }
        return result;
    });
}

async function showStartup() {
    const file = $('startupRun').value;
    $('startupResults').hidden = $('startupDownload').hidden = true;
    if (!file) {
        $('startupSummary').textContent = 'No startup reports yet. Run startup.py and refresh.';
        return;
    }
    $('startupSummary').textContent = 'Loading startup samples…';
    const samples = await request('/startup/rows/' + encodeURIComponent(file));
    if (file !== $('startupRun').value) return;
    const data = summarizeStartup(samples);
    const browsers = unique(samples.map(r => r.browser)).join(', ');
    $('startupSummary').textContent = [browsers, data.length + (data.length === 1 ? ' runtime' : ' runtimes'), samples.length + ' fresh profiles']
        .filter(Boolean).join(' · ');
    $('startupDownload').href = '/startup/csv/' + encodeURIComponent(file);
    $('startupDownload').download = file;
    $('startupResults').hidden = $('startupDownload').hidden = false;
    function sortBy(key) {
        startupMetric = key;
        runtimeTable($('startupHead'), $('startupRows'), data, startupColumns, key, sortBy, false, startupFormat);
    }
    sortBy(startupMetric);
}

async function refreshStartup(preferred) {
    const files = await request('/startup');
    options('startupRun', files.map(file => [file, date(file)]), preferred || files[0]);
    $('startupRun').hidden = !files.length;
    await showStartup();
}

function selectView() {
    const startup = location.hash === '#startup';
    $('workloadView').hidden = $('toggle').hidden = startup;
    $('startupView').hidden = !startup;
    $('workloadTab').removeAttribute('aria-current');
    $('startupTab').removeAttribute('aria-current');
    $(startup ? 'startupTab' : 'workloadTab').setAttribute('aria-current', 'page');
    if (startup) refreshStartup($('startupRun').value);
}

$('startupRun').onchange = showStartup;
$('startupRefresh').onclick = () => refreshStartup();
window.addEventListener('hashchange', selectView);
selectView();

window.addEventListener('unhandledrejection', event => {
    if ($('startupView').hidden) status(event.reason.message, true);
    else $('startupSummary').textContent = event.reason.message;
});
const query = new URLSearchParams(location.search);
measure = measures.find(([key]) => key === query.get('metric')) || measure;
await refresh(query.get('report'), query.get('compare'));
await trackRun();
