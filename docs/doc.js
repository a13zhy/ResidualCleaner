// 残留清理者 · 文档专区脚本 v2
// 阅读进度 / 代码复制 / 目录高亮 / 全站搜索 / 滚动入场 / 图片灯箱 / 回顶 / 标题锚点
(function () {
  'use strict';

  var reduce = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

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
    var pool = document.querySelectorAll('.prose > h2,.prose > h3,.prose > p,.prose > ul,.prose > ol,.prose > .table-wrap,.prose > .codeblock,.prose > .callout,.prose > blockquote,.prose > .step,.prose > .shot,.prose > .shot-row,.prose > .promo,.cards .card');
    var vh = window.innerHeight || 800;
    pool.forEach(function (el, i) {
      if (el.closest('.lb')) return;
      /* 首屏内的元素不进隐藏队列：避免 JS 未回调时整页空白，也避免首屏闪一下 */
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
    /* 兜底：观察器不回调的环境（旧 webview、截图引擎）里，内容必须仍然可见 */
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
  var shots = document.querySelectorAll('.shot img');
  if (shots.length) {
    var lb = document.createElement('div');
    lb.className = 'lb';
    lb.innerHTML = '<button class="lb-close" type="button" aria-label="关闭">×</button><img alt="" />';
    document.body.appendChild(lb);
    var lbImg = lb.querySelector('img');
    var close = function () { lb.classList.remove('open'); document.body.style.overflow = ''; };
    shots.forEach(function (img) {
      img.addEventListener('click', function () {
        lbImg.src = img.currentSrc || img.src;
        lbImg.alt = img.alt || '';
        lb.classList.add('open');
        document.body.style.overflow = 'hidden';
      });
    });
    lb.addEventListener('click', function (e) {
      if (e.target === lb || e.target.className === 'lb-close') close();
    });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && lb.classList.contains('open')) close();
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
  var input = document.getElementById('docSearch');
  if (input) {
    var scopes = Array.prototype.slice.call(document.querySelectorAll('[data-search]'));
    var empty = document.getElementById('docEmpty');
    var run = function () {
      var q = input.value.trim().toLowerCase();
      var shown = 0;
      scopes.forEach(function (el) {
        var hay = (el.getAttribute('data-search') + ' ' + el.textContent).toLowerCase();
        var hit = !q || hay.indexOf(q) > -1;
        el.style.display = hit ? '' : 'none';
        if (hit) shown++;
      });
      if (empty) empty.style.display = shown ? 'none' : 'block';
    };
    input.addEventListener('input', run);
    input.addEventListener('focus', function () {
      if (!input.value) input.placeholder = '搜索全部文档可点右上角搜索，或按 /';
    });
    input.addEventListener('blur', function () {
      input.placeholder = '搜索：隔离区 / 还原 / 开机自启 / 占用 / 退出码 …';
    });
  }

  /* ---------- 9. 全站搜索 ---------- */
  var nav = document.querySelector('.topnav');
  var smBtn = document.createElement('button');
  smBtn.type = 'button';
  smBtn.className = 'search-btn';
  smBtn.setAttribute('aria-label', '搜索文档');
  smBtn.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.6-3.6"/></svg><span>搜索</span><span class="kbd">/</span>';
  if (nav) nav.appendChild(smBtn);
  else document.body.appendChild(smBtn);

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
    return t.replace(/[&<>"]/g, function (c) {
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

  var render = function (q) {
    rows = [];
    active = 0;
    smBody.innerHTML = '';
    if (!index) return;
    var query = q.trim().toLowerCase();
    var hits = index.filter(function (it) {
      if (!query) return true;
      return (it.t + ' ' + it.s + ' ' + (it.k || '') + ' ' + (it.c || '')).toLowerCase().indexOf(query) > -1;
    }).sort(function (a, b) {
      var at = a.t.toLowerCase().indexOf(query) > -1 ? 0 : 1;
      var bt = b.t.toLowerCase().indexOf(query) > -1 ? 0 : 1;
      return at - bt;
    }).slice(0, 24);

    if (!query) {
      smBody.innerHTML = '<div class="sm-empty">输入关键词。命令、路径、注册表键、错误提示都能搜。</div>';
      smCount.textContent = index.length + ' 条索引';
      return;
    }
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
  sm.addEventListener('click', function (e) { if (e.target === sm) closeSm(); });
  smInput.addEventListener('input', function () {
    loadIndex(function () { render(smInput.value); });
  });
  smInput.addEventListener('keydown', function (e) {
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive(active + 1); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(active - 1); }
    else if (e.key === 'Enter') {
      e.preventDefault();
      if (rows[active]) window.location.href = rows[active].getAttribute('href');
    } else if (e.key === 'Escape') { closeSm(); }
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

  /* 首次进入文档页，索引静默预取，打开时无等待 */
  var idle = window.requestIdleCallback || function (fn) { setTimeout(fn, 1200); };
  idle(function () { loadIndex(function () {}); });
})();
