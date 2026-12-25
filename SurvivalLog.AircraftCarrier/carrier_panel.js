(function () {
  if (window.__AcPanelInstalled) return;
  window.__AcPanelInstalled = true;

  var CSS = [
    '#__ac_overlay{position:fixed;inset:0;z-index:2147483000;display:flex;align-items:center;justify-content:center;',
    'background:rgba(4,10,16,.58);font-family:"Microsoft YaHei","Noto Sans SC","Segoe UI",sans-serif;color:#e6f1f6;user-select:none;animation:__acFade .16s ease-out;}',
    '@keyframes __acFade{from{opacity:0}to{opacity:1}}',
    '#__ac_overlay *,#__ac_popover *{box-sizing:border-box;font-family:inherit;}',
    '#__ac_card{width:880px;max-width:95vw;background:linear-gradient(168deg,rgba(24,36,48,.97) 0%,rgba(11,18,25,.985) 100%);',
    'border:1px solid rgba(255,255,255,.18);border-radius:12px;box-shadow:0 25px 60px rgba(0,0,0,.82),inset 0 1px 0 rgba(255,255,255,.14);overflow:hidden;}',
    '.__ac_tb{height:48px;display:flex;align-items:center;padding:0 16px;border-bottom:1px solid rgba(255,255,255,.12);gap:10px;',
    'background:linear-gradient(180deg,rgba(255,255,255,.04),transparent);}',
    '.__ac_bar{width:4px;height:18px;border-radius:2px;background:#f0b354;box-shadow:0 0 8px rgba(240,179,84,.8);flex-shrink:0;}',
    '.__ac_title{font-size:16px;font-weight:700;letter-spacing:.8px;color:#f0b354;text-shadow:0 0 10px rgba(240,179,84,.32);}',
    '.__ac_crumb{font-size:12px;color:#8fa5b0;}',
    '.__ac_lv{margin-left:4px;padding:2px 8px;border-radius:4px;font-size:11.5px;font-weight:700;color:#ffe08a;',
    'background:rgba(240,179,84,.16);border:1px solid rgba(240,179,84,.48);}',
    '.__ac_btn_back{height:26px;padding:0 10px;border-radius:6px;border:1px solid rgba(255,255,255,.16);',
    'background:linear-gradient(180deg,rgba(44,62,78,.65),rgba(20,30,40,.7));color:#e6f1f6;font-size:12px;cursor:pointer;}',
    '.__ac_btn_back:hover{border-color:rgba(240,179,84,.55);color:#ffe08a;}',
    '.__ac_close{margin-left:auto;width:28px;height:28px;padding:0;border-radius:6px;border:1px solid rgba(255,255,255,.10);',
    'background:transparent;color:#8fa5b0;font-size:16px;cursor:pointer;display:flex;align-items:center;justify-content:center;}',
    '.__ac_close:hover{color:#f0b354;border-color:rgba(240,179,84,.5);background:rgba(240,179,84,.10);}',
    '.__ac_body{padding:14px 16px 16px;display:flex;flex-direction:column;gap:12px;}',
    '.__ac_summary{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;}',
    '.__ac_kpi{background:linear-gradient(180deg,rgba(17,32,45,.92),rgba(9,16,24,.95));border:1px solid rgba(255,255,255,.10);border-radius:8px;padding:9px 12px;}',
    '.__ac_kpi_lb{font-size:11px;color:#8fa5b0;letter-spacing:.4px;margin-bottom:3px;}',
    '.__ac_kpi_val{font-size:14.5px;font-weight:700;color:#fcfcfc;}',
    '.__ac_kpi_val.gold{color:#f0b354;}',
    '.__ac_grid{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;}',
    '.__ac_pad{display:flex;flex-direction:column;gap:6px;padding:10px 11px;border-radius:8px;text-align:left;',
    'background:linear-gradient(180deg,rgba(28,42,56,.88),rgba(14,22,30,.95));border:1px solid rgba(255,255,255,.12);color:#e6f1f6;cursor:pointer;transition:.14s;}',
    '.__ac_pad:hover:not(:disabled){border-color:rgba(240,179,84,.65);background:linear-gradient(180deg,rgba(38,56,74,.95),rgba(18,28,38,.98));transform:translateY(-1px);}',
    '.__ac_pad:disabled{opacity:.50;cursor:not-allowed;background:rgba(12,18,24,.75);}',
    '.__ac_pad_top{display:flex;align-items:center;justify-content:space-between;gap:6px;}',
    '.__ac_pad_id{font-size:13px;font-weight:700;color:#fcfcfc;}',
    '.__ac_chip{padding:1px 6px;border-radius:4px;font-size:10.5px;font-weight:600;border:1px solid rgba(255,255,255,.14);color:#b7ccd6;background:rgba(0,0,0,.3);white-space:nowrap;}',
    '.__ac_chip.ok{color:#8ef2b5;border-color:rgba(142,242,181,.4);background:rgba(46,125,82,.22);}',
    '.__ac_chip.cyan{color:#6ee7ff;border-color:rgba(110,231,255,.42);background:rgba(22,102,128,.24);}',
    '.__ac_chip.amber{color:#ffd06b;border-color:rgba(240,179,84,.48);background:rgba(138,95,34,.26);}',
    '.__ac_chip.red{color:#ff9494;border-color:rgba(224,85,85,.5);background:rgba(128,32,32,.26);}',
    '.__ac_pad_meta{display:flex;align-items:center;justify-content:space-between;font-size:11.5px;color:#9fb4bf;}',
    '.__ac_ammo_bar{width:100%;height:5px;border-radius:3px;background:rgba(0,0,0,.55);overflow:hidden;}',
    '.__ac_ammo_fill{height:100%;border-radius:3px;background:linear-gradient(90deg,#1d8ea8,#56e6ff);transition:width .18s;}',
    '.__ac_ammo_fill.mid{background:linear-gradient(90deg,#9c6b1c,#f0b354);}',
    '.__ac_ammo_fill.low{background:linear-gradient(90deg,#9e2c2c,#ff5e5e);}',
    '.__ac_tabs{display:grid;grid-template-columns:repeat(3,1fr);gap:10px;}',
    '.__ac_tab{padding:10px 12px;border-radius:8px;border:1px solid rgba(255,255,255,.12);cursor:pointer;text-align:left;',
    'background:linear-gradient(180deg,rgba(26,38,50,.82),rgba(13,20,27,.94));color:#b7ccd6;display:flex;flex-direction:column;gap:4px;}',
    '.__ac_tab:hover{border-color:rgba(240,179,84,.45);color:#fcfcfc;}',
    '.__ac_tab.active{border-color:#f0b354;background:linear-gradient(180deg,rgba(240,179,84,.22),rgba(138,95,34,.12));color:#fcfcfc;',
    'box-shadow:inset 0 0 12px rgba(240,179,84,.18);}',
    '.__ac_tab_name{font-size:13.5px;font-weight:700;display:flex;align-items:center;justify-content:space-between;}',
    '.__ac_tab_sub{font-size:11.5px;color:#8fa5b0;}',
    '.__ac_stats{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;}',
    '.__ac_stat{background:linear-gradient(180deg,rgba(17,32,45,.92),rgba(9,16,24,.95));border:1px solid rgba(255,255,255,.10);border-radius:8px;padding:10px 12px;}',
    '.__ac_stat_v{font-size:17px;font-weight:700;color:#fcfcfc;font-family:Consolas,monospace;}',
    '.__ac_stat_d{font-size:11.5px;color:#7bd88a;margin-top:2px;font-weight:600;}',
    '.__ac_footer{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:12px 14px;border-radius:8px;',
    'background:rgba(6,11,16,.72);border:1px solid rgba(255,255,255,.10);}',
    '.__ac_costs{display:flex;flex-wrap:wrap;gap:6px;align-items:center;flex:1;min-width:0;}',
    '.__ac_cost_chip{padding:3px 9px;border-radius:5px;font-size:12px;font-weight:600;border:1px solid rgba(255,255,255,.12);background:rgba(20,28,36,.85);}',
    '.__ac_cost_chip.ok{color:#8ef2b5;border-color:rgba(142,242,181,.38);}',
    '.__ac_cost_chip.miss{color:#ff8a80;border-color:rgba(255,138,128,.42);}',
    '.__ac_cta{height:38px;padding:0 22px;border-radius:7px;border:1px solid rgba(255,212,120,.72);cursor:pointer;flex-shrink:0;',
    'background:linear-gradient(180deg,#e09f3e 0%,#a96f1d 100%);color:#141008;font-size:13.5px;font-weight:800;letter-spacing:.4px;',
    'box-shadow:0 4px 14px rgba(240,179,84,.28);}',
    '.__ac_cta:hover:not(:disabled){filter:brightness(1.12);}',
    '.__ac_cta:disabled{background:rgba(50,60,70,.65);border-color:rgba(255,255,255,.12);color:#7c8f99;cursor:not-allowed;box-shadow:none;}',
    /* 无人机两步选中迷你悬浮菜单 */
    '#__ac_popover{position:fixed;z-index:2147482990;min-width:196px;padding:8px;border-radius:10px;',
    'background:linear-gradient(168deg,rgba(24,36,48,.96),rgba(11,18,25,.98));',
    'border:1px solid rgba(240,179,84,.68);box-shadow:0 12px 30px rgba(0,0,0,.78),0 0 18px rgba(240,179,84,.18);',
    'font-family:"Microsoft YaHei","Noto Sans SC","Segoe UI",sans-serif;color:#e6f1f6;transform:translate(-50%,-115%);}',
    '.__ac_pop_hd{display:flex;align-items:center;justify-content:space-between;gap:8px;padding:2px 4px 7px;',
    'border-bottom:1px solid rgba(255,255,255,.10);margin-bottom:6px;font-size:12px;font-weight:700;color:#f0b354;}',
    '.__ac_pop_btn{width:100%;height:30px;margin-top:4px;padding:0 10px;border-radius:6px;border:1px solid rgba(255,255,255,.14);',
    'background:linear-gradient(180deg,rgba(40,56,72,.82),rgba(18,28,38,.9));color:#e6f1f6;font-size:12px;font-weight:600;cursor:pointer;text-align:left;}',
    '.__ac_pop_btn.pri{border-color:rgba(240,179,84,.6);color:#ffe08a;background:linear-gradient(180deg,rgba(176,120,38,.45),rgba(98,64,20,.55));}',
    '.__ac_pop_btn:hover{filter:brightness(1.18);border-color:#f0b354;}'
  ].join('');

  var hostDoc = null, overlay = null, popover = null;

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

  function send(obj) {
    try { if (window.vuplex && window.vuplex.postMessage) window.vuplex.postMessage('__ACUI__:' + JSON.stringify(obj)); } catch (e) {}
  }

  function esc(s) {
    return String(s == null ? '' : s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  }

  function wireKey(doc) {
    if (doc.__acKeyWired) return;
    doc.__acKeyWired = true;
    doc.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && (overlay || popover)) send({ cmd: overlay ? 'close' : 'dismiss' });
    });
  }

  function ensureOverlay() {
    var targetDoc = findHostDoc();
    if (overlay && hostDoc === targetDoc && targetDoc.body.contains(overlay)) return overlay;
    closeOverlay();
    hostDoc = targetDoc; ensureStyle(hostDoc); wireKey(hostDoc);
    overlay = hostDoc.createElement('div');
    overlay.id = '__ac_overlay';
    overlay.setAttribute('data-interactive', '');
    overlay.addEventListener('click', function (e) { if (e.target === overlay) send({ cmd: 'close' }); });
    hostDoc.body.appendChild(overlay);
    return overlay;
  }

  function ensurePopover() {
    var targetDoc = findHostDoc();
    if (popover && hostDoc === targetDoc && targetDoc.body.contains(popover)) return popover;
    closePopover();
    hostDoc = targetDoc; ensureStyle(hostDoc); wireKey(hostDoc);
    popover = hostDoc.createElement('div');
    popover.id = '__ac_popover';
    popover.setAttribute('data-interactive', '');
    hostDoc.body.appendChild(popover);
    return popover;
  }

  function closeOverlay() { if (overlay && overlay.parentNode) try { overlay.parentNode.removeChild(overlay); } catch (e) {} overlay = null; }
  function closePopover() { if (popover && popover.parentNode) try { popover.parentNode.removeChild(popover); } catch (e) {} popover = null; }

  function stateChipClass(st) {
    if (st === '交战中' || st === '垂直起飞') return 'amber';
    if (st === '返航中' || st === '降落中') return 'red';
    if (st === '自动补弹') return 'cyan';
    return 'ok';
  }
  function ammoFillClass(pct) { return pct <= 20 ? 'low' : (pct <= 60 ? 'mid' : ''); }

  function renderCosts(costs) {
    if (!costs || !costs.length) return '<span class="__ac_chip ok">已达最高等级</span>';
    return costs.map(function (c) {
      return '<span class="__ac_cost_chip ' + (c.have >= c.need ? 'ok' : 'miss') + '">' + esc(c.name) + ' ' + c.have + '/' + c.need + '</span>';
    }).join('');
  }

  function renderCarrierView(d) {
    var padsHtml = d.pads.map(function (p) {
      if (!p.unlocked) {
        return '<button type="button" class="__ac_pad" disabled data-interactive>' +
          '<div class="__ac_pad_top"><span class="__ac_pad_id">#' + (p.idx + 1) + ' 机位</span><span class="__ac_chip">未解锁</span></div>' +
          '<div class="__ac_pad_meta"><span>航母 Lv' + p.reqLv + ' 解锁</span></div></button>';
      }
      var pct = p.maxAmmo > 0 ? Math.round(p.ammoLeft * 100 / p.maxAmmo) : 0;
      return '<button type="button" class="__ac_pad" data-pad="' + p.idx + '" data-interactive>' +
        '<div class="__ac_pad_top"><span class="__ac_pad_id">#' + (p.idx + 1) + ' 号机</span>' +
        '<span class="__ac_chip ' + stateChipClass(p.state) + '">' + esc(p.state) + '</span></div>' +
        '<div class="__ac_pad_meta"><span>' + esc(p.ammoName) + ' Lv' + p.ammoLv + '</span><span>' + p.ammoLeft + '/' + p.maxAmmo + '</span></div>' +
        '<div class="__ac_ammo_bar"><div class="__ac_ammo_fill ' + ammoFillClass(pct) + '" style="width:' + pct + '%"></div></div>' +
        '</button>';
    }).join('');

    var vlsStr = d.vlsCount > 0 ? (d.vlsCount + ' 联装 · 伤 ' + d.vlsDmg + ' · ' + d.vlsRange + 'm') : 'Lv2 解锁';
    var ctaLabel = d.maxed ? '已满级' : ('升阶至 Lv' + (d.level + 1));
    var ctaDis = (d.maxed || !d.canUpgrade) ? 'disabled' : '';

    return '<div id="__ac_card" data-interactive>' +
      '<div class="__ac_tb"><div class="__ac_bar"></div><span class="__ac_title">航空母舰总控台</span>' +
      '<span class="__ac_lv">Lv' + d.level + '/' + d.maxLevel + '</span>' +
      '<span class="__ac_crumb">9×3 陆基母舰 · 点击机位单独改造</span>' +
      '<button type="button" class="__ac_close" data-act="close" data-interactive>×</button></div>' +
      '<div class="__ac_body">' +
        '<div class="__ac_summary">' +
          '<div class="__ac_kpi"><div class="__ac_kpi_lb">目标耐久上限</div><div class="__ac_kpi_val">' + d.maxHp + '</div></div>' +
          '<div class="__ac_kpi"><div class="__ac_kpi_lb">活跃机位</div><div class="__ac_kpi_val gold">' + d.activePads + ' / 8 架</div></div>' +
          '<div class="__ac_kpi"><div class="__ac_kpi_lb">VLS 垂发导弹</div><div class="__ac_kpi_val">' + esc(vlsStr) + '</div></div>' +
        '</div>' +
        '<div class="__ac_grid">' + padsHtml + '</div>' +
        '<div class="__ac_footer"><div class="__ac_costs">' + renderCosts(d.costs) + '</div>' +
        '<button type="button" class="__ac_cta" data-act="up_carrier" ' + ctaDis + ' data-interactive>' + esc(ctaLabel) + '</button></div>' +
      '</div></div>';
  }

  function renderDroneView(d) {
    var dr = d.drone;
    var pct = dr.maxAmmo > 0 ? Math.round(dr.ammoLeft * 100 / dr.maxAmmo) : 0;
    var tabsHtml = dr.branches.map(function (b) {
      var active = b.type === dr.ammo ? ' active' : '';
      return '<button type="button" class="__ac_tab' + active + '" data-ammo="' + b.type + '" data-interactive>' +
        '<div class="__ac_tab_name"><span>' + esc(b.name) + '</span><span class="__ac_chip ' + (active ? 'amber' : '') + '">Lv' + b.lv + '/5</span></div>' +
        '<div class="__ac_tab_sub">' + (active ? '当前装备中' : '点击切换（保留等级）') + '</div></button>';
    }).join('');
    var extraDiff = dr.nextRadius > dr.radius ? ('→ ' + dr.nextRadius.toFixed(1) + 'm') : '';
    var dmgLabel = dr.ammo === 0 ? '单发伤害' : (dr.ammo === 1 ? '爆炸伤害' : '命中 + 灼烧/s');
    var dmgVal = dr.ammo === 2 ? (dr.dmg + ' + ' + dr.burnDps) : String(dr.dmg);
    var dmgDiff = dr.maxed ? '' : (dr.ammo === 2 ? ('→ ' + dr.nextDmg + ' + ' + dr.nextBurnDps) : ('→ ' + dr.nextDmg));
    var ctaLabel = dr.maxed ? '已满级' : ('升级至 Lv' + (dr.ammoLv + 1));
    var ctaDis = (dr.maxed || !dr.canUpgrade) ? 'disabled' : '';

    return '<div id="__ac_card" data-interactive>' +
      '<div class="__ac_tb"><button type="button" class="__ac_btn_back" data-act="back" data-interactive>← 返回航母</button>' +
      '<div class="__ac_bar"></div><span class="__ac_title">#' + (dr.pad + 1) + ' 号舰载无人机</span>' +
      '<span class="__ac_chip ' + stateChipClass(dr.state) + '">' + esc(dr.state) + '</span>' +
      '<span class="__ac_crumb" style="margin-left:4px;">余弹 ' + dr.ammoLeft + '/' + dr.maxAmmo + '</span>' +
      '<button type="button" class="__ac_close" data-act="close" data-interactive>×</button></div>' +
      '<div class="__ac_body">' +
        '<div class="__ac_ammo_bar"><div class="__ac_ammo_fill ' + ammoFillClass(pct) + '" style="width:' + pct + '%"></div></div>' +
        '<div class="__ac_tabs">' + tabsHtml + '</div>' +
        '<div class="__ac_stats">' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">' + esc(dmgLabel) + '</div><div class="__ac_stat_v">' + esc(dmgVal) + '</div>' + (dmgDiff ? '<div class="__ac_stat_d">' + esc(dmgDiff) + '</div>' : '') + '</div>' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">射击间隔</div><div class="__ac_stat_v">' + dr.interval.toFixed(2) + 's</div>' + (!dr.maxed ? '<div class="__ac_stat_d">→ ' + dr.nextInterval.toFixed(2) + 's</div>' : '') + '</div>' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">载弹上限</div><div class="__ac_stat_v">' + dr.maxAmmo + '</div>' + (!dr.maxed ? '<div class="__ac_stat_d">→ ' + dr.nextMaxAmmo + '</div>' : '') + '</div>' +
          '<div class="__ac_stat"><div class="__ac_kpi_lb">补弹耗时</div><div class="__ac_stat_v">' + dr.reload.toFixed(1) + 's</div>' + (!dr.maxed ? '<div class="__ac_stat_d">→ ' + dr.nextReload.toFixed(1) + 's' + (extraDiff ? ' · ' + extraDiff : '') + '</div>' : '') + '</div>' +
        '</div>' +
        '<div class="__ac_footer"><div class="__ac_costs">' + renderCosts(dr.costs) + '</div>' +
        '<button type="button" class="__ac_cta" data-act="up_ammo" ' + ctaDis + ' data-interactive>' + esc(ctaLabel) + '</button></div>' +
      '</div></div>';
  }

  function wireClicks(root) {
    var btns = root.querySelectorAll('button');
    for (var i = 0; i < btns.length; i++) {
      (function (btn) {
        btn.addEventListener('click', function (e) {
          e.stopPropagation();
          if (btn.disabled) return;
          var act = btn.getAttribute('data-act');
          var pad = btn.getAttribute('data-pad');
          var ammo = btn.getAttribute('data-ammo');
          if (act === 'close') send({ cmd: 'close' });
          else if (act === 'back') send({ cmd: 'view_carrier' });
          else if (act === 'up_carrier') send({ cmd: 'upgrade_carrier' });
          else if (act === 'up_ammo') send({ cmd: 'upgrade_ammo' });
          else if (act === 'pop_drone') send({ cmd: 'open_drone', pad: parseInt(btn.getAttribute('data-ppad'), 10) });
          else if (act === 'pop_carrier') send({ cmd: 'open_carrier' });
          else if (pad != null) send({ cmd: 'view_drone', pad: parseInt(pad, 10) });
          else if (ammo != null) send({ cmd: 'switch_ammo', ammo: parseInt(ammo, 10) });
        });
      })(btns[i]);
    }
  }

  window.__AcRender = function (data) {
    if (!data || !data.open) { closeOverlay(); return; }
    closePopover();
    var ov = ensureOverlay();
    ov.innerHTML = data.view === 'drone' ? renderDroneView(data) : renderCarrierView(data);
    wireClicks(ov);
  };

  window.__AcRenderPopover = function (data) {
    if (!data || !data.open) { closePopover(); return; }
    var pop = ensurePopover();
    var x = Math.max(10, Math.min(90, data.x));
    var y = Math.max(18, Math.min(92, data.y));
    pop.style.left = x + '%';
    pop.style.top = y + '%';
    pop.innerHTML = '<div class="__ac_pop_hd"><span>#' + (data.pad + 1) + ' 号无人机</span>' +
      '<span class="__ac_chip ' + stateChipClass(data.state) + '">' + esc(data.state) + '</span></div>' +
      '<button type="button" class="__ac_pop_btn pri" data-act="pop_drone" data-ppad="' + data.pad + '" data-interactive>⚙ 武装升级（' + esc(data.ammoName) + ' Lv' + data.ammoLv + '）</button>' +
      '<button type="button" class="__ac_pop_btn" data-act="pop_carrier" data-interactive>✈ 航母总控台</button>';
    wireClicks(pop);
  };
})();
