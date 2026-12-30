/* 3D prohlížeč sestavy robotu (WebGL 2, bez knihoven). Data vyrábí tools/model3d.py.
   Stránka dodá <div class="model3d" data-src="…js"> s <canvas>, posuvníkem [data-rozlozit],
   tlačítky [data-akce=blize|dale|domu|vse] a kdekoli na stránce tlačítky [data-dil="id"].
   Kreslí se jen při změně; soubor se stahuje, až když se prohlížeč přiblíží k obrazovce. */
(function () {
  'use strict';
  var BARVY = { dil: [.44, .48, .51], mimo: [.44, .48, .51], napis: [1.0, .48, .18], kov: [.72, .74, .76], guma: [.13, .14, .15], kolecko: [.80, .62, .32] };
  var VS = '#version 300 es\nin vec3 p;uniform mat4 m;uniform vec3 d;uniform float k;out vec3 w;void main(){w=p*k+d;gl_Position=m*vec4(w,1.);}';
  var FS = '#version 300 es\nprecision highp float;in vec3 w;uniform vec3 c,oko,sv;uniform float cara;out vec4 o;void main(){' +
    'if(cara>0.){o=vec4(c,1.);return;}vec3 n=normalize(cross(dFdx(w),dFdy(w)));if(dot(n,oko)<0.)n=-n;' +
    'float l=.34+.58*max(dot(n,sv),0.)+.22*max(dot(n,oko),0.);o=vec4(c*l,1.);}';

  function start(box) {
    var cv = box.querySelector('canvas'), stav = box.querySelector('[data-stav]');
    var gl = cv.getContext('webgl2', { antialias: true, alpha: true, preserveDrawingBuffer: false });
    function hlas(t) { if (stav) { stav.textContent = t; stav.hidden = !t; } }
    if (!gl) { hlas('Prohlížeč nepodporuje WebGL 2, modely si můžete stáhnout v tabulce níž.'); return; }
    hlas('Načítám model…');
    // Data jsou skript, ne fetch(): ten u stránky otevřené z disku (file://) prohlížeč zablokuje.
    window.arbotModel = function (b64) {
      var s = atob(b64), b = new Uint8Array(s.length);
      for (var i = 0; i < s.length; i++) b[i] = s.charCodeAt(i);
      hlas(''); beh(box, cv, gl, b.buffer);
    };
    var sk = document.createElement('script');
    sk.src = box.dataset.src;
    sk.onerror = function () { hlas('Model se nepodařilo načíst. Soubory jsou ke stažení v tabulce níž.'); };
    document.head.appendChild(sk);
  }

  function beh(box, cv, gl, buf) {
    var dl = new DataView(buf).getUint32(0, true), zac = 4 + dl;
    var hl = JSON.parse(new TextDecoder().decode(new Uint8Array(buf, 4, dl)));
    function sh(t, s) { var x = gl.createShader(t); gl.shaderSource(x, s); gl.compileShader(x); return x; }
    var pr = gl.createProgram();
    gl.attachShader(pr, sh(gl.VERTEX_SHADER, VS)); gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, FS));
    gl.bindAttribLocation(pr, 0, 'p'); gl.linkProgram(pr); gl.useProgram(pr);
    var U = {}; ['m', 'd', 'k', 'c', 'oko', 'sv', 'cara'].forEach(function (n) { U[n] = gl.getUniformLocation(pr, n); });
    var dily = hl.dily.map(function (h) {
      function pas(cil, od, bajtu, attr) {
        var va = gl.createVertexArray(); gl.bindVertexArray(va);
        gl.bindBuffer(gl.ARRAY_BUFFER, h.vb); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.SHORT, false, 0, 0);
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
        gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint8Array(buf, zac + od, bajtu), gl.STATIC_DRAW);
        return va;
      }
      h.vb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, h.vb);
      gl.bufferData(gl.ARRAY_BUFFER, new Uint8Array(buf, zac + h.ov, h.nv * 6), gl.STATIC_DRAW);
      h.vt = pas(0, h.ot, h.nt * h.b); h.vh = pas(0, h.oh, h.nh * h.b); h.typ = h.b === 4 ? gl.UNSIGNED_INT : gl.UNSIGNED_SHORT;
      return h;
    });

    var DOMA = { az: -2.55, el: .42 }, az = DOMA.az, el = DOMA.el, zoom = 1, vyber = null, rozl = 0, ceka = false;
    var pos = box.querySelector('[data-rozlozit]');
    function videt(h) { return vyber ? h.id === vyber : h.druh !== 'mimo'; }
    function meze() {
      var a = [1e9, 1e9, 1e9], b = [-1e9, -1e9, -1e9], k = vyber ? 0 : rozl;
      dily.forEach(function (h) { if (videt(h)) for (var i = 0; i < 3; i++) { a[i] = Math.min(a[i], h.min[i] + k * h.posun[i]); b[i] = Math.max(b[i], h.max[i] + k * h.posun[i]); } });
      return { s: [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2], r: Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) / 2 };
    }
    function kresli() {
      ceka = false;
      var dpr = Math.min(window.devicePixelRatio || 1, 2), W = Math.round(cv.clientWidth * dpr), H = Math.round(cv.clientHeight * dpr);
      if (!W || !H) return;
      if (cv.width !== W || cv.height !== H) { cv.width = W; cv.height = H; }
      gl.viewport(0, 0, W, H); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT); gl.enable(gl.DEPTH_TEST);
      // z = smer ke kameře, x = vpravo, y = nahoru
      var z = [Math.sin(az) * Math.cos(el), Math.sin(el), Math.cos(az) * Math.cos(el)], x = [Math.cos(az), 0, -Math.sin(az)];
      var y = [z[1] * x[2] - z[2] * x[1], z[2] * x[0] - z[0] * x[2], z[0] * x[1] - z[1] * x[0]];
      var q = meze(), f = 3.2, asp = W / H, dal = q.r * f * .97 / Math.min(1, asp) / zoom, n = Math.max(dal - q.r * 1.2, q.r * .02), F = dal + q.r * 1.2;
      function dot(a) { return a[0] * q.s[0] + a[1] * q.s[1] + a[2] * q.s[2]; }
      var A = (F + n) / (n - F), B = 2 * F * n / (n - F), tx = -dot(x), ty = -dot(y), tz = -dot(z) - dal, m = new Float32Array(16);
      for (var i = 0; i < 3; i++) { m[i * 4] = f / asp * x[i]; m[i * 4 + 1] = f * y[i]; m[i * 4 + 2] = A * z[i]; m[i * 4 + 3] = -z[i]; }
      m[12] = f / asp * tx; m[13] = f * ty; m[14] = A * tz + B; m[15] = -tz;
      gl.uniformMatrix4fv(U.m, false, m); gl.uniform1f(U.k, hl.krok); gl.uniform3fv(U.oko, z);
      var s = [0, 1, 2].map(function (i) { return .45 * z[i] + .75 * y[i] - .48 * x[i]; }), l = Math.hypot(s[0], s[1], s[2]);
      gl.uniform3f(U.sv, s[0] / l, s[1] / l, s[2] / l);
      dily.forEach(function (h) {
        if (!videt(h)) return;
        var k = vyber ? 0 : rozl, c = BARVY[h.druh];
        gl.uniform3f(U.d, k * h.posun[0], k * h.posun[1], k * h.posun[2]);
        gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(1, 1);
        gl.uniform1f(U.cara, 0); gl.uniform3fv(U.c, c); gl.bindVertexArray(h.vt); gl.drawElements(gl.TRIANGLES, h.nt, h.typ, 0);
        gl.disable(gl.POLYGON_OFFSET_FILL);
        gl.uniform1f(U.cara, 1); gl.uniform3f(U.c, c[0] * .42, c[1] * .42, c[2] * .42); gl.bindVertexArray(h.vh); gl.drawElements(gl.LINES, h.nh, h.typ, 0);
      });
    }
    function znovu() { if (!ceka) { ceka = true; requestAnimationFrame(kresli); } }

    function priblizit(k) { zoom = Math.max(.5, Math.min(8, zoom * k)); znovu(); }
    function vyberDil(id) {
      vyber = id && id !== vyber ? id : null; zoom = 1;
      document.querySelectorAll('[data-dil]').forEach(function (b) { b.setAttribute('aria-pressed', String(b.dataset.dil === vyber)); });
      var vse = box.querySelector('[data-akce="vse"]'); if (vse) vse.hidden = !vyber;
      if (pos) pos.disabled = !!vyber;
      znovu();
    }
    var tah = null;
    cv.addEventListener('pointerdown', function (e) { tah = [e.clientX, e.clientY]; cv.setPointerCapture(e.pointerId); });
    cv.addEventListener('pointermove', function (e) {
      if (!tah) return;
      az -= (e.clientX - tah[0]) * .01; el = Math.max(-1.5, Math.min(1.5, el + (e.clientY - tah[1]) * .01)); tah = [e.clientX, e.clientY]; znovu();
    });
    ['pointerup', 'pointercancel'].forEach(function (t) { cv.addEventListener(t, function () { tah = null; }); });
    // Samotné kolečko posouvá stránku, přibližuje se s Ctrl (a gestem na touchpadu, to chodí stejně).
    cv.addEventListener('wheel', function (e) { if (e.ctrlKey) { e.preventDefault(); priblizit(Math.exp(-e.deltaY * .003)); } }, { passive: false });
    cv.addEventListener('keydown', function (e) {
      var k = { ArrowLeft: [-.12, 0], ArrowRight: [.12, 0], ArrowUp: [0, .12], ArrowDown: [0, -.12] }[e.key];
      if (k) { az += k[0]; el = Math.max(-1.5, Math.min(1.5, el + k[1])); } else if (e.key === '+') priblizit(1.25); else if (e.key === '-') priblizit(.8); else return;
      e.preventDefault(); znovu();
    });
    if (pos) { pos.addEventListener('input', function () { rozl = pos.value / 100; znovu(); }); rozl = pos.value / 100; }
    box.querySelectorAll('[data-akce]').forEach(function (b) {
      b.addEventListener('click', function () {
        var a = b.dataset.akce;
        if (a === 'blize') priblizit(1.25); else if (a === 'dale') priblizit(.8); else if (a === 'vse') vyberDil(null);
        else { az = DOMA.az; el = DOMA.el; zoom = 1; if (pos) { pos.value = 0; rozl = 0; } vyberDil(null); }
      });
    });
    document.querySelectorAll('[data-dil]').forEach(function (b) {
      b.addEventListener('click', function () {
        vyberDil(b.dataset.dil);
        var r = box.getBoundingClientRect();
        if (vyber && (r.top < 0 || r.bottom > innerHeight)) box.scrollIntoView({ block: 'center' });
      });
    });
    if (window.ResizeObserver) new ResizeObserver(znovu).observe(cv); else window.addEventListener('resize', znovu);
    znovu();
  }

  document.querySelectorAll('.model3d').forEach(function (box) {
    if (!window.IntersectionObserver) { start(box); return; }
    var io = new IntersectionObserver(function (z) { if (z.some(function (x) { return x.isIntersecting; })) { io.disconnect(); start(box); } }, { rootMargin: '600px' });
    io.observe(box);
  });
})();
