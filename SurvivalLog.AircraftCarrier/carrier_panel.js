(function () {
  if (window.__AcPanelInstalled) return;
  window.__AcPanelInstalled = true;

  var CSS = [
    '#__ac_overlay{position:fixed;inset:0;z-index:2147483000;display:flex;align-items:center;justify-content:center;',
    'background:rgba(4,10,16,.58);font-family:"Microsoft YaHei","Noto Sans SC","Segoe UI",sans-serif;color:#e6f1f6;user-select:none;animation:__acFade .14s ease-out;}',
    '@keyframes __acFade{from{opacity:0}to{opacity:1}}',
    '#__ac_overlay *,#__ac_popover *{box-sizing:border-box;font-family:inherit;}',
    '#__ac_card{width:696px;max-width:95vw;background:linear-gradient(168deg,rgba(24,36,48,.97) 0%,rgba(11,18,25,.985) 100%);',
    'border:1px solid rgba(255,255,255,.18);border-radius:9px;box-shadow:0 18px 46px rgba(0,0,0,.80),inset 0 1px 0 rgba(255,255,255,.14);overflow:hidden;}',
    '.__ac_tb{height:36px;display:flex;align-items:center;padding:0 12px;border-bottom:1px solid rgba(255,255,255,.12);gap:7px;background:linear-gradient(180deg,rgba(255,255,255,.04),transparent);}',
    '.__ac_bar{width:3px;height:14px;border-radius:2px;background:#f0b354;box-shadow:0 0 6px rgba(240,179,84,.75);flex-shrink:0;}',
    '.__ac_title{font-size:13.5px;font-weight:700;letter-spacing:.5px;color:#f0b354;}',
    '.__ac_crumb{font-size:11px;color:#8fa5b0;}',
    '.__ac_lv{margin-left:2px;padding:1px 6px;border-radius:4px;font-size:10.5px;font-weight:700;color:#ffe08a;background:rgba(240,179,84,.16);border:1px solid rgba(240,179,84,.48);}',
    '.__ac_btn_back{height:22px;padding:0 8px;border-radius:5px;border:1px solid rgba(255,255,255,.16);background:linear-gradient(180deg,rgba(44,62,78,.65),rgba(20,30,40,.7));color:#e6f1f6;font-size:11px;cursor:pointer;}',
    '.__ac_btn_back:hover{border-color:rgba(240,179,84,.55);color:#ffe08a;}',
    '.__ac_close{margin-left:auto;width:22px;height:22px;padding:0;border-radius:5px;border:1px solid rgba(255,255,255,.10);background:transparent;color:#8fa5b0;font-size:14px;cursor:pointer;display:flex;align-items:center;justify-content:center;}',
    '.__ac_close:hover{color:#f0b354;border-color:rgba(240,179,84,.5);background:rgba(240,179,84,.10);}',
    '.__ac_nav{display:grid;grid-template-columns:repeat(3,1fr);gap:6px;padding:8px 12px 0;}',
    '.__ac_nav_btn{height:28px;border-radius:6px;border:1px solid rgba(255,255,255,.12);background:rgba(16,26,36,.86);color:#9fb4bf;font-size:11.5px;font-weight:700;cursor:pointer;}',
    '.__ac_nav_btn:hover{border-color:rgba(240,179,84,.45);color:#e6f1f6;}',
    '.__ac_nav_btn.active{border-color:#f0b354;color:#ffe08a;background:linear-gradient(180deg,rgba(240,179,84,.24),rgba(138,95,34,.14));}',
    '.__ac_body{padding:9px 12px 12px;display:flex;flex-direction:column;gap:8px;}',
    '.__ac_summary{display:grid;grid-template-columns:repeat(4,1fr);gap:7px;}',
    '.__ac_kpi{background:linear-gradient(180deg,rgba(17,32,45,.92),rgba(9,16,24,.95));border:1px solid rgba(255,255,255,.10);border-radius:6px;padding:6px 8px;}',
    '.__ac_kpi_lb{font-size:10px;color:#8fa5b0;letter-spacing:.2px;margin-bottom:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}',
    '.__ac_kpi_val{font-size:12px;font-weight:700;color:#fcfcfc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}',
    '.__ac_kpi_val.gold{color:#f0b354;}.__ac_kpi_val.cyan{color:#6ee7ff;}.__ac_kpi_val.red{color:#ff8a80;}',
    '.__ac_armory{background:rgba(7,13,20,.78);border:1px solid rgba(255,255,255,.12);border-radius:7px;padding:8px 9px;display:flex;flex-direction:column;gap:7px;}',
    '.__ac_arm_hd{display:flex;align-items:center;justify-content:space-between;gap:8px;}',
    '.__ac_arm_t{font-size:12px;font-weight:700;color:#f0b354;display:flex;align-items:center;gap:6px;}',
    '.__ac_arm_sub{font-size:10.5px;color:#8fa5b0;font-weight:400;}',
    '.__ac_arm_all{height:22px;padding:0 10px;border-radius:4px;border:1px solid rgba(110,231,255,.55);cursor:pointer;background:linear-gradient(180deg,rgba(24,104,128,.65),rgba(14,58,76,.78));color:#d8f8ff;font-size:11px;font-weight:700;}',
    '.__ac_arm_all:hover:not(:disabled){filter:brightness(1.16);border-color:#6ee7ff;}',
    '.__ac_arm_all:disabled{opacity:.42;cursor:not-allowed;border-color:rgba(255,255,255,.12);color:#7c8f99;background:rgba(30,40,48,.5);}',
    '.__ac_arm_grid{display:grid;grid-template-columns:repeat(4,1fr);gap:7px;}',
    '.__ac_slot{background:linear-gradient(180deg,rgba(22,34,46,.92),rgba(11,18,26,.96));border:1px solid rgba(255,255,255,.12);border-radius:6px;padding:7px;display:flex;flex-direction:column;gap:5px;}',
    '.__ac_slot.empty{border-color:rgba(224,85,85,.42);}',
    '.__ac_slot_top{display:flex;align-items:center;gap:7px;}',
    '.__ac_slot_ico{width:36px;height:36px;border-radius:5px;border:1px solid rgba(255,255,255,.15);background:rgba(5,10,16,.85);flex-shrink:0;display:flex;align-items:center;justify-content:center;overflow:hidden;}',
    '.__ac_slot_ico img{width:32px;height:32px;object-fit:contain;display:block;}',
    '.__ac_slot_info{min-width:0;flex:1;display:flex;flex-direction:column;gap:1px;}',
    '.__ac_slot_nm{font-size:11.5px;font-weight:700;color:#fcfcfc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}',
    '.__ac_slot_spec{font-size:9.5px;color:#8fa5b0;}',
    '.__ac_slot_cnt{display:flex;align-items:center;justify-content:space-between;font-size:9.5px;font-family:Consolas,monospace;white-space:nowrap;gap:3px;}',
    '.__ac_slot_stk{font-weight:700;color:#e6f1f6;}.__ac_slot_stk.zero{color:#ff8a80;}',
    '.__ac_slot_bag{font-size:10px;color:#9fb4bf;}.__ac_slot_bag.has{color:#8ef2b5;}',
    '.__ac_slot_btns{display:grid;grid-template-columns:1fr 1fr 1fr;gap:4px;}',
    '.__ac_sbtn{height:21px;padding:0;border-radius:4px;border:1px solid rgba(255,255,255,.14);background:rgba(30,44,58,.85);color:#dcebf2;font-size:10.5px;font-weight:700;cursor:pointer;}',
    '.__ac_sbtn.dep{border-color:rgba(142,242,181,.45);color:#9bf7be;background:rgba(28,84,56,.45);}',
    '.__ac_sbtn.wth{border-color:rgba(240,179,84,.42);color:#ffd88c;background:rgba(92,62,20,.38);}',
    '.__ac_sbtn:hover:not(:disabled){filter:brightness(1.18);}',
    '.__ac_sbtn:disabled{opacity:.36;cursor:not-allowed;border-color:rgba(255,255,255,.08);color:#758791;background:rgba(20,28,36,.5);}',
    '.__ac_rep_row{display:grid;grid-template-columns:1.15fr 1fr;gap:8px;align-items:stretch;}',
    '.__ac_rep_info{background:linear-gradient(180deg,rgba(18,30,42,.92),rgba(10,16,24,.96));border:1px solid rgba(255,255,255,.10);border-radius:6px;padding:8px 10px;display:flex;flex-direction:column;justify-content:space-between;gap:6px;}',
    '.__ac_rep_st{font-size:11px;color:#b7ccd6;line-height:1.45;}',
    '.__ac_toggle{height:24px;padding:0 10px;border-radius:4px;border:1px solid rgba(142,242,181,.5);background:rgba(32,96,62,.5);color:#a6f7c6;font-size:11px;font-weight:700;cursor:pointer;}',
    '.__ac_toggle.off{border-color:rgba(255,138,128,.45);background:rgba(100,34,34,.42);color:#ffb0a8;}',
    '.__ac_toggle:disabled{opacity:.4;cursor:not-allowed;}',
    '.__ac_grid{display:grid;grid-template-columns:repeat(4,1fr);gap:7px;}',
    '.__ac_pad{display:flex;flex-direction:column;gap:4px;padding:7px 8px;border-radius:6px;text-align:left;background:linear-gradient(180deg,rgba(28,42,56,.88),rgba(14,22,30,.95));border:1px solid rgba(255,255,255,.12);color:#e6f1f6;cursor:pointer;}',
    '.__ac_pad:hover:not(:disabled){border-color:rgba(240,179,84,.65);background:linear-gradient(180deg,rgba(38,56,74,.95),rgba(18,28,38,.98));}',
    '.__ac_pad:disabled{opacity:.50;cursor:not-allowed;background:rgba(12,18,24,.75);}',
    '.__ac_pad_top{display:flex;align-items:center;justify-content:space-between;gap:4px;}',
    '.__ac_pad_id{font-size:11.5px;font-weight:700;color:#fcfcfc;}',
    '.__ac_chip{padding:1px 5px;border-radius:3px;font-size:9.5px;font-weight:600;border:1px solid rgba(255,255,255,.14);color:#b7ccd6;background:rgba(0,0,0,.3);white-space:nowrap;}',
    '.__ac_chip.ok{color:#8ef2b5;border-color:rgba(142,242,181,.4);background:rgba(46,125,82,.22);}',
    '.__ac_chip.cyan{color:#6ee7ff;border-color:rgba(110,231,255,.42);background:rgba(22,102,128,.24);}',
    '.__ac_chip.amber{color:#ffd06b;border-color:rgba(240,179,84,.48);background:rgba(138,95,34,.26);}',
    '.__ac_chip.red{color:#ff9494;border-color:rgba(224,85,85,.5);background:rgba(128,32,32,.26);}',
    '.__ac_pad_meta{display:flex;align-items:center;justify-content:space-between;font-size:10.5px;color:#9fb4bf;}',
    '.__ac_ammo_bar{width:100%;height:4px;border-radius:2px;background:rgba(0,0,0,.55);overflow:hidden;}',
    '.__ac_ammo_fill{height:100%;border-radius:2px;background:linear-gradient(90deg,#1d8ea8,#56e6ff);transition:width .16s;}',
    '.__ac_ammo_fill.mid{background:linear-gradient(90deg,#9c6b1c,#f0b354);}.__ac_ammo_fill.low{background:linear-gradient(90deg,#9e2c2c,#ff5e5e);}',
    '.__ac_tech_list{display:flex;flex-direction:column;gap:6px;}',
    '.__ac_tech{display:flex;align-items:center;justify-content:space-between;gap:10px;padding:7px 9px;border-radius:6px;background:linear-gradient(180deg,rgba(20,33,46,.92),rgba(10,17,24,.96));border:1px solid rgba(255,255,255,.11);}',
    '.__ac_tech_l{flex:1;min-width:0;display:flex;flex-direction:column;gap:2px;}',
    '.__ac_tech_hd{display:flex;align-items:center;gap:6px;font-size:12px;font-weight:700;color:#fcfcfc;}',
    '.__ac_tech_cur{font-size:10.5px;color:#9fb4bf;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}',
    '.__ac_tech_nxt{font-size:10.5px;color:#7bd88a;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;}',
    '.__ac_tech_r{display:flex;align-items:center;gap:6px;flex-shrink:0;}',
    '.__ac_tabs{display:grid;grid-template-columns:repeat(3,1fr);gap:7px;}',
    '.__ac_tab{padding:7px 9px;border-radius:6px;border:1px solid rgba(255,255,255,.12);cursor:pointer;text-align:left;background:linear-gradient(180deg,rgba(26,38,50,.82),rgba(13,20,27,.94));color:#b7ccd6;display:flex;flex-direction:column;gap:2px;}',
    '.__ac_tab:hover{border-color:rgba(240,179,84,.45);color:#fcfcfc;}',
    '.__ac_tab.active{border-color:#f0b354;background:linear-gradient(180deg,rgba(240,179,84,.22),rgba(138,95,34,.12));color:#fcfcfc;box-shadow:inset 0 0 10px rgba(240,179,84,.18);}',
    '.__ac_tab_name{font-size:12px;font-weight:700;display:flex;align-items:center;justify-content:space-between;}',
    '.__ac_tab_sub{font-size:10px;color:#8fa5b0;}',
    '.__ac_stats{display:grid;grid-template-columns:repeat(4,1fr);gap:7px;}',
    '.__ac_stat{background:linear-gradient(180deg,rgba(17,32,45,.92),rgba(9,16,24,.95));border:1px solid rgba(255,255,255,.10);border-radius:6px;padding:7px 9px;}',
    '.__ac_stat_v{font-size:14px;font-weight:700;color:#fcfcfc;font-family:Consolas,monospace;}',
    '.__ac_stat_d{font-size:10.5px;color:#7bd88a;margin-top:1px;font-weight:600;}',
    '.__ac_footer{display:flex;align-items:center;justify-content:space-between;gap:10px;padding:8px 10px;border-radius:6px;background:rgba(6,11,16,.72);border:1px solid rgba(255,255,255,.10);}',
    '.__ac_costs{display:flex;flex-wrap:wrap;gap:4px;align-items:center;flex:1;min-width:0;}',
    '.__ac_cost_chip{padding:2px 6px;border-radius:4px;font-size:10.5px;font-weight:600;border:1px solid rgba(255,255,255,.12);background:rgba(20,28,36,.85);white-space:nowrap;}',
    '.__ac_cost_chip.ok{color:#8ef2b5;border-color:rgba(142,242,181,.38);}.__ac_cost_chip.miss{color:#ff8a80;border-color:rgba(255,138,128,.42);}',
    '.__ac_cta{height:26px;padding:0 12px;border-radius:5px;border:1px solid rgba(255,212,120,.72);cursor:pointer;flex-shrink:0;background:linear-gradient(180deg,#e09f3e 0%,#a96f1d 100%);color:#141008;font-size:11.5px;font-weight:800;}',
    '.__ac_cta:hover:not(:disabled){filter:brightness(1.12);}',
    '.__ac_cta:disabled{background:rgba(50,60,70,.65);border-color:rgba(255,255,255,.12);color:#7c8f99;cursor:not-allowed;}',
    '#__ac_popover{position:fixed;z-index:2147482990;width:162px;padding:4px 6px;border-radius:6px;background:linear-gradient(168deg,rgba(24,36,48,.97),rgba(11,18,25,.99));border:1px solid rgba(240,179,84,.68);box-shadow:0 8px 20px rgba(0,0,0,.78);font-family:"Microsoft YaHei","Noto Sans SC","Segoe UI",sans-serif;color:#e6f1f6;transform:translate(-50%,-115%);}',
    '.__ac_pop_hd{display:flex;align-items:center;justify-content:space-between;gap:4px;padding:1px 2px 4px;border-bottom:1px solid rgba(255,255,255,.10);margin-bottom:4px;font-size:10.5px;font-weight:700;color:#f0b354;white-space:nowrap;}',
    '.__ac_pop_row{display:grid;grid-template-columns:1fr 1fr;gap:4px;}',
    '.__ac_pop_btn{width:100%;height:22px;padding:0 5px;border-radius:4px;border:1px solid rgba(255,255,255,.14);background:linear-gradient(180deg,rgba(40,56,72,.85),rgba(18,28,38,.92));color:#e6f1f6;font-size:10.5px;font-weight:600;cursor:pointer;text-align:center;white-space:nowrap;}',
    '.__ac_pop_btn.pri{border-color:rgba(240,179,84,.65);color:#ffe08a;background:linear-gradient(180deg,rgba(176,120,38,.48),rgba(98,64,20,.58));}',
    '.__ac_pop_btn:hover{filter:brightness(1.18);border-color:#f0b354;}'
  ].join('');

  var hostDoc = null, overlay = null, popover = null;
  var lastModalKey = '', lastPopKey = '', lastSendTs = 0;
  var activeTab = 'fleet', lastData = null;

  function findHostDoc() {
    var fs = document.querySelectorAll('#iframe-container iframe');
    var preferred = null, fallback = null;
    for (var i = 0; i < fs.length; i++) {
      var f = fs[i], d = null, id = f.id || '', path = '';
      try { d = f.contentDocument; } catch (e) {}
      if (!d || !d.body) continue;
      try { path = d.location.pathname || ''; } catch (e) {}
      if (id === 'CoreUI0' || path.indexOf('/CoreUI0') !== -1) return d;
      if (!preferred && (id === 'CoreUI1' || path.indexOf('/CoreUI1') !== -1)) preferred = d;
      if (!fallback && path.indexOf('UI/') !== -1) fallback = d;
    }
    return preferred || fallback || document;
  }

  function ensureStyle(doc) {
    if (doc.getElementById('__ac_style')) return;
    var st = doc.createElement('style'); st.id = '__ac_style'; st.textContent = CSS;
    (doc.head || doc.documentElement).appendChild(st);
  }

  function send(obj) { try { if (window.vuplex && window.vuplex.postMessage) window.vuplex.postMessage('__ACUI__:' + JSON.stringify(obj)); } catch (e) {} }
  function sendOnce(obj) { var now = Date.now(); if (now - lastSendTs < 160) return; lastSendTs = now; send(obj); }
  function esc(s) { return String(s == null ? '' : s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); }

  function wireKey(doc) {
    if (doc.__acKeyWired) return;
    doc.__acKeyWired = true;
    doc.addEventListener('keydown', function (e) { if (e.key === 'Escape' && (overlay || popover)) send({ cmd: overlay ? 'close' : 'dismiss' }); });
  }

  function ensureOverlay() {
    var targetDoc = findHostDoc();
    if (overlay && hostDoc === targetDoc && targetDoc.body.contains(overlay)) return overlay;
    closeOverlay();
    hostDoc = targetDoc; ensureStyle(hostDoc); wireKey(hostDoc);
    overlay = hostDoc.createElement('div');
    overlay.id = '__ac_overlay'; overlay.className = 'unity-interactive'; overlay.setAttribute('data-interactive', '');
    overlay.addEventListener('pointerdown', function (e) { if (e.target === overlay) { e.stopPropagation(); e.preventDefault(); sendOnce({ cmd: 'close' }); } });
    hostDoc.body.appendChild(overlay); lastModalKey = '';
    return overlay;
  }

  function ensurePopover() {
    var targetDoc = findHostDoc();
    if (popover && hostDoc === targetDoc && targetDoc.body.contains(popover)) return popover;
    closePopover();
    hostDoc = targetDoc; ensureStyle(hostDoc); wireKey(hostDoc);
    popover = hostDoc.createElement('div');
    popover.id = '__ac_popover'; popover.className = 'unity-interactive'; popover.setAttribute('data-interactive', '');
    popover.addEventListener('pointerdown', function (e) { e.stopPropagation(); });
    hostDoc.body.appendChild(popover); lastPopKey = '';
    return popover;
  }

  function closeOverlay() { if (overlay && overlay.parentNode) try { overlay.parentNode.removeChild(overlay); } catch (e) {} overlay = null; lastModalKey = ''; }
  function closePopover() { if (popover && popover.parentNode) try { popover.parentNode.removeChild(popover); } catch (e) {} popover = null; lastPopKey = ''; }

  function stateChipClass(st) {
    if (st === '交战中' || st === '垂直起飞') return 'amber';
    if (st === '返航中' || st === '降落中' || st === '弹药耗尽' || st === '停电待机') return 'red';
    if (st === '自动补弹' || st === '补弹充能') return 'cyan';
    return 'ok';
  }
  function ammoFillClass(pct) { return pct <= 20 ? 'low' : (pct <= 60 ? 'mid' : ''); }

  function renderCosts(costs) {
    if (!costs || !costs.length) return '<span class="__ac_chip ok">已满级</span>';
    return costs.map(function (c) {
      return '<span class="__ac_cost_chip ' + (c.have >= c.need ? 'ok' : 'miss') + '">' + esc(c.name) + ' ' + c.have + '/' + c.need + '</span>';
    }).join('');
  }
  function costSig(costs) { return (!costs || !costs.length) ? 'MAX' : costs.map(function (c) { return c.id + ':' + c.have + '/' + c.need; }).join(','); }

  function modalStructKey(d) {
    if (d.view === 'drone') {
      var dr = d.drone;
      var bs = dr.branches.map(function (b) { return b.type + ':' + b.lv; }).join(',');
      return 'D|' + dr.pad + '|' + dr.ammo + '|' + dr.ammoLv + '|' + dr.dmg + '|' + dr.maxAmmo + '|' + bs + '|' + (dr.canUpgrade ? 1 : 0) + '|' + costSig(dr.costs);
    }
    var head = 'C|' + activeTab + '|' + d.level + '|' + d.activePads + '|' + d.armorRedPct + '|' + (d.powered ? 1 : 0) + '|' + d.standbyPower + '|' + d.peakPower + '|' + (d.canUpgrade ? 1 : 0) + '|' + costSig(d.costs);
    if (activeTab === 'fleet') {
      var ps = d.pads.map(function (p) { return p.idx + ':' + (p.unlocked ? 1 : 0) + ':' + p.ammoName + ':' + p.ammoLv + ':' + p.maxAmmo; }).join(',');
      return head + '|F|' + d.vlsDmg + '|' + d.detRange + '|' + ps;
    }
    if (activeTab === 'supply') {
      var as = (d.armory || []).map(function (a) { return a.slot + ':' + a.stock + '/' + a.cap + '/' + a.bagHave + ':' + (a.canDeposit ? 1 : 0) + (a.canWithdraw ? 1 : 0); }).join(',');
      var r = d.repair || {};
      return head + '|S|' + as + '|R|' + r.stock + '/' + r.cap + '/' + r.bagUnits + '/' + r.techLv + '/' + (r.enabled ? 1 : 0);
    }
    var ts = (d.techs || []).map(function (t) { return t.id + ':' + t.lv + ':' + (t.canUpgrade ? 1 : 0) + ':' + costSig(t.costs); }).join(',');
    return head + '|T|' + ts;
  }

  function formatVlsKpi(d) {
    if (!d.vlsUnlocked) return 'Lv3解锁 · 存 ' + d.vlsStock + '/' + d.vlsMaxStock;
    var suffix = d.vlsLoadMin > 0 ? (' · ' + d.vlsLoadMin + '分装1') : (d.vlsTube >= d.vlsTubeMax ? ' · 满井' : ' · 缺弹');
    return '井 ' + d.vlsTube + '/' + d.vlsTubeMax + suffix;
  }

  function powerChipClass(d) {
    if (!d.powered) return 'red';
    return d.powerMode === 2 ? 'amber' : (d.powerMode === 1 ? 'cyan' : 'ok');
  }
  function powerChipText(d) {
    if (!d.powered) return '⚡已断电';
    var tag = d.powerMode === 2 ? '战时' : (d.powerMode === 1 ? '补给' : '待机');
    return '⚡' + tag + ' ' + d.powerCost;
  }
  function powerKpiText(d) {
    if (!d.powered) return '⚡已断电 (' + d.powerCost + ')';
    return '⚡' + d.powerCost + ' · ' + (d.powerModeText || '待机');
  }

  function updateLiveFields(root, d) {
    if (d.view === 'drone') {
      var dr = d.drone;
      var pct = dr.maxAmmo > 0 ? Math.round(dr.ammoLeft * 100 / dr.maxAmmo) : 0;
      var stEl = root.querySelector('[data-live="dr-state"]');
      if (stEl) { stEl.className = '__ac_chip ' + stateChipClass(dr.state); stEl.textContent = dr.state; }
      var amEl = root.querySelector('[data-live="dr-ammo"]');
      if (amEl) amEl.textContent = '余弹 ' + dr.ammoLeft + '/' + dr.maxAmmo + ' · 弹药库 ' + (dr.armoryStock || 0) + (dr.armoryUnit || '发');
      var flEl = root.querySelector('[data-live="dr-fill"]');
      if (flEl) { flEl.className = '__ac_ammo_fill ' + ammoFillClass(pct); flEl.style.width = pct + '%'; }
      return;
    }
    var hpEl = root.querySelector('[data-live="hp-val"]');
    if (hpEl) hpEl.textContent = (d.curHp != null ? d.curHp : d.maxHp) + ' / ' + d.maxHp;
    var pcEl = root.querySelector('[data-live="pwr-chip"]');
    if (pcEl) { pcEl.className = '__ac_chip ' + powerChipClass(d); pcEl.textContent = powerChipText(d); }
    var pvEl = root.querySelector('[data-live="pwr-val"]');
    if (pvEl) { pvEl.className = '__ac_kpi_val ' + (!d.powered ? 'red' : (d.powerMode === 2 ? 'gold' : 'cyan')); pvEl.textContent = powerKpiText(d); }
    var vlsEl = root.querySelector('[data-live="vls-stock"]');
    if (vlsEl) vlsEl.textContent = formatVlsKpi(d);
    for (var i = 0; i < d.pads.length; i++) {
      var p = d.pads[i];
      if (!p.unlocked) continue;
      var pct2 = p.maxAmmo > 0 ? Math.round(p.ammoLeft * 100 / p.maxAmmo) : 0;
      var ps = root.querySelector('[data-pad-state="' + p.idx + '"]');
      if (ps) { ps.className = '__ac_chip ' + stateChipClass(p.state); ps.textContent = p.state; }
      var pa = root.querySelector('[data-pad-ammo="' + p.idx + '"]');
      if (pa) pa.textContent = p.ammoLeft + '/' + p.maxAmmo;
      var pf = root.querySelector('[data-pad-fill="' + p.idx + '"]');
      if (pf) { pf.className = '__ac_ammo_fill ' + ammoFillClass(pct2); pf.style.width = pct2 + '%'; }
    }
  }

  function renderFleetBody(d) {
    var padsHtml = d.pads.map(function (p) {
      if (!p.unlocked) {
        return '<button type="button" class="__ac_pad unity-interactive" disabled data-interactive>' +
          '<div class="__ac_pad_top"><span class="__ac_pad_id">#' + (p.idx + 1) + ' 机位</span><span class="__ac_chip">未解锁</span></div>' +
          '<div class="__ac_pad_meta"><span>航母 Lv' + p.reqLv + ' 解锁</span></div></button>';
      }
      var pct = p.maxAmmo > 0 ? Math.round(p.ammoLeft * 100 / p.maxAmmo) : 0;
      return '<button type="button" class="__ac_pad unity-interactive" data-pad="' + p.idx + '" data-interactive>' +
        '<div class="__ac_pad_top"><span class="__ac_pad_id">#' + (p.idx + 1) + ' 号机</span>' +
        '<span class="__ac_chip ' + stateChipClass(p.state) + '" data-pad-state="' + p.idx + '">' + esc(p.state) + '</span></div>' +
        '<div class="__ac_pad_meta"><span>' + esc(p.ammoName) + ' Lv' + p.ammoLv + '</span><span data-pad-ammo="' + p.idx + '">' + p.ammoLeft + '/' + p.maxAmmo + '</span></div>' +
        '<div class="__ac_ammo_bar"><div class="__ac_ammo_fill ' + ammoFillClass(pct) + '" data-pad-fill="' + p.idx + '" style="width:' + pct + '%"></div></div>' +
        '</button>';
    }).join('');
    var pwrCls = !d.powered ? 'red' : (d.powerMode === 2 ? 'gold' : 'cyan');
    var pwrRange = '（待机' + (d.standbyPower || d.powerCost) + '/战' + (d.peakPower || d.powerCost) + '）';
    var ctaLabel = d.maxed ? '已满级' : ('升阶至 Lv' + (d.level + 1));
    var ctaDis = (d.maxed || !d.canUpgrade) ? 'disabled' : '';
    return '<div class="__ac_summary">' +
      '<div class="__ac_kpi"><div class="__ac_kpi_lb">舰体耐久（减伤 ' + d.armorRedPct + '%）</div><div class="__ac_kpi_val" data-live="hp-val">' + d.curHp + ' / ' + d.maxHp + '</div></div>' +
      '<div class="__ac_kpi"><div class="__ac_kpi_lb">活跃机位（侦测 ' + d.detRange + 'm）</div><div class="__ac_kpi_val gold">' + d.activePads + ' / 8 架</div></div>' +
      '<div class="__ac_kpi"><div class="__ac_kpi_lb">动态功耗' + esc(pwrRange) + '</div><div class="__ac_kpi_val ' + pwrCls + '" data-live="pwr-val">' + esc(powerKpiText(d)) + '</div></div>' +
      '<div class="__ac_kpi"><div class="__ac_kpi_lb">VLS 导弹' + (d.vlsUnlocked ? ('（伤 ' + d.vlsDmg + '）') : '') + '</div><div class="__ac_kpi_val" data-live="vls-stock">' + esc(formatVlsKpi(d)) + '</div></div>' +
    '</div>' +
    '<div class="__ac_grid">' + padsHtml + '</div>' +
    '<div class="__ac_footer"><div class="__ac_costs">' + renderCosts(d.costs) + '</div>' +
    '<button type="button" class="__ac_cta unity-interactive" data-act="up_carrier" ' + ctaDis + ' data-interactive>' + esc(ctaLabel) + '</button></div>';
  }

  function renderSupplyBody(d) {
    var list = d.armory || [];
    var slotsHtml = list.map(function (a) {
      var pct = a.cap > 0 ? Math.min(100, Math.round(a.stock * 100 / a.cap)) : 0;
      var specTxt = a.perPack > 1 ? ('1' + a.packUnit + '=' + a.perPack + a.unit) : '单枚装填';
      return '<div class="__ac_slot' + (a.stock <= 0 ? ' empty' : '') + '">' +
        '<div class="__ac_slot_top"><div class="__ac_slot_ico"><img src="' + esc(a.icon) + '" alt="' + esc(a.name) + '"></div>' +
        '<div class="__ac_slot_info"><div class="__ac_slot_nm">' + esc(a.name) + '</div><div class="__ac_slot_spec">' + esc(specTxt) + '</div></div></div>' +
        '<div class="__ac_slot_cnt"><span class="__ac_slot_stk' + (a.stock <= 0 ? ' zero' : '') + '">' + a.stock + '/' + a.cap + esc(a.unit) + '</span>' +
        '<span class="__ac_slot_bag' + (a.bagHave > 0 ? ' has' : '') + '">库' + a.bagHave + esc(a.packUnit) + '</span></div>' +
        '<div class="__ac_ammo_bar"><div class="__ac_ammo_fill ' + ammoFillClass(pct) + '" style="width:' + pct + '%"></div></div>' +
        '<div class="__ac_slot_btns">' +
          '<button type="button" class="__ac_sbtn dep unity-interactive" data-dep="' + a.slot + '" data-packs="1" ' + (a.canDeposit ? '' : 'disabled') + ' data-interactive>+1</button>' +
          '<button type="button" class="__ac_sbtn dep unity-interactive" data-dep="' + a.slot + '" data-packs="0" ' + (a.canDeposit ? '' : 'disabled') + ' data-interactive>全存</button>' +
          '<button type="button" class="__ac_sbtn wth unity-interactive" data-wth="' + a.slot + '" data-packs="1" ' + (a.canWithdraw ? '' : 'disabled') + ' data-interactive>-1</button>' +
        '</div></div>';
    }).join('');

    var r = d.repair || { stock: 0, cap: 150, bagUnits: 0, perPack: 15, icon: '', techLv: 0, enabled: true, hpPerSec: 0, hpPerUnit: 0, costRatioPct: 0 };
    var rPct = r.cap > 0 ? Math.min(100, Math.round(r.stock * 100 / r.cap)) : 0;
    var rDesc = r.techLv > 0
      ? ('自动维修 Lv' + r.techLv + '：<b>' + r.hpPerSec + ' HP/s</b> · 耗料 <b>' + r.costRatioPct + '%</b>（每份回 ' + r.hpPerUnit + ' 耐久）<br>受损且通电时自动消耗预存维修零件修复舰体。')
      : '尚未解锁自动维修：可提前预存原生「维修零件」，并在「科技研发」中研发自动维修 Lv1 后生效。';

    return '<div class="__ac_armory">' +
      '<div class="__ac_arm_hd"><div class="__ac_arm_t"><span>航母弹药库</span><span class="__ac_arm_sub">库存改造科技可扩容至 ×6.0</span></div>' +
      '<button type="button" class="__ac_arm_all unity-interactive" data-act="dep_all" ' + (d.canDepositAny ? '' : 'disabled') + ' data-interactive>一键补给</button></div>' +
      '<div class="__ac_arm_grid">' + slotsHtml + '</div></div>' +
    '<div class="__ac_armory">' +
      '<div class="__ac_arm_hd"><div class="__ac_arm_t"><span>自动维修与维修零件预存仓</span><span class="__ac_arm_sub">原生维修零件（1件=15份，兼容半残件）</span></div>' +
      '<button type="button" class="__ac_toggle unity-interactive' + (r.enabled ? '' : ' off') + '" data-act="toggle_rep" ' + (r.techLv > 0 ? '' : 'disabled') + ' data-interactive>' + (r.techLv > 0 ? (r.enabled ? '自动维修：开' : '自动维修：关') : '未解锁') + '</button></div>' +
      '<div class="__ac_rep_row">' +
        '<div class="__ac_slot' + (r.stock <= 0 ? ' empty' : '') + '">' +
          '<div class="__ac_slot_top"><div class="__ac_slot_ico"><img src="' + esc(r.icon) + '" alt="维修零件"></div>' +
          '<div class="__ac_slot_info"><div class="__ac_slot_nm">维修零件</div><div class="__ac_slot_spec">1件=15份 · 仓容随库存科技提升</div></div></div>' +
          '<div class="__ac_slot_cnt"><span class="__ac_slot_stk' + (r.stock <= 0 ? ' zero' : '') + '">' + r.stock + '/' + r.cap + '份</span>' +
          '<span class="__ac_slot_bag' + (r.bagUnits > 0 ? ' has' : '') + '">可用 ' + r.bagUnits + '份</span></div>' +
          '<div class="__ac_ammo_bar"><div class="__ac_ammo_fill ' + ammoFillClass(rPct) + '" style="width:' + rPct + '%"></div></div>' +
          '<div class="__ac_slot_btns">' +
            '<button type="button" class="__ac_sbtn dep unity-interactive" data-act="dep_rep" data-packs="1" ' + (r.canDeposit ? '' : 'disabled') + ' data-interactive>+1件</button>' +
            '<button type="button" class="__ac_sbtn dep unity-interactive" data-act="dep_rep" data-packs="0" ' + (r.canDeposit ? '' : 'disabled') + ' data-interactive>全存</button>' +
            '<button type="button" class="__ac_sbtn wth unity-interactive" data-act="wth_rep" data-packs="1" ' + (r.canWithdraw ? '' : 'disabled') + ' data-interactive>-1件</button>' +
          '</div></div>' +
        '<div class="__ac_rep_info"><div class="__ac_rep_st">' + rDesc + '</div>' +
        '<div class="__ac_slot_cnt"><span class="__ac_chip ' + (d.powered ? 'ok' : 'red') + '">' + (d.powered ? '供电正常' : '停电暂停') + '</span>' +
        '<span class="__ac_chip cyan" data-live="hp-val">' + d.curHp + ' / ' + d.maxHp + '</span></div></div>' +
      '</div></div>';
  }

  function renderTechBody(d) {
    var rows = (d.techs || []).map(function (t) {
      var btnLbl = t.maxed ? '已满级' : ('研发 Lv' + (t.lv + 1));
      var dis = (t.maxed || !t.canUpgrade) ? 'disabled' : '';
      return '<div class="__ac_tech">' +
        '<div class="__ac_tech_l">' +
          '<div class="__ac_tech_hd"><span>' + esc(t.name) + '</span><span class="__ac_chip ' + (t.lv > 0 ? 'amber' : '') + '">Lv' + t.lv + '/' + t.maxLv + '</span></div>' +
          '<div class="__ac_tech_cur">当前：' + esc(t.curDesc) + '</div>' +
          (!t.maxed ? '<div class="__ac_tech_nxt">下级：' + esc(t.nextDesc) + '</div>' : '') +
        '</div>' +
        '<div class="__ac_tech_r"><div class="__ac_costs">' + renderCosts(t.costs) + '</div>' +
        '<button type="button" class="__ac_cta unity-interactive" data-tech="' + t.id + '" ' + dis + ' data-interactive>' + esc(btnLbl) + '</button></div></div>';
    }).join('');
    return '<div class="__ac_tech_list">' + rows + '</div>';
  }

  function renderCarrierView(d) {
    var pwrChip = '<span class="__ac_chip ' + powerChipClass(d) + '" data-live="pwr-chip">' + esc(powerChipText(d)) + '</span>';
    var body = activeTab === 'supply' ? renderSupplyBody(d) : (activeTab === 'tech' ? renderTechBody(d) : renderFleetBody(d));
    return '<div id="__ac_card" class="unity-interactive" data-interactive>' +
      '<div class="__ac_tb"><div class="__ac_bar"></div><span class="__ac_title">航空母舰总控台</span>' +
      '<span class="__ac_lv">Lv' + d.level + '/' + d.maxLevel + '</span>' + pwrChip +
      '<span class="__ac_crumb">9×3 陆基母舰 · 护甲/火力/库存/维修/能耗</span>' +
      '<button type="button" class="__ac_close unity-interactive" data-act="close" data-interactive>×</button></div>' +
      '<div class="__ac_nav">' +
        '<button type="button" class="__ac_nav_btn unity-interactive' + (activeTab === 'fleet' ? ' active' : '') + '" data-nav="fleet" data-interactive>舰体与编队</button>' +
        '<button type="button" class="__ac_nav_btn unity-interactive' + (activeTab === 'supply' ? ' active' : '') + '" data-nav="supply" data-interactive>弹药与维修</button>' +
        '<button type="button" class="__ac_nav_btn unity-interactive' + (activeTab === 'tech' ? ' active' : '') + '" data-nav="tech" data-interactive>科技研发</button>' +
      '</div>' +
      '<div class="__ac_body">' + body + '</div></div>';
  }

  function renderDroneView(d) {
    var dr = d.drone;
    var pct = dr.maxAmmo > 0 ? Math.round(dr.ammoLeft * 100 / dr.maxAmmo) : 0;
    var tabsHtml = dr.branches.map(function (b) {
      var active = b.type === dr.ammo ? ' active' : '';
      return '<button type="button" class="__ac_tab unity-interactive' + active + '" data-ammo="' + b.type + '" data-interactive>' +
        '<div class="__ac_tab_name"><span>' + esc(b.name) + '</span><span class="__ac_chip ' + (active ? 'amber' : '') + '">Lv' + b.lv + '/5</span></div>' +
        '<div class="__ac_tab_sub">' + (active ? '当前装备中' : '点击切换（保留等级）') + '</div></button>';
    }).join('');
    var extraDiff = dr.nextRadius > dr.radius ? (' · 径' + dr.nextRadius.toFixed(1) + 'm') : '';
    var dmgLabel = dr.ammo === 0 ? '单发伤害' : (dr.ammo === 1 ? '爆炸伤害' : '命中 + 灼烧/s');
    var dmgVal = dr.ammo === 2 ? (dr.dmg + ' + ' + dr.burnDps) : String(dr.dmg);
    var dmgDiff = dr.maxed ? '' : (dr.ammo === 2 ? ('→ ' + dr.nextDmg + ' + ' + dr.nextBurnDps) : ('→ ' + dr.nextDmg));
    var ctaLabel = dr.maxed ? '已满级' : ('升级至 Lv' + (dr.ammoLv + 1));
    var ctaDis = (dr.maxed || !dr.canUpgrade) ? 'disabled' : '';
    return '<div id="__ac_card" class="unity-interactive" data-interactive>' +
      '<div class="__ac_tb"><button type="button" class="__ac_btn_back unity-interactive" data-act="back" data-interactive>← 返回航母</button>' +
      '<div class="__ac_bar"></div><span class="__ac_title">#' + (dr.pad + 1) + ' 号舰载无人机</span>' +
      '<span class="__ac_chip ' + stateChipClass(dr.state) + '" data-live="dr-state">' + esc(dr.state) + '</span>' +
      '<span class="__ac_crumb" data-live="dr-ammo" style="margin-left:4px;">余弹 ' + dr.ammoLeft + '/' + dr.maxAmmo + ' · 弹药库 ' + (dr.armoryStock || 0) + esc(dr.armoryUnit || '发') + '</span>' +
      '<button type="button" class="__ac_close unity-interactive" data-act="close" data-interactive>×</button></div>' +
      '<div class="__ac_body">' +
        '<div class="__ac_ammo_bar"><div class="__ac_ammo_fill ' + ammoFillClass(pct) + '" data-live="dr-fill" style="width:' + pct + '%"></div></div>' +
        '<div class="__ac_tabs">' + tabsHtml + '</div>' +
        '<div class="__ac_stats">' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">' + esc(dmgLabel) + '</div><div class="__ac_stat_v">' + esc(dmgVal) + '</div>' + (dmgDiff ? '<div class="__ac_stat_d">' + esc(dmgDiff) + '</div>' : '') + '</div>' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">射击间隔</div><div class="__ac_stat_v">' + dr.interval.toFixed(2) + 's</div>' + (!dr.maxed ? '<div class="__ac_stat_d">→ ' + dr.nextInterval.toFixed(2) + 's</div>' : '') + '</div>' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">载弹上限（含科技）</div><div class="__ac_stat_v">' + dr.maxAmmo + '</div>' + (!dr.maxed ? '<div class="__ac_stat_d">→ ' + dr.nextMaxAmmo + '</div>' : '') + '</div>' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">补弹耗时（含科技）</div><div class="__ac_stat_v">' + dr.reload.toFixed(1) + 's</div>' + (!dr.maxed ? '<div class="__ac_stat_d">→ ' + dr.nextReload.toFixed(1) + 's' + extraDiff + '</div>' : '') + '</div>' +
        '</div>' +
        '<div class="__ac_footer"><div class="__ac_costs">' + renderCosts(dr.costs) + '</div>' +
        '<button type="button" class="__ac_cta unity-interactive" data-act="up_ammo" ' + ctaDis + ' data-interactive>' + esc(ctaLabel) + '</button></div>' +
      '</div></div>';
  }

  function wireButtons(root) {
    var btns = root.querySelectorAll('button');
    for (var i = 0; i < btns.length; i++) {
      (function (btn) {
        btn.addEventListener('pointerdown', function (e) {
          e.stopPropagation(); e.preventDefault();
          if (btn.disabled) return;
          var nav = btn.getAttribute('data-nav');
          if (nav) { activeTab = nav; lastModalKey = ''; if (lastData) window.__AcRender(lastData); return; }
          var act = btn.getAttribute('data-act');
          var pad = btn.getAttribute('data-pad');
          var ammo = btn.getAttribute('data-ammo');
          var dep = btn.getAttribute('data-dep');
          var wth = btn.getAttribute('data-wth');
          var tech = btn.getAttribute('data-tech');
          if (act === 'close') sendOnce({ cmd: 'close' });
          else if (act === 'back') sendOnce({ cmd: 'view_carrier' });
          else if (act === 'up_carrier') sendOnce({ cmd: 'upgrade_carrier' });
          else if (act === 'up_ammo') sendOnce({ cmd: 'upgrade_ammo' });
          else if (act === 'dep_all') sendOnce({ cmd: 'deposit_all_ammo' });
          else if (act === 'dep_rep') sendOnce({ cmd: 'deposit_repair', packs: parseInt(btn.getAttribute('data-packs') || '1', 10) });
          else if (act === 'wth_rep') sendOnce({ cmd: 'withdraw_repair', packs: parseInt(btn.getAttribute('data-packs') || '1', 10) });
          else if (act === 'toggle_rep') sendOnce({ cmd: 'toggle_auto_repair' });
          else if (act === 'pop_drone') sendOnce({ cmd: 'open_drone', pad: parseInt(btn.getAttribute('data-ppad'), 10) });
          else if (act === 'pop_carrier') sendOnce({ cmd: 'open_carrier' });
          else if (tech != null) sendOnce({ cmd: 'upgrade_tech', tech: parseInt(tech, 10) });
          else if (dep != null) sendOnce({ cmd: 'deposit_ammo', slot: parseInt(dep, 10), packs: parseInt(btn.getAttribute('data-packs') || '1', 10) });
          else if (wth != null) sendOnce({ cmd: 'withdraw_ammo', slot: parseInt(wth, 10), packs: parseInt(btn.getAttribute('data-packs') || '1', 10) });
          else if (pad != null) sendOnce({ cmd: 'view_drone', pad: parseInt(pad, 10) });
          else if (ammo != null) sendOnce({ cmd: 'switch_ammo', ammo: parseInt(ammo, 10) });
        });
      })(btns[i]);
    }
  }

  window.__AcRender = function (data) {
    if (!data || !data.open) { closeOverlay(); lastData = null; return; }
    closePopover();
    lastData = data;
    var ov = ensureOverlay();
    var key = modalStructKey(data);
    if (key === lastModalKey) { updateLiveFields(ov, data); return; }
    lastModalKey = key;
    ov.innerHTML = data.view === 'drone' ? renderDroneView(data) : renderCarrierView(data);
    wireButtons(ov);
  };

  window.__AcRenderPopover = function (data) {
    if (!data || !data.open) { closePopover(); return; }
    var pop = ensurePopover();
    pop.style.left = Math.max(7, Math.min(93, data.x)) + '%';
    pop.style.top = Math.max(14, Math.min(86, data.y)) + '%';
    var key = data.kind === 'carrier' ? ('C|' + data.level + '|' + data.state) : ('D|' + data.pad + '|' + data.ammoName + '|' + data.ammoLv);
    if (key === lastPopKey) {
      var badge = pop.querySelector('[data-pop-state]');
      if (badge) { badge.className = '__ac_chip ' + (data.kind === 'carrier' ? (data.powered ? 'ok' : 'red') : stateChipClass(data.state)); badge.textContent = data.state; }
      return;
    }
    lastPopKey = key;
    if (data.kind === 'carrier') {
      pop.innerHTML = '<div class="__ac_pop_hd"><span>航母 Lv' + data.level + '/5</span>' +
        '<span class="__ac_chip ' + (data.powered ? 'ok' : 'red') + '" data-pop-state>' + esc(data.state) + '</span></div>' +
        '<button type="button" class="__ac_pop_btn pri unity-interactive" data-act="pop_carrier" data-interactive>航母总控台</button>';
    } else {
      pop.innerHTML = '<div class="__ac_pop_hd"><span>#' + (data.pad + 1) + ' ' + esc(data.ammoName) + 'Lv' + data.ammoLv + '</span>' +
        '<span class="__ac_chip ' + stateChipClass(data.state) + '" data-pop-state>' + esc(data.state) + '</span></div>' +
        '<div class="__ac_pop_row">' +
          '<button type="button" class="__ac_pop_btn pri unity-interactive" data-act="pop_drone" data-ppad="' + data.pad + '" data-interactive>武装升级</button>' +
          '<button type="button" class="__ac_pop_btn unity-interactive" data-act="pop_carrier" data-interactive>总控台</button>' +
        '</div>';
    }
    wireButtons(pop);
  };
})();
