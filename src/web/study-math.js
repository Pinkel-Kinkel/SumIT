// Runs offline in generated study pages. Do not process code, scripts or already rendered math.
(() => {
  // Coordinates and plain-text equations such as "P2 (110, 218)" or "Δx = 110 − 130 = −20" are left-to-right runs.
  // Inside a Hebrew paragraph the browser reorders them, so each run gets its own isolated direction.
  // A paragraph takes its direction from its first letter, so a Hebrew one that opens with an English term ("BFS הוא...")
  // would turn left-to-right. Blocks that are mostly Hebrew stay right-to-left.
  function keepHebrewBlocksRtl() {
    document.querySelectorAll('p,li,td,th').forEach(el => {
      if (el.dir === 'ltr') return;
      const copy = el.cloneNode(true); copy.querySelectorAll('.sumit-math,.katex,code,pre,script,style,svg').forEach(x => x.remove());
      const t = copy.textContent, first = /[A-Za-z\u05d0-\u05ea]/.exec(t);
      if (!first || !/[A-Za-z]/.test(first[0])) return;
      if ((t.match(/[\u05d0-\u05ea]/g) || []).length >= (t.match(/[A-Za-z]/g) || []).length) el.style.unicodeBidi = 'isolate';
    });
  }
  // The place of the first bracket without a pair, or -1.
  function loneBracket(text) {
    const open = [];
    for (let i = 0; i < text.length; i++) {
      if (text[i] === '(') open.push(i);
      else if (text[i] === ')') { if (!open.length) return i; open.pop(); }
    }
    return open.length ? open[0] : -1;
  }
  // "ב-$t$." stays together: the Hebrew prefix and the punctuation never move to another line without their formula.
  function glueToMath() {
    document.querySelectorAll('span.sumit-math').forEach(el => {
      if (el.querySelector('.katex-display') || el.closest('.sumit-glue')) return;
      const before = el.previousSibling, after = el.nextSibling;
      const pre = before && before.nodeType === 3 ? /(?:^|[\s(])([א-ת]{1,4}[-־])$/.exec(before.nodeValue) : null;
      const post = after && after.nodeType === 3 ? /^[.,:;?!)]+/.exec(after.nodeValue) : null;
      if (!pre && !post) return;
      const glue = document.createElement('span'); glue.className = 'sumit-glue'; el.before(glue);
      if (pre) { before.nodeValue = before.nodeValue.slice(0, -pre[1].length); glue.append(pre[1]); }
      glue.append(el);
      if (post) { after.nodeValue = after.nodeValue.slice(post[0].length); glue.append(post[0]); }
    });
  }
  function isolateLtrRuns() {
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const nodes = []; while (walker.nextNode()) nodes.push(walker.currentNode);
    const run = /[A-Za-z0-9Δ(−][A-Za-z0-9Δ().,:=+\-−×÷\/^′' ]*[A-Za-z0-9Δ)]/g;
    for (const node of nodes) {
      const p = node.parentElement;
      if (!p || p.closest('script,style,pre,code,textarea,svg,.katex,.sumit-math,.sumit-ltr')) continue;
      const value = node.nodeValue; run.lastIndex = 0; let m, last = 0, frag = document.createDocumentFragment(), found = false;
      while ((m = run.exec(value))) {
        // "(2019 עד 2025)", "שאלה 3 (25 נקודות)": a bracket that closes only later belongs to the Hebrew sentence.
        // Inside a left-to-right run it would be drawn on the wrong side, so the run stops there and starts again after it.
        let text = m[0], start = m.index;
        const lone = loneBracket(text);
        if (lone === 0) { run.lastIndex = m.index + 1; continue; }
        if (lone > 0) { text = text.slice(0, lone).replace(/[ ,:]+$/, ''); run.lastIndex = m.index + lone; }
        if (!/[(=,+−×÷\/]/.test(text) || !/[0-9]/.test(text)) continue;
        found = true; frag.append(document.createTextNode(value.slice(last, start)));
        const el = document.createElement('span'); el.className = 'sumit-ltr'; el.dir = 'ltr'; el.style.unicodeBidi = 'isolate'; el.textContent = text;
        frag.append(el); last = start + text.length;
      }
      if (found) { frag.append(document.createTextNode(value.slice(last))); node.replaceWith(frag); }
    }
  }

  // "צעד 1 ... צעד 2 ..." written as one paragraph is hard to follow: each step gets its own block, with space between.
  function splitSteps() {
    const label = /^\s*צעד\s*\d/;
    for (const p of [...document.querySelectorAll('p,li,div')]) {
      if (p.closest('script,style,pre,code,.katex,.sumit-math') || p.querySelector('p,div,li,ul,ol,table')) continue;
      const marks = [...p.querySelectorAll('strong,b')].filter(b => label.test(b.textContent) && b.parentElement === p);
      if (marks.length < 2) continue;
      const parts = [[]]; for (const n of [...p.childNodes]) { if (marks.includes(n) && parts[parts.length - 1].some(x => x.textContent.trim())) parts.push([]); parts[parts.length - 1].push(n); }
      const tag = p.tagName === 'LI' ? 'div' : p.tagName.toLowerCase();
      const blocks = parts.map(nodes => { const el = document.createElement(tag === 'div' || tag === 'p' ? tag : 'div'); el.className = 'sumit-step'; nodes.forEach(n => el.append(n)); return el; });
      if (p.tagName === 'LI') { p.replaceChildren(...blocks); } else { p.replaceWith(...blocks); }
    }
  }

  // Some pages lay out a step as "formula, then explanation" (.exrow: .exmath before .exwhy), so the student meets an
  // equation before being told what it is. The explanation goes first. The same for a step block that opens with a
  // formula followed by its "צעד N" paragraph.
  const stepLabel = /^\s*צעד\s*\d/;
  function explainFirst() {
    for (const row of document.querySelectorAll('.exrow')) {
      const math = row.querySelector(':scope > .exmath'), why = row.querySelector(':scope > .exwhy');
      if (math && why && (math.compareDocumentPosition(why) & Node.DOCUMENT_POSITION_FOLLOWING)) row.insertBefore(why, math);
    }
    for (const box of document.querySelectorAll('.step,.sumit-step')) {
      const first = box.firstElementChild, next = first && first.nextElementSibling;
      if (!first || !next || next.tagName !== 'P') continue;
      const onlyMath = !first.textContent.replace(/\$\$[\s\S]*?\$\$|\\\[[\s\S]*?\\\]/g, '').trim() && /\$\$|\\\[/.test(first.textContent);
      const lead = next.firstElementChild;
      if (onlyMath && lead && /^(B|STRONG)$/.test(lead.tagName) && stepLabel.test(lead.textContent)) box.insertBefore(next, first);
    }
  }
  // A solution that uses one recipe step twice wrote "צעד 2" twice; the repeats become 2א, 2ב so every step has its own name.
  function numberSteps() {
    for (const sol of document.querySelectorAll('.exsteps,details.reveal')) {
      if (sol.parentElement && sol.parentElement.closest('.exsteps,details.reveal')) continue;
      const labels = [...sol.querySelectorAll('b,strong')].filter(b => /^\s*צעד\s*\d+\s*[.:]?\s*$/.test(b.textContent));
      const nums = labels.map(b => +b.textContent.match(/\d+/)[0]);
      if (nums.some((n, i) => i && n < nums[i - 1])) continue;   // numbering restarts per sub-question: leave it
      const count = {}; labels.forEach(b => { const n = b.textContent.match(/\d+/)[0]; count[n] = (count[n] || 0) + 1; });
      const seen = {}, letters = 'אבגדהוזחטי';
      labels.forEach(b => {
        const n = b.textContent.match(/\d+/)[0]; if (count[n] < 2) return;
        const i = seen[n] = (seen[n] || 0) + 1;
        b.textContent = b.textContent.replace(/\d+/, n + (letters[i - 1] || i));
      });
    }
  }

  // A whole equation inside a Hebrew sentence is hard to read: it gets its own line, in the middle. A single symbol, a given
  // ("m = 2 kg") and a tiny relation ("a = αR") stay in the sentence. So does a formula tied to a Hebrew prefix ("ו-$x$") or to brackets.
  const notHere = 'table,h1,h2,h3,h4,h5,h6,summary,figcaption,figure,b,strong,a,button,label,.question-statement,.givens,.formulas,.ans,.src,nav,header';
  function visibleLength(tex) {
    return tex.replace(/\\(?:mathrm|text|operatorname|mathbf|vec|hat|bar|overline|dfrac|tfrac|frac|left|right|displaystyle|quad|qquad|big|Big|bigl|bigr)(?![a-zA-Z])/g, '').replace(/\\[,;:! ]/g, '').replace(/\\[a-zA-Z]+/g, 'x').replace(/[{}\s_^]/g, '').length;
  }
  function ownLine(tex, el, before, after) {
    if (!/=|\\leq?(?![a-zA-Z])|\\geq?(?![a-zA-Z])|\\approx|\\Rightarrow|\\iff/.test(tex) || !/^(?:P|LI|DIV|SECTION|SPAN)$/.test(el.tagName) || !el.closest('.wrap') || el.closest(notHere)) return false;
    const sides = tex.split('='), number = sides.length === 2 && !/[a-zA-Z\\]/.test(sides[1].replace(/\\(?:mathrm|text)\{[^{}]*\}|\\[,;:! ]|\\(?:cdot|times|circ|pi|infty|d?t?frac|sqrt)(?![a-zA-Z])/g, ''));
    if (number && visibleLength(sides[0]) <= 4) return false;
    const size = visibleLength(tex), tall = /\\(?:d?frac|int|sum|prod|lim|sqrt)(?![a-zA-Z])/.test(tex);
    if (size < (tall ? 8 : 12)) return false;
    if (/[א-ת][-־]\s*$|\(\s*$/.test(before) || /^\s*[)\]:?!\"״'׳-]/.test(after)) return false;
    return !(size < 16 && /^\s*,?\s*ו[-־]\s*$/.test(after));
  }

  function render() {
    if (!window.katex || !document.body) return;
    try { splitSteps(); } catch (_) {}
    try { explainFirst(); } catch (_) {}
    try { numberSteps(); } catch (_) {}
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const nodes = []; while (walker.nextNode()) nodes.push(walker.currentNode);
    const math = /\$\$([\s\S]+?)\$\$|\\\[([\s\S]+?)\\\]|\\\(([\s\S]+?)\\\)|(?<!\\)\$([^$\n]+?)\$/g;
    let failures = 0;
    for (const node of nodes) {
      if (node.parentElement.closest('script,style,pre,code,textarea,.katex,.sumit-math')) continue;
      const value=node.nodeValue; math.lastIndex=0; let match,last=0,frag=document.createDocumentFragment(),found=false;
      while ((match=math.exec(value))) {
        found=true;frag.append(document.createTextNode(value.slice(last,match.index)));
        const el=document.createElement('span');el.className='sumit-math';el.dir='ltr';
        const tex=match[1]??match[2]??match[3]??match[4];
        const inline=match[1]==null&&match[2]==null, end=math.lastIndex; let alone=false;
        if (inline) {
          // The words on both sides, up to the next formula.
          const next=value.slice(end), stop=next.search(/(?<!\\)\$|\\\(/), around=node.parentElement;
          const words=value.slice(0,match.index).replace(/(?<!\\)\$[^$\n]+?\$/g,'');   // inside open brackets the sentence goes on
          alone=words.lastIndexOf('(')<=words.lastIndexOf(')') && ownLine(tex,around,value.slice(last,match.index),stop<0?next:next.slice(0,stop)) && around.textContent.trim()!==match[0];
        }
        try { katex.render(tex,el,{displayMode:!inline||alone,throwOnError:true,trust:false,strict:'ignore',maxExpand:1000}); }
        catch (_) { el.textContent=match[0];el.title='לא ניתן להציג את הנוסחה; מוצג המקור';el.classList.add('sumit-math-error');failures++; }
        // A unit written right after the formula ("(130, 205) m") belongs to it; left outside, it jumps to the wrong side in Hebrew text.
        if(inline){const u=/^[  ]?(?:m\/s²|m\/s\^2|m\/s|km\/h|cm|mm|km|kg|m|s|N|J|W|Hz|g)(?![A-Za-z0-9])/.exec(value.slice(math.lastIndex));
          if(u&&!alone){el.append(document.createTextNode(u[0]));math.lastIndex+=u[0].length;}}
        // The line ends after the equation, so its comma or full stop is not left at the head of the next line.
        if(alone&&el.querySelector('.katex-display')){el.classList.add('own-line');const mark=/^\s*[.,;](?!\d)\s*/.exec(value.slice(math.lastIndex));if(mark)math.lastIndex+=mark[0].length;}
        frag.append(el);last=math.lastIndex;
      }
      if(found){frag.append(document.createTextNode(value.slice(last)));node.replaceWith(frag);}
    }
    isolateLtrRuns();
    glueToMath();
    keepHebrewBlocksRtl();
    markWideMath(); addEventListener('resize',markWideMathSoon); document.addEventListener('sumit-shown',markWideMathSoon); if(document.fonts) document.fonts.addEventListener('loadingdone',markWideMathSoon); document.addEventListener('toggle',markWideMathSoon,true);
    document.querySelectorAll('.wrap p').forEach(function(p){var m=p.querySelector('.sumit-math');if(m&&p.textContent.trim()===m.textContent.trim())p.classList.add('only-math');});
    // A list item that is only formulas has no Hebrew letter to set its direction: it stays beside its number, on the right.
    document.querySelectorAll('li').forEach(function(li){if(!li.querySelector('.sumit-math')||li.querySelector('ul,ol,details'))return;var rest=li.cloneNode(true);rest.querySelectorAll('.sumit-math,.katex').forEach(function(e){e.remove();});if(/[A-Za-z\u0590-\u05FF]/.test(rest.textContent))return;li.classList.add('math-item');var end=li.lastChild;if(end&&end.nodeType===3&&/^\s*[.,;]\s*$/.test(end.nodeValue))end.remove();});
    document.documentElement.dataset.sumitMath='ready';
    document.documentElement.dataset.sumitMathErrors=String(failures);
    document.dispatchEvent(new Event('sumit-math-ready'));
  }
  // "y=x+1,   y=x-1,   y=4": on a narrow screen every equation moves to the next line as a whole.
  function keepEquationsWhole(display) {
    const root=display.querySelector('.katex-html'); if (!root||root.dataset.segments) return; root.dataset.segments='1';
    const wide=e => e.classList.contains('mspace')&&parseFloat(e.style.marginRight)>=1;
    let part=null;
    [...root.children].forEach(base => {
      if (!base.classList.contains('base')) { part=null; return; }
      if (!part) { part=document.createElement('span'); part.className='mathpart'; base.before(part); }
      part.append(base);
      for (let gap; (gap=[...base.children].find((e,i) => wide(e)&&i<base.children.length-1)); ) {
        const rest=base.cloneNode(false), strut=base.querySelector(':scope>.strut'); if (strut) rest.append(strut.cloneNode(true));
        while (gap.nextSibling) rest.append(gap.nextSibling);
        const next=document.createElement('span'); next.className='mathpart'; part.after(next); next.append(rest); part=next; base=rest;
      }
    });
  }
  // Opening many questions at once (print, "open all") measures the page once, not once per question.
  let widePending=false;
  function markWideMathSoon() {
    if (widePending) return; widePending=true;
    requestAnimationFrame(() => { widePending=false; markWideMath(); });
  }
  // One unbreakable piece wider than its paragraph on a phone gets its own scrolling box (see study-book.css).
  // Reset everything, then measure everything, then write: mixing them makes the browser lay the page out for every formula.
  function markWideMath() {
    // A formula a little too long for the screen is drawn smaller. On a phone a much longer one continues on the next line,
    // at = or +, so its beginning is never cut; only a single piece wider than the screen scrolls.
    // What is on a hidden page has no width now: it keeps its fit and is measured when the page is shown.
    const displays=[...document.querySelectorAll('.katex-display')].filter(d => d.clientWidth), phone=innerWidth<=760;
    const inline=phone?[...document.querySelectorAll('span.sumit-math')].filter(el=>!el.querySelector('.katex-display')):[];
    displays.forEach(d => { if (d.style.fontSize) d.style.fontSize=''; d.classList.remove('lines'); });
    inline.forEach(el => el.classList.remove('wrap','wide'));
    // The frame's own padding is not room for the formula.
    const wider=d => {
      if (!d.clientWidth) return 0; if (d.scrollWidth<=d.clientWidth) return 1;
      const s=getComputedStyle(d),start=parseFloat(s.paddingLeft)||0,end=parseFloat(s.paddingRight)||0;
      return (d.scrollWidth-start)/Math.max(1,d.clientWidth-start-end);
    };
    const sizes=displays.map(wider);
    const kinds=inline.map(el => {
      const box=el.parentElement&&el.parentElement.closest('p,li,td,div,section,summary'); if(!box||!box.clientWidth) return '';
      // The formula's own box never reports more than the free room, so its length is the sum of its pieces.
      let widest=0, total=0; el.querySelectorAll('.katex-html>.base').forEach(b => { widest=Math.max(widest,b.offsetWidth); total+=b.offsetWidth; });
      if(!widest) return '';
      const s=getComputedStyle(box),room=box.clientWidth-parseFloat(s.paddingLeft)-parseFloat(s.paddingRight);
      return widest>room?'wide':Math.max(total,el.offsetWidth)>room?'wrap':'';
    });
    displays.forEach((d,i) => {
      if (sizes[i]<=1.01) return;
      const lines=phone&&sizes[i]>1.2;
      d.style.fontSize=(lines?.85:Math.max(.7,.97/sizes[i]))+'em'; if (lines) { keepEquationsWhole(d); d.classList.add('lines'); }
    });
    // One piece that cannot break and is still too wide (a long integral in a narrow frame) is drawn smaller, so its end is not hidden.
    const broken=displays.filter(d => d.classList.contains('lines')), left=broken.map(wider);
    broken.forEach((d,i) => { if (left[i]>1.01) d.style.fontSize=Math.max(.6,.84/left[i])+'em'; });
    inline.forEach((el,i) => { if (kinds[i]) el.classList.add(kinds[i]); });
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',render);else render();
})();
