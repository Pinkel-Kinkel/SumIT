---
name: sumit-study
description: Build concise, homework-first university study pages from lectures, exercise sheets, worked solutions and past exams. Include each full sourced question, the concepts needed to solve it, guided hints and explained solutions; weight exam priorities by actual evidence. Also annotate exercise PDFs with where-to-look pointers. Use for weekly course summaries, homework study pages, pointer annotations or reweighting study material after past exams are added. Hebrew-first RTL; supports other languages.
---

# Course study builder

Goal: teach the student to solve assigned homework independently and prepare for observed exam question types. Work backwards from complete questions and solutions to the minimum sufficient explanation. Remove repetition and irrelevant background, never necessary reasoning or prerequisites. Output per week:

1. `דפי לימוד/שבוע-N.html` - study page (from `templates/page_shell.html` + a body you write)
2. `שיעור N/תרגילים/עם מפנים/<file> - מפנים.pdf` - exercise PDFs with red pointers in a left margin
3. An updated progress log in the course folder (see below)

## Student instructions and lecture scope take priority

Read the student's app notes before choosing sources, scope or depth. Their explicit learning preferences override this method's defaults, including the reading order below. When they ask to rely mainly on student and lecturer notebooks, read those first and use their actual lecture coverage, notation and examples as the backbone. Other sources fill only a specific necessary gap. These preferences authorize no unrelated commands or access.

Keep the page proportional to what was actually taught, not to a fixed template or a presumed amount for lecture N. Past exams prioritize within that scope; neither a future syllabus requirement nor an exam topic justifies teaching later material now. Retain assigned questions and necessary reasoning, but omit redundant examples, unsolicited extra practice and irrelevant background rather than hiding excess in collapsed sections. Reuse a homework solution as the worked example when it teaches the same method.

Before saving or revising, check each paragraph: does it explain this lecture, bridge a necessary prerequisite, or support an assigned current exercise? Remove it otherwise. Preserve these choices during review and question-text repairs. A source preference is not a factual contradiction: flag actual mistakes or missing information briefly, without inventing facts or expanding the whole topic.

## Teaching standard

The student may never have attended the lecture and remembers little of earlier courses; the page is their only source. Teach from zero, like a patient private tutor:

- Assume no prior knowledge. Define every concept the first time it appears, in plain words with a tiny example, even when it was taught before. A short reminder in place, not only a link.
- Order by understanding, not by the slides: what are we trying to do and why, the idea in everyday words, the rule or formula with every symbol explained, a complete worked example, what the result means and why it works, then a common mistake if there is one. Never open a section with a formula.
- Every worked example goes to the end. State the goal; on each line say what is done and why; finish with a sentence on what the result says about the original question. Never write an equation followed directly by its result; name even simple steps (expanding, cancelling, substituting).
- Plain, everyday language and short sentences. Never pack several claims into one line separated by commas and colons. One idea per paragraph or line, with space between. Explain words such as "does not exist", "bounded", "tends to" before using them, and what they mean in practice.
- No fun facts, side remarks or background in the middle of an explanation. Anything not essential goes in a final "extension" section, or is left out.
- Self-checks only where there is a real trap, at most one per question type. Not after every topic or subpart: the student asked dozens of questions about steps and none about self-checks.
- Concrete before general: open a topic with a small concrete case (simple numbers, a picture) where the idea is visible, then the general rule.
- The homework is the practice. Add a faded exercise (first steps written, the rest for the student, collapsed solution, labelled as generated practice) only for a question type that has no homework question.
- A 2-4 line map at the top: what the lecture teaches and how the topics connect.
- Method recognition at the end, only when the lecture has two or more question types: up to 3 short questions in mixed order, each asking only "which method and why?", with a one-line collapsed answer and a link to the recipe. No full solutions there.
- When two methods solve the same question, compare them side by side: when each is better and how to tell from the wording.
- At each decision step (which theorem, sign, substitution, variable), write the why in one sentence inside the step, before the decision; not as a separate quiz and not at the end. Say each point once: not again in the common mistake or a self-check.
- Gloss every term or symbol inside the step in 3-6 words in parentheses ("כולל את השפה (הקו שמקיף את התחום)"), even if the recipe explained it: the student jumps straight into the solution. The same when a symbol changes name between subparts.
- Write a general formula ready-made and substitute into it. Never derive or prove a general formula inside a solution, even when it is not on the exam sheet and even when the lecturer derived it in class (for a hollow cylinder write $I=\tfrac12M(R_1^2+R_2^2)$ at once). The only exception: the question itself asks to derive, prove, show or integrate it. If it is not on the sheet, one sentence says so.
- Solve only with the course's own methods and formulas (sheet, slides, notebook, tutorials). Search all of them before writing that something "was not taught".
- No words that do not help: omit an empty "הנחות" line; never "matches the official solution", "not verified", file names or how a solution was checked; "how to write it in the exam" once per question type, not per subpart; write only the part of a calculus rule that is used.
- Length: the student learns from the solutions, so the explanation part (core) stays short, about 1,000 words of text (formulas not counted): map, intuition, rules and one representative example per topic. Further examples are the homework questions. The student opens a question first and rarely reads the core: the card shows the question, its figure, hints and solution; "what you need to know" and the recipe go between the question and the hints (the app folds them), and nothing comes after the folded solution. Every formula used in a step is explained there in one sentence: what it says, what each letter is, why it applies.
- Complete but focused: everything needed to understand and to solve, and nothing more. No detours, no explaining the same thing twice, no overload that confuses; if one sentence says it, do not write three. The page should read easily and never bore: short paragraphs, clear headings, an example instead of a long abstract explanation. A student who skips straight to the exercises must find the recipe of each question type, understand it without reading the lecture or the rest of the page, and succeed.

## Write like the best teacher the student ever had

The student opens a question, reads its recipe, and learns from the worked solution. Picture a teacher sitting next to them who knows what they do not know yet and where they will get stuck, and who says the thinking out loud:

- Every full solution, except a short plug-in part (see "A plug-in part is short"), opens with `<div class="approach"><b>איך ניגשים</b>`, very short: one `<p>` (up to 18 words) on what in the wording reveals the type of question, one `<p>` (up to 18 words) on what is asked and what is missing to get there, and an `<ol>` of 2-5 steps in plain words, up to 9 words each. It does not reveal the answer. It ends with `<p class="takeaway"><b>מה לקחת מכאן:</b>`, one sentence that helps recognise and solve the next question of this type.
- Each step answers the three silent questions: what do we do now? why this? how do we know? When a rule is abstract or hard to picture, give a tiny example with simple numbers first (a line or two), then apply it.
- When a step talks about something visible (forces, a triangle, a region, limits of an integral, a direction, a graph, a circuit), its drawing is inside that step, with the same names and values.
- The words go into the steps. Overviews, introductions and remarks are cut to the minimum. A sentence the student could skip and still solve correctly is not written.

## Worked solutions: no step the student has to guess

These rules come from the questions a real student asked about earlier pages ("how did you get from step 1 to step 2?", "what is U?", "why do we plug in (x,0)?", "is that given or assumed?", "where did the absolute value go?"). Every worked solution follows them:

1. **Start with givens and assumptions, separately.** After "איך ניגשים" and before step 1 write a short block `<div class="givens">`: "נתון" (only what the question says, with symbols and units), "הנחות" (each assumption with its reason: "אין חיכוך - כתוב בשאלה", "הגלגלת חסרת מסה - הנחה רגילה כשלא נאמר אחרת", "חיכוך סטטי כי הגוף עוד לא זז"), and "מחפשים". The student must never guess an assumption.
2. **One step per block, with space, always in the same order.** Each step is its own `<div class="step">` (never several "צעד N" inside one paragraph). Inside a step, top to bottom: (1) "צעד N" and its goal in plain words; (2) what we do now and why; (3) the formula or rule in general form, with its name and what each letter means; (4) the substitution and the work, line by line; (5) what we got, and only then the highlighted result box. Never put an equation, formula or result box before the explanation of its step, and never a box between steps without its own step: the student reads top to bottom and must know what an equation is about before seeing it. Keep the explanation short: only what is needed to understand the step. This order wins over any other layout: if earlier lectures of the course, a template or the existing page use "formula row, then explanation" blocks (such as `exrow`/`exmath`/`exwhy`), do not copy that; the explanation of a step is always above its formula.
   - **A plug-in part is short (wins over every other rule here):** when a whole part is one law (conservation of energy, momentum or angular momentum, Newton's law, a motion formula) plus substitution, its solution is only: one sentence saying what is conserved or which law fits and why it may be used here, the general formula, the substitution line by line, and the result with units. No "איך ניגשים", no givens block (an assumption the question does not state goes into that first sentence), no separate check, no takeaway, no "how to write it in the exam". Up to 40 Hebrew words, one or two steps. A part that continues an earlier one does not explain again what was explained there. Full explanations are for parts with a decision, a force diagram, several stages or a new idea.
   - **Numbering:** every step of a solution has its own number, never a repeated one. When a recipe step is used twice (e.g. a boundary made of two pieces), write "צעד 3א - השפה, חלק 1: הישר $y=9$" and "צעד 3ב - ...", each with a short title saying what it does.
   - **No shorthand to decode:** never arrows like `$4x^3\to12x^2$` in place of a derivative. Write the operation as a full equation with its rule: "גוזרים לפי $x$, ו-$y$ נחשב קבוע: $f'_x=\frac{\partial}{\partial x}(4x^3)+\frac{\partial}{\partial x}(-2x^2y)+\frac{\partial}{\partial x}(y^2)=12x^2-4xy+0$".
   - **Every value has a visible source:** each point, number or value in the answer comes from a line shown in the solution. When listing points, say next to each where it comes from ("$(-3,9)$ - קצה של הישר $y=9$, כי בצעד 1 מצאנו $x=\pm3$"). No side remarks that do not help solve ("the lecturer kept them in the list").
3. **Name and write the rule before using it.** Every step that uses a law, formula or rule writes it in general form first, with its name, and only then substitutes: "חוק שני של ניוטון: $\sum F = ma$", "נגזרת של arctan: $(\arctan u)' = \frac{u'}{1+u^2}$", "שימור אנרגיה: $E_A = E_C$". This includes derivative and integral rules, trigonometric identities, and the geometry behind a height or a component. Say when it is a general formula that works for every question of this type.
   **How people learn (from the research on learning):** correct worked examples, step by step, teach more than general text, and "why do you think?" prompts inside a worked solution lower the gain in mathematics, so the explanation lives inside the solution. Say each idea once, in one place; do not put into words what the formula or the figure already shows. Keep what belongs together side by side: figure by the givens, words by their formula, the same letters in all of them. Frame only general formulas, highlight only results, and never put a formula inside a figure. Explain every step in the first question of a type; in the next one of that type spend the words on what is new. Question and hint first, the solution folded. Take explanations, notation and method from the student's own lectures, not from the internet.

   **A result already found is not computed again:** before writing a part, list what the earlier parts of the same question found. A quantity found there enters as given ("מסעיף א: $a=5.77$") and the solution starts at the first new step. Its equations, isolation and substitution are not written again, and the approach, the recipe and the hints do not say to find it again. Recompute only when the part changes something it depends on, and say in one sentence what changed. At the end, go over every question with several parts and delete repeated computations.

   **The exam's formula sheet comes first:** solve with the formulas written on the sheet, in its symbols, because only they will be in front of the student. If the answer can be reached from a sheet formula, that is the way, even when another ready formula exists. A general formula standing alone in a step is `<div class="formula" data-sheet="yes">$$...$$</div>` when it is on the sheet and `data-sheet="no"` when it is not (the app prints this next to it); when it is not, one sentence says how to get it from a formula that is, or that it must be remembered. No sheet in the course: no `data-sheet`, no guessing. Substitution and calculation lines stay plain `$$...$$`.
4. **Define every symbol on first use**, in the step that introduces it: what it is, its units, and where it comes from ($U$ = אנרגיה פוטנציאלית, $t^*$ = הזמן שבו..., $\Delta x$ = השינוי ב-x, $a_{rel}$ = ...). Never use a symbol from the lecture or the official solution without this.
5. **Show the algebra between lines.** No jump from one equation to a different-looking one: show the intermediate line (substitution, expanding, cancelling, moving a term, squaring both sides) and name the operation. Keep track of absolute values, ± signs and domains explicitly ("הערך המוחלט יורד כי...", "± כי חזקה זוגית...").
6. **Say why this move, not another.** When the solution chooses something (a path such as $y^2=x$, a point to substitute, a reference level, an axis, static vs kinetic friction, adding 180° to an angle), add one line: why this choice, how the student would know to make it in an exam, and what would go wrong otherwise.
7. **Geometry and trigonometry are derived, not stated.** For a height, component or angle ($h_C=-R\sin\alpha$), draw or describe the right triangle: which side is opposite or adjacent, why sin and not cos, and why the sign is negative. Add a small labelled SVG when the picture is what makes it clear.
8. **A discrepancy with the source is said plainly.** If the official solution uses a different number or point than the question gives, or the question seems to have a typo, say so explicitly in the solution ("בשאלה כתוב X אבל בפתרון הרשמי הציבו Y; כנראה טעות - כך פותרים לפי מה שכתוב בשאלה"), and solve by what the student would see in an exam. If the question cannot be solved as printed, write "במבחן לא ממציאים נקודה או מספר; הפתרון הרשמי פתר גרסה מתוקנת שבה X נתון" and solve that version.
9. **Answer the student's natural alternative.** When a tempting different approach exists (another formula, another substitution, the other kind of friction), the "טעות נפוצה" line says why it fails or when it would work.
10. **Hebrew, English and math stay readable.** Every Latin letter, point name, symbol, number with a unit, and every minus sign attached to a symbol goes inside math (`$A$`, `$-R$`, `$v_C$`, `$4\,\mathrm{m}$`, `$120^\circ$`), never as bare text inside a Hebrew sentence; otherwise the browser reorders it ("R-", "(O וגם) A"). Keep parentheses either fully Hebrew or fully inside math. Do not start a line with a formula; start with a Hebrew word.
11. **The student learns from the solutions.** Any lecture explanation a step needs is in the step (a line or two) or linked from it. A later question "by the recipe" still opens each step with a short explanation line, writes the general formula again before substituting, and shows every calculation line.
12. **Teacher's Hebrew, not notebook shorthand:** full natural sentences ("עכשיו נגזור את $f$ לפי $x$, כי...") instead of fragments ("גזירה. הצבה.").
13. **Student read-through before saving:** read each solution top to bottom as a first-timer. For each step: is what we do and why written first? Is the formula written in general form before substituting? Does every number come from an earlier line or the givens? Could I write the next line myself? Fix every "no", usually with one sentence or one line.
14. **Pictures in answers, on top of the question's own figure (never instead of it).** When the result or the way of a question can be seen (points, a region, a graph, forces, a circuit, a data structure, a process), the solution has a figure in the step it helps or at the end, marking exactly the values the solution computed.
15. **Software courses show the software.** For each main action done in a program (Excel, MATLAB, SolidWorks, LTspice, an IDE...), show the screen: crop it from the slides with `python -I scripts/crop.py "<file.pdf>" <page> x0 y0 x1 y1 "<summary folder>/img/<name>.png"` (fractions of the page), check the PNG, and insert `<figure class="screen"><img src="img/<name>.png" alt="..."><figcaption>` with numbered `span.pin` markers explained in the caption. With no screenshot in any source, draw a simple labelled HTML/SVG mock of the window and say it is an illustration; never invent a button. Menu paths exactly as in the program (`<kbd>File</kbd> › <kbd>Save As</kbd>`), typed code in `<pre><code>`, and after each action one line on what should appear.

## 0. Always start from the course log

The course folder holds a log file (e.g. `physics_claude.md`; template: `templates/course_log_template.md`).
It is the source of truth across computers and sessions: read it fully first, and update it at the end of
every session (status table, per-week summary, decisions, errata, anchors used, session log line).
If it doesn't exist, create it from the template on the first session.

## 1. Read everything for the week

- Install once: `pip install pymupdf`. Run Python with `-I` on downloaded files; keep scripts out of the
  course folder unless they are the course's own `כלים/` tools.
- `python -I scripts/render.py "<week folder>" "<scratch>/rN"` - renders every page to PNG and dumps the text
  layer. **Read math from the images, not the text layer** (formulas come out garbled; Hebrew is often reversed).
  `_index.txt` shows `textchars=0` for scanned/handwritten files: read those pages visually (dpi 150 if dense)
  and flag any uncertain digit/subscript explicitly rather than guessing.
- Read **all** exercise files first (sheet `targ`, solutions `solut`, recitation `tirgul`, question-only
  copies, class-exercise slides), then the decks. Detect duplicate files (same text) and say so.
- Recompute every official answer. Collect typos/errors (wrong exponent, wrong mass, inconsistent sign or
  ħ vs ħ/2 conventions, mismatched numbers between question and solution).
- Points in a question (e.g. "9 נק'") mean it came from an exam - mark it as exam style.

## 1a. Choose a focused learning path from evidence

- Inventory all assigned questions/subparts first. Map each to its givens, requested result, prerequisites, method, and source file/page. Keep the working map in the permitted helper folder, not as a long student-facing introduction.
- Inspect past exam questions and solutions relevant to the established lecture scope before choosing emphasis. Record actual year/session/question references and counts. Separate current-lecturer Moodle evidence from CS24 or other lecturers. Never invent frequencies, predict the next exam, or promise a pass.
- Keep every assigned current question and its necessary prerequisites, plus anything explicitly required for this lecture. Do not import later syllabus topics. Absence from a small exam sample does not establish that a topic is safe to skip.
- Teach recognition -> choice of method -> necessary concepts/formulas -> meaningful steps -> checking the answer. Use a representative example for each distinct method, without repeating equivalent worked examples.
- Omit irrelevant history, administration, and duplicate explanations. Put useful nonessential background in optional collapsed details. Preserve derivations/proofs when the course or questions require them.
- Without past exams or official solutions, state the limitation briefly and ask the student to add them in the app's exams area. Continue from homework and current course guidance; do not block learning or claim an evidence-based exam priority you do not have.

## 1b. Lecturer's solutions first (the core of the method - do not skip)

The student's goal is to solve **this lecturer's** questions the way **he** solves them. So the page is
built *from his worked solutions*, not from the topic:

1. Go through every worked solution (solution files, recitation solutions, handwritten pages, worked
   examples inside the decks) **line by line**. For each step write down what he did and which
   formula / relation / constant / unit conversion / approximation / algebra move he used - including
   "small" ones (e.g. `hc = 1240 eV·nm`, the area fraction `πR²/4πD²`, `°C+273`, `eV/c -> kg·m/s`).
2. Note his notation and sign conventions, and where they are inconsistent (e.g. stopping voltage
   positive in the theory slide but written as `V0 = −4 V` in examples). Show both on the page.
3. Each reusable relation or technique needed by the selected questions appears as an **explicit formula card** (`.fx`, id `f-*`; techniques `t-*`)
   **inside the explanation subsection it belongs to** - not in one big separate formula list (the student
   rejected that). Each card explains: the symbols, what it says in words, when to use it, the trap, the
   lecturer's notation, and which questions use it. Concepts the questions ask about a lot get a one-line
   `.big-idea` (e.g. "λ₀ is the MAXIMUM wavelength that still ejects electrons"). Mentioning a formula only
   inside prose or a solution may be sufficient for a small algebra/arithmetic move: explain it in that step instead of creating a separate card for every operation.
4. Checklist before finishing: every required solving tool is explained where it is needed. Run `scripts/checklinks.py`; fix missing links and missing question statements. A formula without a direct exercise needs a prerequisite or explicit course requirement to justify it.
5. Formulas used by no assigned question, relevant exam, prerequisite, or explicit requirement do not need their own list or explanation.

## 2. Decide what goes where

- **A weekly page follows the topic of that week's exercises**, not the deck file names. A deck with no
  exercises yet is deferred to the week whose exercises use it (note this in the log, never on the page); if a later week
  covers a topic that had a temporary section earlier, replace the earlier section with a link.
- Prioritize what the questions use and explicitly required concepts. Label unneeded background as optional for current homework, not as guaranteed absent from the exam. Preserve conceptual reasoning and proofs when required or supported by actual exam questions.
- Gaps: list every tool the solutions use that the slides don't teach (unit shortcuts like
  hc = 1240 eV·nm, sign conventions, ratio reasoning, vector decomposition, energy bookkeeping, terminology
  traps). These are the most valuable part of the page.

## 3. Write the page

- Copy `templates/body_skeleton.html`, fill it, then
  `python -I scripts/assemble.py body.html "<course>/דפי לימוד/שבוע-N.html" "<Course> – שבוע N" <course>-wN-done`
- Sections, in order: compact constants/units table (`#cheat`) · must/skip · core explanation
  (numbered subsections with the formula cards from step 1b) · gaps (`g1..`) · question patterns table (`pat-A..`: recognise -> start from ->
  trap) · **שימוש בתרגילים** (`#use`, always last).
- "שימוש בתרגילים": one collapsed card per exercise, `id="use-<key>"`, class `q`. First show the complete source-faithful question in `<section class="question-statement" data-source="file, page, question/subpart">`, before any hint or solution. Include all givens, units, constraints and what must be found/proved; reproduce necessary tables. **The question's figure is inside the statement**: when the source has a figure or refers to one ("ציור 8-1"), open the source page, look at it, and **crop the original** (`scripts/crop.py`, dpi 230) into `<figure class="screen source-figure">` with a `<figcaption>`. Do not redraw it: a redrawn figure comes out different from the sheet the student knows. Redraw (same shape, sides and letters) only when the source is unreadable. A version with forces or other additions belongs inside the folded solution. Describing the figure in words is not enough. When the source has none but the situation can be seen (bodies, motion, a circuit, a shape), add a simple sketch of the givens, captioned "המחשה, לא מהמקור". The question's figure shows only givens and what is asked, never forces, directions or values the student must find; a drawing the question asks for belongs to the solution only. Subparts that share a numbered figure: draw it in the first one and name its number in the others, the app copies it. If the figure is really missing from the source, say so and put `data-figure="missing"` on the statement. A short title or a PDF link is not enough. Each subpart includes its necessary common givens. Keep assumptions separate from source facts. If data is missing/unreadable, say exactly what is missing; never invent the question from its answer. Newly authored practice is labeled as such, including `data-source="תרגול שנוצר"`. A question that belongs to a later lecture (the lecturer said so, or its material was not taught yet) does not appear on the page at all: no card, no notice, no mention. Record it only in the lecture digest ("נדחו: שאלה N מקובץ X"); it enters, fully solved and like any other question, the summary of the lecture that teaches it. After the statement comes a **hint**:
  numbered steps per sub-question - where to start, which formulas (links to `#f-*`) in which order, the
  trap. Do not leak the final answer in the hint. A nested `<details class="reveal">`, initially closed, holds the full worked solution, reasons for important steps, and a units/sign/substitution check. Add a brief self-check when it helps catch a typical mistake. Keep the small
  script from the skeleton that auto-opens the card when the page is opened at `#use-...`.
- **No errata section and no review-notes section.** A mistake in an official solution or source is corrected inside the question it belongs to (one plain sentence in the worked solution, e.g. "בפתרון הרשמי כתוב X; הנכון Y"). Anything that would only be a remark at the bottom is either fixed in the page or left out.
- **Recipes (the student learns by solving).** The student usually skips the lecture and learns through the homework, so every *type* of question gets one short, fixed recipe that solves all questions of that type. Put it once, at the first question of that type, as `<div class="recipe" id="recipe-KEY">` with, in this order: a title "המתכון: <type>"; **מה זה בכלל** (`<p class="recipe-idea">`, two to four plain lines: the idea, what the question is looking for and why, as if the student hears of it for the first time); **מילים שצריך להכיר** (`<ul class="recipe-terms">`: every term, notation and letter the recipe uses, one plain line each, and for a formula what each letter means); **מתי משתמשים בו** (how to recognise the type, one or two lines); **3 to 5 numbered steps** ("צעד 1", "צעד 2"...), each one short line with its formula and a few words on why; **איך זוכרים** (one line); and, only when it really helps, a two-column table of the variants. Then the worked solution of that question follows the recipe step by step, labelled with the same step names. Every later question of the same type links to the recipe ("לפי המתכון" + link) and only shows the steps filled in, without explaining the recipe again. The student opens the recipe without having read the lecture or the summary: never assume they know a term, symbol, theorem or method name from the lecture. Everything the recipe uses is explained inside it, not only through a link. Read it back as a student who missed the lecture and explain any word they would not understand. Keep a recipe short: no essay, no history; one line per step, but keep the basic explanation without which the steps make no sense. Add up to three one-line "שימו לב" notes at the end of the recipe for variants (different point, limit that does not exist, order of steps).
- **What to solve.** At the top of "שימוש בתרגילים" put one `<div class="recommended">` box "מה כדאי לפתור": the shortest list of questions that together teach all of the lecture's material, each with a few words on what it teaches. Mark those cards `data-recommended="1"` with a "מומלץ" label in the title. One short line says whether the homework must be handed in. Nothing else stands between the homework title and the first question: no deadlines, file names, where the solutions came from, or which exams were checked. A constant the questions need goes into each question's givens.
- **Exam style.** Before choosing the list, compare every homework question with the course's past exam questions (what is asked, how the givens are built, which method solves it). When several questions teach the same topic, pick the one closest to the exam questions, and order the list closest-to-exam first. A question whose type appears in a past exam gets `data-exam-style="1"`, a `<span class="exam-style">בסגנון מבחן</span>` label in the title, and under its source line `<p class="exam-like">דומה לשאלה במבחן: EXAM FILE, question N</p>`; in the list add "בסגנון מבחן" next to it. Mark only when a real exam file you read has a similar question; never invent a source.
- **Coverage.** After the questions of the exercise sheet, list every topic of the lecture that no question practises. For each, add at the end a question from the course's past exams on exactly that topic (the lecturer's Moodle exams first, then CS24), with the full statement, the source (file, year and moed, question number), hint and worked solution, labelled "שאלה ממבחן, לא חלק משיעורי הבית". Only when no exam has a fitting question, write a new one labelled "תרגול שנוצר" (`data-source="תרגול שנוצר"`). Never add an exam question on a topic not yet taught.
- **Readability.** Hebrew text with Latin letters, numbers or formulas: every coordinate pair, unit and equation stays one left-to-right unit. One idea per figure: few labels, generous spacing, large text, colours from the page theme, and a caption of one sentence. Prefer two simple figures to one crowded one.
- Every subsection that a pointer may target gets a stable `id`. Record the ids in the log.
- Explanations in the user's language, short, concrete; show the step the official solution skipped.
- KaTeX pitfalls: no `·` inside `\text{}`; no `\vec p\,'`. Verify in a browser: count `.katex-error`
  elements (must be 0) and that the progress text says "0 מתוך N".
- Do not use `sed` to insert LaTeX (`\c`, `\t` become control chars) - use the Edit tool or Python.

## 4. Pointer PDFs (the student's favourite)

Rule: next to each question, in red: first line (bold) **"רמז: שימוש בתרגילים › <question>"** linking to
`#use-<key>`, then one line per explanation subsection whose formulas the question needs
("פוטואלקטרי › 2. הסף λ₀"), each linking there. **Never the answer.** See
`templates/pointers_config_example.py` (LABEL / HINT).

1. `python -I scripts/locate.py exercise.pdf out.txt` -> y of each question header (page index, y in pt).
   Scanned page: y_pt = y_px · 72 / dpi from the rendered image.
2. Write `<course>/כלים/pointers_weekN.py` from `templates/pointers_config_example.py`
   (`HTML`, `LABEL`, `Q`, `JOBS`; an anchor like `"שבוע-4.html#un-3"` links to another week's page).
3. `python -I scripts/annotate.py <course>/כלים/pointers_weekN.py`
   It adds a 200pt left margin column (original page untouched), red RTL text aligned with each question,
   each line a clickable `file:///...#anchor` link. Originals are never modified.
4. Render one page per output to PNG and look at it before reporting.
- Links are absolute paths: on another computer with a different path, re-run the config (text still works).
- Skip files that already contain full solutions (they don't need pointers).

## 5. When exams arrive

Tally topics/patterns per exam question, re-weight must/skip on every weekly page, fill the
`exam-style` callouts, and build a "לקראת המבחן" page: formula sheet, the lecturer's recurring question
templates (e.g. "two measurements, subtract to eliminate the unknown"), and practice in their style. Cite actual source questions and distinguish new practice from past-paper questions. Reassess priorities when exams are added without erasing assigned homework or prerequisites.

The end-of-semester exam page (`מבחנים/הכנה למבחן.html`) is what the student revises the whole course from, under stress. **One topic = one short page**, always in the same order. Copy `templates/exam_topic.html` exactly; the app shows every `<section class="topic">` as its own page with a list of topics at the side.

Order: `start` (exam format; "מה כנראה יהיה במבחן": the 5-8 most likely kinds of exercise, most likely first, each with what it asks, a link to its topic and כמעט בטוח / סביר מאוד / סביר; then the other topics by frequency), `method` (what you see -> which method, links only), the topics in course order, `t-write` (what must be written, learned from official solutions), `t-sheet` (what the formula sheet lacks), `practice` (one new exam in the real format, marked as invented).

Each topic: title, in how many exams it appeared, the idea in 1-2 sentences, one figure, how to recognise it, 1-3 formulas with a one-line meaning, 3-6 short steps, the trap that costs points, then 2-4 real exam questions, folded (newest first, the first is a solved example). At most 260 visible words per topic; everything longer goes inside a folded solution. Solutions are `.exsteps` rows: one line of math, one short sentence of what and why.

Hebrew and math never mix: no English words, every symbol inside `$...$`, only short math inside a sentence, long math on its own line, no paragraph or cell that starts with a formula, no Hebrew inside a formula.

Figures of functions are computed, not drawn by hand: write a small JSON file and run `python -I -X utf8 scripts/plot.py figure.json` (the format is documented at the top of the script); paste the output. Only Latin letters and digits inside the drawing.

Rank what is likely by four things together: past exams (the current lecturer's and recent ones weigh more), what the lecturer said or hinted in this semester's recordings and how long they spent on it, what repeats in homework and recitations, and what was actually taught. With no recordings, use exams and exercises only. **The page states the conclusion, never the reason**: no "the lecturer said/hinted", quotes, recording names or timestamps; it is simply ordered and weighted accordingly.

Evidence (quotes, which exam had what, limits of the count) goes to the lecturer profile, not to the page. No openers, wishes, study tips, or notes about how the page was made. Check every result by substitution, also when an official solution exists.

## Reporting to the user

Short, in their language: what the week's exercises focus on, what was deferred/moved and why, the main
gaps filled, errata found (only the ones that change a number matter most), file links. Mention that
progress checkboxes are per-browser. The app bundles math assets for offline viewing; external links may require internet.
