// Expenses — page script (moved out of Views/BudgetControl/Expenses.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

const USER_DEPT_CODE = BcPage.userDeptCode;
const USER_DEPT_NAME = BcPage.userDeptName;
const IS_ACCOUNTING = BcPage.isAccounting;
const MONTH_NAMES = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

const BudgetExpenses = {
    state: {
        rows: [],
        totals: null,
        year: BcPage.year,
        month: BcPage.month,
        isMonthFrozen: false,
        isPlanFrozen: false,
        isRevising: false,
        viewMode: 'grid',
        token: document.querySelector('input[name="__RequestVerificationToken"]')?.value
            ?? document.querySelector('meta[name="antiforgery-token"]')?.content
            ?? ''
    },

    resize: {
        initDescriptionResize() {
            const table = document.getElementById('expensesTable');
            const handle = document.getElementById('descResizeHandle');

            if (!table || !handle) return;

            const savedWidth = localStorage.getItem('expensesDescColWidth');

            if (savedWidth) {
            table.style.setProperty('--desc-col-width', `${savedWidth}px`);
            }

            let isDragging = false;
            let startX = 0;
            let startWidth = 0;

            handle.addEventListener('mousedown', function (e) {
                isDragging = true;
                startX = e.clientX;

                const currentWidth = getComputedStyle(table)
                    .getPropertyValue('--desc-col-width')
                    .replace('px', '')
                    .trim();

                startWidth = parseInt(currentWidth || '420', 10);

                document.body.style.cursor = 'col-resize';
                document.body.style.userSelect = 'none';

                e.preventDefault();
            });

            document.addEventListener('mousemove', function (e) {
                if (!isDragging) return;

                const diff = e.clientX - startX;
                let newWidth = startWidth + diff;

                if (newWidth < 260) newWidth = 260;
                if (newWidth > 700) newWidth = 700;

                table.style.setProperty('--desc-col-width', `${newWidth}px`);
            });

            document.addEventListener('mouseup', function () {
                if (!isDragging) return;

                isDragging = false;
                document.body.style.cursor = '';
                document.body.style.userSelect = '';

                const finalWidth = getComputedStyle(table)
                    .getPropertyValue('--desc-col-width')
                    .replace('px', '')
                    .trim();

                localStorage.setItem('expensesDescColWidth', finalWidth);
            });
        }
    },

    util: {
        esc(s) {
            return (s ?? '').toString().replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
        },

        normalizeAmount(value) {
            return String(value ?? '').trim().replace(/,/g, '');
        },

        isValidNonNegativeAmount(value) {
            const text = this.normalizeAmount(value);
            return text === '' || /^\d+(\.\d+)?$/.test(text);
        },

        isValidSignedAmount(value) {
            const text = this.normalizeAmount(value);
            return /^-?\d+(\.\d+)?$/.test(text);
        },

        toNumber(value) {
            const text = this.normalizeAmount(value);
            if (text === '') return 0;
            const numberValue = Number(text);
            return Number.isFinite(numberValue) ? numberValue : 0;
        },

        num(d) {
            const n = +d || 0;
            if (n === 0) return '<span class="val-zero">0.00</span>';
            return n.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        },

        numRaw(d) {
            return (+d || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        },

        pct(pct) {
            const n = +pct || 0;
            const cls = n === 0 ? '' : (n > 100 ? 'pct-over' : 'pct-ok');
            return `<span class="pct-badge ${cls}">${n}%</span>`;
        },

        diffNum(val) {
            const n = +val || 0;
            if (n === 0) return '<span class="val-zero">0.00</span>';
            return `<span class="${n < 0 ? 'val-over' : 'val-ok'}">${n.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</span>`;
        }
    },

    permission: {
        selectedDeptCode() {
            return IS_ACCOUNTING
                ? (document.getElementById('fDept')?.value ?? USER_DEPT_CODE)
                : USER_DEPT_CODE;
        },

        canRevise() {
            return IS_ACCOUNTING || this.selectedDeptCode() === USER_DEPT_CODE;
        },

        canEditBudgetPlan() {
            return IS_ACCOUNTING && !BudgetExpenses.state.isPlanFrozen;
        },

        canFreeze() {
            return IS_ACCOUNTING;
        }
    },

    render: {
        rowHtml(r) {
            const u = BudgetExpenses.util;
            const canRevise = BudgetExpenses.permission.canRevise();
            const actualRowKey = r.mapGlDeptId;
            const revisionCommentHtml = BudgetExpenses.state.isRevising && canRevise && !BudgetExpenses.state.isMonthFrozen
                ? `<div class="comment-textarea-wrap">
                       <textarea class="comment-textarea form-control form-control-sm revision-comment-input"
                                 data-expense-id="${r.expenseId}"
                                 data-map-gl-dept-id="${r.mapGlDeptId}"
                                 data-original="${u.esc(r.revisionComment || '')}">${u.esc(r.revisionComment || '')}</textarea>
                       <button type="button" class="comment-ai-btn" title="AI Summary"
                               onclick="BudgetExpenses.comment.summarizeRevisionByMapId(${r.mapGlDeptId}, this)"><i class="bi bi-stars"></i></button>
                   </div>
                   <div id="aiSummaryBox_revision_${r.mapGlDeptId}" class="ai-summary-box mt-2" style="display:none"></div>`
                : `<span class="revision-comment-display${!r.revisionComment ? ' empty' : ''}">${u.esc(r.revisionComment || '–')}</span>`;
            const budgetCommentHtml = `<span class="budget-comment-display${!r.budgetComment ? ' empty' : ''}">${u.esc(r.budgetComment || '–')}</span>`;
            const isFullYear = (BudgetExpenses.state.month === 0);
            const canAdjustActual = IS_ACCOUNTING && BudgetExpenses.state.isMonthFrozen &&
                !BudgetExpenses.state.isRevising && !isFullYear;
            const actualAmountHtml = canAdjustActual
                ? `<span class="actual-amount-display" role="button" title="Edit frozen Actual"
                         style="cursor:pointer;text-decoration:underline dotted"
                         onclick="BudgetExpenses.actualAdjustment.start(${actualRowKey})">${u.num(r.actual)}</span>
                   <div id="actualAmountEditor_${actualRowKey}" style="display:none"></div>`
                : u.num(r.actual);
            const actualCommentHtml = BudgetExpenses.state.isMonthFrozen && !BudgetExpenses.state.isRevising && !isFullYear && canRevise
                ? `<span class="actual-comment-display${!r.actualComment ? ' empty' : ''}" onclick="BudgetExpenses.comment.startActualEdit(${actualRowKey})">${u.esc(r.actualComment || '–')}</span><div id="actualEditor_${actualRowKey}" style="display:none"></div>`
                : `<span class="actual-comment-display${!r.actualComment ? ' empty' : ''}">${u.esc(r.actualComment || '–')}</span>`;

            return `<tr data-expense-id="${r.expenseId}" data-map-gl-dept-id="${r.mapGlDeptId}">
                <td class="td-account sticky-exp-account">${u.esc(r.accountCode)}</td>
                <td class="sticky-exp-desc">
                    <div class="d-flex align-items-start justify-content-between gap-2">
                        <div class="td-desc-en" id="desc_en_${u.esc(r.accountCode)}">${u.esc(r.accountDescription || r.accountCode)}</div>
                        ${BudgetExpenses.history.button(r)}
                    </div>
                    <div class="td-desc-th" id="desc_th_${u.esc(r.accountCode)}">${u.esc(r.accountDescriptionTh || '')}</div>
                </td>
                <td class="text-end" id="budget_td_${r.expenseId}">${u.num(r.budget)}</td>
                <td class="text-end" id="rev_td_${r.mapGlDeptId}"><span class="val-budgetrev">${u.numRaw(r.budgetRev)}</span></td>
                <td class="text-end">${u.diffNum(r.bgtVsRev)}</td>
                <td class="text-center">${u.pct(r.bgtVsRevPct)}</td>
                <td class="text-end actual-amount-cell">${actualAmountHtml}</td>
                <td class="text-end">${u.diffNum(r.bgtVsAct)}</td>
                <td class="text-center">${u.pct(r.bgtVsActPct)}</td>
                <td class="text-end">${u.diffNum(r.bgtRevVsAct)}</td>
                <td class="text-center">${u.pct(r.bgtRevVsActPct)}</td>
                <td class="budget-comment-cell">${budgetCommentHtml}</td>
                <td class="revision-comment-cell">${revisionCommentHtml}</td>
                <td class="actual-comment-cell">${actualCommentHtml}</td>
            </tr>`;
            },

        totalsHtml(t) {
            const u = BudgetExpenses.util;

            return `<tr>
                <td class="sticky-exp-account"></td>
                <td class="sticky-exp-desc">Total</td>
                <td class="text-end fw-bold">${u.numRaw(t.totalBudget)}</td>
                <td class="text-end fw-bold val-budgetrev">${u.numRaw(t.totalBudgetRev)}</td>
                <td class="text-end">${u.diffNum(t.totalBgtVsRev)}</td>
                <td class="text-center">${u.pct(t.totalBgtVsRevPct)}</td>
                <td class="text-end fw-bold">${u.numRaw(t.totalActual)}</td>
                <td class="text-end">${u.diffNum(t.totalBgtVsAct)}</td>
                <td class="text-center">${u.pct(t.totalBgtVsActPct)}</td>
                <td class="text-end">${u.diffNum(t.totalBgtRevVsAct)}</td>
                <td class="text-center">${u.pct(t.totalBgtRevVsActPct)}</td>
                <td colspan="3"></td>
            </tr>`;
        },

        table(data) {
            BudgetExpenses.state.rows = data.rows ?? [];
            BudgetExpenses.state.totals = data;

            if (!data.rows || data.rows.length === 0) {
                BudgetExpenses.ui.show('empty');
                return;
            }

            document.getElementById('expensesTbody').innerHTML = data.rows.map(r => BudgetExpenses.render.rowHtml(r)).join('');
            document.getElementById('expensesTfoot').innerHTML = BudgetExpenses.render.totalsHtml(data);

            BudgetExpenses.ui.show('table');

            document.getElementById('expensesTbody')
                .querySelectorAll('[data-bs-toggle="tooltip"]')
                .forEach(el => new bootstrap.Tooltip(el, { html: true }));
        }
    },

    report: {
        async load() {
            BudgetExpenses.ui.show('loading');

            const year = BudgetExpenses.state.year;
            const month = BudgetExpenses.state.month;

            document.getElementById('hdrYear').textContent = year;
            document.getElementById('hdrMonthLabel').textContent = month === 0
                ? `Full Year ${year}`
                : `${MONTH_NAMES[month - 1]} ${year}`;
            document.getElementById('hdrSync').textContent = 'Syncing…';

            try {
                const dept = IS_ACCOUNTING
                    ? (document.getElementById('fDept')?.value ?? '')
                    : USER_DEPT_CODE;

                const resp = await fetch(`/api/budget/expenses-table?Year=${year}&Month=${month}&DeptCode=${encodeURIComponent(dept)}`);
                const data = await resp.json();

                const hdrDept = document.getElementById('hdrDept');

                if (hdrDept) {
                    if (IS_ACCOUNTING) {
                        const sel = document.getElementById('fDept');
                        hdrDept.textContent = sel ? sel.options[sel.selectedIndex].text : '';
                    } else {
                        hdrDept.textContent = USER_DEPT_NAME;
                    }
                }

                document.getElementById('hdrSync').textContent = `Actuals synced from Odoo · ${new Date().toLocaleString('en-GB', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' })}`;

                const isMonthFrozen = month > 0 && data.isMonthFrozen === true;
                BudgetExpenses.state.isMonthFrozen = isMonthFrozen;
                BudgetExpenses.state.isPlanFrozen = data.isPlanFrozen === true;
                BudgetExpenses.render.table(data);
                BudgetExpenses.report.loadDescriptions(data.rows ?? []);

                if (data.rows && data.rows.length > 0) {
                    const isFullYear = BudgetExpenses.state.month === 0;
                    document.getElementById('tableActions').style.display = '';
                    const canRevise = BudgetExpenses.permission.canRevise();
                    const canEditRevision = canRevise && !isMonthFrozen;
                    const canEditBudgetPlan = BudgetExpenses.permission.canEditBudgetPlan();
                    const canFreeze = BudgetExpenses.permission.canFreeze();
                    document.getElementById('btnRevise').style.display =
                        (!isFullYear && (canEditRevision || canEditBudgetPlan)) ? '' : 'none';
                    document.getElementById('btnExportExcel').style.display = '';
                    const btnSyncActual = document.getElementById('btnSyncActual');
                    if (btnSyncActual) {
                        btnSyncActual.style.display = (IS_ACCOUNTING && !isFullYear && !isMonthFrozen) ? '' : 'none';
                    }
                    const btnFreeze = document.getElementById('btnFreeze');

                    if (btnFreeze) {
                        btnFreeze.style.display = (canFreeze && !isFullYear) ? '' : 'none';

                        if (isMonthFrozen) {
                            btnFreeze.innerHTML = `<i class="bi bi-unlock-fill"></i>Unfreeze`;
                            btnFreeze.onclick = () => BudgetExpenses.report.unfreezeMonth();
                        } else {
                            btnFreeze.innerHTML = `<i class="bi bi-lock-fill"></i>Freeze`;
                            btnFreeze.onclick = () => BudgetExpenses.report.freezeMonth();
                        }
                    }

                    const role = IS_ACCOUNTING ? 'บัญชีและการเงิน' : 'Department Head';

                    document.getElementById('footerMsg').innerHTML = IS_ACCOUNTING
                        ? `You are viewing as <strong>${role}</strong> — full access including Freeze.`
                        : `You are viewing as <strong>${role}</strong> — read-only access to your department's budget. Editing &amp; revisions are available to Finance / Accounting.`;

                    document.getElementById('expInfoFooter').style.display = '';
                } else {
                    document.getElementById('tableActions').style.display = '';
                    document.getElementById('btnRevise').style.display = 'none';
                    document.getElementById('btnExportExcel').style.display = 'none';

                    if (document.getElementById('btnFreeze')) {
                        document.getElementById('btnFreeze').style.display = 'none';
                    }

                    if (document.getElementById('btnSyncActual')) {
                        document.getElementById('btnSyncActual').style.display = 'none';
                    }

                    document.getElementById('expInfoFooter').style.display = 'none';
                }
            } catch (err) {
                BudgetExpenses.ui.show('empty');
                console.error(err);
            }
        },

        onPeriodChange() {
            BudgetExpenses.state.month = +document.getElementById('fMonth').value;
            BudgetExpenses.state.year = +document.getElementById('fYear').value;

            const m = BudgetExpenses.state.month;

            document.getElementById('hdrMonthLabel').textContent = m === 0
                ? `Full Year ${BudgetExpenses.state.year}`
                : `${MONTH_NAMES[m - 1]} ${BudgetExpenses.state.year}`;

            BudgetExpenses.report.load();
        },

            toggleRevise() {
                const canEditRevision = BudgetExpenses.permission.canRevise() &&
                    !BudgetExpenses.state.isMonthFrozen;
                const canEditBudgetPlan = BudgetExpenses.permission.canEditBudgetPlan();

                if (!canEditRevision && !canEditBudgetPlan) {
                    return;
                }

                BudgetExpenses.state.isRevising = true;

            document.getElementById('btnRevise').style.display = 'none';
            document.getElementById('btnSaveRevise').style.display = '';
            document.getElementById('btnCancelRevise').style.display = '';
            document.getElementById('fMonth').disabled = true;
            document.getElementById('fYear').disabled = true;
            const fDept = document.getElementById('fDept');
            if (fDept) {
                fDept.disabled = true;
            }

            if (document.getElementById('btnFreeze')) {
                document.getElementById('btnFreeze').style.display = 'none';
            }

            if (document.getElementById('btnSyncActual')) {
                document.getElementById('btnSyncActual').style.display = 'none';
            }

            BudgetExpenses.render.table(BudgetExpenses.state.totals);

            BudgetExpenses.state.rows.forEach(r => {

                    if (canEditRevision) {
                        const td = document.getElementById(`rev_td_${r.mapGlDeptId}`);

                        if (td) {
                           td.innerHTML = `<input type="text" inputmode="decimal" class="form-control form-control-sm text-end input-revise" data-expense-id="${r.expenseId}" data-map-gl-dept-id="${r.mapGlDeptId}" data-original="${r.budgetRev}" value="${r.budgetRev}" style="min-width:90px">`;
                        }
                    }

                    if (BudgetExpenses.permission.canEditBudgetPlan()) {
                        const budgetTd = document.getElementById(`budget_td_${r.expenseId}`);

                        if (budgetTd) {
                            budgetTd.innerHTML = `<input type="text" inputmode="decimal" class="form-control form-control-sm text-end input-budget-plan" data-id="${r.expenseId}" data-original="${r.budget}" value="${r.budget}" style="min-width:90px">`;
                        }
                    }
                }
            );
        },

        async cancelRevise() {
            const inputs = document.querySelectorAll('.input-revise, .input-budget-plan');
            const hasChanges = Array.from(inputs).some(
                i => i.value !== i.dataset.original
            );

            if (hasChanges) {
                const conf = await Swal.fire({
                    icon: 'warning',
                    title: 'Cancel editing?',
                    text: 'Unsaved changes will be discarded.',
                    showCancelButton: true,
                    confirmButtonColor: '#dc3545',
                    confirmButtonText: 'Discard',
                    cancelButtonText: 'Keep editing'
                });

                if (!conf.isConfirmed) return;
            }

            BudgetExpenses.report._exitReviseUi();
        },

        _exitReviseUi() {
            BudgetExpenses.state.isRevising = false;

            const canEditRevision = BudgetExpenses.permission.canRevise() &&
                !BudgetExpenses.state.isMonthFrozen;
            const canEditBudgetPlan = BudgetExpenses.permission.canEditBudgetPlan();
            document.getElementById('btnRevise').style.display =
                (BudgetExpenses.state.month !== 0 && (canEditRevision || canEditBudgetPlan))
                    ? ''
                    : 'none';
            document.getElementById('btnSaveRevise').style.display = 'none';
            document.getElementById('btnCancelRevise').style.display = 'none';
            document.getElementById('fMonth').disabled = false;
            document.getElementById('fYear').disabled = false;
            const fDept = document.getElementById('fDept');
            if (fDept) {
                fDept.disabled = false;
            }

            if (document.getElementById('btnFreeze')) {
                document.getElementById('btnFreeze').style.display = '';
            }

            if (document.getElementById('btnSyncActual')) {
                document.getElementById('btnSyncActual').style.display =
                    (IS_ACCOUNTING && BudgetExpenses.state.month !== 0 && !BudgetExpenses.state.isMonthFrozen)
                        ? ''
                        : 'none';
            }

            BudgetExpenses.render.table(BudgetExpenses.state.totals);
        },

        async saveRevisions() {
            const canEditRevision = BudgetExpenses.permission.canRevise() &&
                !BudgetExpenses.state.isMonthFrozen;
            const canEditBudgetPlan = BudgetExpenses.permission.canEditBudgetPlan();

            if (!canEditRevision && !canEditBudgetPlan) {
                return;
            }
            const inputs = document.querySelectorAll('.input-revise');
            const revisionItems = [];

        let validationMessage = '';
        let focusTarget = null;

        inputs.forEach(inp => {
            const expenseId = parseInt(inp.dataset.expenseId || '0', 10);
            const mapGlDeptId = parseInt(inp.dataset.mapGlDeptId || '0', 10);
            const rawValue = inp.value.trim();
            if (!BudgetExpenses.util.isValidNonNegativeAmount(rawValue) && !validationMessage) {
                validationMessage = 'ยอด Revise ต้องเป็นตัวเลข 0 ขึ้นไปเท่านั้น';
                focusTarget = inp;
                return;
            }
            const newValue = BudgetExpenses.util.toNumber(rawValue);
            const originalValue = Number(inp.dataset.original || 0);

            const revisionCommentInput = document.querySelector(`.revision-comment-input[data-map-gl-dept-id="${mapGlDeptId}"]`);
            const revisionComment = revisionCommentInput ? revisionCommentInput.value.trim() : '';
            const originalComment = revisionCommentInput ? (revisionCommentInput.dataset.original || '').trim() : '';

            const amountChanged = newValue !== originalValue;
            const commentChanged = revisionComment !== originalComment;

            if (newValue < 0 && !validationMessage) {
                validationMessage = 'ยอด Revise ห้ามติดลบ';
                focusTarget = inp;
                return;
            }

            if ((amountChanged || commentChanged) && !revisionComment && !validationMessage) {
                validationMessage = 'กรุณาใส่ Revision Comment ก่อนบันทึก';
                focusTarget = revisionCommentInput || inp;
                return;
            }

            if (amountChanged || commentChanged) {
                revisionItems.push({
                    expenseId,
                    mapGlDeptId,
                    year: BudgetExpenses.state.year,
                    month: BudgetExpenses.state.month,
                    amount: newValue,
                    remark: revisionComment || null
                });
            }
        });

        const budgetPlanInputs = document.querySelectorAll('.input-budget-plan');
        const budgetPlans = {};

        budgetPlanInputs.forEach(inp => {
            const expenseId = inp.dataset.id;
            const rawValue = inp.value.trim();
            if (!BudgetExpenses.util.isValidNonNegativeAmount(rawValue) && !validationMessage) {
                validationMessage = 'ยอด Budget Plan ต้องเป็นตัวเลข 0 ขึ้นไปเท่านั้น';
                focusTarget = inp;
                return;
            }
            const newValue = BudgetExpenses.util.toNumber(rawValue);
            const originalValue = Number(inp.dataset.original || 0);

            if (newValue < 0 && !validationMessage) {
                validationMessage = 'ยอด Budget Plan ห้ามติดลบ';
                focusTarget = inp;
                return;
            }

            if (newValue !== originalValue) {
                budgetPlans[expenseId] = newValue;
            }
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

            if (revisionItems.length === 0 && Object.keys(budgetPlans).length === 0) {
                BudgetExpenses.report._exitReviseUi();
                Swal.fire({ icon: 'info', title: 'No changes', text: 'No changes to save', timer: 1500, showConfirmButton: false });
                return;
            }

            const btn = document.getElementById('btnSaveRevise');
            const orig = btn.innerHTML;

            btn.innerHTML = `<span class="spinner-border spinner-border-sm me-1"></span>Saving...`;
            btn.disabled = true;

            try {
                const resp = await fetch('/BudgetControl/SaveRevisions', {
                    method: 'POST',
                    credentials: 'same-origin',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        RevisionItems: revisionItems,
                        BudgetPlans: budgetPlans
                    })
                });

                const res = await resp.json();

                if (res.success) {
                    BudgetExpenses.state.isRevising = false;
                    document.getElementById('btnRevise').style.display = '';
                    document.getElementById('btnSaveRevise').style.display = 'none';
                    document.getElementById('btnCancelRevise').style.display = 'none';
                    document.getElementById('fMonth').disabled = false;
                    document.getElementById('fYear').disabled = false;

                    const fDept = document.getElementById('fDept');

                    if (fDept) {
                        fDept.disabled = false;
                    }

                    await BudgetExpenses.report.load();
                    Swal.fire({ icon: 'success', title: 'Saved!', text: 'Revisions saved successfully', timer: 1500, showConfirmButton: false });
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message || '...' });
                }
            } catch (err) {
                console.error('save-revisions error:', err);
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                btn.innerHTML = orig;
                btn.disabled = false;
            }
        },

        async syncActual() {
            if (!IS_ACCOUNTING) return;
            if (BudgetExpenses.state.month === 0) return;

            const conf = await Swal.fire({
                icon: 'question',
                title: 'Sync Actual',
                text: `Import actual expense from Odoo for month ${BudgetExpenses.state.month} year ${BudgetExpenses.state.year}?`,
                showCancelButton: true,
                confirmButtonText: 'Sync Actual',
                cancelButtonText: 'Cancel'
            });

            if (!conf.isConfirmed) return;

            const btn = document.getElementById('btnSyncActual');
            const orig = btn.innerHTML;

            btn.innerHTML = `<span class="spinner-border spinner-border-sm me-1"></span>Syncing...`;
            btn.disabled = true;
            document.getElementById('hdrSync').textContent = 'Syncing…';

            try {
                const resp = await fetch('/BudgetControl/ImportExpenseActual', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        year: BudgetExpenses.state.year,
                        month: BudgetExpenses.state.month
                    })
                });

            const res = await resp.json();

            if (res.success) {
                await BudgetExpenses.report.load();

                const previewRowCount = res.result?.previewRowCount ?? res.result?.PreviewRowCount ?? 0;
                const mappedRowCount = res.result?.mappedRowCount ?? res.result?.MappedRowCount ?? 0;

                // Both dead ends used to only rewrite the header line, which is easy to miss
                // right after a confirm dialog — the sync reads as done while no amount moved.
                if (previewRowCount === 0) {
                    document.getElementById('hdrSync').textContent = 'No Odoo actual record found for this period';
                    Swal.fire({ icon: 'warning', title: 'Nothing to sync', text: 'No Odoo actual record found for this period.' });
                } else if (mappedRowCount === 0) {
                    document.getElementById('hdrSync').textContent = 'Odoo returned rows, but no mapping matched';
                    Swal.fire({ icon: 'warning', title: 'Nothing mapped', text: 'Odoo returned rows, but no GL mapping matched — check GL Management.' });
                } else {
                    document.getElementById('hdrSync').textContent =
                        `Actuals synced from Odoo · ${new Date().toLocaleString('en-GB', {
                            day: '2-digit',
                            month: 'short',
                            year: 'numeric',
                            hour: '2-digit',
                            minute: '2-digit'
                        })}`;
                    const updatedRowCount = res.result?.updatedRowCount ?? res.result?.UpdatedRowCount ?? mappedRowCount;
                    Swal.fire({
                        icon: 'success',
                        title: 'Saved!',
                        text: `Actuals synced successfully — ${updatedRowCount} GL updated.`
                    });
                }
            } else {
                // res.message only comes from the controller's catch block (thrown
                // exceptions) — a normal abort (e.g. mappedRowCount stayed 0) returns
                // Success:false with the detail in result.Messages instead, so fall back to
                // that array's last entry before the generic text.
                const messages = res.result?.messages ?? res.result?.Messages ?? [];
                const detail = res.message ?? messages[messages.length - 1] ?? 'Sync failed';
                console.error('Sync Actual error:', detail, res.result);
                document.getElementById('hdrSync').textContent = detail;
                Swal.fire({ icon: 'error', title: 'Error', text: detail });
            }
            } catch (err) {
                console.error('Sync Actual connection error:', err);
                document.getElementById('hdrSync').textContent = 'Sync failed';
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                btn.innerHTML = orig;
                btn.disabled = false;
            }
        },

        async freezeMonth() {
            if (!BudgetExpenses.permission.canFreeze()) {
                return;
            }

            if (BudgetExpenses.state.month === 0) {
                return;
            }
            const conf = await Swal.fire({
                icon: 'warning',
                title: 'Freeze Month',
                text: `Freeze budget for month ${BudgetExpenses.state.month} year ${BudgetExpenses.state.year}?`,
                showCancelButton: true,
                confirmButtonColor: '#b45309',
                confirmButtonText: 'Freeze',
                cancelButtonText: 'Cancel'
            });

            if (!conf.isConfirmed) return;

            const btn = document.getElementById('btnFreeze');
            const orig = btn.innerHTML;
            let success = false;

            btn.innerHTML = `<span class="spinner-border spinner-border-sm me-1"></span>Freezing...`;
            btn.disabled = true;

            try {
                const resp = await fetch('/BudgetControl/FreezeExpenseMonth', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        Year: BudgetExpenses.state.year,
                        Month: BudgetExpenses.state.month
                    })
                });

                const res = await resp.json();

                if (res.success) {
                    success = true;
                    await BudgetExpenses.report.load();
                    Swal.fire({ icon: 'success', title: 'Saved!', text: 'Month frozen successfully', timer: 1500, showConfirmButton: false });
                } else {
                    console.error('Freeze error:', res.message);
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message || 'Freeze failed' });
                }
            } catch (err) {
                console.error('Freeze connection error:', err);
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                if (!success) {
                    btn.innerHTML = orig;
                }

                btn.disabled = false;
            }
        },

        async unfreezeMonth() {
            if (!BudgetExpenses.permission.canFreeze()) {
                return;
            }

            if (BudgetExpenses.state.month === 0) {
                return;
            }

            const conf = await Swal.fire({
                icon: 'info',
                title: 'Unfreeze Month',
                text: `Unfreeze budget for month ${BudgetExpenses.state.month} year ${BudgetExpenses.state.year}?`,
                showCancelButton: true,
                confirmButtonColor: '#1A3FA0',
                confirmButtonText: 'Unfreeze',
                cancelButtonText: 'Cancel'
            });

            if (!conf.isConfirmed) return;

            const btn = document.getElementById('btnFreeze');
            const orig = btn.innerHTML;

            btn.innerHTML = `<span class="spinner-border spinner-border-sm me-1"></span>Unfreezing...`;
            btn.disabled = true;
            let success = false;

            try {
                const resp = await fetch('/BudgetControl/UnfreezeExpenseMonth', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        Year: BudgetExpenses.state.year,
                        Month: BudgetExpenses.state.month
                    })
                });

                const res = await resp.json();

                if (res.success) {
                    success = true;
                    await BudgetExpenses.report.load();
                    Swal.fire({ icon: 'success', title: 'Saved!', text: 'Month unfrozen successfully', timer: 1500, showConfirmButton: false });
                } else {
                    console.error('Unfreeze error:', res.message);
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message || 'Unfreeze failed' });
                }
            } catch (err) {
                console.error('Unfreeze connection error:', err);
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                if (!success) {
                    btn.innerHTML = orig;
                }

                btn.disabled = false;
            }
        },

        async loadDescriptions(rows) {
            const codes = [...new Set(rows.map(r => r.accountCode).filter(Boolean))];

            if (codes.length === 0) return;

            try {
                const query = codes
                    .map(code => `codes=${encodeURIComponent(code)}`)
                    .join('&');

                const resp = await fetch(`/api/odoo/account-names?${query}`);

                if (!resp.ok) throw new Error();

                const json = await resp.json();

                for (const code of codes) {
                    const item = json[code];

                    document.querySelectorAll(`#desc_en_${CSS.escape(code)}`).forEach(el => {
                        el.textContent = item?.name ?? code;
                    });

                    document.querySelectorAll(`#desc_th_${CSS.escape(code)}`).forEach(el => {
                        el.textContent = item?.nameTh ?? '';
                    });
                }
            } catch {
                for (const code of codes) {
                    document.querySelectorAll(`#desc_en_${CSS.escape(code)}`).forEach(el => {
                        el.textContent = code;
                    });
                }
            }
        },

        exportExcel() {
            const deptCode = IS_ACCOUNTING
                ? document.getElementById('fDept')?.value
                : USER_DEPT_CODE;

            if (!deptCode) {
                Swal.fire({ icon: 'warning', title: 'Department required', text: 'Select a department before exporting.' });
                return;
            }

            const query = new URLSearchParams({
                year: String(BudgetExpenses.state.year),
                deptCode
            });

            window.location.assign(`/BudgetControl/ExportExpenses?${query.toString()}`);
        }
    },

        comment: {
            startEdit(cell, expenseId) {
            if (cell.querySelector('.comment-textarea')) return;

            const displayEl = cell.querySelector('.comment-display');
            const currentVal = displayEl?.classList.contains('empty') ? '' : (displayEl?.textContent.trim() ?? '');
            const ta = document.createElement('textarea');

            ta.className = 'comment-textarea form-control form-control-sm';
            ta.value = currentVal === 'Click to add…' ? '' : (currentVal ?? '');
            ta.dataset.origVal = ta.value;

            // ป้องกัน Error หากไม่มี displayEl
            if (displayEl) {
                displayEl.style.display = 'none';
            }

            cell.appendChild(ta);
            ta.focus();

            ta.addEventListener('blur', () => BudgetExpenses.comment.save(cell, expenseId, ta));
            ta.addEventListener('keydown', e => {
                if (e.key === 'Escape') {
                    ta.value = ta.dataset.origVal;
                    ta.blur();
                }
            });
        },

        async save(cell, expenseId, ta) {
            const newVal = ta.value.trim();
            const origVal = ta.dataset.origVal ?? '';
            const displayEl = cell.querySelector('.comment-display');

            ta.remove();

            if (displayEl) {
                displayEl.style.display = '';
            }

            if (newVal === origVal) return;

            if (BudgetExpenses.state.isRevising) {
                if (displayEl) {
                    displayEl.textContent = newVal || 'Click to add…';
                    if (!newVal) {
                        displayEl.classList.add('empty');
                    } else {
                        displayEl.classList.remove('empty');
                    }
                }

                const row = BudgetExpenses.state.rows.find(r => r.expenseId == expenseId);

                if (row) {
                    row.revisionComment = newVal || null;
                }

                return;
            }

            if (BudgetExpenses.state.month === 0) {
                Swal.fire({ icon: 'warning', title: 'Error', text: 'Full Year view cannot save comments. Please select a month.' });
                if (displayEl) {
                    displayEl.textContent = origVal || 'Click to add...';
                }
                return;
            }

            const spinner = document.getElementById(`cmtSpinner_${expenseId}`);

            if (spinner) {
                spinner.style.display = '';
            }

            try {
                const resp = await fetch('/BudgetControl/SaveRemark', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        expenseId: parseInt(expenseId), // แปลงเป็น int ป้องกัน Type Error ฝั่ง API
                        remark: newVal || null
                    })
                });

                const json = await resp.json();

                if (json.success) {
                    if (displayEl) {
                        displayEl.textContent = newVal || 'Click to add…';
                        if (!newVal) {
                            displayEl.classList.add('empty');
                        } else {
                            displayEl.classList.remove('empty');
                        }
                    }

                    const row = BudgetExpenses.state.rows.find(r => r.expenseId == expenseId);

                    if (row) {
                        row.actualComment = newVal || null;
                    }
                } else {
                    if (displayEl) displayEl.textContent = origVal || 'Click to add…';
                    Swal.fire({ icon: 'error', title: 'Error', text: 'Failed to save comment: ' + json.message });
                }
            } catch {
                if (displayEl) displayEl.textContent = origVal || 'Click to add…';
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                if (spinner) {
                    spinner.style.display = 'none';
                }
            }
        },

        saveActualByMapId(mapGlDeptId) {
            const ta = document.querySelector(`.actual-comment-input[data-map-gl-dept-id="${mapGlDeptId}"]`);
            if (!ta) return;
            return BudgetExpenses.comment.saveActual(ta);
        },

        summarizeRevisionByMapId(mapGlDeptId, button) {
            const ta = document.querySelector(`.revision-comment-input[data-map-gl-dept-id="${mapGlDeptId}"]`);
            if (!ta) return;
            return BudgetExpenses.comment.requestSummary({
                expenseId: ta.dataset.expenseId,
                textarea: ta,
                button,
                commentType: 'RevisionComment',
                boxId: `aiSummaryBox_revision_${mapGlDeptId}`
            });
        },

        summarizeActualByMapId(mapGlDeptId, button) {
            const ta = document.querySelector(`.actual-comment-input[data-map-gl-dept-id="${mapGlDeptId}"]`);
            if (!ta) return;
            return BudgetExpenses.comment.requestSummary({
                expenseId: ta.dataset.expenseId,
                textarea: ta,
                button,
                commentType: 'ActualComment',
                boxId: `aiSummaryBox_actual_${mapGlDeptId}`
            });
        },

        async requestSummary({ expenseId, textarea, button, commentType, boxId }) {
            if (button?.disabled) return;

            const originalText = textarea.value.trim();
            if (!originalText) {
                Swal.fire({ icon: 'warning', title: 'Error', text: 'Please enter a comment first.' });
                return;
            }

            const box = document.getElementById(boxId);
            if (!box) return;

            if (button) button.disabled = true;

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
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        comment: originalText,
                        commentType
                    })
                });

                const json = await resp.json();

                if (!json.success || !json.summary) {
                    box.style.display = 'none';
                    Swal.fire({ icon: 'error', title: 'Error', text: json.message || 'Unable to summarize comment. Please try again.' });
                    return;
                }

                BudgetExpenses.comment.renderSummaryChoice({
                    box,
                    textarea,
                    originalText,
                    summaryText: json.summary
                });
            } catch (err) {
                console.error('AI summary error:', err);
                box.style.display = 'none';
                Swal.fire({ icon: 'error', title: 'Error', text: 'Unable to summarize comment. Please try again.' });
            } finally {
                if (button) button.disabled = false;
            }
        },

        startActualEdit(mapGlDeptId) {
            const cell = document.querySelector(`tr[data-map-gl-dept-id="${mapGlDeptId}"] .actual-comment-cell`);
            if (!cell) return;

            const displayEl = cell.querySelector('.actual-comment-display');
            const editor = document.getElementById(`actualEditor_${mapGlDeptId}`);
            const row = BudgetExpenses.state.rows.find(r => r.mapGlDeptId == mapGlDeptId);

            if (!editor) return;

            const expenseId = row?.expenseId ?? 0;
            const originalText = row?.actualComment ?? '';

            if (displayEl) {
                displayEl.style.display = 'none';
            }

            editor.style.display = '';
            editor.innerHTML = `
                <div class="comment-textarea-wrap">
                    <textarea class="comment-textarea form-control form-control-sm actual-comment-input"
                                data-expense-id="${expenseId}"
                                data-map-gl-dept-id="${mapGlDeptId}"></textarea>
                    <button type="button" class="comment-ai-btn" title="AI Summary"
                            onclick="BudgetExpenses.comment.summarizeActualByMapId(${mapGlDeptId}, this)"><i class="bi bi-stars"></i></button>
                </div>
                <div class="d-flex align-items-center gap-2 mt-1">
                    <button type="button"
                            class="btn btn-sm btn-primary"
                            onclick="BudgetExpenses.comment.saveActualByMapId(${mapGlDeptId})">
                        Save
                    </button>
                    <button type="button"
                            class="btn btn-sm btn-outline-secondary"
                            onclick="BudgetExpenses.comment.cancelActual(${mapGlDeptId})">
                        Cancel
                    </button>
                    <span id="cmtSpinner_${mapGlDeptId}" class="spinner-border spinner-border-sm" style="display:none"></span>
                </div>
                <div id="aiSummaryBox_actual_${mapGlDeptId}" class="ai-summary-box mt-2" style="display:none"></div>`;

            const ta = editor.querySelector('.actual-comment-input');
            if (ta) {
                ta.value = originalText;
                ta.dataset.original = originalText;
                ta.focus();
            }
        },

        renderSummaryChoice({ box, textarea, originalText, summaryText }) {
            box.style.display = '';
            box.innerHTML = `
                <div class="border rounded p-2 bg-light">
                    <div class="fw-semibold mb-2">AI Summary Preview</div>

                    <div class="mb-2">
                        <div class="small text-muted">Original</div>
                        <div class="small border rounded bg-white p-2">${BudgetExpenses.util.esc(originalText)}</div>
                    </div>

                    <div class="mb-2">
                        <div class="small text-muted">AI Summary</div>
                        <div class="small border rounded bg-white p-2">${BudgetExpenses.util.esc(summaryText)}</div>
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

        cancelActual(mapGlDeptId) {
            const cell = document.querySelector(`tr[data-map-gl-dept-id="${mapGlDeptId}"] .actual-comment-cell`);
            if (!cell) return;

            const displayEl = cell.querySelector('.actual-comment-display');
            const editor = document.getElementById(`actualEditor_${mapGlDeptId}`);
            const ta = cell.querySelector(`.actual-comment-input[data-map-gl-dept-id="${mapGlDeptId}"]`);
            const originalText = ta?.dataset.original ?? '';

            if (displayEl) {
                displayEl.textContent = originalText || '–';
                displayEl.classList.toggle('empty', !originalText);
                displayEl.style.display = '';
            }

            if (editor) {
                editor.style.display = 'none';
                editor.innerHTML = '';
            }
        },

        async saveActual(ta) {
            if (!BudgetExpenses.permission.canRevise() || !BudgetExpenses.state.isMonthFrozen) {
                ta.value = ta.dataset.original ?? '';
                return;
            }
            const expenseId = parseInt(ta.dataset.expenseId || '0', 10);
            const mapGlDeptId = parseInt(ta.dataset.mapGlDeptId || '0', 10);
            const newVal = ta.value.trim();
            const origVal = ta.dataset.original ?? '';

            if (newVal === origVal) {
                BudgetExpenses.comment.cancelActual(mapGlDeptId);
                return;
            }

            if (BudgetExpenses.state.month === 0) {
                Swal.fire({ icon: 'warning', title: 'Error', text: 'Full Year view cannot save comments. Please select a month.' });
                ta.value = origVal;
                return;
            }

            const spinner = document.getElementById(`cmtSpinner_${mapGlDeptId}`);

            if (spinner) {
                spinner.style.display = '';
            }

            try {
                const resp = await fetch('/BudgetControl/SaveRemark', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        expenseId,
                        mapGlDeptId,
                        year: BudgetExpenses.state.year,
                        month: BudgetExpenses.state.month,
                        remark: newVal || null
                    })
                });

                const json = await resp.json();

                if (json.success) {
                    await BudgetExpenses.report.load();
                } else {
                    ta.value = origVal;
                    Swal.fire({ icon: 'error', title: 'Error', text: 'Failed to save actual comment: ' + json.message });
                }
            } catch (err) {
                console.error('save actual comment error:', err);
                ta.value = origVal;
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                if (spinner) {
                    spinner.style.display = 'none';
                }
            }
        }
    },

    actualAdjustment: {
        start(mapGlDeptId) {
            if (!IS_ACCOUNTING ||
                !BudgetExpenses.state.isMonthFrozen ||
                BudgetExpenses.state.isRevising ||
                BudgetExpenses.state.month === 0) {
                return;
            }

            const cell = document.querySelector(`tr[data-map-gl-dept-id="${mapGlDeptId}"] .actual-amount-cell`);
            const row = BudgetExpenses.state.rows.find(r => r.mapGlDeptId == mapGlDeptId);
            const editor = document.getElementById(`actualAmountEditor_${mapGlDeptId}`);
            if (!cell || !row || !editor) return;

            const displayEl = cell.querySelector('.actual-amount-display');
            if (displayEl) displayEl.style.display = 'none';

            editor.style.display = '';
            editor.innerHTML = `
                <div class="d-flex align-items-center justify-content-end gap-1">
                    <input type="text" inputmode="decimal"
                           class="form-control form-control-sm text-end frozen-actual-input"
                           style="min-width:110px"
                           data-expense-id="${row.expenseId || 0}"
                           data-map-gl-dept-id="${mapGlDeptId}"
                           data-original="${row.actual}"
                           value="${row.actual}">
                    <button type="button" class="btn btn-sm btn-primary"
                            onclick="BudgetExpenses.actualAdjustment.saveByMapId(${mapGlDeptId})">Save</button>
                    <button type="button" class="btn btn-sm btn-outline-secondary"
                            onclick="BudgetExpenses.actualAdjustment.cancel(${mapGlDeptId})">Cancel</button>
                    <span id="actualSpinner_${mapGlDeptId}" class="spinner-border spinner-border-sm" style="display:none"></span>
                </div>`;

            editor.querySelector('.frozen-actual-input')?.focus();
        },

        cancel(mapGlDeptId) {
            const cell = document.querySelector(`tr[data-map-gl-dept-id="${mapGlDeptId}"] .actual-amount-cell`);
            if (!cell) return;

            const displayEl = cell.querySelector('.actual-amount-display');
            const editor = document.getElementById(`actualAmountEditor_${mapGlDeptId}`);
            if (displayEl) displayEl.style.display = '';
            if (editor) {
                editor.style.display = 'none';
                editor.innerHTML = '';
            }
        },

        saveByMapId(mapGlDeptId) {
            const input = document.querySelector(`.frozen-actual-input[data-map-gl-dept-id="${mapGlDeptId}"]`);
            if (!input) return;
            return BudgetExpenses.actualAdjustment.save(input);
        },

        async save(input) {
            if (!IS_ACCOUNTING ||
                !BudgetExpenses.state.isMonthFrozen ||
                BudgetExpenses.state.month === 0) {
                return;
            }

            const rawValue = input.value.trim();
            if (!BudgetExpenses.util.isValidSignedAmount(rawValue)) {
                input.setCustomValidity('Actual must be a valid number.');
                input.reportValidity();
                input.addEventListener('input', function clearValidation() {
                    this.setCustomValidity('');
                    this.removeEventListener('input', clearValidation);
                }, { once: true });
                return;
            }

            const actual = BudgetExpenses.util.toNumber(rawValue);
            const original = Number(input.dataset.original || 0);
            const expenseId = parseInt(input.dataset.expenseId || '0', 10);
            const mapGlDeptId = parseInt(input.dataset.mapGlDeptId || '0', 10);

            if (!Number.isFinite(actual)) {
                input.setCustomValidity('Actual must be a valid number.');
                input.reportValidity();
                return;
            }

            if (actual === original) {
                BudgetExpenses.actualAdjustment.cancel(mapGlDeptId);
                return;
            }

            const spinner = document.getElementById(`actualSpinner_${mapGlDeptId}`);
            if (spinner) spinner.style.display = '';
            input.disabled = true;

            try {
                const resp = await fetch('/BudgetControl/SaveFrozenActual', {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': BudgetExpenses.state.token
                    },
                    body: JSON.stringify({
                        expenseId,
                        mapGlDeptId,
                        year: BudgetExpenses.state.year,
                        month: BudgetExpenses.state.month,
                        actual
                    })
                });

                const json = await resp.json();
                if (json.success) {
                    await BudgetExpenses.report.load();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: 'Failed to update frozen Actual: ' + json.message });
                }
            } catch (err) {
                console.error('save frozen actual error:', err);
                Swal.fire({ icon: 'error', title: 'Error', text: 'Connection error' });
            } finally {
                input.disabled = false;
                if (spinner) spinner.style.display = 'none';
            }
        }
    },

    history: {
        modal: null,

        button(row) {
            if (BudgetExpenses.state.month < 1 || BudgetExpenses.state.month > 12 || !row.mapGlDeptId)
                return '';
            return `<button type="button" class="btn btn-sm btn-link p-0 flex-shrink-0"
                            title="View Expense history" aria-label="View Expense history"
                            onclick="BudgetExpenses.history.open(${Number(row.mapGlDeptId)}); return false;">
                        <i class="bi bi-clock-history"></i>
                    </button>`;
        },

        async open(mapGlDeptId) {
            const modalElement = document.getElementById('expensesHistoryModal');
            const body = document.getElementById('expensesHistoryBody');
            const target = document.getElementById('expensesHistoryTarget');
            target.textContent = '';
            body.innerHTML = `<div class="text-center text-muted py-4"><span class="spinner-border spinner-border-sm me-2"></span>Loading history...</div>`;
            this.modal ??= bootstrap.Modal.getOrCreateInstance(modalElement);
            this.modal.show();

            const query = new URLSearchParams({
                targetType: 'expense',
                year: BudgetExpenses.state.year,
                month: BudgetExpenses.state.month,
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
                body.innerHTML = `<div class="alert alert-danger mb-0">${BudgetExpenses.util.esc(error.message || 'Unable to load history.')}</div>`;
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
                    <td>${BudgetExpenses.util.esc(entry.versionType || '–')}</td>
                    <td class="text-end">${amount}</td>
                    <td style="white-space:pre-wrap">${BudgetExpenses.util.esc(entry.remark || '–')}</td>
                    <td>${BudgetExpenses.util.esc(entry.changedBy || '–')}</td>
                    <td>${BudgetExpenses.util.esc(changedDate)}</td>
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

    ui: {
        show(state) {
            document.getElementById('loadingState').style.display = state === 'loading' ? '' : 'none';
            document.getElementById('emptyState').style.display = state === 'empty' ? '' : 'none';
            document.getElementById('tableWrap').style.display = state === 'table' ? '' : 'none';
        }
    },

    init() {
        BudgetExpenses.resize?.initDescriptionResize();
        BudgetExpenses.report.load();
    }
};

document.addEventListener('DOMContentLoaded', () => BudgetExpenses.init());
