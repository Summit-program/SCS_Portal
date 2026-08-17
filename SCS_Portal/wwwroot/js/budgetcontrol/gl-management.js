// GLManagement — page script (moved out of Views/BudgetControl/GLManagement.cshtml).
// Values Razor still has to render are read off window.BcPage, set inline by the view.

const MappingManage = {
    state: {
        token: document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '',
        // Same rows the table was rendered from — the Edit dialog needs the record behind a
        // button, and every department for the dropdown, including ones with no GL mapped yet.
        rows: BcPage.rows,
        departments: BcPage.departments,
        totalCount: BcPage.totalCount,
        activeCount: BcPage.activeCount
    },

    util: {
        esc(s) {
            return (s ?? '').toString().replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
        },
        money(v) {
            return (+v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        },
        deptShort(deptCode) {
            return deptCode && deptCode.length >= 4 ? deptCode.substring(2, 4) : (deptCode || '');
        },
        deptNameEn(r) {
            return r.deptNameE || r.deptName || '';
        },
        deptLabel(r) {
            const short = MappingManage.util.deptShort(r.deptCmb2Code);
            const name  = MappingManage.util.deptNameEn(r);
            if (short && name) return `${short} - ${name}`;
            return short || name || '—';
        }
    },

    filter: {
        // One pass through the datatable's own filter API — dept, free text and status together.
        // The component owns showing/hiding and re-paginating; this only answers keep-or-drop.
        apply() {
            if (typeof mappingTable_filter !== 'function') return;

            const dept   = document.getElementById('selDeptFilter')?.value || '';
            const query  = (document.getElementById('txtSearchMapping')?.value || '').toLowerCase().trim();
            const status = document.getElementById('selStatusFilter')?.value || '';

            mappingTable_filter(row => {
                if (dept && (row.getAttribute('data-dept') || '') !== dept) return false;
                if (query && !(row.getAttribute('data-search') || '').includes(query)) return false;
                if (status === 'active'   && row.getAttribute('data-active') !== '1') return false;
                if (status === 'inactive' && row.getAttribute('data-active') !== '0') return false;
                return true;
            });

            MappingManage.filter.updateCounts(dept || query || status);
        },

        // Denominator stays the full list so the ratio reads the same whichever filter is on
        // (e.g. InActive → 5 / 2791).
        updateCounts(isFiltered) {
            const st = MappingManage.state;
            const visible = typeof mappingTable_getFilteredRows === 'function'
                ? mappingTable_getFilteredRows().length
                : st.totalCount;

            document.getElementById('hdrCount').textContent =
                isFiltered ? `${visible} / ${st.totalCount}` : `${st.totalCount}`;
            document.getElementById('hdrActive').textContent = st.activeCount;
        }
    },

    report: {
        // เช็คว่า GL นี้มีตัวเลขคีย์ไว้แล้วหรือยัง ก่อนจะปิด — คืน null ถ้าเช็คไม่ได้
        // (ปล่อยให้ปิดต่อได้ ไม่บล็อกงานเพราะ endpoint เสริมล่ม)
        async fetchUsage(queryString) {
            try {
                const resp = await fetch(`/api/budget/manage/usage?${queryString}`);
                if (!resp.ok) return null;
                return await resp.json();
            } catch (err) {
                console.error('Failed to check GL usage:', err);
                return null;
            }
        },

        usageWarnHtml(usage, note) {
            if (!usage || !usage.hasData) return '';
            const u = MappingManage.util;
            const noteText = note || 'Deactivating hides them from Expenses / Summary. The data stays in the database and reappears if you activate it again.';
            return `<div class="usage-warn">
                <i class="bi bi-exclamation-triangle-fill me-1"></i>
                This GL already has <b>${usage.expenseCount}</b> expense row(s) in ${usage.year} —
                Budget <b>${u.money(usage.totalPlan)}</b> · Actual <b>${u.money(usage.totalActual)}</b>.
                <span class="usage-warn-note">${u.esc(noteText)}</span>
            </div>`;
        },

        // Every write reloads the page: the rows came down with it, so re-rendering them by hand
        // would be a second copy of the markup that has to be kept in step with the Razor one.
        async post(url, payload, successText) {
            try {
                const resp = await fetch(url, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': MappingManage.state.token },
                    body: JSON.stringify(payload)
                });
                const res = await resp.json();
                if (res.success) {
                    await Swal.fire({ icon: 'success', title: 'Saved!', text: successText || res.message, timer: 1500, showConfirmButton: false });
                    location.reload();
                } else {
                    Swal.fire({ icon: 'error', title: 'Error', text: res.message });
                }
            } catch (err) {
                Swal.fire({ icon: 'error', title: 'Connection Error', text: 'Unable to reach the server.' });
            }
        },

        async toggleMappingActive(mapGlDeptId, isActive) {
            const u = MappingManage.util;
            const row = MappingManage.state.rows.find(r => r.mapGlDeptId === mapGlDeptId);
            if (!row) return;

            const statusText = isActive ? 'Active' : 'Inactive';
            const warnHtml = isActive
                ? ''
                : MappingManage.report.usageWarnHtml(await MappingManage.report.fetchUsage(`mapGlDeptId=${mapGlDeptId}`));

            const confirmed = await Swal.fire({
                icon: isActive ? 'question' : 'warning',
                title: `Make ${row.accountCode} ${statusText} for ${u.deptShort(row.deptCmb2Code)}?`,
                html: `This affects <b>${u.esc(u.deptLabel(row))}</b> only — other departments keep their current status.${warnHtml}`,
                showCancelButton: true,
                confirmButtonColor: '#2563eb',
                confirmButtonText: `Yes, make ${statusText}`,
                cancelButtonText: 'Cancel'
            });
            if (!confirmed.isConfirmed) return;

            MappingManage.report.post('/BudgetControl/ToggleMappingActive',
                { MapGlDeptId: mapGlDeptId, IsActive: isActive },
                `${row.accountCode} is now ${statusText}.`);
        },

        async toggleCodeActive(accountCode, isActive) {
            const statusText = isActive ? 'Active' : 'Inactive';
            const warnHtml = isActive
                ? ''
                : MappingManage.report.usageWarnHtml(
                    await MappingManage.report.fetchUsage(`accountCode=${encodeURIComponent(accountCode)}`));

            const confirmed = await Swal.fire({
                icon: isActive ? 'question' : 'warning',
                title: `Make Account Code ${accountCode} ${statusText}?`,
                html: `This will set the account code to <b>${statusText}</b> for <b>all departments</b>, overwriting any per-department setting.<br><span style="font-size:0.85rem;color:#6b7a8f">InActive codes are hidden from the Summary page.</span>${warnHtml}`,
                showCancelButton: true,
                confirmButtonColor: '#2563eb',
                confirmButtonText: `Yes, make ${statusText}`,
                cancelButtonText: 'Cancel'
            });
            if (!confirmed.isConfirmed) return;

            MappingManage.report.post('/BudgetControl/ToggleAccountCodeActive',
                { AccountCode: accountCode, IsActive: isActive },
                `Account Code ${accountCode} is now ${statusText}.`);
        },

        async deleteMapping(id) {
            const warnHtml = MappingManage.report.usageWarnHtml(
                await MappingManage.report.fetchUsage(`mapGlDeptId=${id}`),
                'Deleting the mapping orphans these expense rows. Deactivate it instead if you only want to hide the GL.');

            const confirmed = await Swal.fire({
                icon: 'warning',
                title: 'Delete this mapping?',
                html: `This will completely remove the account code &ndash; department relationship.<br><span style="font-size:0.85rem;color:#6b7a8f">This action cannot be undone.</span>${warnHtml}`,
                showCancelButton: true,
                confirmButtonColor: '#dc2626',
                confirmButtonText: 'Yes, delete it',
                cancelButtonText: 'Cancel'
            });
            if (!confirmed.isConfirmed) return;

            MappingManage.report.post('/BudgetControl/DeleteMapping',
                { MapGlDeptId: id },
                'The mapping has been removed.');
        }
    },

    modal: {
        showCreate() {
            MappingManage.modal.showFormSwal(null);
        },

        showEdit(id) {
            const row = MappingManage.state.rows.find(r => r.mapGlDeptId === id);
            if (!row) return;

            MappingManage.modal.showFormSwal(row);
        },

        async showFormSwal(row) {
            const isEdit = !!row;
            const u = MappingManage.util;
            const deptOptionsHtml = MappingManage.state.departments
                // กรองด้วยชื่อไทยเสมอ — Cmb2NameE ของแผนกผู้บริหารไม่ได้สะกดตายตัว
                .filter(d => !(d.deptName || '').includes('ผู้บริหาร'))
                .map(d => {
                    const abbrev = d.deptCode && d.deptCode.length >= 4 ? d.deptCode.substring(2, 4) : d.deptCode;
                    return `<option value="${u.esc(d.deptCode)}">${u.esc(abbrev)} - ${u.esc(u.deptNameEn(d))}</option>`;
                })
                .join('');
            let tsDept = null;

            const result = await Swal.fire({
                title: isEdit ? 'Edit Mapping' : 'Add New Mapping',
                customClass: {
                    popup: 'mapping-swal-popup',
                    title: 'mapping-swal-title',
                    confirmButton: 'mapping-swal-confirm-btn',
                    cancelButton: 'mapping-swal-cancel-btn'
                },
                html: `
                    <div class="mapping-swal-form">
                        <label class="mapping-swal-label" for="swalAccountCode">Account Code</label>
                        <input type="text" id="swalAccountCode" class="mapping-swal-input" placeholder="e.g. 74800"
                               inputmode="numeric" maxlength="10" autocomplete="off"
                               value="${isEdit ? u.esc(row.accountCode) : ''}">

                        <label class="mapping-swal-label" for="swalSelDept">Department</label>
                        <select id="swalSelDept">
                            ${deptOptionsHtml}
                        </select>

                        <div class="mapping-swal-switch-row">
                            <div class="form-check form-switch m-0">
                                <input class="form-check-input" type="checkbox" role="switch" id="swalIsActive" ${(!isEdit || row.isActive) ? 'checked' : ''}>
                            </div>
                            <div>
                                <label class="form-check-label small fw-bold m-0" for="swalIsActive">Active Status</label>
                                <p class="mapping-swal-hint">InActive account codes will be hidden from the Summary page.</p>
                            </div>
                        </div>
                    </div>
                `,
                didOpen: () => {
                    // Account Code is digits only. Stripping on `input` catches typing, paste and
                    // drag-drop in one place; the caret is put back where the text actually shrank
                    // so cleaning a character mid-code doesn't kick the cursor to the end.
                    const inpCode = document.getElementById('swalAccountCode');
                    inpCode.addEventListener('input', () => {
                        const digits = inpCode.value.replace(/\D/g, '');
                        if (digits === inpCode.value) return;
                        const pos = Math.max(0, (inpCode.selectionStart || 0) - (inpCode.value.length - digits.length));
                        inpCode.value = digits;
                        inpCode.setSelectionRange(pos, pos);
                    });

                    if (isEdit) {
                        document.getElementById('swalSelDept').value = row.deptCmb2Code || '';
                    } else {
                        // A <select> with no blank option auto-selects its first entry, which made
                        // Save go through on a department the user never chose. Clearing the native
                        // selection leaves TomSelect with no item, so it shows its placeholder and
                        // reports '' until a department is picked. (A blank <option> would do the
                        // same to the value, but renders as an empty zero-height item and collapses
                        // the control, so deselecting is the version that keeps the box its size.)
                        document.getElementById('swalSelDept').selectedIndex = -1;
                    }
                    tsDept = new TomSelect('#swalSelDept', {
                        allowEmptyOption: true,
                        placeholder: '-- Select Department --',
                        plugins: ['clear_button'],
                        dropdownParent: 'body'
                    });
                },
                didClose: () => {
                    if (tsDept) {
                        tsDept.destroy();
                        tsDept = null;
                    }
                },
                showCancelButton: true,
                confirmButtonColor: '#2563eb',
                confirmButtonText: 'Save Mapping',
                cancelButtonText: 'Cancel',
                allowOutsideClick: false,
                showLoaderOnConfirm: true,
                preConfirm: async () => {
                    const accountCode = document.getElementById('swalAccountCode').value.trim();
                    const deptCmb2Code = document.getElementById('swalSelDept').value;
                    const isActive = document.getElementById('swalIsActive').checked;

                    if (!accountCode) {
                        Swal.showValidationMessage('Account Code is required');
                        return false;
                    }
                    // Backstop for anything the input handler can't reach (autofill, DevTools edit)
                    if (!/^\d+$/.test(accountCode)) {
                        Swal.showValidationMessage('Account Code must contain numbers only');
                        return false;
                    }
                    if (!deptCmb2Code) {
                        Swal.showValidationMessage('Department is required');
                        return false;
                    }

                    const url = isEdit ? '/BudgetControl/UpdateMapping' : '/BudgetControl/CreateMapping';
                    const payload = {
                        AccountCode: accountCode,
                        DeptCmb2Code: deptCmb2Code,
                        IsActive: isActive
                    };
                    if (isEdit) {
                        payload.MapGlDeptId = row.mapGlDeptId;
                    }

                    try {
                        const resp = await fetch(url, {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': MappingManage.state.token },
                            body: JSON.stringify(payload)
                        });
                        const res = await resp.json();
                        if (!res.success) {
                            Swal.showValidationMessage(res.message || 'Save failed');
                            return false;
                        }
                        return res;
                    } catch (err) {
                        Swal.showValidationMessage('Unable to save the mapping.');
                        return false;
                    }
                }
            });

            if (result.isConfirmed) {
                await Swal.fire({ icon: 'success', title: 'Saved!', text: 'The mapping has been saved.', timer: 1500, showConfirmButton: false });
                location.reload();
            }
        }
    },

    init() {
        MappingManage.filter.apply();
    }
};

// Thin wrappers for the inline onclick handlers in the markup
function showCreateMapping() { MappingManage.modal.showCreate(); }
function showEditMapping(id) { MappingManage.modal.showEdit(id); }
function toggleMappingActive(id, isActive) { MappingManage.report.toggleMappingActive(id, isActive); }
function toggleCodeActive(code, isActive) { MappingManage.report.toggleCodeActive(code, isActive); }
function deleteMapping(id) { MappingManage.report.deleteMapping(id); }

document.addEventListener('DOMContentLoaded', () => MappingManage.init());
