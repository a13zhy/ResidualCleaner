// 残留清理者 · 文档专区脚本
(function () {
  'use strict';

  /* 1. 代码块复制按钮（HTML 里不写按钮，统一注入） */
  document.querySelectorAll('.codeblock').forEach(function (block) {
    var head = block.querySelector('.cb-head');
    var pre = block.querySelector('pre');
    if (!head || !pre) return;
    if (head.querySelector('.cb-copy')) return;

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

  /* 2. 侧边目录随滚动高亮 */
  var tocLinks = Array.prototype.slice.call(document.querySelectorAll('.toc a[href^="#"]'));
  if (tocLinks.length) {
    var targets = tocLinks.map(function (a) {
      return document.getElementById(a.getAttribute('href').slice(1));
    });
    var tick = function () {
      var y = window.scrollY + 110;
      var current = -1;
      targets.forEach(function (el, i) {
        if (el && el.offsetTop <= y) current = i;
      });
      tocLinks.forEach(function (a, i) {
        a.classList.toggle('on', i === current);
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

  /* 3. 目录页 / 文档页搜索过滤 */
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
  }

  /* 4. 卡片依次入场（无 IntersectionObserver 也可见） */
  document.querySelectorAll('.card').forEach(function (card, i) {
    card.style.animationDelay = Math.min(i * 45, 360) + 'ms';
  });
})();
