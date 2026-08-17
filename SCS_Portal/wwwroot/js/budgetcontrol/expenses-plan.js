// ExpensesPlan — page script (moved out of Views/BudgetControl/ExpensesPlan.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

const IS_ACCOUNTING = BcPage.isAccounting;

const ExpensesPlanPage = {
    isEditMode: false,
    isPlanFrozen: false,
    isDirty: false,
    rows: [],

    init() {
        const currentYear = new Date().getFullYear();
        document.getElementById('budgetYear').value = currentYear;

        document.getElementById('budgetYear').addEventListener('change',() => {ExpensesPlanPage.setEditMode(false); ExpensesPlanPage.load(); });
        document.getElementById('btnEditPlan').addEventListener('click', () => {ExpensesPlanPage.isDirty = false; ExpensesPlanPage.setEditMode(true); });
        document.getElementById('btnCancelPlan').addEventListener('click', () => {ExpensesPlanPage.isDirty = false; ExpensesPlanPage.setEditMode(false); ExpensesPlanPage.renderRows(); ExpensesPlanPage.renderTotals(); });
        document.getElementById('btnSavePlan').addEventListener('click', () => {ExpensesPlanPage.create(); });
        document.getElementById('btnTogglePlanFreeze')?.addEventListener('click', () => {ExpensesPlanPage.togglePlanFreeze(); });
        document.getElementById('btnImportPlan').addEventListener('click', () => { ExpensesPlanPage.excelImport.openPicker(); });
        document.getElementById('planImportFile').addEventListener('change', event => { ExpensesPlanPage.excelImport.onFilePicked(event.target); });

        ExpensesPlanPage.load();
    },

    async load() {
        const year = document.getElementById('budgetYear').value || new Date().getFullYear();
        const tbody = document.getElementById('planTableBody');

        tbody.innerHTML = `
            <tr>
                <td colspan="15" class="text-center text-muted py-4">
                    กำลังโหลดข้อมูล...
                </td>
            </tr>
        `;
        try {
            const response = await fetch(`/api/budget/expenses-plan?year=${encodeURIComponent(year)}`);
            if (!response.ok) {
                tbody.innerHTML = `
                    <tr>
                        <td colspan="15" class="text-center text-danger py-4">
                            โหลดข้อมูลไม่สำเร็จ
                        </td>
                    </tr>
                `;
                return;
            }

            const data = await response.json();
            document.getElementById('deptCodeText').textContent = data.deptName || data.deptCode || '-';
            this.rows = data.rows || [];
            this.isPlanFrozen = data.isPlanFrozen === true;
            this.isEditMode = false;
            this.isDirty = false;
            this.renderRows();
            this.renderTotals(data);
            this.setEditMode(false);
        } catch {
            tbody.innerHTML = `
                <tr>
                    <td colspan="15" class="text-center text-danger py-4">
                        Connection error
                    </td>
                </tr>
            `;
        }
    },

    async create() {
        this.clearPlanMessage();

        if (!this.isDirty) {
            Swal.fire({ icon: 'info', title: 'No changes', text: 'ยังไม่มีการเปลี่ยนแปลง' });
            return;
        }

        if (this.isPlanFrozen) {
            this.showPlanMessage('The Annual Plan is frozen for this Budget Year. Please use Revision.');
            this.setEditMode(false);
            return;
        }

        const year = parseInt(document.getElementById('budgetYear').value || new Date().getFullYear());
        const items = [];

        let validationMessage = '';
        let focusTarget = null;

        document.querySelectorAll('#planTableBody tr[data-map-gl-dept-id]').forEach(row => {
            const item = {
                mapGlDeptId: parseInt(row.dataset.mapGlDeptId)
            };

            row.querySelectorAll('.plan-input').forEach(input => {
                const month = input.dataset.month;
                const rawValue = input.value.trim();
                if (input.validity.badInput && !validationMessage) {
                    validationMessage = `ยอด Plan เดือน ${month} ต้องเป็นตัวเลข 0 ขึ้นไปเท่านั้น`;
                    focusTarget = input;
                }

                if (!input.validity.badInput && !this.isValidNonNegativeAmount(rawValue) && !validationMessage) {
                    validationMessage = `ยอด Plan เดือน ${month} ต้องเป็นตัวเลข 0 ขึ้นไปเท่านั้น`;
                    focusTarget = input;
                }

                const value = this.toNumber(input.value);
                if (value < 0 && !validationMessage) {
                    validationMessage = `ยอด Plan เดือน ${month} ห้ามติดลบ`;
                    focusTarget = input;
                }

                item[`month${month}`] = value;

                const remarkInput = row.querySelector(`.plan-remark[data-month="${month}"]`);
                item[`month${month}Remark`] = remarkInput ? remarkInput.value.trim() || null : null;
            });

            items.push(item);
        });
        if (validationMessage) {
            if (focusTarget) {
                focusTarget.setCustomValidity(validationMessage);
                focusTarget.reportValidity();
                focusTarget.addEventListener('input', function clearValidation() {
                    this.setCustomValidity('');
                    this.removeEventListener('input', clearValidation);
                }, { once: true });
                focusTarget.focus();
            }
            return;
        }
        if (!items.length) {
            this.showPlanMessage('ไม่มีข้อมูลสำหรับบันทึก');
            return;
        }

        const btn = document.getElementById('btnSavePlan');
        const originalHtml = btn.innerHTML;

        btn.disabled = true;
        btn.innerHTML = 'กำลังบันทึก...';
        try {
            const response = await fetch('/BudgetControl/CreateExpensesPlan', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value
                },
                body: JSON.stringify({
                    year: year,
                    items: items
                })
            });
            const result = await response.json();

            if (result.success) {
                Swal.fire({ icon: 'success', title: 'Saved!', text: 'บันทึกแผนสำเร็จ', timer: 1500, showConfirmButton: false });
                this.isDirty = false;
                await this.load();
            } else {
                this.handlePlanSaveError(result.message || 'บันทึกไม่สำเร็จ');
            }
        } catch {
            this.showPlanMessage('Connection error');
        } finally {
            btn.disabled = false;
            btn.innerHTML = originalHtml;
        }
    },

    history: {
        modal: null,

        button(row, month) {
            if (!row.mapGlDeptId) return '';
            return `<button type="button" class="btn btn-sm btn-link p-0 mt-1"
                            title="View Expense Plan history" aria-label="View Expense Plan history"
                            onclick="ExpensesPlanPage.history.open(${Number(row.mapGlDeptId)}, ${Number(month)}); return false;">
                        <i class="bi bi-clock-history"></i>
                    </button>`;
        },

        async open(mapGlDeptId, month) {
            const year = parseInt(document.getElementById('budgetYear').value || new Date().getFullYear(), 10);
            const modalElement = document.getElementById('expensesPlanHistoryModal');
            const body = document.getElementById('expensesPlanHistoryBody');
            const target = document.getElementById('expensesPlanHistoryTarget');
            target.textContent = '';
            body.innerHTML = `<div class="text-center text-muted py-4"><span class="spinner-border spinner-border-sm me-2"></span>Loading history...</div>`;
            this.modal ??= bootstrap.Modal.getOrCreateInstance(modalElement);
            this.modal.show();

            const query = new URLSearchParams({
                targetType: 'expense',
                year,
                month,
                mapGlDeptId
            });

            try {
                const response = await fetch(`/api/budget/history?${query}`);
                if (!response.ok) throw new Error('History request failed.');
                const result = await response.json();
                if (!result.success) throw new Error(result.message || 'History is unavailable.');
                target.textContent = result.targetLabel || '';
                body.innerHTML = this.table(result.entries || []);
            } catch (error) {
                body.innerHTML = `<div class="alert alert-danger mb-0">${ExpensesPlanPage.escapeHtml(error.message || 'Unable to load history.')}</div>`;
            }
        },

        table(entries) {
            if (!entries.length) return '<div class="text-center text-muted py-4">No saved versions yet.</div>';

            const rows = entries.map(entry => {
                const amount = entry.planAmount == null
                    ? '–'
                    : Number(entry.planAmount).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 4 });
                const changedDate = entry.changedDate
                    ? new Date(entry.changedDate).toLocaleString('en-GB')
                    : '–';
                return `<tr>
                    <td class="text-center">${Number(entry.versionNo) || 0}</td>
                    <td>${ExpensesPlanPage.escapeHtml(entry.versionType || '–')}</td>
                    <td class="text-end">${amount}</td>
                    <td style="white-space:pre-wrap">${ExpensesPlanPage.escapeHtml(entry.remark || '–')}</td>
                    <td>${ExpensesPlanPage.escapeHtml(entry.changedBy || '–')}</td>
                    <td>${ExpensesPlanPage.escapeHtml(changedDate)}</td>
                    <td class="text-center">${entry.isCurrent ? '<span class="badge bg-success">Current</span>' : '<span class="text-muted">Previous</span>'}</td>
                </tr>`;
            }).join('');

            return `<div class="table-responsive">
                <table class="table table-sm table-hover align-middle mb-0">
                    <thead><tr><th>Version</th><th>Type</th><th class="text-end">Plan</th><th>Comment</th><th>Changed by</th><th>Changed date</th><th>Status</th></tr></thead>
                    <tbody>${rows}</tbody>
                </table>
            </div>`;
        }
    },

    renderRows() {
        const tbody = document.getElementById('planTableBody');
        if (!this.rows.length) {
            tbody.innerHTML = `
                <tr>
                    <td colspan="15" class="text-center text-muted py-4">
                        ไม่พบข้อมูล GL ของแผนกนี้
                    </td>
                </tr>
            `;
            return;
        }

        tbody.innerHTML = this.rows.map(row => {
            return `
                    <tr
                        data-map-gl-dept-id="${row.mapGlDeptId}"
                        data-account-code="${this.escapeHtml(row.accountCode || '')}"
                        data-dept-code="${this.escapeHtml(row.deptCode || row.deptCmb2Code || '')}">
                    <td class="sticky-account">
                        ${this.escapeHtml(row.accountCode || '')}
                    </td>
                    <td class="sticky-desc">
                        <div class="plan-desc-en">${this.escapeHtml(row.accountDescription || row.accountCode || '')}</div>
                        ${row.accountDescriptionTh ? `<div class="plan-desc-th">${this.escapeHtml(row.accountDescriptionTh)}</div>` : ''}
                    </td>
                    ${this.renderMonthInput(row, 1)}
                    ${this.renderMonthInput(row, 2)}
                    ${this.renderMonthInput(row, 3)}
                    ${this.renderMonthInput(row, 4)}
                    ${this.renderMonthInput(row, 5)}
                    ${this.renderMonthInput(row, 6)}
                    ${this.renderMonthInput(row, 7)}
                    ${this.renderMonthInput(row, 8)}
                    ${this.renderMonthInput(row, 9)}
                    ${this.renderMonthInput(row, 10)}
                    ${this.renderMonthInput(row, 11)}
                    ${this.renderMonthInput(row, 12)}
                    <td class="text-end row-total total-col">${this.formatNumber(this.getRowTotal(row))}</td>
                </tr>
            `;
        }).join('');

        document.querySelectorAll('.plan-input').forEach(input => {
            input.addEventListener('input', () => {
                this.isDirty = true;
                this.updateRowTotal(input.closest('tr'));
                this.updateFooterTotalsFromInputs();
            });
        });

        document.querySelectorAll('.plan-remark').forEach(textarea => {
            const autoResize = function() {
                if (this.scrollHeight > this.offsetHeight) {
                    this.style.height = this.scrollHeight + 'px';
                }
            };

            textarea.addEventListener('input', () => { this.isDirty = true; });
            textarea.addEventListener('input', autoResize);

            setTimeout(() => autoResize.call(textarea), 0);
        });
    },

    renderMonthInput(row, month) {
        const key = `month${month}`;
        const remarkKey = `month${month}Remark`;

        const value = this.toNumber(row[key]);
        const remarkValue = row[remarkKey] || '';
        return `
            <td class="text-end month-col plan-month-cell">
                <input
                    type="text"
                    inputmode="decimal"
                    class="form-control form-control-sm plan-input"
                    data-month="${month}"
                    value="${value}"
                    min="0"
                    step="0.01"
                    readonly
                />
                <div class="plan-remark-wrap">
                    <textarea class="form-control form-control-sm plan-remark" data-month="${month}" rows="1" placeholder="" readonly>${this.escapeHtml(remarkValue)}</textarea>
                    <button type="button" class="plan-remark-ai-btn" title="AI Summary" onclick="ExpensesPlanPage.summarizePlanRemark(this)" style="display:none"><i class="bi bi-stars"></i></button>
                </div>
                ${this.history.button(row, month)}
                
                <div class="plan-ai-summary-box mt-2" style="display:none"></div>
            </td>
        `;
    },

    renderTotals(data) {
        const source = data || this.calculateTotalsFromRows();

        for (let month = 1; month <= 12; month++) {
            document.getElementById(`totalMonth${month}`).textContent = this.formatNumber(source[`totalMonth${month}`] || 0);
        }

        document.getElementById('grandTotal').textContent = this.formatNumber(source.grandTotal || 0);
    },

    setEditMode(isEdit) {
        this.isEditMode = Boolean(isEdit && !this.isPlanFrozen);
        document.getElementById('btnEditPlan').classList.toggle(
            'd-none',
            this.isEditMode || this.isPlanFrozen);
        document.getElementById('btnSavePlan').classList.toggle('d-none', !this.isEditMode);
        document.getElementById('btnCancelPlan').classList.toggle('d-none', !this.isEditMode);

        document.querySelectorAll('.plan-input').forEach(input => {
            if (this.isEditMode) {
                input.removeAttribute('readonly');
            } else {
                input.setAttribute('readonly', 'readonly');
            }
        });
        document.querySelectorAll('.plan-remark').forEach(textarea => {
            if (this.isEditMode) {
                textarea.removeAttribute('readonly');
            } else {
                textarea.setAttribute('readonly', 'readonly');
            }
        });

        document.querySelectorAll('.plan-remark-ai-btn').forEach(btn => {
                btn.style.display = this.isEditMode ? '' : 'none';
        });

        this.updatePlanFreezeUi();
    },

    updatePlanFreezeUi() {
        const status = document.getElementById('planFreezeStatus');

        if (status) {
            status.textContent = this.isPlanFrozen ? 'Annual Plan Frozen' : 'Annual Plan Open';
            status.classList.toggle('text-bg-danger', this.isPlanFrozen);
            status.classList.toggle('text-bg-success', !this.isPlanFrozen);
        }

        const button = document.getElementById('btnTogglePlanFreeze');

        if (button) {
            button.innerHTML = this.isPlanFrozen
                ? '<i class="bi bi-unlock-fill"></i>Unfreeze Annual Plan'
                : '<i class="bi bi-lock-fill"></i>Freeze Annual Plan';
            button.classList.toggle('btn-unfreeze', this.isPlanFrozen);
            button.classList.toggle('btn-freeze', !this.isPlanFrozen);
        }

        const importButton = document.getElementById('btnImportPlan');
        if (importButton) {
            importButton.disabled = this.isPlanFrozen || this.isEditMode;
            importButton.title = this.isPlanFrozen
                ? 'The Annual Plan is frozen.'
                : this.isEditMode ? 'Save or cancel manual changes before importing.' : '';
        }
    },

    async togglePlanFreeze() {
        if (!IS_ACCOUNTING) return;

        const year = parseInt(document.getElementById('budgetYear').value || new Date().getFullYear());
        const nextFrozenState = !this.isPlanFrozen;
        const action = nextFrozenState ? 'freeze' : 'unfreeze';
        const confirmResult = await Swal.fire({
            icon: 'warning',
            title: `${nextFrozenState ? 'Freeze' : 'Unfreeze'} Annual Plan?`,
            html: `Are you sure you want to ${action} the Annual Plan for <b>${year}</b>?<br><br>` +
                'This applies to every department and all 12 months in this Budget Year.',
            showCancelButton: true,
            confirmButtonColor: '#dc3545',
            confirmButtonText: `Yes, ${action}`,
            cancelButtonText: 'Cancel'
        });

        if (!confirmResult.isConfirmed) return;

        const button = document.getElementById('btnTogglePlanFreeze');
        if (button) button.disabled = true;

        try {
            const response = await fetch('/BudgetControl/SetExpensePlanFreeze', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value
                },
                body: JSON.stringify({
                    year: year,
                    isPlanFrozen: nextFrozenState
                })
            });

            if (!response.ok) {
                throw new Error(response.status === 403
                    ? 'Only Accounting can freeze or unfreeze the Annual Plan.'
                    : 'Unable to update Annual Plan status.');
            }

            const result = await response.json();

            if (!result.success) {
                throw new Error(result.message || 'Unable to update Annual Plan status.');
            }

            await this.load();
            Swal.fire({ icon: 'success', title: 'Saved!', text: result.message, timer: 1500, showConfirmButton: false });
        } catch (error) {
            Swal.fire({ icon: 'error', title: 'Error', text: error.message || 'Connection error' });
        } finally {
            if (button) button.disabled = false;
        }
    },

    async summarizePlanRemark(button) {
        if (button.disabled) return;

        const cell = button.closest('.plan-month-cell');
        const textarea = cell?.querySelector('.plan-remark');
        const box = cell?.querySelector('.plan-ai-summary-box');

        if (!textarea || !box || textarea.hasAttribute('readonly')) {
            return;
        }

        const originalText = textarea.value.trim();
        if (!originalText) {
            Swal.fire({ icon: 'warning', title: 'Comment required', text: 'Please enter a comment first.' });
            return;
        }

        button.disabled = true;

        box.style.display = '';
        box.innerHTML = `
            <div class="border rounded p-2 bg-light">
                <div class="fw-semibold mb-1">AI Summary Preview</div>
                <div class="text-muted small">Generating summary...</div>
            </div>`;
        try {
             const resp = await fetch('/api/budget/ai/summarize-comment', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value
                },
                body: JSON.stringify({
                    comment: originalText,
                    commentType: 'PlanComment'
                })
            });
            const json = await resp.json();

            if (!json.success || !json.summary) {
                box.style.display = 'none';
                Swal.fire({ icon: 'error', title: 'Error', text: json.message || 'Unable to summarize comment. Please try again.' });
                return;
            }

            this.renderPlanSummaryChoice({
                box,
                textarea,
                originalText,
                summaryText: json.summary
            });
        } catch (err) {
            console.error('AI summary error:', err);
            box.style.display = 'none';
            Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to summarize comment. Please try again.' });
        } finally {
            button.disabled = false;
        }
    },
    renderPlanSummaryChoice({ box, textarea, originalText, summaryText }) {
        box.style.display = '';
        box.innerHTML = `
            <div class="border rounded p-2 bg-light">
                <div class="fw-semibold mb-2">AI Summary Preview</div>

                <div class="mb-2">
                    <div class="small text-muted">Original</div>
                    <div class="small border rounded bg-white p-2">${this.escapeHtml(originalText)}</div>
                </div>

                <div class="mb-2">
                    <div class="small text-muted">AI Summary</div>
                    <div class="small border rounded bg-white p-2">${this.escapeHtml(summaryText)}</div>
                </div>

                <div class="d-flex gap-2">
                    <button type="button" class="btn btn-sm btn-outline-secondary js-ai-use-original">Use Original</button>
                    <button type="button" class="btn btn-sm btn-primary js-ai-use-summary">Use AI Summary</button>
                    <button type="button" class="btn btn-sm btn-outline-danger js-ai-close">Close</button>
                </div>
            </div>`;

        box.querySelector('.js-ai-use-original')?.addEventListener('click', () => {
            textarea.value = originalText;
            box.style.display = 'none';
            box.innerHTML = '';
        });

        box.querySelector('.js-ai-use-summary')?.addEventListener('click', () => {
            textarea.value = summaryText;
            box.style.display = 'none';
            box.innerHTML = '';
        });

        box.querySelector('.js-ai-close')?.addEventListener('click', () => {
            box.style.display = 'none';
            box.innerHTML = '';
        });
    },

    updateRowTotal(rowElement) {
        let total = 0;
        rowElement.querySelectorAll('.plan-input').forEach(input => {
            total += this.toNumber(input.value);
        });
        rowElement.querySelector('.row-total').textContent = this.formatNumber(total);
    },

    updateFooterTotalsFromInputs() {
        const totals = this.calculateTotalsFromInputs();
        this.renderTotals(totals);
    },

    getRowTotal(row) {
        let total = 0;
        for (let month = 1; month <= 12; month++) {
            total += this.toNumber(row[`month${month}`]);
        }

        return total;
    },

    calculateTotalsFromRows() {
        const totals = this.createEmptyTotals();
        this.rows.forEach(row => {
            for (let month = 1; month <= 12; month++) {
                const value = this.toNumber(row[`month${month}`]);
                totals[`totalMonth${month}`] += value;
                totals.grandTotal += value;
            }
        });
        return totals;
    },

    calculateTotalsFromInputs() {
        const totals = this.createEmptyTotals();
        document.querySelectorAll('#planTableBody tr[data-map-gl-dept-id]').forEach(row => {
            row.querySelectorAll('.plan-input').forEach(input => {
                const month = input.dataset.month;
                const rawValue = input.value.trim();
                const value = this.toNumber(rawValue);

                totals[`totalMonth${month}`] += value;
                totals.grandTotal += value;
            });
        });
        return totals;
    },

    createEmptyTotals() {
        return {
            totalMonth1: 0,
            totalMonth2: 0,
            totalMonth3: 0,
            totalMonth4: 0,
            totalMonth5: 0,
            totalMonth6: 0,
            totalMonth7: 0,
            totalMonth8: 0,
            totalMonth9: 0,
            totalMonth10: 0,
            totalMonth11: 0,
            totalMonth12: 0,
            grandTotal: 0
        };
    },

    excelImport: {
        selectedMonths: Array.from({ length: 12 }, (_, index) => index + 1),
        monthLabels: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'],

        async openPicker() {
            if (ExpensesPlanPage.isPlanFrozen) {
                ExpensesPlanPage.showPlanMessage('The Annual Plan is frozen for this Budget Year. Please use Revision.');
                return;
            }
            if (ExpensesPlanPage.isEditMode) {
                Swal.fire({ icon: 'info', title: 'Finish editing first', text: 'Save or cancel the current manual changes before importing.' });
                return;
            }
            const monthOptions = this.monthLabels.map((label, index) => `
                <div class="form-check form-check-inline text-start me-3 mb-2">
                    <input class="form-check-input expense-import-month" type="checkbox" value="${index + 1}" id="expenseImportMonth${index + 1}" checked>
                    <label class="form-check-label" for="expenseImportMonth${index + 1}">${label}</label>
                </div>`).join('');
            const selection = await Swal.fire({
                icon: 'question',
                title: 'Select months to import',
                html: `
                    <p class="text-muted small mb-3">Only selected months can be updated or reset to 0. Other months will stay unchanged.</p>
                    <div class="text-start border-bottom pb-2 mb-2">
                        <div class="form-check">
                            <input class="form-check-input" type="checkbox" id="expenseImportAllMonths" checked>
                            <label class="form-check-label fw-semibold" for="expenseImportAllMonths">All months</label>
                        </div>
                    </div>
                    <div class="text-start">${monthOptions}</div>`,
                showCancelButton: true,
                confirmButtonText: 'Choose Excel file',
                didOpen: () => {
                    const container = Swal.getHtmlContainer();
                    const allMonths = container.querySelector('#expenseImportAllMonths');
                    const monthInputs = Array.from(container.querySelectorAll('.expense-import-month'));
                    allMonths.addEventListener('change', () => {
                        monthInputs.forEach(input => { input.checked = allMonths.checked; });
                    });
                    monthInputs.forEach(input => {
                        input.addEventListener('change', () => {
                            allMonths.checked = monthInputs.every(month => month.checked);
                        });
                    });
                },
                preConfirm: () => {
                    const months = Array.from(Swal.getHtmlContainer().querySelectorAll('.expense-import-month:checked'))
                        .map(input => Number(input.value));
                    if (months.length === 0) {
                        Swal.showValidationMessage('Select at least one month to import.');
                        return false;
                    }
                    return months;
                }
            });
            if (!selection.isConfirmed) return;

            this.selectedMonths = selection.value;
            document.getElementById('planImportFile').click();
        },

        onFilePicked(input) {
            const file = input.files?.[0];
            input.value = '';
            if (file) this.preview(file, this.selectedMonths);
        },

        async preview(file, months) {
            const year = document.getElementById('budgetYear').value || new Date().getFullYear();
            const formData = new FormData();
            formData.append('file', file);
            formData.append('year', year);
            months.forEach(month => formData.append('months', month));

            Swal.fire({
                title: 'Reading Excel file...',
                text: 'Checking the department sheet and proposed Plan changes.',
                allowOutsideClick: false,
                didOpen: () => Swal.showLoading()
            });

            try {
                const token = document.querySelector('input[name="__RequestVerificationToken"]').value;
                formData.append('__RequestVerificationToken', token);
                const response = await fetch('/BudgetControl/PreviewExpensePlanImport', {
                    method: 'POST',
                    body: formData
                });
                const result = await response.json();
                if (!response.ok || !result.success) {
                    throw new Error(result.message || 'Unable to preview this Excel file.');
                }
                this.showPreview(result.preview, file, months);
            } catch (error) {
                Swal.fire({ icon: 'error', title: 'Import preview failed', text: error.message || 'Unable to preview this Excel file.' });
            }
        },

        async confirm(file, comments, months) {
            const year = document.getElementById('budgetYear').value || new Date().getFullYear();
            const formData = new FormData();
            formData.append('file', file);
            formData.append('year', year);
            months.forEach(month => formData.append('months', month));
            formData.append('__RequestVerificationToken', document.querySelector('input[name="__RequestVerificationToken"]').value);
            comments.forEach((comment, index) => {
                formData.append(`comments[${index}].accountCode`, comment.accountCode);
                formData.append(`comments[${index}].month`, comment.month);
                formData.append(`comments[${index}].budgetRemark`, comment.budgetRemark);
                formData.append(`comments[${index}].budgetRevRemark`, comment.budgetRevRemark);
            });

            const response = await fetch('/BudgetControl/ConfirmExpensePlanImport', {
                method: 'POST',
                body: formData
            });
            const result = await response.json();
            if (!response.ok || !result.success) {
                throw new Error(result.message || 'Unable to import this Excel file.');
            }
            return result;
        },

        collectComments() {
            const rowsByKey = new Map();
            Swal.getHtmlContainer().querySelectorAll('.import-plan-comment').forEach(input => {
                const accountCode = input.dataset.accountCode;
                const month = Number(input.dataset.month);
                const key = `${accountCode}|${month}`;
                const row = rowsByKey.get(key) || {
                    accountCode,
                    month,
                    budgetRemark: '',
                    budgetRevRemark: ''
                };

                if (input.dataset.commentType === 'budget') row.budgetRemark = input.value;
                else row.budgetRevRemark = input.value;
                rowsByKey.set(key, row);
            });
            return Array.from(rowsByKey.values());
        },

        value(value) {
            return Number(value || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        },

        changes(row) {
            const labels = [];
            if (row.budgetChanged) labels.push('Budget');
            if (row.budgetRevChanged) labels.push('Budget Rev.');
            if (row.budgetRemarkChanged) labels.push('Budget note');
            if (row.budgetRevRemarkChanged) labels.push('Budget Rev. note');
            return labels.join(', ');
        },

        escape(value) {
            return String(value ?? '')
                .replace(/&/g, '&amp;')
                .replace(/</g, '&lt;')
                .replace(/>/g, '&gt;')
                .replace(/"/g, '&quot;')
                .replace(/'/g, '&#39;');
        },

        showPreview(preview, file, months) {
            const rows = preview.rows || [];
            const selectedMonthLabels = months.map(month => this.monthLabels[month - 1]).join(', ');
            const requiredPlanCommentCount = rows.filter(row => row.isBudgetCommentRequired).length;
            const requiredRevisionCommentCount = rows.filter(row => row.isBudgetRevCommentRequired).length;
            const warnings = (preview.warnings || [])
                .map(warning => `<div class="alert alert-warning py-2 mb-2 text-start">${this.escape(warning)}</div>`)
                .join('');
            const tableRows = rows.length
                ? rows.map(row => `
                    <tr class="${row.isMissingFromWorkbook ? 'table-warning' : ''}">
                        <td>${row.accountCode}</td>
                        <td>${row.month}</td>
                        <td class="text-end">${this.value(row.currentBudget)}</td>
                        <td class="text-end">${this.value(row.currentBudgetRev)}</td>
                        <td class="text-end">${this.value(row.importedBudget)}</td>
                        <td class="text-end">${this.value(row.importedBudgetRev)}</td>
                        <td><textarea class="form-control form-control-sm import-plan-comment ${row.isBudgetCommentRequired ? 'is-invalid' : ''}" rows="2" maxlength="255" data-account-code="${this.escape(row.accountCode)}" data-month="${row.month}" data-comment-type="budget">${this.escape(row.importedBudgetRemark)}</textarea>${row.isBudgetCommentRequired ? '<div class="invalid-feedback d-block">Comment required</div>' : ''}</td>
                        <td><textarea class="form-control form-control-sm import-plan-comment ${row.isBudgetRevCommentRequired ? 'is-invalid' : ''}" rows="2" maxlength="255" data-account-code="${this.escape(row.accountCode)}" data-month="${row.month}" data-comment-type="revision">${this.escape(row.importedBudgetRevRemark)}</textarea>${row.isBudgetRevCommentRequired ? '<div class="invalid-feedback d-block">Revision comment required</div>' : ''}</td>
                    </tr>`).join('')
                : '<tr><td colspan="8" class="text-center text-muted">No changes found.</td></tr>';

            Swal.fire({
                icon: 'info',
                title: 'Expense Plan import preview',
                width: '90%',
                html: `
                    <p class="mb-2">Sheet <b>${preview.sheetName}</b> for <b>${preview.deptCode}</b>. Preview only — nothing has been saved.</p>
                    <p class="small text-muted mb-2">Selected months: <b>${selectedMonthLabels}</b></p>
                    <div class="d-flex gap-2 justify-content-center mb-3">
                        <span class="badge text-bg-primary">Changes: ${preview.updatedCount}</span>
                        <span class="badge text-bg-secondary">Unchanged: ${preview.unchangedCount}</span>
                        <span class="badge text-bg-warning">Set to 0: ${preview.resetToZeroCount}</span>
                        <span class="badge text-bg-light border">Other GLs ignored: ${preview.ignoredGlCount || 0}</span>
                        ${requiredPlanCommentCount > 0 ? `<span class="badge text-bg-danger">Plan comment required: ${requiredPlanCommentCount}</span>` : ''}
                        ${requiredRevisionCommentCount > 0 ? `<span class="badge text-bg-danger">Revision comment required: ${requiredRevisionCommentCount}</span>` : ''}
                    </div>
                    ${warnings}
                    <p class="small text-muted mb-2 text-start">Type or update the Plan and Revision comments below before confirming.</p>
                    <div class="table-responsive" style="max-height: 420px;">
                        <table class="table table-sm table-striped text-start">
                            <thead><tr><th>GL Code</th><th>Month</th><th class="text-end">Current Budget</th><th class="text-end">Current Rev.</th><th class="text-end">Imported Budget</th><th class="text-end">Imported Rev.</th><th>Budget Comment</th><th>Budget Rev. Comment</th></tr></thead>
                            <tbody>${tableRows}</tbody>
                        </table>
                    </div>`,
                showCancelButton: rows.length > 0,
                confirmButtonText: rows.length > 0 ? 'Confirm Import' : 'Close',
                cancelButtonText: 'Cancel',
                didOpen: () => {
                    Swal.getHtmlContainer().querySelectorAll('.import-plan-comment.is-invalid').forEach(box => {
                        const feedback = box.nextElementSibling?.classList.contains('invalid-feedback')
                            ? box.nextElementSibling
                            : null;

                        box.addEventListener('input', () => {
                            const filled = box.value.trim().length > 0;
                            box.classList.toggle('is-invalid', !filled);
                            feedback?.classList.toggle('d-block', !filled);
                            feedback?.classList.toggle('d-none', filled);
                        });
                    });
                },
                preConfirm: rows.length > 0
                    ? async () => {
                        try {
                            return await this.confirm(file, this.collectComments(), months);
                        } catch (error) {
                            Swal.showValidationMessage(error.message || 'Unable to import this Excel file.');
                            return false;
                        }
                    }
                    : undefined
            }).then(result => {
                if (!result.isConfirmed || rows.length === 0 || !result.value) return;

                Swal.fire({
                    icon: 'success',
                    title: 'Expense Plan imported',
                    text: result.value.message
                });
                ExpensesPlanPage.load();
            });
        }
    },

    isValidNonNegativeAmount(value) {
        const text = String(value ?? '').trim().replace(/,/g, '');

        if (text === '') {
            return true;
        }

        return /^\d+(\.\d+)?$/.test(text);
    },

    toNumber(value) {
        const text = String(value ?? '').trim().replace(/,/g, '');
        if (text === '') {
            return 0;
        }
        const numberValue = Number(text);
        return Number.isFinite(numberValue) ? numberValue : 0;
    },

    formatNumber(value) {
        return Number(value || 0).toLocaleString('en-US', {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        });
    },

    escapeHtml(value) {
        return String(value ?? '')
            .replaceAll('&', '&amp;')
            .replaceAll('<', '&lt;')
            .replaceAll('>', '&gt;')
            .replaceAll('"', '&quot;')
            .replaceAll("'", '&#039;');
    },

    clearPlanMessage() {
        const el = document.getElementById('planValidationMessage');

        if (el) {
            el.textContent = '';
            el.classList.add('d-none');
        }

        document.querySelectorAll('.is-invalid').forEach(el => {
            el.classList.remove('is-invalid');
        });
    },

    showPlanMessage(message) {
        const el = document.getElementById('planValidationMessage');

        if (!el) {
            console.warn(message);
            return;
        }

        el.textContent = message;
        el.classList.remove('d-none');

        el.scrollIntoView({ behavior: 'smooth', block: 'center' });
    },

    handlePlanSaveError(message) {
        if (message && message.startsWith('PLAN_COMMENT_REQUIRED_LIST|')) {
            const parts = message.split('|');

            const fieldText = parts[1] || '';
            const displayMessage = parts.slice(2).join('|') || 'กรุณาใส่ Comment ในช่องที่ถูกไฮไลต์สีแดง';

            this.showPlanMessage(displayMessage);

            const fields = fieldText
                .split(';')
                .map(x => x.trim())
                .filter(Boolean);

            let firstInvalidInput = null;

            fields.forEach(field => {
                const [accountCode, deptCode, month] = field.split(',');

                if (!accountCode || !deptCode || !month) {
                    return;
                }

                const row = document.querySelector(
                    `tr[data-account-code="${CSS.escape(accountCode)}"][data-dept-code="${CSS.escape(deptCode)}"]`
                );

                const commentInput = row
                    ? row.querySelector(`.plan-remark[data-month="${month}"]`)
                    : null;

                if (commentInput) {
                    commentInput.classList.add('is-invalid');

                    if (!firstInvalidInput) {
                        firstInvalidInput = commentInput;
                    }
                }
            });

            if (firstInvalidInput) {
                firstInvalidInput.focus();
                firstInvalidInput.scrollIntoView({
                    behavior: 'smooth',
                    block: 'center',
                    inline: 'center'
                });
            }
            return;
        }
        this.showPlanMessage(message || 'บันทึกไม่สำเร็จ');
    }
};
document.addEventListener('DOMContentLoaded', () => {
    ExpensesPlanPage.init();
});
