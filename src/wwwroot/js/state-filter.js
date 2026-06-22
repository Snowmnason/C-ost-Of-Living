// State filter dropdown helper - used by County view
// Builds state dropdown and checkbox filters

function initializeStateFilter(allCounties, onRender) {
    const stateFilter = document.getElementById('state-filter');
    
    // Extract unique states and populate dropdown
    const uniqueStates = [...new Set(allCounties.map(county => county.state))].sort();
    uniqueStates.forEach(state => {
        const option = document.createElement('option');
        option.value = state;
        option.textContent = state;
        stateFilter.appendChild(option);
    });
    
    // When state dropdown changes, filter table and rebuild county checkboxes if needed
    stateFilter.addEventListener('change', function() {
        if (window.filterByState) {
            window.filterByState(this.value);
        }
    });
    
    // Build initial state checkboxes for filter panel
    buildStateCheckboxes(uniqueStates, onRender);
}

function buildStateCheckboxes(states, onRender) {
    const container = document.getElementById('state-checkboxes');
    if (!container) return;
    
    container.innerHTML = states.map(state =>
        `<label class="flex items-center gap-2 cursor-pointer text-sm">
            <input type="checkbox" checked class="w-4 h-4 cursor-pointer"
                   onchange="toggleStateCheckbox('${escHtml(state)}', this.checked)">
            <span>${escHtml(state)}</span>
         </label>`
    ).join('');
}

function toggleStateCheckbox(state, checked) {
    if (window.toggleCountyState) {
        window.toggleCountyState(state, checked);
    }
}
