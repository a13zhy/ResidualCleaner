// 残留清理者 · 站点脚本 v3
// 主题切换 / 阅读进度 / 代码复制 / 目录高亮 / 标题锚点 / 滚动入场 / 图片灯箱
// 回顶 / 目录页筛选 / 全站搜索（含最近与热门）/ PWA 注册
(function () {
  'use strict';

  var reduce = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var STORE = {
    get: function (k) { try { return localStorage.getItem(k); } catch (e) { return null; } },
    set: function (k, v) { try { localStorage.setItem(k, v); } catch (e) {} }
  };

  /* ---------- 0. 主题 ---------- */
  var root = document.documentElement;
  var mqDark = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;

  var applyTheme = function (mode) {
    if (mode === 'light' || mode === 'dark') root.setAttribute('data-theme', mode);
    else root.removeAttribute('data-theme');
  };
  // 允许 ?theme=light|dark|auto 直接指定并记住（便于分享与截图）
  try {
    var qTheme = new URLSearchParams(location.search).get('theme');
    if (qTheme === 'light' || qTheme === 'dark' || qTheme === 'auto') STORE.set('rc_theme', qTheme);
  } catch (e) {}
  applyTheme(STORE.get('rc_theme'));

  var themeBtn = document.createElement('button');
  themeBtn.type = 'button';
  themeBtn.className = 'theme-btn';
  themeBtn.setAttribute('aria-label', '切换配色：跟随系统 / 浅色 / 深色');
  themeBtn.innerHTML =
    '<svg class="i-auto" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><circle cx="12" cy="12" r="8"/><path d="M12 4v16"/><path d="M12 4a8 8 0 0 1 0 16z" fill="currentColor" stroke="none" opacity=".35"/></svg>' +
    '<svg class="i-light" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><circle cx="12" cy="12" r="4"/><path d="M12 3v2M12 19v2M3 12h2M19 12h2M5.6 5.6l1.4 1.4M17 17l1.4 1.4M18.4 5.6L17 7M7 17l-1.4 1.4"/></svg>' +
    '<svg class="i-dark" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><path d="M20 14.5A8.5 8.5 0 0 1 9.5 4a8.5 8.5 0 1 0 10.5 10.5z"/></svg>';

  var nav = document.querySelector('.topnav');
  if (nav) nav.appendChild(themeBtn); else document.body.appendChild(themeBtn);

  themeBtn.addEventListener('click', function () {
    var cur = root.getAttribute('data-theme') || 'auto';
    var next = cur === 'auto' ? 'light' : (cur === 'light' ? 'dark' : 'auto');
    root.classList.add('theme-anim');
    applyTheme(next);
    if (next === 'auto') STORE.set('rc_theme', 'auto'); else STORE.set('rc_theme', next);
    setTimeout(function () { root.classList.remove('theme-anim'); }, 340);
    themeBtn.setAttribute('aria-label', '当前：' + (next === 'auto' ? '跟随系统' : next === 'light' ? '浅色' : '深色') + '，点击切换');
  });
  if (mqDark && mqDark.addEventListener) {
    mqDark.addEventListener('change', function () {
      if (!root.getAttribute('data-theme')) applyTheme('auto');
    });
  }

  /* ---------- 1. 阅读进度条 ---------- */
  var main = document.querySelector('.prose');
  if (main && !document.querySelector('.progress')) {
    var bar = document.createElement('div');
    bar.className = 'progress';
    document.body.appendChild(bar);
    var paint = function () {
      var rect = main.getBoundingClientRect();
      var total = rect.height - window.innerHeight + 90;
      var done = Math.min(Math.max(-rect.top + 60, 0), Math.max(total, 1));
      bar.style.width = (total > 0 ? (done / total) * 100 : 0) + '%';
    };
    window.addEventListener('scroll', paint, { passive: true });
    window.addEventListener('resize', paint);
    paint();
  }

  /* ---------- 2. 代码块复制 ---------- */
  document.querySelectorAll('.codeblock').forEach(function (block) {
    var head = block.querySelector('.cb-head');
    var pre = block.querySelector('pre');
    if (!head || !pre || head.querySelector('.cb-copy')) return;

    var btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'cb-copy';
    btn.textContent = '复制';
    head.appendChild(btn);

    btn.addEventListener('click', function () {
      var text = pre.innerText.replace(/\s+$/, '');
      var done = function () {
        btn.textContent = '已复制';
        btn.classList.add('done');
        setTimeout(function () {
          btn.textContent = '复制';
          btn.classList.remove('done');
        }, 1600);
      };
      if (navigator.clipboard && window.isSecureContext) {
        navigator.clipboard.writeText(text).then(done, fallback);
      } else {
        fallback();
      }
      function fallback() {
        var ta = document.createElement('textarea');
        ta.value = text;
        ta.style.position = 'fixed';
        ta.style.top = '-1000px';
        document.body.appendChild(ta);
        ta.select();
        try { document.execCommand('copy'); done(); }
        catch (e) { btn.textContent = '请手动选择'; }
        document.body.removeChild(ta);
      }
    });
  });

  /* ---------- 3. 侧边目录跟随滚动 ---------- */
  var tocLinks = Array.prototype.slice.call(document.querySelectorAll('.toc a[href^="#"]'));
  if (tocLinks.length) {
    var targets = tocLinks.map(function (a) {
      var id = a.getAttribute('href').slice(1);
      return document.getElementById(id);
    });
    var current = -1;
    var tick = function () {
      var y = window.scrollY + 120;
      var idx = -1;
      targets.forEach(function (el, i) {
        if (el && el.offsetTop <= y) idx = i;
      });
      if (idx === current) return;
      current = idx;
      tocLinks.forEach(function (a, i) {
        a.classList.toggle('on', i === idx);
      });
    };
    var queued = false;
    window.addEventListener('scroll', function () {
      if (queued) return;
      queued = true;
      requestAnimationFrame(function () { tick(); queued = false; });
    }, { passive: true });
    tick();
  }

  /* ---------- 4. 标题锚点（悬停出现 #） ---------- */
  document.querySelectorAll('.prose h2[id],.prose h3[id]').forEach(function (h) {
    var a = document.createElement('a');
    a.className = 'anchor-link';
    a.href = '#' + h.id;
    a.textContent = '#';
    a.setAttribute('aria-label', '本节链接');
    h.appendChild(a);
  });

  /* ---------- 5. 滚动入场 ---------- */
  var revealEls = [];
  if (!reduce && 'IntersectionObserver' in window) {
    var pool = document.querySelectorAll(
      '.prose > h2,.prose > h3,.prose > p,.prose > ul,.prose > ol,.prose > .table-wrap,.prose > .codeblock,' +
      '.prose > .callout,.prose > blockquote,.prose > .step,.prose > .shot,.prose > .shot-row,.prose > .promo,' +
      '.cards .card,.feature-grid .fcard,.stat,.cov,.flow-step,.plan,.split,.dlx,.faq2 details,.tl-item'
    );
    var vh = window.innerHeight || 800;
    pool.forEach(function (el, i) {
      if (el.closest('.lb')) return;
      if (el.getBoundingClientRect().top < vh * 0.85) return;
      el.classList.add('reveal');
      if (i % 3 === 1) el.classList.add('d1');
      if (i % 3 === 2) el.classList.add('d2');
      revealEls.push(el);
    });
    var io = new IntersectionObserver(function (entries) {
      entries.forEach(function (e) {
        if (e.isIntersecting) {
          e.target.classList.add('is-in');
          io.unobserve(e.target);
        }
      });
    }, { rootMargin: '0px 0px -8% 0px', threshold: 0.06 });
    revealEls.forEach(function (el) { io.observe(el); });
    setTimeout(function () {
      var h = window.innerHeight || 800;
      revealEls.forEach(function (el) {
        if (el.getBoundingClientRect().top < h) el.classList.add('is-in');
      });
    }, 900);
    setTimeout(function () {
      revealEls.forEach(function (el) { el.classList.add('is-in'); });
    }, 3200);
  }

  /* ---------- 6. 图片灯箱 ---------- */
  var shots = document.querySelectorAll('.shot img, .split-art .shot img');
  if (shots.length) {
    var lb = document.createElement('div');
    lb.className = 'lb';
    lb.innerHTML = '<button class="lb-close" type="button" aria-label="关闭">×</button><img alt="" />';
    document.body.appendChild(lb);
    var lbImg = lb.querySelector('img');
    var closeLb = function () { lb.classList.remove('open'); document.body.style.overflow = ''; };
    shots.forEach(function (img) {
      img.addEventListener('click', function () {
        lbImg.src = img.currentSrc || img.src;
        lbImg.alt = img.alt || '';
        lb.classList.add('open');
        document.body.style.overflow = 'hidden';
      });
    });
    lb.addEventListener('click', function (e) {
      if (e.target === lb || e.target.className === 'lb-close') closeLb();
    });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && lb.classList.contains('open')) closeLb();
    });
  }

  /* ---------- 7. 回到顶部 ---------- */
  var toTop = document.createElement('button');
  toTop.className = 'to-top';
  toTop.type = 'button';
  toTop.setAttribute('aria-label', '回到顶部');
  toTop.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M12 19V5M5 12l7-7 7 7"/></svg>';
  document.body.appendChild(toTop);
  toTop.addEventListener('click', function () {
    window.scrollTo({ top: 0, behavior: reduce ? 'auto' : 'smooth' });
  });
  window.addEventListener('scroll', function () {
    toTop.classList.toggle('show', window.scrollY > 620);
  }, { passive: true });

  /* ---------- 8. 目录页即时筛选 ---------- */
  var filterInput = document.getElementById('docSearch');
  if (filterInput) {
    var scopes = Array.prototype.slice.call(document.querySelectorAll('[data-search]'));
    var empty = document.getElementById('docEmpty');
    var runFilter = function () {
      var q = filterInput.value.trim().toLowerCase();
      var shown = 0;
      scopes.forEach(function (el) {
        var hay = (el.getAttribute('data-search') + ' ' + el.textContent).toLowerCase();
        var hit = !q || hay.indexOf(q) > -1;
        el.style.display = hit ? '' : 'none';
        if (hit) shown++;
      });
      if (empty) empty.style.display = shown ? 'none' : 'block';
    };
    filterInput.addEventListener('input', runFilter);
    filterInput.addEventListener('focus', function () {
      if (!filterInput.value) filterInput.placeholder = '搜索全部文档可点右上角搜索，或按 /';
    });
    filterInput.addEventListener('blur', function () {
      filterInput.placeholder = '搜索：隔离区 / 还原 / 开机自启 / 占用 / 退出码 …';
    });
  }

  /* ---------- 9. 全站搜索 ---------- */
  var smBtn = document.createElement('button');
  smBtn.type = 'button';
  smBtn.className = 'search-btn';
  smBtn.setAttribute('aria-label', '搜索文档');
  smBtn.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.6-3.6"/></svg><span>搜索</span><span class="kbd">/</span>';
  if (nav) nav.appendChild(smBtn); else document.body.appendChild(smBtn);

  var sm = document.createElement('div');
  sm.className = 'sm';
  sm.innerHTML =
    '<div class="sm-box" role="dialog" aria-modal="true" aria-label="搜索文档">' +
      '<div class="sm-head">' +
        '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.6-3.6"/></svg>' +
        '<input type="search" placeholder="搜索命令、路径、错误码、功能名…" aria-label="搜索关键词" autocomplete="off" />' +
        '<button class="sm-close" type="button">Esc</button>' +
      '</div>' +
      '<div class="sm-body" role="listbox"></div>' +
      '<div class="sm-foot"><span><kbd>↑</kbd><kbd>↓</kbd> 选择</span><span><kbd>Enter</kbd> 打开</span><span><kbd>/</kbd> 唤出</span><span style="margin-left:auto" class="sm-count"></span></div>' +
    '</div>';
  document.body.appendChild(sm);

  var smInput = sm.querySelector('input');
  var smBody = sm.querySelector('.sm-body');
  var smCount = sm.querySelector('.sm-count');
  var rows = [];
  var active = 0;
  var index = null;
  var loading = false;

  var loadIndex = function (cb) {
    if (index) return cb();
    if (loading) {
      setTimeout(function () { loadIndex(cb); }, 120);
      return;
    }
    loading = true;
    var s = document.createElement('script');
    s.src = 'search-index.js';
    s.onload = function () { index = window.RC_DOC_INDEX || []; loading = false; cb(); };
    s.onerror = function () { index = []; loading = false; cb(); };
    document.head.appendChild(s);
  };

  var esc = function (t) {
    return String(t).replace(/[&<>"]/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c];
    });
  };
  var mark = function (text, q) {
    var t = esc(text);
    if (!q) return t;
    var safe = esc(q).replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    return t.replace(new RegExp('(' + safe + ')', 'ig'), '<mark>$1</mark>');
  };
  var snippet = function (text, q) {
    if (!q) return text.slice(0, 90);
    var i = text.toLowerCase().indexOf(q.toLowerCase());
    if (i < 0) return text.slice(0, 90);
    var start = Math.max(0, i - 26);
    return (start > 0 ? '…' : '') + text.slice(start, start + 96) + (text.length > start + 96 ? '…' : '');
  };

  var getRecents = function () {
    try { return JSON.parse(STORE.get('rc_recent') || '[]').slice(0, 5); } catch (e) { return []; }
  };
  var pushRecent = function (q) {
    q = (q || '').trim();
    if (!q) return;
    var list = getRecents().filter(function (x) { return x !== q; });
    list.unshift(q);
    STORE.set('rc_recent', JSON.stringify(list.slice(0, 5)));
  };

  var hot = ['隔离区', '还原', 'plan', 'agent', 'push', '便携', '退出码', '开机自启', '占用', '规则库'];

  var render = function (q) {
    rows = [];
    active = 0;
    smBody.innerHTML = '';
    if (!index) return;
    var query = q.trim().toLowerCase();
    if (!query) {
      var recents = getRecents();
      var html = '';
      if (recents.length) {
        html += '<div class="sm-empty" style="padding:14px 14px 6px;text-align:left;font-size:11.5px">最近搜索</div>' +
          '<div style="display:flex;gap:8px;flex-wrap:wrap;padding:0 14px 12px">' +
          recents.map(function (r) {
            return '<button type="button" class="seg" data-recent="' + esc(r) + '" style="height:28px;font-size:12px">' + esc(r) + '</button>';
          }).join('') + '</div>';
      }
      html += '<div class="sm-empty" style="padding:12px 14px 6px;text-align:left;font-size:11.5px">常搜</div>' +
        '<div style="display:flex;gap:8px;flex-wrap:wrap;padding:0 14px 16px">' +
        hot.map(function (h) {
          return '<button type="button" class="seg" data-hot="' + esc(h) + '" style="height:28px;font-size:12px">' + esc(h) + '</button>';
        }).join('') + '</div>';
      smBody.innerHTML = html;
      smCount.textContent = index.length + ' 条索引';
      return;
    }
    var hits = index.filter(function (it) {
      return (it.t + ' ' + it.s + ' ' + (it.k || '') + ' ' + (it.c || '')).toLowerCase().indexOf(query) > -1;
    }).sort(function (a, b) {
      var at = a.t.toLowerCase().indexOf(query) > -1 ? 0 : 1;
      var bt = b.t.toLowerCase().indexOf(query) > -1 ? 0 : 1;
      return at - bt;
    }).slice(0, 24);

    if (!hits.length) {
      smBody.innerHTML = '<div class="sm-empty">没有匹配「' + esc(q) + '」。换个词，或去 <a href="docs.html">文档目录</a> 逐篇看。</div>';
      smCount.textContent = '0 条';
      return;
    }
    hits.forEach(function (it, i) {
      var a = document.createElement('a');
      a.className = 'sm-item' + (i === 0 ? ' on' : '');
      a.href = it.u;
      a.innerHTML =
        '<div class="sm-cat">' + esc(it.c || '文档') + '</div>' +
        '<div class="sm-t">' + mark(it.t, q) + '</div>' +
        '<div class="sm-s">' + mark(snippet(it.s, q), q) + '</div>';
      smBody.appendChild(a);
      rows.push(a);
    });
    smCount.textContent = hits.length + ' 条';
  };

  var openSm = function () {
    sm.classList.add('open');
    document.body.style.overflow = 'hidden';
    loadIndex(function () {
      render(smInput.value);
      smInput.focus();
    });
  };
  var closeSm = function () {
    sm.classList.remove('open');
    document.body.style.overflow = '';
    smInput.value = '';
  };
  var setActive = function (i) {
    if (!rows.length) return;
    active = (i + rows.length) % rows.length;
    rows.forEach(function (r, j) { r.classList.toggle('on', j === active); });
    rows[active].scrollIntoView({ block: 'nearest' });
  };

  smBtn.addEventListener('click', openSm);
  sm.querySelector('.sm-close').addEventListener('click', closeSm);
  sm.addEventListener('click', function (e) {
    if (e.target === sm) closeSm();
    var chip = e.target.closest ? e.target.closest('[data-hot],[data-recent]') : null;
    if (chip) {
      smInput.value = chip.getAttribute('data-hot') || chip.getAttribute('data-recent') || '';
      render(smInput.value);
      smInput.focus();
    }
  });
  smInput.addEventListener('input', function () {
    loadIndex(function () { render(smInput.value); });
  });
  smInput.addEventListener('keydown', function (e) {
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive(active + 1); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(active - 1); }
    else if (e.key === 'Enter') {
      e.preventDefault();
      if (rows[active]) {
        pushRecent(smInput.value);
        window.location.href = rows[active].getAttribute('href');
      }
    } else if (e.key === 'Escape') { closeSm(); }
  });
  smBody.addEventListener('click', function (e) {
    if (e.target.closest && e.target.closest('.sm-item')) pushRecent(smInput.value);
  });
  document.addEventListener('keydown', function (e) {
    var tag = (e.target.tagName || '').toLowerCase();
    var typing = tag === 'input' || tag === 'textarea' || e.target.isContentEditable;
    if ((e.key === '/' && !typing) || ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k')) {
      e.preventDefault();
      openSm();
      return;
    }
    if (e.key === 'Escape' && sm.classList.contains('open')) closeSm();
  });

  var idle = window.requestIdleCallback || function (fn) { setTimeout(fn, 1200); };
  idle(function () { loadIndex(function () {}); });

  /* ---------- 10. PWA / 离线缓存 ---------- */
  if ('serviceWorker' in navigator && window.isSecureContext) {
    window.addEventListener('load', function () {
      navigator.serviceWorker.register('sw.js').catch(function () {});
    });
  }
})();
