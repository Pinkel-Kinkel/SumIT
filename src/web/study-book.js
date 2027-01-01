// A study page as a small book: the pages are listed on the right (overview, summary, homework); the homework is grouped by question,
// and questions that are not for this lecture are not shown at all.
(function () {
  var NAMES = { over: 'סקירה', sum: 'הסיכום', hw: 'שיעורי בית' };
  var ICONS = { over: '', sum: '', hw: '' };
  var LONG = { over: 'סקירה: מה חובה לדעת', sum: 'הסיכום', hw: 'שיעורי בית' };


  // Dark by default; light only when the student chose it (the choice is remembered on this PC).
  function currentTheme() {
    var t = document.documentElement.getAttribute('data-theme');
    if (t === 'dark' || t === 'light') return t;
    return 'dark';
  }
  function applyTheme(t) { document.documentElement.setAttribute('data-theme', t); try { fixContrast(); } catch (e) { } }

  // A page written with its own light boxes (a pale background set in the page itself) becomes light text on a light box in the dark
  // theme. In the dark theme the text inside such a box is darkened (and a figure drawn on a white sheet gets dark ink); in the
  // light theme everything goes back to what the page says.
  function rgbOf(c) { var m = /rgba?\(([\d.]+)[ ,]+([\d.]+)[ ,]+([\d.]+)(?:[ ,/]+([\d.]+))?/.exec(c || ''); return m ? [+m[1], +m[2], +m[3], m[4] === undefined ? 1 : +m[4]] : null; }
  function lum(c) { return (0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]) / 255; }
  function lightBackground(el) {
    for (var n = el; n && n.nodeType === 1; n = n.parentElement) {
      var bg = rgbOf(getComputedStyle(n).backgroundColor);
      if (bg && bg[3] > 0.6) return lum(bg) > 0.72;
      if (n.classList && n.classList.contains('wrap')) break;
    }
    return false;
  }
  // Remembers what the page itself said inline, so the light theme can put it back exactly.
  function setInk(el, prop, val) {
    var saved = {}; try { saved = JSON.parse(el.getAttribute('data-ink') || '{}'); } catch (e) { saved = {}; }
    if (!(prop in saved)) saved[prop] = [el.style.getPropertyValue(prop), el.style.getPropertyPriority(prop)];
    el.setAttribute('data-ink', JSON.stringify(saved));
    el.style.setProperty(prop, val, 'important');
  }
  function clearInk(el) {
    var saved = {}; try { saved = JSON.parse(el.getAttribute('data-ink') || '{}'); } catch (e) { saved = {}; }
    for (var prop in saved) { el.style.removeProperty(prop); if (saved[prop][0]) el.style.setProperty(prop, saved[prop][0], saved[prop][1]); }
    el.removeAttribute('data-ink');
  }
  function fixContrast() {
    var root = document.querySelector('.wrap'); if (!root) return;
    var all = root.querySelectorAll('*'), i, el, cs;
    for (i = 0; i < all.length; i++) if (all[i].hasAttribute('data-ink')) clearInk(all[i]);
    if (currentTheme() !== 'dark') return;
    // 1. A box the page painted light becomes a dark box (the page's own light colours would glare on the dark page).
    for (i = 0; i < all.length; i++) {
      el = all[i]; if (/^(script|style)$/i.test(el.tagName) || el instanceof SVGElement) continue;
      var bg = rgbOf(getComputedStyle(el).backgroundColor);
      if (bg && bg[3] > 0.6 && lum(bg) > 0.72) setInk(el, 'background-color', '#1c2538');
    }
    // 2. Text the page coloured dark now sits on a dark box or the dark page: it turns light.
    for (i = 0; i < all.length; i++) {
      el = all[i]; if (/^(script|style)$/i.test(el.tagName) || el instanceof SVGElement) continue;
      var col = rgbOf(getComputedStyle(el).color);
      if (col && lum(col) < 0.45 && !lightBackground(el)) setInk(el, 'color', '#ecebe6');
    }
    // 3. Figures: a white sheet disappears, and ink that is almost black turns light.
    var svgs = root.querySelectorAll('svg');
    for (i = 0; i < svgs.length; i++) {
      var s = svgs[i], vb = (s.getAttribute('viewBox') || '').split(/[ ,]+/).map(Number), parts = s.querySelectorAll('*'), k;
      for (k = 0; k < parts.length; k++) {
        var part = parts[k]; cs = getComputedStyle(part);
        var f = cs.fill && cs.fill !== 'none' ? rgbOf(cs.fill) : null, st = cs.stroke && cs.stroke !== 'none' ? rgbOf(cs.stroke) : null;
        if (f && lum(f) > 0.9 && part.tagName.toLowerCase() === 'rect' && vb.length === 4 && (parseFloat(part.getAttribute('width')) || 0) >= vb[2] * 0.85) setInk(part, 'fill', 'transparent');
        else if (f && lum(f) < 0.2 && f[3] > 0.5) setInk(part, 'fill', '#e6e9f2');
        if (st && lum(st) < 0.2 && st[3] > 0.5) setInk(part, 'stroke', '#cbd2e0');
      }
    }
  }
  if (window.matchMedia) { try { matchMedia('(prefers-color-scheme: dark)').addEventListener('change', function () { fixContrast(); }); } catch (e) { } }
  try { var saved = localStorage.getItem('sumit-study-theme'); applyTheme(saved === 'light' ? 'light' : 'dark'); } catch (e) { applyTheme('dark'); }
  function themeButton(parent) {
    var b = document.createElement('button'); b.type = 'button'; b.className = 'booktheme' + (parent ? '' : ' floating');
    function label() { b.textContent = currentTheme() === 'dark' ? 'מצב בהיר' : 'מצב כהה'; }
    b.onclick = function () { var n = currentTheme() === 'dark' ? 'light' : 'dark'; applyTheme(n); try { localStorage.setItem('sumit-study-theme', n); } catch (e) { } label(); };
    label(); (parent || document.body).appendChild(b); return b;
  }
  function kindOf(h) {
    var id = h.id || '', t = h.textContent || '';
    // The end-of-semester exam page: what to expect / how to answer / formulas, the course summary, the exam questions.
    if (/^(expect|answer)$/.test(id)) return 'over';
    if (/^(exam-questions|practice)$/.test(id)) return 'hw';
    if (id === 'course-summary') return 'sum';
    if (/^use/.test(id) || /שיעורי בית|שימוש בתרגילים|תרגילים|פתרונות/.test(t)) return 'hw';
    if (/^(must|cheat)$/.test(id) || /חובה|לדלג|קבועים|יחידות/.test(t)) return 'over';
    return 'sum';
  }
  function isNotYet(el) {
    if (!el.classList) return false;
    if (el.tagName === 'DETAILS' || el.tagName === 'H2' || el.querySelector('details')) return false;
    if (el.classList.contains('notyet')) return true;
    return /לא לעשות עדיין/.test((el.textContent || '').slice(0, 200)) && /callout|alert|note|warn|err/.test(el.className || '');
  }
  // A question that waits for a later lecture only confuses here, so it is not shown: its card, the note about it and links to it go.
  // Older pages still carry them (class notyet); the lecture that teaches the material has the full question.
  function dropDeferred(wrap) {
    var ids = {};
    Array.prototype.forEach.call(wrap.querySelectorAll('details.q.notyet, details.q[data-homework-status="deferred"]'), function (q) {
      if (q.id) ids[q.id] = true;
      Array.prototype.forEach.call(q.querySelectorAll('[id]'), function (e) { ids[e.id] = true; });
      q.remove();
    });
    Array.prototype.forEach.call(wrap.querySelectorAll('.notyet, .callout, .alert, .note, .warn'), function (e) { if (isNotYet(e) || e.classList.contains('notyet') && !e.querySelector('details.q')) e.remove(); });
    Array.prototype.forEach.call(wrap.querySelectorAll('a[href^="#"]'), function (a) {
      if (!ids[decodeURIComponent(a.getAttribute('href').slice(1))]) return;
      var li = a.closest('li');
      if (li && li.querySelectorAll('a').length === 1) li.remove(); else a.replaceWith(document.createTextNode(a.textContent));
    });
  }
  // The homework page opens with what to solve and the questions. Where the files came from and how the solutions were checked
  // is kept, closed, at the end of the page; the same remark is not repeated under every question.
  function quietNotes(page) {
    var notes = [], k = page.firstElementChild, unverified = page.querySelectorAll('p.unverified');
    for (; k && !k.matches('h3,details,section:not(.card)'); k = k.nextElementSibling)
      if (k.matches('p,.callout,.src-note,.progress') && !k.matches('.recommended,.recipe')) notes.push(k);
    Array.prototype.forEach.call(unverified, function (e) { e.remove(); });
    if (!page.querySelector('details.q')) return;
    if (unverified.length) { var p = document.createElement('p'); p.textContent = 'חלק מהפתרונות בדף לא הושוו לפתרון רשמי.'; notes.push(p); }
    if (!notes.length) return;
    var box = document.createElement('details'), s = document.createElement('summary'); box.className = 'page-notes';
    s.textContent = 'מקורות והערות'; box.appendChild(s); notes.forEach(function (e) { box.appendChild(e); });
    page.insertBefore(box, page.querySelector('.pagenav'));
  }


  var EMOJI = /[\u{1F300}-\u{1FAFF}\u{1F000}-\u{1F2FF}\u{2600}-\u{26FF}\u{2700}-\u{27BF}\u{2B50}\u{2B55}\u{FE0F}\u{200D}]/gu;
  function stripEmoji() {
    var w = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, null), n, list = [];
    while ((n = w.nextNode())) list.push(n);
    list.forEach(function (t) {
      var p = t.parentNode; if (!p || /^(SCRIPT|STYLE|TEXTAREA)$/.test(p.nodeName) || (p.closest && p.closest('.katex,.chev,svg'))) return;
      var v = t.nodeValue, c = v.replace(EMOJI, function (m) { return /[\u2713\u2714\u2717\u2718]/.test(m) ? m : ''; }).replace(/^\s{2,}/, ' ');
      if (c !== v) t.nodeValue = c;
    });
  }

  // "תרגיל בית 5.pdf" is drawn as "pdf.5" inside a Hebrew line, and the ending tells the student nothing.
  function plainFileNames() {
    Array.prototype.forEach.call(document.querySelectorAll('.src,.question-source,.exam-like,.where,.src-note'), function (e) {
      var w = document.createTreeWalker(e, NodeFilter.SHOW_TEXT, null), n;
      while ((n = w.nextNode())) if (/\.pdf/i.test(n.nodeValue)) n.nodeValue = n.nodeValue.replace(/([^\s\/\\])\.pdf\b/gi, '$1');
    });
  }

  function build() {
    var wrap = document.querySelector('.wrap');
    if (!wrap || wrap.getAttribute('data-book')) return;
    dropDeferred(wrap);
    var kids = Array.prototype.slice.call(wrap.children), first = -1, i;
    // A part is either a bare <h2> or a card that opens with its <h2> (<section id="must"><h2>...): newer pages are written the second way.
    function headOf(k) {
      if (k.tagName === 'H2') return k;
      var f = k.firstElementChild;
      if (k.tagName === 'SECTION' && f && f.tagName === 'H2') return { id: f.id || k.id || '', textContent: f.textContent || '' };
      return null;
    }
    for (i = 0; i < kids.length; i++) if (headOf(kids[i])) { first = i; break; }
    var topics = kids.filter(function (k) { return k.tagName === 'SECTION' && k.id && k.classList.contains('topic'); });
    if (topics.length > 2) { buildTopics(wrap, kids, topics); return; }
    if (first < 0) return;
    if (wrap.querySelector('h2#expect, h2#exam-questions')) {
      NAMES = { over: 'מה צפוי במבחן', sum: 'סיכום הקורס', hw: 'שאלות ממבחנים' };
      LONG = { over: 'מה צפוי במבחן ואיך כותבים תשובה', sum: 'סיכום הקורס', hw: 'שאלות ממבחנים ומבחן תרגול' };
    }

    var g = { over: [], sum: [], hw: [] }, cur = 'sum', ended = false, lead = [];
    for (i = 0; i < first; i++) {
      var p = kids[i];
      if (p.tagName === 'HEADER' || p.tagName === 'NAV' || p.tagName === 'STYLE' || p.tagName === 'SCRIPT') continue;
      lead.push(p);
    }
    for (i = first; i < kids.length; i++) {
      var k = kids[i];
      if (k.tagName === 'FOOTER' || k.tagName === 'SCRIPT' || k.tagName === 'STYLE') ended = true;
      if (ended) continue;
      var hk = headOf(k); if (hk) cur = kindOf(hk);
      g[cur].push(k);
    }
    var order = ['over', 'sum', 'hw'].filter(function (n) { return g[n].length > 0; });
    if (order.length < 2) { return; }
    wrap.setAttribute('data-book', '1');

    var toc = wrap.querySelector('nav.toc');
    var grid = document.createElement('div'); grid.className = 'bookgrid';
    var side = document.createElement('aside'); side.className = 'booktabs';
    var main = document.createElement('div'); main.className = 'bookmain';
    var reading = document.createElement('div'); reading.className = 'bookreading';
    var pin = document.createElement('aside'); pin.className = 'book-question-pin'; pin.hidden = true;
    pin.setAttribute('aria-label', 'השאלה לצד ההסבר');
    reading.appendChild(pin); reading.appendChild(main);
    grid.appendChild(side); grid.appendChild(reading);
    var controls = document.createElement('div'); controls.className = 'book-controls';
    var menuToggle = document.createElement('button'); menuToggle.type = 'button';
    menuToggle.setAttribute('aria-controls', 'sumit-book-sections'); side.id = 'sumit-book-sections';
    controls.appendChild(menuToggle); wrap.insertBefore(controls, kids[first]);
    var collapsed = false, pinned = null, printQuestion = null;
    function collapseSections(value) {
      collapsed = value; grid.classList.toggle('tabs-collapsed', value); side.hidden = value;
      menuToggle.textContent = value ? 'הצג סעיפים ☰' : 'הסתר סעיפים ☰';
      menuToggle.setAttribute('aria-expanded', String(!value));
    }
    menuToggle.onclick = function () { collapseSections(!collapsed); if (pinned) pinned.previousCollapsed = collapsed; };
    collapseSections(false);
    function restoreQuestion() {
      if (!pinned) return;
      var old = pinned; pinned = null;
      old.placeholder.parentNode.replaceChild(old.question, old.placeholder);
      pin.replaceChildren(); pin.hidden = true;
      reading.classList.remove('with-question'); wrap.classList.remove('has-question');
      collapseSections(old.previousCollapsed);
    }
    function pinQuestion(question) {
      if (pinned && pinned.question === question) return;
      restoreQuestion();
      var placeholder = document.createComment('question reading position');
      question.parentNode.insertBefore(placeholder, question);
      pinned = { question:question, placeholder:placeholder, previousCollapsed:collapsed };
      var head = document.createElement('div'); head.className = 'book-pin-head';
      var title = document.createElement('b'); title.textContent = 'השאלה שלך'; head.appendChild(title);
      var back = document.createElement('button'); back.type = 'button'; back.textContent = 'חזרה לתרגיל';
      back.onclick = function () { goBack(function () { restoreQuestion(); show('hw', false); question.open = true; question.scrollIntoView({block:'start'}); }); };
      var close = document.createElement('button'); close.type = 'button'; close.textContent = 'סגור';
      close.onclick = restoreQuestion; head.appendChild(back); head.appendChild(close);
      pin.appendChild(head); pin.appendChild(question); question.open = true; pin.hidden = false;
      reading.classList.add('with-question'); wrap.classList.add('has-question'); collapseSections(true);
    }
    addEventListener('beforeprint', function () { printQuestion = pinned && pinned.question; restoreQuestion(); });
    addEventListener('afterprint', function () { if (printQuestion) pinQuestion(printQuestion); printQuestion = null; });
    wrap.insertBefore(grid, kids[first]);
    if (toc) main.appendChild(toc);

    var pages = {};
    order.forEach(function (n) {
      var s = document.createElement('section'); s.className = 'bookpage'; s.id = 'bp-' + n; main.appendChild(s); pages[n] = s;
      var h = document.createElement('h1'); h.className = 'bookpage-title print-only'; h.textContent = LONG[n]; s.appendChild(h);
    });
    lead.forEach(function (e) { (pages.over || pages.sum).appendChild(e); });
    order.forEach(function (n) { g[n].forEach(function (e) { pages[n].appendChild(e); }); });
    // Tabs on the right, with a number: the student sees there are pages and where he is.
    var label = document.createElement('div'); label.className = 'booklabel'; label.textContent = 'עמודים'; side.appendChild(label);
    order.forEach(function (n, ix) {
      var b = document.createElement('button'); b.type = 'button'; b.setAttribute('data-p', n);
      b.innerHTML = '<span class="bn">' + (ix + 1) + '</span><span class="bt">' + NAMES[n] + '</span>';
      b.onclick = function () { if (n === 'hw' && returnTo) { goBack(); return; } restoreQuestion(); show(n, true); };
      side.appendChild(b);
    });

    themeButton(side);

    // Bottom of each page: the way to the next one.
    order.forEach(function (n, ix) {
      if (ix >= order.length - 1) return;
      var nav = document.createElement('div'); nav.className = 'pagenav';
      var next = document.createElement('button'); next.type = 'button'; next.textContent = 'לעמוד הבא: ' + NAMES[order[ix + 1]] + ' ←';
      next.onclick = function () { show(order[ix + 1], true); };
      nav.appendChild(next); pages[n].appendChild(nav);
    });

    markReveals(main);
    if (pages.hw) { plainFileNames(); repeatFigures(pages.hw); quietNotes(pages.hw); foldBackground(pages.hw); shortSolutions(pages.hw); markAsk(pages.hw); groupQuestions(pages.hw); }
    if (pages.hw) solvedCount(pages.hw, side.querySelector('button[data-p="hw"]'));

    // The link in the homework the student followed to an explanation: "back" returns exactly there, not to the
    // top of the homework or of the question. A history entry lets the browser/phone back button do the same.
    var returnTo = null;
    function backToLink() {
      var a = returnTo; returnTo = null; if (!a) return false;
      restoreQuestion(); show('hw', false);
      for (var p = a; p; p = p.parentElement) if (p.tagName === 'DETAILS') p.open = true;
      a.scrollIntoView({block:'center'});
      a.classList.add('book-return'); setTimeout(function () { a.classList.remove('book-return'); }, 2200);
      return true;
    }
    function goBack(otherwise) {
      if (returnTo && history.state && history.state.sumitReturn) { history.back(); return; }
      if (!backToLink() && otherwise) otherwise();
    }
    addEventListener('popstate', function () { backToLink(); });
    function pageOf(el) { var p = el.closest ? el.closest('.bookpage') : null; return p ? p.id.slice(3) : null; }
    function show(n, top) {
      document.dispatchEvent(new Event('sumit-shown'));
      order.forEach(function (x) { pages[x].classList.toggle('on', x === n); });
      Array.prototype.forEach.call(side.querySelectorAll('button'), function (b) { b.classList.toggle('on', b.getAttribute('data-p') === n); });
      Array.prototype.forEach.call(document.querySelectorAll('nav.toc a[href^="#"]'), function (a) {
        var t = document.getElementById(decodeURIComponent(a.getAttribute('href').slice(1))), pg = t ? pageOf(t) : null;
        a.style.display = (pg && pg !== n) ? 'none' : '';
      });
      if (top) { try { grid.scrollIntoView(); } catch (e) { } }
    }
    function goHash() {
      var id = decodeURIComponent(location.hash.slice(1)), t = id && document.getElementById(id), pg = t && pageOf(t);
      if (pg) { show(pg, false); for (var up = t; up; up = up.parentElement) if (up.tagName === 'DETAILS') up.open = true; t.scrollIntoView(); }
    }
    Array.prototype.forEach.call(document.querySelectorAll('nav.toc a[href^="#"]'), function (a) {
      a.addEventListener('click', function (ev) {
        var t = document.getElementById(decodeURIComponent(a.getAttribute('href').slice(1))), pg = t && pageOf(t);
        if (pg) { ev.preventDefault(); show(pg, false); t.scrollIntoView(); }
      });
    });
    // A link inside the text to another page's section opens that page first.
    document.addEventListener('click', function (ev) {
      var a = ev.target.closest ? ev.target.closest('a[href^="#"]') : null; if (!a || a.closest('nav.toc')) return;
      var t = document.getElementById(decodeURIComponent(a.getAttribute('href').slice(1))), pg = t && pageOf(t);
      if (pg) {
        ev.preventDefault();
        var question = a.closest('details.q');
        if (pageOf(a) === 'hw' && pg !== 'hw') {
          returnTo = a;
          try { if (!(history.state && history.state.sumitReturn)) history.pushState({ sumitReturn: 1 }, ''); } catch (e) { }
        }
        if (question && pg !== 'hw') pinQuestion(question);
        else if (pg === 'hw') restoreQuestion();
        show(pg, false);
        for (var parent = t; parent; parent = parent.parentElement) if (parent.tagName === 'DETAILS') parent.open = true;
        t.scrollIntoView({block:'start'});
      }
    });
    addEventListener('hashchange', goHash);
    show(order[0], false); goHash();

    // Two ways in, right under the title: read the lecture, or go straight to the questions (each type has its recipe).
    var head = document.querySelector('header.top');
    if (head && !head.querySelector('.book-paths')) {
      var words = ((pages.over ? pages.over.textContent : '') + ' ' + (pages.sum ? pages.sum.textContent : '')).split(/\s+/).length, mins = Math.max(3, Math.round(words / 180));
      var count = main.querySelectorAll('details.q').length;
      var paths = document.createElement('div'); paths.className = 'book-paths';
      function path(page, title, sub, primary) {
        var b = document.createElement('button'); b.type = 'button'; b.className = 'book-path' + (primary ? ' primary' : '');
        b.innerHTML = '<b></b><small></small>'; b.querySelector('b').textContent = title; b.querySelector('small').textContent = sub;
        b.onclick = function () { restoreQuestion(); show(page, true); }; paths.appendChild(b);
      }
      if (pages.over || pages.sum) path(pages.over ? 'over' : 'sum', 'לקרוא את הסיכום', 'כ-' + mins + ' דקות', false);
      if (pages.hw) path('hw', 'לפתור שאלות', count + ' שאלות, עם מתכון ופתרון מלא', true);
      head.appendChild(paths);
    }
    // A thin bar at the top shows how far down the page the student is.
    if (!document.querySelector('.book-readbar')) {
      var bar = document.createElement('div'); bar.className = 'book-readbar'; bar.innerHTML = '<i></i>'; document.body.appendChild(bar);
      var fill = function () { var max = document.documentElement.scrollHeight - innerHeight; bar.firstChild.style.width = (max > 0 ? Math.min(100, 100 * scrollY / max) : 0) + '%'; };
      addEventListener('scroll', fill, { passive: true }); fill();
    }
  }

  // The exam page: every topic is a page of its own (<section class="topic" id data-tab data-part>), listed by part on the right.
  function buildTopics(wrap, kids, topics) {
    wrap.setAttribute('data-book', '1'); wrap.classList.add('topic-book'); markAsk(wrap);
    var toc = wrap.querySelector('nav.toc'); if (toc) toc.remove();
    var controls = document.createElement('div'); controls.className = 'book-controls';
    var toggle = document.createElement('button'); toggle.type = 'button'; toggle.setAttribute('aria-controls', 'sumit-book-sections'); controls.appendChild(toggle);
    var grid = document.createElement('div'); grid.className = 'bookgrid';
    var side = document.createElement('aside'); side.className = 'booktabs'; side.id = 'sumit-book-sections';
    var main = document.createElement('div'); main.className = 'bookmain';
    grid.appendChild(side); grid.appendChild(main);
    wrap.insertBefore(controls, topics[0]); wrap.insertBefore(grid, topics[0]);
    var part = null, tabs = {}, current = null, KEY = 'sumit-topic:' + location.pathname;
    function tabName(t) { var h = t.querySelector('h2'); return t.getAttribute('data-tab') || (h ? h.textContent : t.id); }
    topics.forEach(function (t, ix) {
      var p = t.getAttribute('data-part') || '';
      if (p !== part) { part = p; if (p) { var l = document.createElement('div'); l.className = 'booklabel'; l.textContent = p; side.appendChild(l); } }
      var b = document.createElement('button'); b.type = 'button'; b.setAttribute('data-p', t.id);
      var name = document.createElement('span'); name.className = 'bt'; name.textContent = tabName(t); b.appendChild(name);
      b.onclick = function () { go(t.id, true); }; side.appendChild(b); tabs[t.id] = b;
      t.classList.add('bookpage'); main.appendChild(t);
      if (ix < topics.length - 1) {
        var nav = document.createElement('div'); nav.className = 'pagenav';
        var next = document.createElement('button'); next.type = 'button'; next.textContent = 'לנושא הבא: ' + tabName(topics[ix + 1]) + ' ←';
        next.onclick = function () { go(topics[ix + 1].id, true); }; nav.appendChild(next); t.appendChild(nav);
      }
      solvedCount(t, b);
    });
    themeButton(side); markReveals(main);
    function narrow() { return window.matchMedia && matchMedia('(max-width:760px)').matches; }
    function collapse(v) {
      grid.classList.toggle('tabs-collapsed', v); side.hidden = v;
      toggle.textContent = v ? 'כל הנושאים ☰' : 'הסתר נושאים ☰'; toggle.setAttribute('aria-expanded', String(!v));
    }
    toggle.onclick = function () { collapse(!side.hidden); };
    function show(id) {
      document.dispatchEvent(new Event('sumit-shown'));
      current = id; wrap.classList.toggle('in-topic', id !== topics[0].id);
      topics.forEach(function (t) { t.classList.toggle('on', t.id === id); tabs[t.id].classList.toggle('on', t.id === id); });
      if (side.scrollHeight > side.clientHeight) { var tab = tabs[id]; side.scrollTop = tab.offsetTop - side.clientHeight / 2; }
      try { localStorage.setItem(KEY, id); } catch (e) { }
    }
    // Every move is a step in the history: the back button returns to the topic and the place the student came from.
    function remember() { try { history.replaceState({ sumitTopic: current, y: scrollY }, ''); } catch (e) { } }
    function reveal(el, block) { for (var p = el; p; p = p.parentElement) if (p.tagName === 'DETAILS') p.open = true; el.scrollIntoView({ block: block || 'start' }); }
    function go(id, top) {
      var el = document.getElementById(id), page = el && el.closest('.bookpage'); if (!page) return false;
      remember(); show(page.id); if (narrow()) collapse(true);
      try { history.pushState({ sumitTopic: page.id, y: 0 }, ''); } catch (e) { }
      if (top || el === page) controls.scrollIntoView(); else reveal(el);
      if (history.state) remember();
      return true;
    }
    addEventListener('popstate', function (ev) {
      if (!ev.state || !tabs[ev.state.sumitTopic]) return;
      show(ev.state.sumitTopic); scrollTo(0, ev.state.y || 0);
    });
    document.addEventListener('click', function (ev) {
      var a = ev.target.closest ? ev.target.closest('a[href^="#"]') : null; if (!a) return;
      if (go(decodeURIComponent(a.getAttribute('href').slice(1)), false)) ev.preventDefault();
    });
    function fromHash() { var id = decodeURIComponent(location.hash.slice(1)), el = id && document.getElementById(id), page = el && el.closest('.bookpage'); if (!page) return false; show(page.id); reveal(el); return true; }
    addEventListener('hashchange', fromHash);
    collapse(!!narrow());
    var last = null; try { last = localStorage.getItem(KEY); } catch (e) { }
    if (!fromHash()) show(last && tabs[last] ? last : topics[0].id);
    remember();
  }

  // The homework, question by question: one block for each, the parts (א, ב, ...) inside it. A question with one card needs no block.
  function groupQuestions(page) {
    var items = Array.prototype.slice.call(page.querySelectorAll('details.q')), groups = {};
    items.forEach(function (d) {
      var t = (d.querySelector('summary') || d).textContent || '', m = /שאלה\s*(\d+(?:\.\d+)*)/.exec(t), named = d.getAttribute('data-group');
      if (!m && !named) return;
      var n = named || m[1], gr = groups[n];
      if (!gr) {
        gr = document.createElement('section'); gr.className = 'qgroup'; gr.dataset.question = n;
        var h = document.createElement('h3'); h.className = 'qghead'; h.textContent = named || ('שאלה ' + n);

        gr.appendChild(h); d.parentNode.insertBefore(gr, d); groups[n] = gr;
      }
      gr.appendChild(d);
    });
    Object.keys(groups).forEach(function (n) { if (groups[n].querySelectorAll('details.q').length === 1) groups[n].classList.add('single'); });
  }

  // A hint and a full solution look different: the class is chosen from the button's own words.
  function markReveals(root) {
    // The heading over the hints says nothing the buttons do not say; inside the solution "איך ניגשים" opens the explanation.
    Array.prototype.forEach.call(root.querySelectorAll('.qbody h3,.qbody h4,.qbody h5,.qbody p'), function (e) {
      if (/^איך ניגשים:?$/.test(e.textContent.trim()) && !e.closest('details.reveal') && !e.querySelector('img,svg')) e.remove();
    });
    var list = root.querySelectorAll('details.reveal'), i, s, t;
    for (i = 0; i < list.length; i++) {
      s = list[i].querySelector('summary'); t = s ? (s.textContent || '') : '';
      if (/רמז/.test(t)) list[i].classList.add('is-hint');
      else if (/פתרון|תשובה/.test(t)) list[i].classList.add('is-solution');
    }
  }
  // A question opens with only what is needed to try it: the question, its figure, the hints and the solution.
  // The recipe and the background between them are one tap away, instead of a page of text before the first hint.
  // When a card only links to the recipe of its type, the recipe itself is copied in: the student reads it beside the question.
  function recipeCopy(q, parts) {
    if (q.querySelector('.recipe')) return null;
    for (var i = 0; i < parts.length; i++) {
      var links = parts[i].querySelectorAll('a[href^="#"]');
      for (var j = 0; j < links.length; j++) {
        var t = document.getElementById(decodeURIComponent(links[j].getAttribute('href').slice(1)));
        var r = t && (t.classList.contains('recipe') ? t : t.closest('.recipe')); if (!r) continue;
        var copy = r.cloneNode(true); copy.removeAttribute('id');
        Array.prototype.forEach.call(copy.querySelectorAll('[id]'), function (e) { if (!e.closest('svg')) e.removeAttribute('id'); });
        return copy;
      }
    }
    return null;
  }
  // What the question asks for stands out from its data: a lettered part, or the sentence that asks.
  function markAsk(root) {
    var ASK = /(^|[.:;]\s+)(?=ו?(?:חשבו?|מצאו?|מהו|מהי|מהם|מהן|מה|הוכיחו?|הראו|קבעו?|כמה|האם|בדקו|רשמו|כתבו|תארו|שרטטו|פתרו|הסבירו|באיזה|באיזו|מתי)(?=[\s:,]))/;
    Array.prototype.forEach.call(root.querySelectorAll('.question-statement'), function (box) {
      if (box.querySelector('.asked')) return;
      var ps = Array.prototype.filter.call(box.querySelectorAll('p'), function (p) { return !p.matches('.question-source,.exam-like') && !p.closest('figure,table') && p.closest('details') === box.closest('details'); });
      var parts = ps.filter(function (p) { return /^\s*\(?[א-ת]['׳]?\)/.test(p.textContent); });
      if (parts.length) { parts.forEach(function (p) { p.classList.add('asked'); }); return; }
      for (var i = ps.length - 1; i >= 0; i--) {
        for (var n = ps[i].firstChild; n; n = n.nextSibling) {
          if (n.nodeType !== 3) continue;
          var m = ASK.exec(n.nodeValue); if (!m || (m[1] === '' && n.previousSibling)) continue;
          var from = n.splitText(m.index + m[1].length), ask = document.createElement('span'); ask.className = 'asked';
          ps[i].insertBefore(ask, from); while (ask.nextSibling) ask.appendChild(ask.nextSibling);
          return;
        }
      }
    });
  }
  // The numbers the question gives, and the formulas of its box where the solution uses them, with the exam sheet's word on each.
  function texOf(e) {
    var a = e.querySelector('annotation');
    return a ? a.textContent.replace(/\\(left|right|,|;|!|:|quad|qquad|displaystyle|[bB]igg?[lr]?)(?![a-zA-Z])/g, '').replace(/\\[dt]frac/g, '\\frac').replace(/[\s{}]/g, '').replace(/[.,]$/, '') : '';
  }
  function markFormulas() {
    Array.prototype.forEach.call(document.querySelectorAll('.question-statement .sumit-math'), function (e) {
      if (/=.*\d|^-?\d/.test(texOf(e)) && !e.querySelector('.katex-display') && !e.closest('.asked,figcaption')) e.classList.add('given-value');
    });
    Array.prototype.forEach.call(document.querySelectorAll('details.q'), function (q) {
      var sol = q.querySelector('.is-solution'); if (!sol) return;
      var used = Array.prototype.slice.call(sol.querySelectorAll('.sumit-math')).map(function (e) { return { e: e, tex: texOf(e) }; });
      Array.prototype.forEach.call(q.querySelectorAll('.formulas .flist>li'), function (li) {
        var f = li.querySelector('.fline .sumit-math'); if (!f) return;
        var tex = texOf(f), sheet = li.querySelector('.insheet') ? 'yes' : li.querySelector('.notsheet') ? 'no' : '', first = true;
        used.forEach(function (u) {
          if (!tex || u.tex !== tex || u.e.closest('.ans,.result,table,.sn')) return;
          u.e.classList.add('rule-math'); if (first && sheet && u.e.querySelector('.katex-display') && !u.e.closest('.formula,.fx')) u.e.setAttribute('data-sheet', sheet); first = false;
        });
      });
    });
  }
  if (document.documentElement.dataset.sumitMath === 'ready') setTimeout(markFormulas, 0); else document.addEventListener('sumit-math-ready', markFormulas);

  // A part that is only "write the law and substitute" is read as the law, the substitution and the answer.
  // Whatever surrounds those (approach, checks, remarks) repeats them, so it waits closed at the end.
  addEventListener('beforeprint', function () { Array.prototype.forEach.call(document.querySelectorAll('.is-solution[open] .more-words'), function (d) { d.open = true; }); });
  function shortSolutions(root) {
    Array.prototype.forEach.call(root.querySelectorAll('details.is-solution'), function (sol) {
      if (sol.querySelector('details.more-words')) return;
      var steps = Array.prototype.slice.call(sol.querySelectorAll('.step')), checks = steps.filter(function (s) {
        var t = s.querySelector('.sn,b,strong,h4,h5'); return t && /(^|[\s:.)])(בדיקה|בדיקת|בודקים)(?=[\s:.]|$)/.test(t.textContent);
      });
      var work = steps.length - checks.length; if (work < 1 || work > 2) return;
      var extra = Array.prototype.filter.call(sol.querySelectorAll('.approach,.lect,.howwrite,.unverified,.takeaway,.step'), function (e) {
        return !e.matches('.step') ? !e.closest('.step') : checks.indexOf(e) >= 0 && !e.querySelector('.ans,.result,.boxed');
      });
      // A check written as plain paragraphs folds too, up to the next step or result.
      Array.prototype.forEach.call(sol.querySelectorAll('p'), function (p) {
        if (!/^\s*(בדיקה|בדיקת)[\s:.]/.test(p.textContent) || !p.querySelector('b,strong') || extra.some(function (e) { return e.contains(p); })) return;
        for (var e = p; e && !e.matches('.step,.givens,.ans,.result,.boxed,details,h3,h4,h5') && !e.querySelector('.ans,.result,.boxed'); e = e.nextElementSibling) if (extra.indexOf(e) < 0) extra.push(e);
      });
      if (!extra.length) return;
      var fold = document.createElement('details'), s = document.createElement('summary'); fold.className = 'more-words'; s.textContent = 'עוד הסבר ובדיקה'; fold.appendChild(s);
      extra.forEach(function (e) { fold.appendChild(e); }); sol.appendChild(fold);
    });
  }
  function foldBackground(root) {
    Array.prototype.forEach.call(root.querySelectorAll('details.q'), function (q) {
      var statement = q.querySelector('.question-statement'); if (!statement || q.querySelector('details.prep')) return;
      // Common mistakes and self checks give the answer away: they are read inside the solution, not under a closed one.
      var kids = Array.prototype.slice.call(statement.parentNode.children), solved = -1;
      kids.forEach(function (k, i) { if (k.tagName === 'DETAILS' && k.classList.contains('is-solution')) solved = i; });
      if (solved >= 0) kids.slice(solved + 1).forEach(function (k) { if (k.tagName !== 'DETAILS') kids[solved].appendChild(k); });
      // The formulas box stays first, right under the question.
      var box = statement.parentNode.querySelector('details.formulas'); if (box) statement.parentNode.insertBefore(box, statement.nextSibling);
      var move = [], n = (box || statement).nextElementSibling;
      while (n && !(n.tagName === 'DETAILS' && n.classList.contains('reveal'))) { move.push(n); n = n.nextElementSibling; }
      if (!n) return;
      while (move.length && /^H[3-6]$/.test(move[move.length - 1].tagName)) move.pop();
      var recipe = recipeCopy(q, move); if (recipe) move.push(recipe);
      if (move.map(function (e) { return e.textContent; }).join(' ').trim().split(/\s+/).length < 12) return;
      var fold = document.createElement('details'), s = document.createElement('summary'); fold.className = 'prep';
      s.textContent = move.some(function (e) { return e.matches('.recipe') || e.querySelector('.recipe'); }) ? 'המתכון: איך פותרים שאלה כזו' : 'מה צריך לדעת לשאלה הזו'; fold.appendChild(s);
      statement.parentNode.insertBefore(fold, (box || statement).nextSibling);
      move.forEach(function (e) { fold.appendChild(e); });
    });
  }
  // A later part of a question that only says "the figure in part a" shows that figure itself.
  function repeatFigures(root) {
    var last = {}, copies = 0;
    Array.prototype.forEach.call(root.querySelectorAll('details.q[id]'), function (q) {
      var statement = q.querySelector('.question-statement'), base = q.id.replace(/[a-hא-ח]$/, ''); if (!statement) return;
      var figure = statement.querySelector('figure');
      if (figure) { if (!last[base]) last[base] = figure; return; }
      if (base === q.id || !last[base] || !/ציור|איור|תרשים|שרטוט/.test(statement.textContent)) return;
      var copy = last[base].cloneNode(true), tag = '-copy' + (++copies), html;
      html = copy.innerHTML.replace(/\bid="([^"]+)"/g, 'id="$1' + tag + '"').replace(/url\((["']|&quot;)?#([^)"'&]+)(["']|&quot;)?\)/g, 'url(#$2' + tag + ')').replace(/href="#([^"]+)"/g, 'href="#$1' + tag + '"');
      copy.innerHTML = html; copy.removeAttribute('id');
      statement.insertBefore(copy, statement.querySelector('.question-source'));
    });
  }
  // A drawing cut out of the exercise sheet is black ink on white paper, a glaring box on the dark page. For the dark theme the
  // same drawing is shown as ink alone: the paper becomes transparent, black turns light and colours stay. Every line stays where
  // the lecturer drew it. A photo, or a screenshot of a program, is not ink on paper and stays as it is.
  function inkOnly(img) {
    var w = img.naturalWidth, h = img.naturalHeight; if (!w || !h || w * h > 12e6) return null;
    var k = Math.max(1, Math.min(3, Math.round(1300 / w))), c = document.createElement('canvas'), g, d, p, i, x, y;
    c.width = w * k; c.height = h * k; g = c.getContext('2d', { willReadFrequently: true });
    g.fillStyle = '#fff'; g.fillRect(0, 0, c.width, c.height); g.imageSmoothingQuality = 'high'; g.drawImage(img, 0, 0, c.width, c.height);
    d = g.getImageData(0, 0, c.width, c.height); p = d.data;
    var paper = 0, edge = 0, edgePaper = 0, all = c.width * c.height, tones = [];
    for (i = 0; i < 16; i++) tones[i] = 0;
    for (i = 0, y = 0; y < c.height; y++) for (x = 0; x < c.width; x++, i += 4) {
      var white = Math.min(p[i], p[i + 1], p[i + 2]) > 232, rim = x < k * 2 || y < k * 2 || x >= c.width - k * 2 || y >= c.height - k * 2;
      if (white) paper++; else tones[Math.min(p[i], p[i + 1], p[i + 2]) >> 4]++; if (rim) { edge++; if (white) edgePaper++; }
    }
    // Mostly paper; or a drawing with a large area in one flat grey.
    tones.sort(function (m, n) { return n - m; });
    if (edgePaper / edge < 0.75 || paper / all < 0.6 && (paper / all < 0.25 || (paper + tones[0] + tones[1]) / all < 0.85)) return null;
    for (i = 0; i < p.length; i += 4) {
      var lo = Math.min(p[i], p[i + 1], p[i + 2]), hi = Math.max(p[i], p[i + 1], p[i + 2]), a = 1 - lo / 255;
      if (a < 0.06) { p[i + 3] = 0; continue; }
      if (hi - lo < 40) { p[i] = 232; p[i + 1] = 235; p[i + 2] = 243; }
      else for (var j = 0; j < 3; j++) { var v = (p[i + j] - (1 - a) * 255) / a; p[i + j] = Math.round(Math.max(0, v) * 0.6 + 255 * 0.4); }
      p[i + 3] = Math.round(255 * Math.min(1, (a - 0.06) / 0.74));
    }
    g.putImageData(d, 0, 0); return c.toDataURL('image/png');
  }
  function inkFigures(root) {
    Array.prototype.forEach.call(root.querySelectorAll('figure img'), function (img) {
      var figure = img.closest('figure');
      if (img.hasAttribute('data-ink-copy') || figure.classList.contains('screen') && !figure.classList.contains('source-figure')) return;
      function make() {
        if (img.hasAttribute('data-paper')) return;
        // One comfortable size for every drawing, whatever the resolution it was cut in: the question and its figure fit on one screen.
        var ratio = img.naturalWidth / img.naturalHeight, width = Math.min(img.naturalWidth, 520, 440 * ratio, Math.sqrt(140000 * ratio));
        if (figure.classList.contains('source-figure') && width) { img.style.width = Math.round(width) + 'px'; img.style.marginInline = 'auto'; }
        var src = null; try { src = inkOnly(img); } catch (e) { }   // a picture from another file cannot be read: it stays as it is
        if (!src) return;
        var copy = img.cloneNode(false); copy.src = src; copy.removeAttribute('id'); copy.removeAttribute('loading'); clearInk(copy); copy.setAttribute('data-ink-copy', '');
        img.setAttribute('data-paper', ''); img.parentNode.insertBefore(copy, img.nextSibling);
      }
      if (img.complete && img.naturalWidth) make(); else img.addEventListener('load', make, { once: true });
    });
  }
  // How many homework questions the student marked as solved, shown on the homework tab (the page saves the marks itself).
  function solvedCount(page, tab) {
    if (!tab) return;
    var badge = document.createElement('span'); badge.className = 'bdone'; tab.appendChild(badge);
    function update() {
      var all = page.querySelectorAll('details.q .done input'), n = 0, i;
      for (i = 0; i < all.length; i++) if (all[i].checked) n++;
      badge.hidden = !all.length; badge.textContent = n + '/' + all.length;
      badge.classList.toggle('all', all.length > 0 && n === all.length);
      badge.setAttribute('aria-label', 'נפתרו ' + n + ' מתוך ' + all.length);
    }
    document.addEventListener('change', function (ev) { if (ev.target && ev.target.closest && ev.target.closest('.done')) update(); });
    update(); setTimeout(update, 0); addEventListener('load', update);
  }

  // A formula in a table cell stays on one line; a table wider than the page scrolls sideways instead of breaking its formulas.
  function wrapTables() {
    var tables = document.querySelectorAll('table');
    for (var i = 0; i < tables.length; i++) {
      var t = tables[i];
      if (t.closest('.tablewrap, .sumit-tablewrap') || t.closest('.katex')) continue;
      var w = document.createElement('div'); w.className = 'sumit-tablewrap';
      t.parentNode.insertBefore(w, t); w.appendChild(t);
    }
  }
  function start() { stripEmoji(); try { wrapTables(); } catch (e) { } build(); try { fixContrast(); } catch (e) { } try { inkFigures(document); } catch (e) { } if (!document.querySelector('.booktheme') && document.body) themeButton(null); }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();
