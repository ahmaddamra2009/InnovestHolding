/* F13a — the forum landing (/forum only, deferred). No library. The page works without it: the server renders the
   countdown's state and numbers for the request; this file only keeps them moving, marks the sub-nav item of the
   section in view and shows the mobile registration bar. */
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

  // ---- Sub-nav scroll-spy: aria-current="location" on the item of the section in view ----
  var links = Array.prototype.slice.call(document.querySelectorAll('.fl-subnav-list a[href^="#"]'));
  if (links.length && 'IntersectionObserver' in window) {
    var byId = {};
    links.forEach(function (a) { byId[a.getAttribute('href').slice(1)] = a; });
    var visible = {};
    var mark = function () {
      var current = null;
      links.forEach(function (a) { var id = a.getAttribute('href').slice(1); if (!current && visible[id]) current = a; });
      links.forEach(function (a) {
        if (a === current) {
          a.setAttribute('aria-current', 'location');
          if (a.parentNode && a.parentNode.parentNode) {
            var list = a.parentNode.parentNode;
            var r = a.getBoundingClientRect(), lr = list.getBoundingClientRect();
            if (r.left < lr.left || r.right > lr.right) list.scrollLeft += (r.left - lr.left) - (lr.width - r.width) / 2;
          }
        } else {
          a.removeAttribute('aria-current');
        }
      });
    };
    var spy = new IntersectionObserver(function (entries) {
      entries.forEach(function (e) { visible[e.target.id] = e.isIntersecting; });
      mark();
    }, { rootMargin: '-35% 0px -55% 0px' });
    Object.keys(byId).forEach(function (id) { var s = document.getElementById(id); if (s) spy.observe(s); });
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
