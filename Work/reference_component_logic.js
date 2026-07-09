/*
  REFERENCE FILE — decoded from Sale___PD_Plan_1a__standalone_.html
  This is the interactive logic of the prototype's budget-vs-actual table:
  collapsible sections, Week1-4 / Month tabs, editable plan cells, number/percent/
  baht formatting, plan-vs-actual diff coloring. It was written as a React class
  component using a custom "DCLogic" base class (Claude's internal prototyping
  runtime) — it will NOT run as-is in a normal project. Treat it purely as a
  SPECIFICATION of the behavior/formatting rules to reimplement (in whatever
  stack the target .cshtml project actually uses: vanilla JS, jQuery, etc.)
*/


class Component extends DCLogic {
  state = { tabA: 'm', tabB: 'm', openA: {}, openB: {}, edits: {}, month: 5, year: 2026 };

  componentDidMount() {
    const s = window.PDPLAN_SECTIONS || [];
    const openA = {}, openB = {};
    s.forEach(sec => { openA[sec.id] = true; openB[sec.id] = true; });
    this.setState({ sections: s, openA, openB });
  }

  accent() { return this.props.accent || '#2f6bd8'; }
  showRevised() { return this.props.showRevised !== false; }

  isPct(u) { return u === '%NG' || /%/.test(u || ''); }
  isPrice(u) { return /^(Price|Cost)/.test(u || ''); }
  fmt(v, u) {
    if (v == null || v === '') return '\u2013';
    if (this.isPct(u)) return (v * 100).toFixed(1) + '%';
    if (this.isPrice(u)) { const per = (u.split('/')[1] || ''); return v.toFixed(2) + ' \u0E3F/' + per; }
    return Math.round(v).toLocaleString('en-US');
  }
  fmtInt(v) { if (v == null) return ''; const r = Math.round(v); return (r === 0 ? 0 : r).toLocaleString('en-US'); }
  parseNum(s) { const n = parseFloat(String(s).replace(/[^0-9.\-]/g, '')); return isNaN(n) ? null : n; }
  fmtPct(v) { return (v == null) ? '\u2013' : Math.round(v * 100) + '%'; }
  period(row, tab) { const V = row.values; return tab === 'm' ? V.m : (V['w' + (tab + 1)] || [null, null, null]); }

  tab(v) { return v === 'A' ? this.state.tabA : this.state.tabB; }
  open(v) { return v === 'A' ? this.state.openA : this.state.openB; }
  setTab(v, t) { this.setState(v === 'A' ? { tabA: t } : { tabB: t }); }
  toggle(v, id) {
    const key = v === 'A' ? 'openA' : 'openB';
    const cur = { ...this.state[key] }; cur[id] = !cur[id];
    this.setState({ [key]: cur });
  }
  setEdit(k, val) { const e = { ...this.state.edits }; e[k] = val; this.setState({ edits: e }); }
  planVal(v, row, tab, fld) {
    const base = fld === 'o' ? row.values.planOrg : this.period(row, tab)[0];
    const k = v + ':' + row.r + ':' + fld + ':' + tab;
    const e = this.state.edits[k];
    return { key: k, display: (e != null ? e : this.fmtInt(base)), num: (e != null ? this.parseNum(e) : base) };
  }

  weeks() {
    return [
      { k: 0, label: 'Week 1', range: '1\u20137 Jun' },
      { k: 1, label: 'Week 2', range: '8\u201314 Jun' },
      { k: 2, label: 'Week 3', range: '15\u201321 Jun' },
      { k: 3, label: 'Week 4', range: '22\u201330 Jun' },
      { k: 'm', label: 'Month Total', range: 'Jun 2026' },
    ];
  }
  periodLabel(tab) { const w = this.weeks().find(x => x.k === tab); return w ? w.label + ' \u00B7 ' + w.range : 'Month'; }

  byR() {
    if (this._byR) return this._byR;
    const m = {};
    (this.state.sections || []).forEach(sec => sec.rows.forEach(r => { m[r.r] = r; }));
    this._byR = m; return m;
  }

  // ---------- rendering ----------
  safe(v) {
    try { return this.renderReport(v); }
    catch (e) {
      console.error('renderReport ' + v + ' failed:', e && e.stack || e);
      return React.createElement('pre', { style: { color: '#c0392b', fontSize: '12px', whiteSpace: 'pre-wrap' } }, String(e && e.stack || e));
    }
  }
  renderVals() {
    this._byR = null;
    return { reportA: this.safe('A') };
  }

  loading() {
    const h = React.createElement;
    return h('div', { style: { padding: '60px', textAlign: 'center', color: '#8593a3', fontSize: '14px' } }, 'Loading plan\u2026');
  }

  renderReport(v) {
    const h = React.createElement;
    if (!this.state.sections) return this.loading();
    const dense = v === 'B';
    return h('div', { style: { display: 'flex', flexDirection: 'column', gap: dense ? '16px' : '20px', paddingBottom: '20px' } },
      this.renderControls(v),
      this.renderTabs(v),
      this.renderKpis(v),
      dense ? this.renderGrid(v) : this.renderAccordion(v)
    );
  }

  renderControls(v) {
    const h = React.createElement;
    const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    const sel = {
      appearance: 'none', border: '1px solid #d5dce4', background: '#fff', borderRadius: '9px',
      padding: '9px 30px 9px 13px', fontFamily: "'Poppins',sans-serif", fontWeight: 600, fontSize: '13.5px',
      color: '#1f2d3d', cursor: 'pointer'
    };
    return h('div', { style: { display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '12px' } },
      h('div', { style: { display: 'flex', alignItems: 'center', gap: '10px' } },
        h('span', { style: { fontSize: '12px', fontWeight: 700, letterSpacing: '.06em', color: '#8593a3', textTransform: 'uppercase' } }, 'Period'),
        h('div', { style: { position: 'relative' } },
          h('select', { value: this.state.month, onChange: e => this.setState({ month: +e.target.value }), style: sel },
            months.map((m, i) => h('option', { key: i, value: i }, m))),
          h('span', { style: { position: 'absolute', right: '11px', top: '50%', transform: 'translateY(-50%)', pointerEvents: 'none', color: '#8593a3', fontSize: '10px' } }, '\u25BC')),
        h('div', { style: { position: 'relative' } },
          h('select', { value: this.state.year, onChange: e => this.setState({ year: +e.target.value }), style: sel },
            [2025, 2026, 2027].map(y => h('option', { key: y, value: y }, y))),
          h('span', { style: { position: 'absolute', right: '11px', top: '50%', transform: 'translateY(-50%)', pointerEvents: 'none', color: '#8593a3', fontSize: '10px' } }, '\u25BC'))
      ),
      h('div', { style: { display: 'flex', alignItems: 'center', gap: '16px' } },
        h('div', { style: { display: 'flex', alignItems: 'center', gap: '7px', fontSize: '12.5px', color: '#5f7183' } },
          h('span', { style: { width: '8px', height: '8px', borderRadius: '999px', background: '#12b886', boxShadow: '0 0 0 3px rgba(18,184,134,.18)' } }),
          'Actuals synced from Odoo \u00B7 08 Jul 2026, 09:12'),
        h('button', {
          style: {
            border: 'none', background: this.accent(), color: '#fff', fontFamily: "'Poppins',sans-serif",
            fontWeight: 600, fontSize: '13px', padding: '9px 18px', borderRadius: '9px', cursor: 'pointer',
            boxShadow: '0 4px 12px rgba(47,107,216,.28)'
          }
        }, 'Save Plan')
      )
    );
  }

  renderTabs(v) {
    const h = React.createElement;
    const cur = this.tab(v);
    return h('div', { style: { display: 'flex', gap: '6px', background: '#e4e9ef', padding: '5px', borderRadius: '11px', width: 'fit-content' } },
      this.weeks().map(w => {
        const active = cur === w.k;
        return h('button', {
          key: String(w.k), onClick: () => this.setTab(v, w.k),
          style: {
            border: 'none', cursor: 'pointer', borderRadius: '8px', padding: '8px 16px',
            background: active ? '#fff' : 'transparent',
            boxShadow: active ? '0 2px 6px rgba(20,40,70,.12)' : 'none',
            display: 'flex', flexDirection: 'column', alignItems: 'flex-start', gap: '1px', minWidth: '86px'
          }
        },
          h('span', { style: { fontFamily: "'Poppins',sans-serif", fontWeight: 600, fontSize: '13px', color: active ? '#1f2d3d' : '#5f7183' } }, w.label),
          h('span', { style: { fontSize: '11px', color: active ? this.accent() : '#93a1b0' } }, w.range)
        );
      })
    );
  }

  attain(plan, actual) {
    if (plan == null || actual == null || plan === 0) return null;
    return actual / plan;
  }
  toneColor(good) { return good ? '#0f9d76' : '#d98324'; }

  renderKpis(v) {
    const h = React.createElement;
    const tab = this.tab(v);
    const byR = this.byR();
    const defs = [
      { r: 13, label: 'Sales', sub: 'Baht', kind: 'val' },
      { r: 12, label: 'Sales', sub: 'Pieces', kind: 'val' },
      { r: 57, label: 'PD Net Output', sub: 'Pieces', kind: 'val' },
      { r: 54, label: 'Total NG / FM', sub: '% of output', kind: 'pct', inverse: true },
      { r: 102, label: 'Ending Inventory', sub: '% of sale plan', kind: 'pct' },
      { r: 64, label: 'Material Cost', sub: '% of selling price', kind: 'pct', inverse: true },
    ];
    return h('div', { style: { display: 'grid', gridTemplateColumns: 'repeat(6,1fr)', gap: '12px' } },
      defs.map(d => {
        const row = byR[d.r];
        const p = row ? this.period(row, tab) : [null, null, null];
        const unit = row ? row.unit : '';
        const pf = x => x == null ? '\u2013' : (x * 100).toFixed(1) + '%';
        const main = d.kind === 'pct' ? pf(p[1]) : this.fmt(p[1], unit);
        let badge = null, bt = '#8593a3', planTxt = null;
        if (d.kind === 'val') {
          if (p[0] != null) planTxt = 'Plan ' + this.fmt(p[0], unit);
          const a = this.attain(p[0], p[1]);
          if (a != null) { const good = a >= 0.98; bt = this.toneColor(good); badge = (good ? '\u25B2 ' : '\u25BC ') + Math.round(a * 100) + '%'; }
        } else {
          if (p[0] != null) planTxt = 'Target ' + pf(p[0]);
          if (p[0] != null && p[1] != null) {
            const good = d.inverse ? (p[1] <= p[0]) : (p[1] >= p[0]);
            bt = this.toneColor(good);
            badge = (p[1] >= p[0] ? '\u25B2' : '\u25BC') + ' vs ' + pf(p[0]);
          }
        }
        return h('div', {
          key: d.r,
          style: {
            background: '#fff', border: '1px solid #e3e8ee', borderRadius: '13px', padding: '14px 15px',
            display: 'flex', flexDirection: 'column', gap: '7px', boxShadow: '0 1px 2px rgba(20,40,70,.04)'
          }
        },
          h('div', { style: { display: 'flex', flexDirection: 'column' } },
            h('span', { style: { fontFamily: "'Poppins',sans-serif", fontWeight: 600, fontSize: '12.5px', color: '#5f7183' } }, d.label),
            h('span', { style: { fontSize: '10.5px', color: '#9aa7b5', textTransform: 'uppercase', letterSpacing: '.04em' } }, d.sub)),
          h('div', { className: 'pd-num', style: { fontFamily: "'Poppins',sans-serif", fontWeight: 700, fontSize: '21px', color: '#1f2d3d', lineHeight: 1 } }, main),
          h('div', { style: { display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' } },
            badge ? h('span', { style: { fontSize: '11.5px', fontWeight: 700, color: bt } }, badge) : null,
            planTxt ? h('span', { style: { fontSize: '11.5px', color: '#93a1b0' }, className: 'pd-num' }, planTxt) : null
          )
        );
      })
    );
  }

  rowTint(row) {
    if (row.color === 'ng') return '#c0392b';
    if (row.color === 'baht') return this.accent();
    return '#334155';
  }

  cellInput(v, row, tab, fld, tint) {
    const h = React.createElement;
    const pv = this.planVal(v, row, tab, fld);
    return h('input', {
      className: 'pd-in pd-num', type: 'text', value: pv.display,
      onChange: e => this.setEdit(pv.key, e.target.value),
      style: {
        width: '100%', border: '1px solid #dbe2ea', borderRadius: '6px', padding: '5px 7px',
        textAlign: 'right', fontSize: '12.5px', color: tint, background: '#f8fafc', fontWeight: 500
      }
    });
  }

  // build header (returns thead element)
  thead(v, sticky) {
    const h = React.createElement;
    const rev = this.showRevised();
    const tab = this.tab(v);
    const thBase = { padding: '8px 10px', fontFamily: "'Poppins',sans-serif", fontWeight: 600, fontSize: '11.5px', color: '#5f7183', background: '#f1f4f8', borderBottom: '1px solid #dde4ec', whiteSpace: 'nowrap' };
    const stick = sticky ? { position: 'sticky', top: 0, zIndex: 3 } : {};
    const num = { textAlign: 'right' };
    const grp = { textAlign: 'center', borderLeft: '1px solid #dde4ec', color: '#1f2d3d' };
    return h('thead', null,
      h('tr', null,
        h('th', { style: { ...thBase, ...stick, textAlign: 'left', left: 0, zIndex: 4, minWidth: '230px' }, rowSpan: 2 }, 'Description'),
        h('th', { style: { ...thBase, ...stick, textAlign: 'left', zIndex: 4 }, rowSpan: 2 }, 'Unit'),
        rev ? h('th', { style: { ...thBase, ...stick, ...grp }, colSpan: 3 }, 'Before Revised (27/05)') : null,
        h('th', { style: { ...thBase, ...stick, ...grp }, colSpan: 3 }, this.periodLabel(tab))
      ),
      h('tr', null,
        rev ? h('th', { style: { ...thBase, ...stick, ...num, borderLeft: '1px solid #dde4ec' } }, 'Org Plan') : null,
        rev ? h('th', { style: { ...thBase, ...stick, ...num } }, '\u0394') : null,
        rev ? h('th', { style: { ...thBase, ...stick, ...num } }, '%') : null,
        h('th', { style: { ...thBase, ...stick, ...num, borderLeft: '1px solid #dde4ec' } }, 'Plan'),
        h('th', { style: { ...thBase, ...stick, ...num, color: '#0f8a5f' } }, 'Actual'),
        h('th', { style: { ...thBase, ...stick, ...num } }, '% Plan')
      )
    );
  }

  dataRow(v, row, tab, dense) {
    const h = React.createElement;
    const rev = this.showRevised();
    const tint = this.rowTint(row);
    const editable = !this.isPct(row.unit) && !this.isPrice(row.unit);
    const hasVal = row.values.planOrg != null || this.period(row, tab).some(x => x != null);
    const isTotal = row.kind === 'total';
    const isMetric = row.kind === 'metric';
    const labelTxt = row.label || row.unit;
    const muted = !row.label;
    const py = dense ? '4px' : '7px';
    const td = { padding: py + ' 10px', borderBottom: '1px solid #eef2f6', fontSize: dense ? '12px' : '12.5px' };
    const numTd = { ...td, textAlign: 'right', fontFamily: "'IBM Plex Mono',monospace", color: tint };
    const per = this.period(row, tab);
    const planNum = editable && per[0] != null ? this.planVal(v, row, tab, 'p').num : per[0];
    const actual = per[1];
    let pct = per[2];
    if (planNum && actual != null) pct = actual / planNum;
    const bg = isTotal ? '#f6f8fb' : (isMetric ? '#fafbfd' : '#fff');
    const fw = (isTotal || isMetric) ? 700 : 500;

    const revCells = rev ? [
      h('td', { key: 'o', style: { ...numTd, borderLeft: '1px solid #eef2f6' } },
        (editable && row.values.planOrg != null) ? this.cellInput(v, row, tab, 'o', tint) : this.fmt(row.values.planOrg, row.unit)),
      h('td', { key: 'd', style: { ...numTd, color: (row.values.diff < 0 ? '#c0392b' : '#5f7183') } }, row.values.diff != null ? this.fmtInt(row.values.diff) : '\u2013'),
      h('td', { key: 'dp', style: { ...numTd, color: (row.values.diffPct < 0 ? '#c0392b' : '#5f7183') } }, this.fmtPct(row.values.diffPct))
    ] : [];

    let pctColor = '#8593a3';
    if (pct != null && !this.isPct(row.unit) && !this.isPrice(row.unit) && per[0] != null) {
      pctColor = pct >= 0.98 ? '#0f9d76' : '#d98324';
    }

    return h('tr', { key: row.r, style: { background: bg } },
      h('td', { style: { ...td, textAlign: 'left', paddingLeft: (10 + (row.indent + (muted ? 1 : 0)) * 14) + 'px', fontWeight: fw, color: muted ? '#93a1b0' : (row.color === 'ng' ? '#c0392b' : '#1f2d3d'), position: 'sticky', left: 0, background: bg, whiteSpace: dense ? 'nowrap' : 'normal', minWidth: '230px' } }, labelTxt),
      h('td', { style: { ...td, textAlign: 'left', color: '#93a1b0', fontSize: '11px' } }, row.unit),
      ...revCells,
      h('td', { style: { ...numTd, borderLeft: '1px solid #eef2f6' } },
        (editable && per[0] != null) ? this.cellInput(v, row, tab, 'p', tint) : (per[0] != null ? this.fmt(per[0], row.unit) : '\u2013')),
      h('td', { style: { ...numTd, color: actual != null ? '#0f8a5f' : '#c3ccd6', fontWeight: 600 } }, actual != null ? this.fmt(actual, row.unit) : '\u2013'),
      h('td', { style: { ...numTd, color: pctColor, fontWeight: 700 } }, (per[0] != null || per[1] != null) ? this.fmtPct(pct) : '\u2013')
    );
  }

  subRow(v, row, dense, cols) {
    const h = React.createElement;
    return h('tr', { key: row.r },
      h('td', { colSpan: cols, style: { padding: (dense ? '6px' : '9px') + ' 10px', background: '#eaf1fb', borderBottom: '1px solid #d7e2f2', borderTop: '1px solid #d7e2f2', fontFamily: "'Poppins',sans-serif", fontWeight: 700, fontSize: '12.5px', color: this.accent(), position: 'sticky', left: 0 } }, row.label)
    );
  }

  colsCount() { return 2 + (this.showRevised() ? 3 : 0) + 3; }

  renderRows(v, rows, dense) {
    const tab = this.tab(v);
    const cols = this.colsCount();
    return rows.map(r => r.kind === 'sub' ? this.subRow(v, r, dense, cols) : this.dataRow(v, r, tab, dense));
  }

  // Variant A: accordion of cards
  renderAccordion(v) {
    const h = React.createElement;
    const open = this.open(v);
    return h('div', { style: { display: 'flex', flexDirection: 'column', gap: '14px' } },
      this.state.sections.map(sec => {
        const isOpen = open[sec.id];
        return h('div', { key: sec.id, style: { background: '#fff', border: '1px solid #e3e8ee', borderRadius: '13px', overflow: 'hidden', boxShadow: '0 1px 2px rgba(20,40,70,.04)' } },
          h('button', {
            onClick: () => this.toggle(v, sec.id),
            style: { width: '100%', border: 'none', background: isOpen ? '#f7f9fc' : '#fff', cursor: 'pointer', display: 'flex', alignItems: 'center', gap: '12px', padding: '14px 18px', textAlign: 'left', borderBottom: isOpen ? '1px solid #eef2f6' : 'none' }
          },
            h('span', { style: { width: '26px', height: '26px', borderRadius: '7px', background: this.accent(), color: '#fff', display: 'flex', alignItems: 'center', justifyContent: 'center', fontFamily: "'Poppins',sans-serif", fontWeight: 700, fontSize: '12px' } }, sec.title.match(/^\d/)[0]),
            h('span', { style: { flex: 1, fontFamily: "'Poppins',sans-serif", fontWeight: 700, fontSize: '15px', color: '#1f2d3d' } }, sec.title),
            h('span', { style: { color: '#8593a3', fontSize: '12px', transform: isOpen ? 'rotate(180deg)' : 'none', transition: 'transform .15s' } }, '\u25BC')
          ),
          isOpen ? h('div', { style: { overflowX: 'auto' } },
            h('table', { style: { width: '100%', borderCollapse: 'collapse' } },
              this.thead(v, false),
              h('tbody', null, this.renderRows(v, sec.rows, false))
            )
          ) : null
        );
      })
    );
  }

  // Variant B: one continuous worksheet grid with collapsible group headers
  renderGrid(v) {
    const h = React.createElement;
    const open = this.open(v);
    const cols = this.colsCount();
    const body = [];
    this.state.sections.forEach(sec => {
      const isOpen = open[sec.id];
      body.push(h('tr', { key: 'sec-' + sec.id },
        h('td', {
          colSpan: cols, onClick: () => this.toggle(v, sec.id),
          style: { cursor: 'pointer', padding: '9px 12px', background: '#eef3fa', borderTop: '2px solid #cdd9e8', borderBottom: '1px solid #cdd9e8', position: 'sticky', left: 0 }
        },
          h('div', { style: { display: 'flex', alignItems: 'center', gap: '9px' } },
            h('span', { style: { color: this.accent(), fontSize: '11px', transform: isOpen ? 'none' : 'rotate(-90deg)', transition: 'transform .15s' } }, '\u25BC'),
            h('span', { style: { fontFamily: "'Poppins',sans-serif", fontWeight: 700, fontSize: '13.5px', color: '#12324c' } }, sec.title)))
      ));
      if (isOpen) this.renderRows(v, sec.rows, true).forEach(r => body.push(r));
    });
    return h('div', { style: { background: '#fff', border: '1px solid #e3e8ee', borderRadius: '13px', overflow: 'hidden', boxShadow: '0 1px 2px rgba(20,40,70,.04)' } },
      h('div', { style: { maxHeight: '620px', overflow: 'auto' } },
        h('table', { style: { width: '100%', borderCollapse: 'collapse' } },
          this.thead(v, true),
          h('tbody', null, body)
        )
      )
    );
  }
}
