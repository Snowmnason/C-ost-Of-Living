// State view: filter, sort, and render all 51 states

// Job selection state (shared with job-search.js)
let selectedJob = null;
let selectedPercentile = 'median';
let jobWages = null;

// States filtered out by user
let excluded = new Set();
let filterOpen = false;

// Table sort state
const SORT_LABELS = {
    state: 'State',
    gross: 'Gross Monthly Income',
    net: 'Net Income',
    housing: 'Housing Cost',
    electric: 'Electric Cost',
    internet: 'Internet Cost',
    phone: 'Phone Cost',
    car: 'Car Insurance Cost',
    food: 'Food Cost',
    total: 'Total Monthly Expenses',
    remaining: 'Monthly Remaining'
};
let sortState = { sortCol: null, sortDir: 'asc' };

// Set up State view
function initializeStateView(allStates, allJobs, profile, foodMap, housingMap) {
    // Make data available to other functions
    window.ALL_STATES = allStates;
    window.ALL_JOBS = allJobs;
    window.PROFILE = profile;
    window.FOOD_MAP = foodMap;
    window.HOUSING_MAP = housingMap;
    
    // Set up filter checkboxes
    buildStateCheckboxes();
    updateFilterCount();
    
    // Expose functions to HTML event handlers
    window.toggleFilter = toggleFilter;
    window.clearFilters = clearFilters;
    window.toggleState = toggleState;
    window.renderTable = renderStateTable;
    window.jobWagesEndpoint = '/State/JobWages';
    
    // Set up job search
    initializeJobSearch(allJobs, renderStateTable);
    
    // Render
    renderStateTable();
}

// Create filter checkboxes for each state
function buildStateCheckboxes() {
    const stateRows = window.ALL_STATES.filter(r => r.state !== 'United States');
    document.getElementById('state-checkboxes').innerHTML = stateRows.map(row => {
        // Escape single quotes for inline JavaScript
        const stateEsc = row.state.replace(/'/g, "\\'");
        return `<label class="flex items-center gap-2 cursor-pointer text-sm">
            <input type="checkbox" checked class="w-4 h-4 cursor-pointer"
                   onchange="toggleState('${stateEsc}', this.checked)">
            <span>${escHtml(row.state)}</span>
         </label>`;
    }).join('');
}

// Add/remove state from filter when checkbox changes
function toggleState(state, checked) {
    if (checked) {
        excluded.delete(state);
    } else {
        excluded.add(state);
    }
    
    // Update the select-all checkbox
    const selectAllCheckbox = document.getElementById('select-all-checkbox');
    const allChecked = excluded.size === 0;
    selectAllCheckbox.checked = allChecked;
    document.getElementById('select-all-label').textContent = allChecked ? 'Deselect All' : 'Select All';
    
    // Show/hide the clear button
    document.getElementById('clear-filter-btn').classList.toggle('hidden', excluded.size === 0);
    
    updateFilterCount();
    renderStateTable();
}

// Select or deselect all states
function toggleSelectAll(checked) {
    const stateRows = window.ALL_STATES.filter(r => r.state !== 'United States');
    
    if (checked) {
        excluded.clear();
        document.querySelectorAll('#state-checkboxes input[type=checkbox]').forEach(cb => cb.checked = true);
        document.getElementById('select-all-label').textContent = 'Deselect All';
    } else {
        stateRows.forEach(r => excluded.add(r.state));
        document.querySelectorAll('#state-checkboxes input[type=checkbox]').forEach(cb => cb.checked = false);
        document.getElementById('select-all-label').textContent = 'Select All';
    }
    
    document.getElementById('clear-filter-btn').classList.toggle('hidden', excluded.size === 0);
    updateFilterCount();
    renderStateTable();
}

// Reset filters to show all states
function clearFilters() {
    excluded.clear();
    document.querySelectorAll('#state-checkboxes input[type=checkbox]').forEach(cb => cb.checked = true);
    document.getElementById('select-all-checkbox').checked = true;
    document.getElementById('select-all-label').textContent = 'Deselect All';
    document.getElementById('clear-filter-btn').classList.add('hidden');
    updateFilterCount();
    renderStateTable();
}

// Update filter button with count of visible states
function updateFilterCount() {
    const total = window.ALL_STATES.filter(r => r.state !== 'United States').length;
    document.getElementById('filter-count').textContent = (total - excluded.size) + '/' + total;
}

// Show or hide the filter panel
function toggleFilter() {
    filterOpen = !filterOpen;
    document.getElementById('filter-panel').classList.toggle('hidden', !filterOpen);
}

// Sorting: click handler for column headers
function sortBy(column) {
    tableUtilsSortBy(column, SORT_LABELS, sortState, renderStateTable);
}

// Calculation functions (delegate to shared table-utils.js)
function getGrossIncome(row) {
    return tableUtilsGetGrossIncome(row, selectedJob, jobWages, selectedPercentile, 'stateFips');
}

function getHousingCost(row) {
    return tableUtilsGetHousingCost(row, window.PROFILE, window.HOUSING_MAP, 'stateFips');
}

function getFoodCost(row) {
    return tableUtilsGetFoodCost(row, window.PROFILE, window.FOOD_MAP, 'stateFips');
}

function getNetIncome(row) {
    return tableUtilsGetNetIncome(row, window.PROFILE, selectedJob, jobWages, selectedPercentile, window.HOUSING_MAP, window.FOOD_MAP, 'stateFips');
}

function getTotalExpenses(row) {
    return tableUtilsGetTotalExpenses(row, window.PROFILE, selectedJob, jobWages, selectedPercentile, window.HOUSING_MAP, window.FOOD_MAP, 'stateFips');
}

function getMonthlyRemaining(row) {
    return tableUtilsGetMonthlyRemaining(row, window.PROFILE, selectedJob, jobWages, selectedPercentile, window.HOUSING_MAP, window.FOOD_MAP, 'stateFips');
}

// Render the filtered and sorted table
function renderStateTable() {
    // Filter: remove "United States" and excluded states
    let rows = window.ALL_STATES.filter(r =>
        r.state !== 'United States' && !excluded.has(r.state)
    );
    
    // Sort using shared sorting logic
    const rowGetters = {
        'state':     r => r.state,
        'gross':     r => getGrossIncome(r),
        'net':       r => getNetIncome(r) ?? -1e9,
        'housing':   r => getHousingCost(r) ?? 0,
        'electric':  r => r.electricCost ?? 0,
        'internet':  r => r.internetCost ?? 0,
        'phone':     r => r.phoneCost ?? 0,
        'car':       r => r.carInsuranceCost ?? 0,
        'food':      r => getFoodCost(r),
        'total':     r => getTotalExpenses(r),
        'remaining': r => getMonthlyRemaining(r) ?? -1e9
    };
    rows = tableUtilsApplySort(rows, sortState.sortCol, sortState.sortDir, rowGetters);
    
    // Generate table HTML
    const householdType = window.PROFILE.householdType || '1 Adult, 0 Kids';
    const filingStatus = window.PROFILE.filingStatus;
    
    document.getElementById('state-tbody').innerHTML = rows.map((row, idx) => {
        const gross = getGrossIncome(row);
        const net = getNetIncome(row);
        const housing = getHousingCost(row);
        const food = getFoodCost(row);
        const total = getTotalExpenses(row);
        const remaining = getMonthlyRemaining(row);
        
        // Alternate row backgrounds
        const rowBackground = idx % 2 === 0 ? 'background-color:#f5f3f800' : 'background-color:#72648e64';
        
        // Political affiliation color coding
        const politicalColor = getPoliticalStyle(row.political);
        
        // Remaining income color (green if positive, red if negative)
        const remainingColor = remaining !== null ? (remaining >= 0 ? '#22c55e' : '#ef4444') : '';
        
        // Tooltip content for utility costs with variations
        const internetTooltip = row.internetMin && row.internetMax
            ? `Lowest: ${fmtCurrency(row.internetMin)} | Highest: ${fmtCurrency(row.internetMax)}`
            : '';
        const phoneTooltip = row.phoneProvider && row.phoneAltProvider
            ? `${row.phoneProvider} (selected) | Alt: ${row.phoneAltProvider} (${fmtCurrency(row.phoneAltCost ?? 0)}/mo)`
            : '';
        const carTooltip = row.carInsuranceBaseCost
            ? `State average (age 25): ${fmtCurrency(row.carInsuranceBaseCost)}`
            : '';
        
        return `<tr style="${rowBackground};border-bottom:1px solid var(--border)">
            <td class="py-3 text-center text-xs select-none" style="width:36px;min-width:36px;color:var(--muted-foreground)">${idx + 1}</td>
            <td class="px-4 py-3 font-semibold text-center" style="${politicalColor}">${escHtml(row.state)}</td>
            <td class="px-4 py-3 text-center">${fmtCurrency(gross)}</td>
            <td class="px-4 py-3 text-center" title="${filingStatus ? 'Filing Status: ' + escHtml(filingStatus) : 'Fill in profile to see net income'}">${net !== null ? fmtCurrency(net) : '-'}</td>
            <td class="px-4 py-3 text-center">${housing !== null ? fmtCurrency(housing) : '-'}</td>
            <td class="px-4 py-3 text-center">${row.electricCost ? fmtCurrency(row.electricCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="${escHtml(internetTooltip)}">${row.internetCost ? fmtCurrency(row.internetCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="${escHtml(phoneTooltip)}">${row.phoneCost ? fmtCurrency(row.phoneCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="${escHtml(carTooltip)}">${row.carInsuranceCost ? fmtCurrency(row.carInsuranceCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="Household: ${escHtml(householdType)}">${fmtCurrency(food)}</td>
            <td class="px-4 py-3 text-center font-semibold">${fmtCurrency(total)}</td>
            <td class="px-4 py-3 text-center font-semibold" style="color:${remainingColor}">${remaining !== null ? fmtCurrency(remaining) : '-'}</td>
        </tr>`;
    }).join('') || `<tr><td colspan="12" class="text-center py-16" style="color:var(--muted-foreground)">No data available</td></tr>`;
}

// Apply political party color coding
function getPoliticalStyle(political) {
    const partyName = (political || '').toLowerCase();
    if (partyName === 'democrat' || partyName === 'dem') return 'color:#2563eb';
    if (partyName === 'republican' || partyName === 'rep') return 'color:#dc2626';
    return '';
}
