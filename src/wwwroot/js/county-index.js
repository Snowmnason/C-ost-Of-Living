// County view: filter by state, search by county name, sort, and render ~3,000 counties

// Job selection state (shared with job-search.js)
let selectedJob = null;
let selectedPercentile = 'median';
let jobWages = null;

// Selected states for filtering
let selectedStates = new Set();
let countySearch = '';
let filterOpen = false;

// Table sort state
const SORT_LABELS = {
    state: 'State',
    county: 'County',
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

// Set up County view
function initializeCountyView(allCounties, allJobs, profile, foodMap, housingMap) {
    // Make data available to other functions
    window.ALL_COUNTIES = allCounties;
    window.ALL_JOBS = allJobs;
    window.PROFILE = profile;
    window.FOOD_MAP = foodMap;
    window.HOUSING_MAP = housingMap;
    
    // Build dropdown for quick state selection
    const stateFilter = document.getElementById('state-filter');
    const uniqueStates = [...new Set(allCounties.map(county => county.state))].sort();
    uniqueStates.forEach(state => {
        const option = document.createElement('option');
        option.value = state;
        option.textContent = state;
        stateFilter.appendChild(option);
    });
    
    // Sync checkboxes when dropdown changes
    stateFilter.addEventListener('change', function() {
        if (this.value) {
            selectedStates = new Set([this.value]);
            // Keep checkboxes in sync with dropdown
            document.querySelectorAll('#state-checkboxes input').forEach(checkbox => {
                const stateName = checkbox.parentElement.querySelector('span').textContent;
                checkbox.checked = stateName === this.value;
            });
        } else {
            selectedStates.clear();
            document.querySelectorAll('#state-checkboxes input').forEach(cb => cb.checked = false);
        }
        updateClearButton();
        renderCountyTable();
    });
    
    // Build county autocomplete datalist
    const datalist = document.getElementById('county-autocomplete-list');
    [...new Set(allCounties.map(county => county.countyName))].sort().forEach(countyName => {
        const option = document.createElement('option');
        option.value = countyName;
        datalist.appendChild(option);
    });
    
    // Build state checkboxes for filter panel
    document.getElementById('state-checkboxes').innerHTML = uniqueStates.map(state => {
        // Escape single quotes for inline JavaScript
        const stateEsc = state.replace(/'/g, "\\'");
        return `<label class="flex items-center gap-2 cursor-pointer text-sm">
            <input type="checkbox" class="w-4 h-4 cursor-pointer" style="accent-color:var(--accent)"
                   onchange="toggleStateFilter('${stateEsc}', this.checked)">
            <span>${escHtml(state)}</span>
         </label>`;
    }).join('');
    
    // County search input
    const countySearchEl = document.getElementById('county-search');
    countySearchEl.addEventListener('input', function() {
        countySearch = this.value;
        document.getElementById('county-clear-btn').classList.toggle('hidden', !countySearch);
        renderCountyTable();
    });
    
    document.getElementById('county-clear-btn').addEventListener('click', function() {
        countySearch = '';
        countySearchEl.value = '';
        this.classList.add('hidden');
        renderCountyTable();
    });
    
    // Set up global functions for event handlers
    window.toggleFilter = toggleFilter;
    window.toggleStateFilter = toggleStateFilter;
    window.updateClearBtn = updateClearButton;
    
    // Export render for job-search.js callback
    window.renderTable = renderCountyTable;
    window.jobWagesEndpoint = '/County/JobWages';
    
    // Initialize job search (shared component)
    initializeJobSearch(allJobs, renderCountyTable);
    
    // Initial render
    renderCountyTable();
}

// Toggle state filter checkbox
function toggleStateFilter(state, checked) {
    if (checked) {
        selectedStates.add(state);
    } else {
        selectedStates.delete(state);
    }
    
    // Sync dropdown: if exactly one state selected, update dropdown value
    const stateFilter = document.getElementById('state-filter');
    stateFilter.value = selectedStates.size === 1 ? [...selectedStates][0] : '';
    
    updateClearButton();
    renderCountyTable();
}

// Toggle filter panel visibility
function toggleFilter() {
    filterOpen = !filterOpen;
    document.getElementById('filter-panel').classList.toggle('hidden', !filterOpen);
}

// Update clear filters button visibility
function updateClearButton() {
    const hasFilters = selectedStates.size > 0 || countySearch.trim().length > 0;
    document.getElementById('clear-filter-btn').classList.toggle('hidden', !hasFilters);
}

// Clear all active filters
function clearFilters() {
    selectedStates.clear();
    countySearch = '';
    document.getElementById('county-search').value = '';
    document.getElementById('county-clear-btn').classList.add('hidden');
    document.getElementById('state-filter').value = '';
    document.querySelectorAll('#state-checkboxes input').forEach(cb => cb.checked = false);
    updateClearButton();
    renderCountyTable();
}

// Sorting: click handler for column headers
function sortBy(column) {
    tableUtilsSortBy(column, SORT_LABELS, sortState, renderCountyTable);
}

// Calculation wrappers (call shared table-utils.js functions)
function getGrossIncome(row) {
    return tableUtilsGetGrossIncome(row, selectedJob, jobWages, selectedPercentile, 'msaCode');
}

function getHousingCost(row) {
    return tableUtilsGetHousingCost(row, window.PROFILE, window.HOUSING_MAP, 'msaCode');
}

function getFoodCost(row) {
    return tableUtilsGetFoodCost(row, window.PROFILE, window.FOOD_MAP, 'msaCode');
}

function getNetIncome(row) {
    return tableUtilsGetNetIncome(row, window.PROFILE, selectedJob, jobWages, selectedPercentile, window.HOUSING_MAP, window.FOOD_MAP, 'msaCode');
}

function getTotalExpenses(row) {
    return tableUtilsGetTotalExpenses(row, window.PROFILE, selectedJob, jobWages, selectedPercentile, window.HOUSING_MAP, window.FOOD_MAP, 'msaCode');
}

function getMonthlyRemaining(row) {
    return tableUtilsGetMonthlyRemaining(row, window.PROFILE, selectedJob, jobWages, selectedPercentile, window.HOUSING_MAP, window.FOOD_MAP, 'msaCode');
}

// Render the entire county table
function renderCountyTable() {
    // Start with all counties
    let rows = window.ALL_COUNTIES.slice();
    
    // Filter by selected states (if any)
    if (selectedStates.size > 0) {
        rows = rows.filter(county => selectedStates.has(county.state));
    }
    
    // Filter by county search text (if any)
    if (countySearch.trim()) {
        const searchLower = countySearch.toLowerCase().trim();
        rows = rows.filter(county => county.countyName.toLowerCase().includes(searchLower));
    }
    
    // Sort using shared sorting logic
    const rowGetters = {
        'state':     r => r.state,
        'county':    r => r.countyName,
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
    
    document.getElementById('county-tbody').innerHTML = rows.map((row, idx) => {
        const gross = getGrossIncome(row);
        const net = getNetIncome(row);
        const housing = getHousingCost(row);
        const food = getFoodCost(row);
        const total = getTotalExpenses(row);
        const remaining = getMonthlyRemaining(row);
        
        // Alternate row backgrounds
        const rowBackground = idx % 2 === 0 ? 'background-color:#f5f3f800' : 'background-color:#72648e64';
        
        // Remaining income color (green if positive, red if negative)
        const remainingColor = remaining !== null ? (remaining >= 0 ? '#22c55e' : '#ef4444') : '';
        
        // Tooltip content for utility costs with variations
        const phoneTooltip = row.phoneProvider && row.phoneAltProvider
            ? `${row.phoneProvider} (selected) | Alt: ${row.phoneAltProvider} (${fmtCurrency(row.phoneAltCost ?? 0)}/mo)`
            : '';
        const carTooltip = row.carInsuranceBaseCost
            ? `State average (age 25): ${fmtCurrency(row.carInsuranceBaseCost)}`
            : '';
        
        return `<tr style="${rowBackground};border-bottom:1px solid var(--border)">
            <td class="py-3 text-center text-xs select-none" style="width:36px;min-width:36px;color:var(--muted-foreground)">${idx + 1}</td>
            <td class="px-4 py-3 font-medium text-center">${escHtml(row.state)}</td>
            <td class="px-4 py-3 text-center">${escHtml(row.countyName)}</td>
            <td class="px-4 py-3 text-center">${fmtCurrency(gross)}</td>
            <td class="px-4 py-3 text-center" title="${filingStatus ? 'Filing Status: ' + escHtml(filingStatus) : 'Fill in profile'}">${net !== null ? fmtCurrency(net) : '-'}</td>
            <td class="px-4 py-3 text-center" title="HUD FMR for ${escHtml(householdType)}">${housing !== null ? fmtCurrency(housing) : '-'}</td>
            <td class="px-4 py-3 text-center">${row.electricCost ? fmtCurrency(row.electricCost) : '-'}</td>
            <td class="px-4 py-3 text-center">${row.internetCost ? fmtCurrency(row.internetCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="${escHtml(phoneTooltip)}">${row.phoneCost ? fmtCurrency(row.phoneCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="${escHtml(carTooltip)}">${row.carInsuranceCost ? fmtCurrency(row.carInsuranceCost) : '-'}</td>
            <td class="px-4 py-3 text-center" title="Household: ${escHtml(householdType)}">${fmtCurrency(food)}</td>
            <td class="px-4 py-3 text-center font-semibold">${fmtCurrency(total)}</td>
            <td class="px-4 py-3 text-center font-semibold" style="color:${remainingColor}">${remaining !== null ? fmtCurrency(remaining) : '-'}</td>
        </tr>`;
    }).join('') || `<tr><td colspan="13" class="text-center py-16" style="color:var(--muted-foreground)">No data available</td></tr>`;
}
