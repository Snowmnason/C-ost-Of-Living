// Shared cost-of-living calculation utilities
// Ported 1:1 from TaxCalculationService.cs and React dataLoader.ts

const TAX_DATA = {
    // Keys match React option values exactly: "Single", "Married Joint", "Married Separate",
    // "Head of Household", "Qualifying Widow"
    standardDeductions: {
        'Single':            14600,
        'Married Joint':     29200,
        'Married Separate':  14600,
        'Head of Household': 21900,
        'Qualifying Widow':  29200,
    },
    bracketsSingle: [
        [0, 0.10], [11600, 0.12], [47150, 0.22],
        [100525, 0.24], [191950, 0.32], [243725, 0.35], [609350, 0.37]
    ],
    bracketsMFJ: [
        [0, 0.10], [23200, 0.12], [94300, 0.22],
        [201050, 0.24], [383900, 0.32], [487450, 0.35], [731200, 0.37]
    ],
    bracketsHOH: [
        [0, 0.10], [16550, 0.12], [63100, 0.22],
        [100500, 0.24], [191950, 0.32], [243700, 0.35], [609350, 0.37]
    ],
    stateTaxRates: {
        'AL': 0.05, 'AK': 0.0, 'AZ': 0.0555, 'AR': 0.0599, 'CA': 0.093, 'CO': 0.044, 'CT': 0.0699,
        'DE': 0.066, 'FL': 0.0, 'GA': 0.0575, 'HI': 0.108, 'ID': 0.058, 'IL': 0.0495, 'IN': 0.0323,
        'IA': 0.0843, 'KS': 0.0657, 'KY': 0.0575, 'LA': 0.0425, 'ME': 0.085, 'MD': 0.0875, 'MA': 0.05,
        'MI': 0.04, 'MN': 0.0985, 'MS': 0.0500, 'MO': 0.0575, 'MT': 0.06, 'NE': 0.0684, 'NV': 0.0,
        'NH': 0.0, 'NJ': 0.0885, 'NM': 0.059, 'NY': 0.0882, 'NC': 0.0475, 'ND': 0.0, 'OH': 0.0575,
        'OK': 0.0575, 'OR': 0.099, 'PA': 0.0307, 'RI': 0.0675, 'SC': 0.0575, 'SD': 0.0, 'TN': 0.0,
        'TX': 0.0, 'UT': 0.0495, 'VT': 0.0875, 'VA': 0.0575, 'WA': 0.0, 'WV': 0.065, 'WI': 0.0764, 'WY': 0.0
    }
};

function _getBrackets(filingStatus) {
    if (!filingStatus) return TAX_DATA.bracketsSingle;
    const f = filingStatus.toLowerCase();
    if (f.includes('married joint') || f.includes('qualifying widow')) return TAX_DATA.bracketsMFJ;
    if (f.includes('head')) return TAX_DATA.bracketsHOH;
    return TAX_DATA.bracketsSingle;
}

function _calcFederalTax(taxableIncome, brackets) {
    if (taxableIncome <= 0) return 0;
    let tax = 0;
    for (let i = 0; i < brackets.length; i++) {
        const [min, rate] = brackets[i];
        const nextMin = i < brackets.length - 1 ? brackets[i + 1][0] : Infinity;
        const slice = Math.max(0, Math.min(taxableIncome, nextMin) - min);
        tax += slice * rate;
        if (taxableIncome <= nextMin) break;
    }
    return tax;
}

// Returns net annual income, or null if no filingStatus
function calculateNetIncome(grossIncome, stateAbbr, filingStatus, rate401k) {
    if (!filingStatus) return null;
    const contribution = grossIncome * (rate401k || 0);
    const stdDed = TAX_DATA.standardDeductions[filingStatus] || 14600;
    const brackets = _getBrackets(filingStatus);
    const taxableIncome = Math.max(0, grossIncome - contribution - stdDed);
    const federalTax = _calcFederalTax(taxableIncome, brackets);
    const stateTaxRate = TAX_DATA.stateTaxRates[stateAbbr] || 0;
    const stateTax = (grossIncome - contribution) * stateTaxRate;
    const ficaSS = Math.min(grossIncome * 0.062, 168600 * 0.062);
    const ficaMedicare = grossIncome * 0.0145;
    return Math.round((grossIncome - federalTax - stateTax - ficaSS - ficaMedicare - contribution) * 100) / 100;
}

function fmtCurrency(value) {
    if (value === null || value === undefined || isNaN(value)) return '-';
    return '$' + Number(value).toFixed(2);
}

function politicalStyle(political) {
    if (!political) return '';
    const p = political.toLowerCase();
    if (p === 'democrat' || p === 'dem') return 'color:#2563eb;';
    if (p === 'republican' || p === 'rep') return 'color:#dc2626;';
    return '';
}

function rowBg(idx) {
    return idx % 2 !== 0 ? 'background-color:#72648e64;' : '';
}

// ─── JobSearchBar component ───────────────────────────────────────────────────
// Creates the job search bar inside the element with the given id.
// allJobs: array of { occCode, occTitle }
// onChange: called with { job: {occCode, occTitle} | null, percentile: string }
function createJobSearchBar(containerId, allJobs, onChange) {
    const container = document.getElementById(containerId);
    if (!container) return;

    const PERCENTILES = [
        { value: 'median', label: 'Median' },
        { value: 'pct10',  label: '10th %ile' },
        { value: 'pct25',  label: '25th %ile' },
        { value: 'pct75',  label: '75th %ile' },
        { value: 'pct90',  label: '90th %ile' },
    ];

    const id = containerId;

    container.innerHTML = `
        <div style="background-color:var(--background);border:1px solid var(--border);border-radius:var(--radius);padding:1rem;display:flex;flex-direction:column;gap:0.75rem;">
            <div style="display:flex;flex-wrap:wrap;align-items:center;gap:0.75rem;">
                <span style="font-size:0.75rem;font-weight:600;white-space:nowrap;color:var(--muted-foreground);">Gross Monthly Income:</span>
                <div id="${id}-input-wrap" style="position:relative;min-width:16rem;">
                    <input id="${id}-q" type="text" placeholder="Search job title (type 2+ chars)"
                        style="width:100%;padding:0.5rem 0.75rem;border-radius:var(--radius);background-color:var(--muted);border:1px solid var(--border);color:var(--foreground);font-size:0.875rem;outline:none;box-sizing:border-box;">
                    <div id="${id}-dropdown" style="display:none;position:absolute;top:100%;margin-top:0.25rem;width:100%;max-height:15rem;overflow-y:auto;border-radius:var(--radius);background-color:#1c1430;border:1px solid rgba(124,58,237,0.4);z-index:1000;box-shadow:0 4px 16px rgba(0,0,0,0.4);"></div>
                </div>
                <div id="${id}-badge" style="display:none;align-items:center;gap:0.5rem;padding:0.5rem 0.75rem;border-radius:var(--radius);min-width:16rem;background-color:rgba(124,58,237,0.15);border:1px solid rgba(124,58,237,0.4);">
                    <span id="${id}-badge-title" style="flex:1;font-weight:500;color:var(--accent);font-size:0.875rem;"></span>
                    <span id="${id}-badge-code" style="font-size:0.75rem;color:var(--muted-foreground);white-space:nowrap;"></span>
                    <button id="${id}-clear" title="Clear" style="background:none;border:none;cursor:pointer;color:var(--muted-foreground);font-size:0.875rem;margin-left:0.25rem;opacity:0.7;padding:0;line-height:1;">&#x2715;</button>
                </div>
                <span id="${id}-hint" style="font-size:0.75rem;color:var(--muted-foreground);font-style:italic;">Default: state minimum wage &times; 160 hrs/mo</span>
            </div>
            <div id="${id}-pct-row" style="display:none;flex-wrap:wrap;align-items:center;gap:0.75rem;">
                <span style="font-size:0.75rem;font-weight:500;color:var(--muted-foreground);">Show wage at:</span>
                ${PERCENTILES.map(p => `
                    <label style="display:flex;align-items:center;gap:0.375rem;cursor:pointer;">
                        <input type="radio" name="${id}-pct" value="${p.value}" ${p.value === 'median' ? 'checked' : ''} style="cursor:pointer;accent-color:var(--accent);">
                        <span style="font-size:0.75rem;">${p.label}</span>
                    </label>
                `).join('')}
            </div>
        </div>
    `;

    const inputWrap  = document.getElementById(`${id}-input-wrap`);
    const input      = document.getElementById(`${id}-q`);
    const dropdown   = document.getElementById(`${id}-dropdown`);
    const badge      = document.getElementById(`${id}-badge`);
    const badgeTitle = document.getElementById(`${id}-badge-title`);
    const badgeCode  = document.getElementById(`${id}-badge-code`);
    const clearBtn   = document.getElementById(`${id}-clear`);
    const hint       = document.getElementById(`${id}-hint`);
    const pctRow     = document.getElementById(`${id}-pct-row`);

    function updateDropdown(query) {
        if (query.length < 2) { dropdown.style.display = 'none'; dropdown.innerHTML = ''; return; }
        const q = query.toLowerCase();
        const filtered = allJobs.filter(j => j.occTitle.toLowerCase().includes(q)).slice(0, 15);
        if (!filtered.length) { dropdown.style.display = 'none'; dropdown.innerHTML = ''; return; }

        dropdown.innerHTML = filtered.map((j, i) =>
            `<button data-idx="${i}" style="display:flex;justify-content:space-between;align-items:center;gap:0.5rem;width:100%;text-align:left;padding:0.5rem 0.75rem;background:transparent;border:none;cursor:pointer;color:#e8deff;font-size:0.875rem;">
                <span>${j.occTitle}</span>
                <span style="font-size:0.75rem;opacity:0.4;white-space:nowrap;">${j.occCode}</span>
            </button>`
        ).join('');
        dropdown.style.display = 'block';

        dropdown.querySelectorAll('button').forEach(btn => {
            btn.addEventListener('mouseenter', () => btn.style.backgroundColor = 'rgba(124,58,237,0.25)');
            btn.addEventListener('mouseleave', () => btn.style.backgroundColor = 'transparent');
            btn.addEventListener('mousedown', e => {
                e.preventDefault();
                selectJob(filtered[parseInt(btn.dataset.idx)]);
            });
        });
    }

    function selectJob(job) {
        badgeTitle.textContent = job.occTitle;
        badgeCode.textContent  = job.occCode;
        badge.style.display    = 'flex';
        inputWrap.style.display = 'none';
        hint.style.display     = 'none';
        pctRow.style.display   = 'flex';
        input.value = '';
        dropdown.style.display = 'none';
        onChange({ job, percentile: getCurrentPercentile() });
    }

    function clearJob() {
        badge.style.display    = 'none';
        inputWrap.style.display = 'block';
        hint.style.display     = '';
        pctRow.style.display   = 'none';
        const medRadio = container.querySelector(`input[name="${id}-pct"][value="median"]`);
        if (medRadio) medRadio.checked = true;
        onChange({ job: null, percentile: 'median' });
    }

    function getCurrentPercentile() {
        const checked = container.querySelector(`input[name="${id}-pct"]:checked`);
        return checked ? checked.value : 'median';
    }

    input.addEventListener('input', () => updateDropdown(input.value));
    input.addEventListener('focus', () => { if (input.value.length >= 2) updateDropdown(input.value); });
    clearBtn.addEventListener('click', clearJob);
    pctRow.querySelectorAll(`input[name="${id}-pct"]`).forEach(radio => {
        radio.addEventListener('change', () => onChange({ job: { occCode: badgeCode.textContent, occTitle: badgeTitle.textContent }, percentile: radio.value }));
    });
    document.addEventListener('mousedown', e => {
        if (!container.contains(e.target)) dropdown.style.display = 'none';
    });
}
