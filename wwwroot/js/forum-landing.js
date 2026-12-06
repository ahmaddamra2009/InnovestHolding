/* F13a — the forum landing (/forum only, deferred). No library. The page works without it: the server renders the
   countdown's state and numbers for the request; this file only keeps them moving, marks the header link of the
   section in view (F18: and runs the header's ☰ menu) and shows the mobile registration bar. F13b: the register section's tabs, deep links, UTM capture and
   form submission (fetch, JSON reply). */
(function () {
  'use strict';

  // ---- Countdown: one timer aligned to the next second, paused while the tab is hidden ----
  var box = document.querySelector('.fl-count[data-start][data-end]');
  if (box) {
    var start = Date.parse(box.getAttribute('data-start'));
    var end = Date.parse(box.getAttribute('data-end'));
    var cells = box.querySelector('.fl-count-cells');
    var live = box.querySelector('.fl-count-live');
    var after = box.querySelector('.fl-count-after');
    var sr = box.querySelector('.fl-count-sr');
    var srTemplate = box.getAttribute('data-sr') || '';
    var out = {};
    ['d', 'h', 'm', 's'].forEach(function (k) { out[k] = box.querySelector('[data-cd="' + k + '"]'); });
    var timer = 0;
    var lastMinute = -1;
    var two = function (n) { return (n < 10 ? '0' : '') + n; };

    var render = function () {
      var now = Date.now();
      var state = now > end ? 'after' : now >= start ? 'live' : 'before';
      if (box.getAttribute('data-state') !== state) {
        box.setAttribute('data-state', state);
        if (cells) cells.hidden = state !== 'before';
        if (live) live.hidden = state !== 'live';
        if (after) after.hidden = state !== 'after';
        // Announced once, through the polite region.
        if (sr) sr.textContent = state === 'live' && live ? live.textContent : state === 'after' && after ? after.textContent : '';
      }
      if (state !== 'before') return false;
      var total = Math.max(0, Math.ceil((start - now) / 1000));
      var d = Math.floor(total / 86400), h = Math.floor(total % 86400 / 3600), m = Math.floor(total % 3600 / 60), s = total % 60;
      if (out.d) out.d.textContent = String(d);
      if (out.h) out.h.textContent = two(h);
      if (out.m) out.m.textContent = two(m);
      if (out.s) out.s.textContent = two(s);
      // The screen-reader sentence changes at most once a minute (never every second).
      var minute = Math.floor(total / 60);
      if (sr && srTemplate && minute !== lastMinute) {
        lastMinute = minute;
        sr.textContent = srTemplate.replace('{0}', String(d)).replace('{1}', String(h));
      }
      return true;
    };

    var tick = function () {
      timer = 0;
      if (document.hidden) return;
      if (render()) timer = window.setTimeout(tick, 1000 - (Date.now() % 1000) + 5);
    };

    if (!isNaN(start) && !isNaN(end)) {
      // The server already wrote this minute's sentence: do not repeat it on load.
      lastMinute = Math.floor(Math.max(0, Math.ceil((start - Date.now()) / 1000)) / 60);
      tick();
      document.addEventListener('visibilitychange', function () {
        if (timer) { window.clearTimeout(timer); timer = 0; }
        if (!document.hidden) tick();
      });
    }
  }

  // ---- F18: the header's section links — aria-current="location" on the link of the section in view ----
  var links = Array.prototype.slice.call(document.querySelectorAll('.fl-nav-menu a[href^="#"]'));
  if (links.length && 'IntersectionObserver' in window) {
    var visible = {};
    var mark = function () {
      var current = null;
      links.forEach(function (a) { if (!current && visible[a.getAttribute('href').slice(1)]) current = a; });
      links.forEach(function (a) {
        if (a === current) a.setAttribute('aria-current', 'location'); else a.removeAttribute('aria-current');
      });
    };
    var spy = new IntersectionObserver(function (entries) {
      entries.forEach(function (e) { visible[e.target.id] = e.isIntersecting; });
      mark();
    }, { rootMargin: '-35% 0px -55% 0px' });
    links.forEach(function (a) { var s = document.getElementById(a.getAttribute('href').slice(1)); if (s) spy.observe(s); });
  }

  // ---- F18: the header's ☰ menu (≤1024 px): opens the section links under the bar; a link, Escape or a click outside
  // closes it (Escape returns focus to the button), and so does widening the window past 1024 px (the links are then in
  // the bar). Opening it from the keyboard moves focus to its first link: the links come before the button in the page,
  // so Tab from the button would leave the menu (F18 QA). Without this script forum-shell-nojs.css shows the links as a
  // scrolling row and hides the button. ----
  var menuBtn = document.querySelector('.fl-menu-btn');
  var menu = document.getElementById('fl-menu');
  if (menuBtn && menu) {
    var setOpen = function (open) {
      menu.classList.toggle('open', open);
      menuBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
    };
    menuBtn.addEventListener('click', function (e) {
      var open = !menu.classList.contains('open');
      setOpen(open);
      // e.detail is 0 for a keyboard (Enter, Space), script or assistive-technology click, not for a mouse or touch one.
      if (open && e.detail === 0) {
        var first = menu.querySelector('a');
        if (first) first.focus();
      }
    });
    menu.addEventListener('click', function (e) { if (e.target.closest && e.target.closest('a')) setOpen(false); });
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && menu.classList.contains('open')) { setOpen(false); menuBtn.focus(); }
    });
    document.addEventListener('click', function (e) {
      if (menu.classList.contains('open') && !menu.contains(e.target) && !menuBtn.contains(e.target)) setOpen(false);
    });
    var wide = window.matchMedia ? window.matchMedia('(min-width: 1025px)') : null;
    var onWide = function (e) { if (e.matches) setOpen(false); };
    if (wide && wide.addEventListener) wide.addEventListener('change', onWide);
    else if (wide && wide.addListener) wide.addListener(onWide);
  }

  // ---- F13b: the register section — tabs, deep links, UTM, submit ----
  // Without this script the four panels are stacked (each with its h3, plain regions without tab roles): the server
  // renders the tablist hidden and no panel hidden. A form then posts normally and the reply is the JSON body: no-JS is
  // not a supported submit path. The script reveals the tablist, gives each panel its tab roles and shows one panel at
  // a time.
  var reg = document.getElementById('register');
  var tablist = reg ? reg.querySelector('[role="tablist"]') : null;
  var tabs = tablist ? Array.prototype.slice.call(tablist.querySelectorAll('[role="tab"]')) : [];
  var keyOf = function (tab) { return tab.id.replace(/^tab-/, ''); };
  var tabFor = function (key) {
    for (var i = 0; i < tabs.length; i++) if (keyOf(tabs[i]) === key) return tabs[i];
    return null;
  };

  // The URL's fragment element is a panel's intro (#register-{t}), lower down inside the box. The browser may jump to
  // it on its own after this script has run (on a fresh load it repeats the fragment jump while the page is still
  // loading), which would leave the tabs and the top of the box under the sticky bars. Each visible intro's
  // scroll-margin is therefore set so that the browser's own jump puts the box exactly where this script puts it.
  // Run whenever a panel is shown and before every scripted jump.
  var alignIntros = function () {
    var box = reg ? reg.querySelector('.fl-reg-box') : null;
    if (!box) return;
    var boxMargin = parseFloat(window.getComputedStyle(box).scrollMarginTop) || 0;
    var boxTop = box.getBoundingClientRect().top;
    Array.prototype.forEach.call(box.querySelectorAll('.fl-reg-intro[id]'), function (intro) {
      if (intro.offsetParent === null) return;
      intro.style.scrollMarginTop = (boxMargin + intro.getBoundingClientRect().top - boxTop) + 'px';
    });
  };

  var selectTab = function (tab, focus) {
    tabs.forEach(function (t) {
      var on = t === tab;
      t.setAttribute('aria-selected', on ? 'true' : 'false');
      t.tabIndex = on ? 0 : -1;
      var panel = document.getElementById(t.getAttribute('aria-controls'));
      if (panel) panel.hidden = !on;
    });
    alignIntros();
    if (focus) tab.focus();
  };

  // The URL keeps the open tab (a copied link reopens it) without scrolling or adding a history entry.
  var remember = function (tab) {
    if (window.history && history.replaceState) {
      try { history.replaceState(history.state, '', '#register-' + keyOf(tab)); } catch (e) { /* file:// or sandbox */ }
    }
  };

  // #register → the box (the tab stays as it is); #register-{t} → that tab, or the first one when it is unknown or off.
  // Returns true when the hash was ours.
  var openHash = function (hash, smooth) {
    if (hash !== '#register' && hash.indexOf('#register-') !== 0) return false;
    if (tabs.length && hash !== '#register') selectTab(tabFor(hash.slice('#register-'.length)) || tabs[0], false);
    var box = reg.querySelector('.fl-reg-box') || reg;
    alignIntros();
    // The target may be inside a hidden panel: scroll to the box ourselves. html's scroll-padding-top and the box's
    // scroll-margin-top clear the landing header.
    var reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    // 'instant', not 'auto': 'auto' follows html's scroll-behavior: smooth, and a long animation on load ends short when
    // the page above changes height on the way.
    // An engine that does not know 'instant' throws: then the plain jump (which follows the CSS behaviour).
    try { box.scrollIntoView({ block: 'start', behavior: smooth && !reduced ? 'smooth' : 'instant' }); }
    catch (e) { box.scrollIntoView(true); }
    return true;
  };
  var fromHash = function () { return openHash(window.location.hash, false); };

  if (tabs.length) {
    tablist.hidden = false;
    reg.classList.add('fl-reg--tabs');
    // The panels become tab panels only now that their tabs are visible.
    tabs.forEach(function (t) {
      var panel = document.getElementById(t.getAttribute('aria-controls'));
      if (!panel) return;
      panel.setAttribute('role', 'tabpanel');
      panel.setAttribute('aria-labelledby', t.id);
      panel.tabIndex = 0;
    });
    selectTab(tabs.filter(function (t) { return t.getAttribute('aria-selected') === 'true'; })[0] || tabs[0], false);

    tabs.forEach(function (t) {
      t.addEventListener('click', function () { selectTab(t, false); remember(t); });
    });
    // Automatic activation; the arrows move visually, so "next" depends on the tablist's computed direction.
    tablist.addEventListener('keydown', function (e) {
      var i = tabs.indexOf(document.activeElement);
      if (i < 0) return;
      var rtl = window.getComputedStyle(tablist).direction === 'rtl';
      var next = rtl ? 'ArrowLeft' : 'ArrowRight', prev = rtl ? 'ArrowRight' : 'ArrowLeft';
      var to = e.key === next ? (i + 1) % tabs.length
        : e.key === prev ? (i - 1 + tabs.length) % tabs.length
        : e.key === 'Home' ? 0
        : e.key === 'End' ? tabs.length - 1
        : -1;
      if (to < 0) return;
      e.preventDefault();
      selectTab(tabs[to], true);
      remember(tabs[to]);
    });
  }
  // After a jump to the URL's #register-{t}, the box can still end up under the header: on a fresh load the page above
  // it changes height (web fonts, late layout); after a same-page hash change F18 QA twice saw the tabs at −15 px, under
  // the header — the position a late scroll to the fragment element (the panel's intro) at its CSS scroll-margin gives,
  // which a simulated late jump reproduces and the extra jumps below undo.
  // settle() returns { again, done }: again() jumps again, only while the visitor has not scrolled, clicked or pressed
  // a key since; done() stops listening for that.
  var INPUT = ['wheel', 'touchstart', 'keydown', 'mousedown'];
  var settle = function () {
    var moved = false;
    var stop = function () { moved = true; };
    INPUT.forEach(function (ev) { window.addEventListener(ev, stop, { once: true, passive: true }); });
    return {
      again: function () { if (!moved) fromHash(); },
      done: function () { INPUT.forEach(function (ev) { window.removeEventListener(ev, stop); }); }
    };
  };

  if (reg) {
    // A fresh load on #register-{t}: jump again once the page and its fonts have loaded.
    if (fromHash()) {
      var onLoad = settle();
      if (document.readyState === 'complete') window.setTimeout(onLoad.again, 0); else window.addEventListener('load', onLoad.again, { once: true });
      if (document.fonts && document.fonts.ready) document.fonts.ready.then(onLoad.again);
    }
    // A same-page hash change: jump now, then again after the next two frames and once more a little later, so that a
    // late fragment scroll of the browser's own is undone.
    window.addEventListener('hashchange', function () {
      if (!fromHash()) return;
      var s = settle();
      window.requestAnimationFrame(function () { window.requestAnimationFrame(s.again); });
      window.setTimeout(function () { s.again(); s.done(); }, 400);
    });
    // In-page links to #register-{t} (hero, cards, sticky bar) are claimed here; #register stays main.js's. The listener
    // is on the document in the CAPTURE phase, so it runs before any listener on the link itself, whatever the script
    // order; preventDefault() tells main.js's smooth scroll (which skips a click already handled) to leave it. The
    // target of #register-{t} sits in a hidden panel until its tab is selected, so neither the browser nor main.js could
    // scroll to it. The URL gets the hash without a history entry, like a tab click.
    document.addEventListener('click', function (e) {
      if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
      var a = e.target && e.target.closest ? e.target.closest('a[href^="#register-"]') : null;
      if (!a) return;
      var hash = a.getAttribute('href');
      if (!openHash(hash, true)) return;
      e.preventDefault();
      if (window.location.hash !== hash && window.history && history.replaceState) {
        try { history.replaceState(history.state, '', hash); } catch (err) { /* file:// or sandbox */ }
      }
    }, true);
  }

  // UTM: the first campaign of the session wins; the five values go into the hidden inputs of every register form.
  var UTM = [['utm_source', 'UtmSource'], ['utm_medium', 'UtmMedium'], ['utm_campaign', 'UtmCampaign'], ['utm_term', 'UtmTerm'], ['utm_content', 'UtmContent']];
  var utm = null;
  try { utm = JSON.parse(window.sessionStorage.getItem('fl-utm') || 'null'); } catch (e) { utm = null; }
  if (!utm || typeof utm !== 'object') {
    var params = new URLSearchParams(window.location.search);
    var found = {}, any = false;
    UTM.forEach(function (u) {
      var v = (params.get(u[0]) || '').trim().slice(0, 100);
      if (v) { found[u[0]] = v; any = true; }
    });
    if (any) {
      utm = found;
      try { window.sessionStorage.setItem('fl-utm', JSON.stringify(found)); } catch (e) { /* storage off: this page only */ }
    }
  }

  var forms = reg ? Array.prototype.slice.call(reg.querySelectorAll('form.fl-reg-form')) : [];
  forms.forEach(function (form) {
    if (utm) {
      UTM.forEach(function (u) {
        var input = form.querySelector('input[type="hidden"][name="' + u[1] + '"]');
        // A hidden input's value IS its default value, so form.reset() keeps it.
        if (input && typeof utm[u[0]] === 'string') input.value = utm[u[0]].slice(0, 100);
      });
    }
    bindRegisterForm(form);
  });

  function bindRegisterForm(form) {
    var d = form.dataset;
    var alertBox = form.querySelector('.fl-reg-alert');
    var okBox = form.querySelector('.fl-reg-success');
    var btn = form.querySelector('button[type="submit"]');
    var label = btn ? btn.querySelector('span') : null;
    var idleText = label ? label.textContent : '';
    // The script shows its own messages, in the page language; without the script the browser's own checks apply.
    form.noValidate = true;

    var fields = function () {
      return Array.prototype.slice.call(form.elements).filter(function (el) {
        return el.name && el.type !== 'hidden' && !el.classList.contains('hp-field') && el.tagName !== 'BUTTON';
      });
    };
    var slotOf = function (el) { return document.getElementById(el.id + '-err'); };
    var describe = function (el, on) {
      var ids = (el.getAttribute('aria-describedby') || '').split(/\s+/).filter(Boolean);
      var mine = el.id + '-err';
      ids = ids.filter(function (x) { return x !== mine; });
      if (on) ids.push(mine);
      if (ids.length) el.setAttribute('aria-describedby', ids.join(' ')); else el.removeAttribute('aria-describedby');
    };
    var clearErrors = function () {
      fields().forEach(function (el) {
        el.removeAttribute('aria-invalid');
        var slot = slotOf(el);
        if (slot) { slot.textContent = ''; slot.hidden = true; describe(el, false); }
      });
      alertBox.textContent = '';
    };
    var markField = function (el, text) {
      el.setAttribute('aria-invalid', 'true');
      var slot = slotOf(el);
      if (slot && text) { slot.textContent = text; slot.hidden = false; describe(el, true); }
    };
    var fieldNamed = function (name) {
      var wanted = String(name || '').toLowerCase();
      return wanted ? fields().filter(function (el) { return el.name.toLowerCase() === wanted; })[0] || null : null;
    };
    // The alert above the button: a sentence, then one line per message (textContent only).
    var showAlert = function (text, lines) {
      alertBox.textContent = '';
      var p = document.createElement('p');
      p.textContent = text;
      alertBox.appendChild(p);
      if (lines && lines.length) {
        var ul = document.createElement('ul');
        lines.forEach(function (t) { var li = document.createElement('li'); li.textContent = t; ul.appendChild(li); });
        alertBox.appendChild(ul);
      }
    };
    var busy = function (on) {
      if (btn) btn.disabled = on;
      if (label) label.textContent = on ? d.msgBusy : idleText;
      if (on) form.setAttribute('aria-busy', 'true'); else form.removeAttribute('aria-busy');
    };
    // The field's own messages (the server's resx texts with the same label, rendered on the field).
    var clientMessage = function (el) {
      return el.validity.valueMissing ? el.dataset.msgRequired || d.msgSummary : el.dataset.msgInvalid || d.msgSummary;
    };

    form.addEventListener('input', function (e) {
      var el = e.target;
      if (el.getAttribute && el.getAttribute('aria-invalid') === 'true' && el.checkValidity()) {
        el.removeAttribute('aria-invalid');
        var slot = slotOf(el);
        if (slot) { slot.textContent = ''; slot.hidden = true; describe(el, false); }
      }
    });

    form.addEventListener('submit', function (e) {
      e.preventDefault();
      clearErrors();
      okBox.textContent = '';

      // Browser checks first (same rules as the server's): nothing is sent while a field is visibly wrong.
      var bad = fields().filter(function (el) { return el.willValidate && !el.checkValidity(); });
      if (bad.length) {
        bad.forEach(function (el) { markField(el, clientMessage(el)); });
        showAlert(d.msgSummary);
        bad[0].focus();
        return;
      }

      busy(true);
      // Set once the server has said the request was saved: from then on nothing may show "couldn't send" (a resend
      // would be a duplicate).
      var saved = false;
      fetch(form.action, {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'Accept': 'application/json' },
        body: new URLSearchParams(new FormData(form)),
        credentials: 'same-origin'
      })
        .then(function (r) {
          var type = r.headers.get('content-type') || '';
          if (type.indexOf('application/json') === -1) return { status: r.status, data: null };
          return r.json().then(function (data) { return { status: r.status, data: data }; },
            function () { return { status: r.status, data: null }; });
        })
        .then(function (res) {
          busy(false);
          var data = res.data;
          if (data && data.success) {
            saved = true;
            // The success UI in its own try: a failure here is cosmetic and never reaches the send-error path below.
            try {
              okBox.textContent = data.message || '';
              form.reset();
              okBox.scrollIntoView({ block: 'center' });
              okBox.focus();
            } catch (e) { /* the request was saved: say nothing more */ }
            return;
          }
          // Not sent: the typed data stays.
          if (data) {
            var errors = Array.isArray(data.errors) ? data.errors : [];
            var named = errors.length ? errors : (data.field ? [{ field: data.field, message: data.message }] : []);
            var first = null;
            named.forEach(function (er) {
              var el = fieldNamed(er.field);
              if (!el) return;
              markField(el, er.message);
              if (!first) first = el;
            });
            if (errors.length) showAlert(d.msgSummary, errors.map(function (er) { return er.message; }));
            else showAlert(data.message || (res.status === 429 ? d.msgTooMany : d.msgError));
            if (first) first.focus(); else alertBox.focus();
            return;
          }
          showAlert(res.status === 429 ? d.msgTooMany
            : res.status === 413 ? d.msgTooLarge
            : res.status === 400 ? d.msgExpired
            : d.msgError);
          alertBox.focus();
        })
        .catch(function () {
          busy(false);
          if (saved) return;
          showAlert(d.msgError);
          alertBox.focus();
        });
    });
  }

  // ---- Mobile bar: after the hero, never over the register section or the footer ----
  var bar = document.querySelector('.fl-sticky');
  var hero = document.getElementById('top');
  if (bar && 'IntersectionObserver' in window) {
    var heroIn = !!hero, coverIn = false;
    var update = function () {
      var show = !heroIn && !coverIn;
      bar.hidden = !show;
      document.body.classList.toggle('fl-sticky-on', show);
    };
    if (hero) new IntersectionObserver(function (e) { heroIn = e[0].isIntersecting; update(); }).observe(hero);
    var covers = [document.getElementById('register'), document.querySelector('footer')].filter(Boolean);
    var coverState = new Map();
    if (covers.length) {
      var io = new IntersectionObserver(function (entries) {
        entries.forEach(function (e) { coverState.set(e.target, e.isIntersecting); });
        coverIn = Array.from(coverState.values()).some(Boolean);
        update();
      });
      covers.forEach(function (c) { io.observe(c); });
    }
    update();
  }
})();
