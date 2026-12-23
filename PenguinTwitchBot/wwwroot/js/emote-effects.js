(function (global) {
    'use strict';

    // ---------- Pure helpers (tested without a DOM) ----------

    function hiResUrl(url, px) {
        if (!url) return url;
        const tier = px > 72 ? 3 : px > 36 ? 2 : 1;
        const match = /^https:\/\/([^/?#]+)(\/[^?#]*)$/i.exec(url);
        if (!match) return url;
        const host = match[1].toLowerCase();
        const path = match[2];
        if (host === 'static-cdn.jtvnw.net' && path.indexOf('/emoticons/v2/') === 0) {
            return url.replace(/\/(1|2|3)\.0$/, '/' + tier + '.0');
        }
        if (host === 'cdn.betterttv.net' && path.indexOf('/emote/') === 0) {
            return url.replace(/\/[123]x$/, '/' + tier + 'x');
        }
        if (host === 'cdn.frankerfacez.com') {
            return url.replace(/\/[124]$/, '/' + (tier === 3 ? 4 : tier));
        }
        if (host === 'cdn.7tv.app' && path.indexOf('/emote/') === 0) {
            return url.replace(/\/[1-4]x(\.\w+)$/, '/' + (tier === 3 ? 4 : tier) + 'x$1');
        }
        return url;
    }

    // Learns the clock offset between the bot and this page from what arrives, so stale
    // events (a backlog after a reconnect) are dropped even when the two clocks disagree.
    function createFreshness() {
        let offset = null;
        return {
            // A server timestamp (from the state endpoint or a Settings event) sets the baseline,
            // so even the first event after a reconnect can be judged stale.
            calibrate: function (serverTime, now) {
                if (typeof serverTime !== 'number' || !isFinite(serverTime)) return;
                const observed = now - serverTime;
                if (offset === null || observed < offset) offset = observed;
            },
            isFresh: function (sentAt, maxAgeMs, now) {
                if (typeof sentAt !== 'number' || !isFinite(sentAt)) return true;
                const observed = now - sentAt;
                if (offset === null || observed < offset) offset = observed;
                return observed - offset <= (maxAgeMs || 5000);
            }
        };
    }

    function clamp(value, min, max) { return Math.max(min, Math.min(max, value)); }

    function spriteBudget(requested, active, max) {
        return clamp(Math.min(requested, max - active), 0, requested);
    }

    // Ballistic path sampled into keyframes so the compositor runs it without per-frame JS.
    function ballistic(x0, y0, vx, vy, gravity, seconds, steps) {
        const frames = [];
        for (let i = 0; i <= steps; i++) {
            const t = (seconds * i) / steps;
            frames.push({ x: x0 + vx * t, y: y0 + vy * t + 0.5 * gravity * t * t, offset: i / steps });
        }
        return frames;
    }

    // Grid points on the six faces of a cube (side 2), as close to count as the grid allows.
    function cubePoints(count) {
        const g = Math.max(1, Math.floor(Math.sqrt(count / 6)));
        const points = [];
        for (let axis = 0; axis < 3; axis++) {
            for (let side = -1; side <= 1; side += 2) {
                for (let i = 0; i < g; i++) {
                    for (let j = 0; j < g; j++) {
                        const p = [0, 0, 0];
                        p[axis] = side;
                        p[(axis + 1) % 3] = -1 + (i + 0.5) * 2 / g;
                        p[(axis + 2) % 3] = -1 + (j + 0.5) * 2 / g;
                        points.push(p);
                    }
                }
            }
        }
        return { grid: g, points: points.slice(0, count) };
    }

    function rotateXY(p, ax, ay) {
        const x1 = p[0] * Math.cos(ay) + p[2] * Math.sin(ay);
        const z1 = -p[0] * Math.sin(ay) + p[2] * Math.cos(ay);
        return [x1, p[1] * Math.cos(ax) - z1 * Math.sin(ax), p[1] * Math.sin(ax) + z1 * Math.cos(ax)];
    }

    function stepBall(b, dt, height) {
        b.vy += 1800 * dt;
        b.x += b.vx * dt;
        b.y += b.vy * dt;
        const floor = height - b.size;
        if (b.y > floor && b.vy > 0) {
            b.y = floor;
            b.vy = Math.abs(b.vy) < 120 ? 0 : -b.vy * b.bounce;
            b.vx *= 0.97;
        }
        b.rot += (b.vx * dt) / (b.size / 2);
        return b;
    }

    function spiral(cx, cy, startRadius, startAngle, turns, steps) {
        const frames = [];
        for (let i = 0; i <= steps; i++) {
            const p = i / steps;
            const angle = startAngle + p * turns * Math.PI * 2;
            const r = startRadius * (1 - p);
            frames.push({ x: cx + Math.cos(angle) * r, y: cy + Math.sin(angle) * r, s: 1 - p * 0.8, offset: p });
        }
        return frames;
    }

    function seasonFor(mode, date) {
        if (mode !== 'auto') return mode || 'off';
        const m = date.getMonth() + 1;
        const d = date.getDate();
        if (m === 12 && d <= 26) return 'christmas';
        if ((m === 12) || (m === 1 && d <= 2)) return 'newyear';
        if (m === 2 && d >= 7 && d <= 14) return 'valentines';
        if (m === 3 && d >= 10 && d <= 17) return 'stpatricks';
        if (m === 10 && d >= 15) return 'halloween';
        return 'off';
    }

    const svgUris = new Map();
    function svgUri(svg) {
        let uri = svgUris.get(svg);
        if (!uri) {
            uri = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
            svgUris.set(svg, uri);
        }
        return uri;
    }

    // Original artwork: simple shapes, sized relative to the emote.
    const DECORATIONS = {
        christmas: {
            w: 0.8, x: 0.35, y: -0.42, rot: 18,
            svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 90"><path d="M10 70 C25 30 55 5 82 14 C70 30 66 50 72 70 Z" fill="#d62828"/><path d="M60 20 C70 12 80 12 82 14" stroke="#a4161a" stroke-width="3" fill="none"/><rect x="4" y="64" width="76" height="18" rx="9" fill="#fff"/><circle cx="84" cy="16" r="11" fill="#fff"/></svg>'
        },
        newyear: {
            w: 0.6, x: 0.45, y: -0.5, rot: 16,
            svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 90"><path d="M30 6 L56 82 L4 82 Z" fill="#1d1d2c"/><path d="M30 6 L40 35 L20 35 Z M17 45 L43 45 L47 57 L13 57 Z M9 68 L51 68 L55 80 L5 80 Z" fill="#f4c542"/><circle cx="30" cy="7" r="7" fill="#f4c542"/></svg>'
        },
        birthday: {
            w: 0.6, x: 0.45, y: -0.5, rot: 16,
            svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 90"><path d="M30 6 L56 82 L4 82 Z" fill="#4cc9f0"/><path d="M30 6 L40 35 L20 35 Z M17 45 L43 45 L47 57 L13 57 Z M9 68 L51 68 L55 80 L5 80 Z" fill="#f72585"/><circle cx="30" cy="7" r="7" fill="#ffd166"/></svg>'
        },
        valentines: {
            w: 0.45, x: 0.62, y: -0.12, rot: 14,
            svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 90"><path d="M50 86 C20 62 2 46 2 26 C2 12 14 2 28 2 C38 2 46 8 50 16 C54 8 62 2 72 2 C86 2 98 12 98 26 C98 46 80 62 50 86 Z" fill="#ff4d6d" stroke="#fff" stroke-width="5"/></svg>'
        },
        stpatricks: {
            w: 0.75, x: 0.13, y: -0.52, rot: -8,
            svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 90"><rect x="24" y="8" width="52" height="62" rx="4" fill="#1b7a3a"/><rect x="2" y="66" width="96" height="16" rx="8" fill="#145c2b"/><rect x="24" y="50" width="52" height="10" fill="#111"/><rect x="44" y="49" width="12" height="12" fill="none" stroke="#f4c542" stroke-width="3"/><g fill="#7ed957"><circle cx="66" cy="26" r="6"/><circle cx="74" cy="20" r="6"/><circle cx="74" cy="32" r="6"/></g></svg>'
        },
        halloween: {
            w: 0.9, x: 0.05, y: -0.55, rot: -10,
            svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 90"><path d="M48 4 C58 18 64 40 70 66 L30 66 C36 44 40 24 48 4 Z" fill="#3c096c"/><path d="M48 4 C40 6 36 12 34 18" stroke="#3c096c" stroke-width="6" fill="none" stroke-linecap="round"/><ellipse cx="50" cy="70" rx="48" ry="12" fill="#240046"/><rect x="31" y="56" width="38" height="8" fill="#ff9e00"/></svg>'
        }
    };

    const AMBIENT = {
        christmas: { colors: ['#ffffff'], shape: 'snow' },
        newyear: { colors: ['#f4c542', '#ffffff', '#c0c0c0'], shape: 'confetti' },
        birthday: { colors: ['#f72585', '#4cc9f0', '#ffd166', '#06d6a0'], shape: 'confetti' },
        valentines: { colors: ['#ff4d6d', '#ff8fa3'], shape: 'heart' },
        stpatricks: { colors: ['#2a9d4a', '#7ed957'], shape: 'clover' },
        halloween: { colors: ['#ff9e00', '#9d4edd', '#ff6d00'], shape: 'leaf' }
    };

    function ambientSvg(shape, color) {
        switch (shape) {
            case 'heart': return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 90"><path d="M50 86 C20 62 2 46 2 26 C2 12 14 2 28 2 C38 2 46 8 50 16 C54 8 62 2 72 2 C86 2 98 12 98 26 C98 46 80 62 50 86 Z" fill="' + color + '"/></svg>';
            case 'clover': return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40" fill="' + color + '"><circle cx="20" cy="11" r="8"/><circle cx="11" cy="22" r="8"/><circle cx="29" cy="22" r="8"/><rect x="18" y="22" width="4" height="16"/></svg>';
            case 'leaf': return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40"><ellipse cx="20" cy="20" rx="9" ry="17" fill="' + color + '" transform="rotate(30 20 20)"/></svg>';
            case 'confetti': return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 20 10"><rect width="20" height="10" fill="' + color + '"/></svg>';
            default: return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 20 20"><circle cx="10" cy="10" r="8" fill="' + color + '" opacity="0.9"/></svg>';
        }
    }

    const Core = {
        hiResUrl: hiResUrl,
        createFreshness: createFreshness,
        spriteBudget: spriteBudget,
        ballistic: ballistic,
        cubePoints: cubePoints,
        rotateXY: rotateXY,
        stepBall: stepBall,
        spiral: spiral,
        seasonFor: seasonFor,
        decorationFor: function (season) { return DECORATIONS[season] || null; },
        decorationUri: function (season) { return DECORATIONS[season] ? svgUri(DECORATIONS[season].svg) : null; }
    };
    global.EmoteEffectsCore = Core;

    // ---------- Renderer ----------

    function start() {
        const doc = global.document;
        const stage = doc.getElementById('stage');
        const ambientLayer = doc.getElementById('ambient');
        const params = new URLSearchParams(global.location.search);
        const flag = function (name, fallback) {
            const value = params.get(name);
            return value === null || value === '' ? fallback : value === 'true';
        };
        const cfg = {
            scale: clamp(parseFloat(params.get('scale') || '1') || 1, 0.2, 5),
            maxSprites: clamp(parseInt(params.get('maxSprites') || '150', 10) || 150, 10, 1000),
            sources: {
                passive: flag('showPassive', true),
                command: flag('showCommands', true),
                subaction: flag('showSubActions', true),
                combo: flag('showCombos', true),
                test: true
            },
            showCounter: flag('showComboCounter', true),
            counterPosition: params.get('counterPosition') || ''
        };
        const key = params.get('key') || '';
        const freshness = createFreshness();
        const sprites = new Set();
        const physics = new Set();
        const comboStacks = {};
        const combos = new Map();
        let season = { season: 'off', chance: 100, scale: 100, offsetX: 0, offsetY: 0, customImage: '', ambient: false };
        let rafId = 0;
        let lastFrame = 0;

        const W = function () { return global.innerWidth || 1920; };
        const H = function () { return global.innerHeight || 1080; };
        const rand = function (min, max) { return min + Math.random() * (max - min); };
        const pick = function (list) { return list[Math.floor(Math.random() * list.length)]; };

        // ---- Sprites ----

        function createSprite(emote, size, d) {
            const outer = doc.createElement('div');
            outer.className = 'sprite';
            outer.style.width = size + 'px';
            outer.style.height = size + 'px';
            if (d.glow) outer.classList.add('glow');
            if (d.rainbow) outer.classList.add('rainbow');
            let inner = outer;
            const wrap = function (className, delay) {
                const div = doc.createElement('div');
                div.className = className;
                div.style.animationDelay = delay;
                inner.appendChild(div);
                inner = div;
            };
            if (d.tilt) {
                wrap('', '');
                inner.style.transform = 'rotate(' + rand(-d.tilt, d.tilt).toFixed(1) + 'deg)';
            }
            if (d.wobble) wrap('ee-wobble', -rand(0, 0.7) + 's');
            if (d.pulse) wrap('ee-pulse', -rand(0, 0.5) + 's');
            const spin = d.spin === 'random' ? pick(['off', 'slow', 'fast']) : d.spin;
            if (spin === 'slow' || spin === 'fast') {
                wrap('ee-spin-' + spin + (Math.random() < 0.5 ? ' ee-spin-reverse' : ''), -rand(0, 4) + 's');
            }
            const img = doc.createElement('img');
            img.className = 'emote';
            img.alt = '';
            img.draggable = false;
            img.decoding = 'async';
            img.src = hiResUrl(emote.url, size);
            inner.appendChild(img);
            if (d.seasonal) decorate(inner, size);
            outer.style.opacity = '0';
            stage.appendChild(outer);
            sprites.add(outer);
            return outer;
        }

        function decorate(container, size) {
            const name = season.season;
            if (!name || name === 'off' || Math.random() * 100 >= season.chance) return;
            const spec = name === 'custom' ? { w: 0.7, x: 0.3, y: -0.45, rot: 0 } : DECORATIONS[name];
            if (!spec) return;
            const src = name === 'custom' ? season.customImage : svgUri(spec.svg);
            if (!src) return;
            const scale = season.scale / 100;
            const deco = doc.createElement('img');
            deco.className = 'deco';
            deco.alt = '';
            deco.src = src;
            deco.style.width = size * spec.w * scale + 'px';
            deco.style.left = size * (spec.x + season.offsetX / 100) + 'px';
            deco.style.top = size * (spec.y + season.offsetY / 100) + 'px';
            deco.style.transform = 'rotate(' + spec.rot + 'deg)';
            container.appendChild(deco);
        }

        function release(el) {
            if (!sprites.delete(el)) return;
            physics.delete(el);
            el.remove();
            if (el.__body && el.__body.kind === 'pile' && !Array.from(sprites).some(function (other) { return other.__body && other.__body.kind === 'pile'; })) {
                pileHeights = [];
            }
        }

        function toTransform(frame, half) {
            return 'translate3d(' + (frame.x - half).toFixed(1) + 'px,' + (frame.y - half).toFixed(1) + 'px,0) scale(' + (frame.s == null ? 1 : frame.s) + ')';
        }

        // Moves a sprite along keyframes on the compositor; removes it when done.
        function run(el, frames, duration, delay, easing, fade) {
            const half = parseFloat(el.style.width) / 2;
            const keyframes = frames.map(function (frame, index) {
                const opacity = frame.o != null ? frame.o
                    : fade && index === frames.length - 1 ? 0
                        : fade && index === 0 ? 0 : 1;
                const k = { transform: toTransform(frame, half), opacity: opacity };
                if (frame.offset != null) k.offset = frame.offset;
                if (frame.z != null) k.zIndex = frame.z;
                return k;
            });
            el.dataset.endAt = String(performance.now() + delay + duration + 500);
            const animation = el.animate(keyframes, { duration: duration, delay: delay, easing: easing || 'linear', fill: 'both' });
            animation.onfinish = function () { release(el); };
            animation.oncancel = function () { release(el); };
            return animation;
        }

        function sizeFor(d, multiplier) {
            const base = d.size * cfg.scale * (multiplier || 1);
            const variance = (d.sizeVariance || 0) / 100;
            return Math.max(8, Math.round(base * (1 + rand(-variance, variance))));
        }

        // ---- Effects ----

        // Randomness (d.r, 0-1) widens spread, timing and path variation for every effect.
        function vary(d, base, extra) { const spread = base + extra * d.r; return 1 + rand(-spread, spread); }
        function jitter(d, base, extra) { return rand(-1, 1) * (base + extra * d.r); }

        function floatPath(d, count, direction) {
            for (let i = 0; i < count; i++) {
                const size = sizeFor(d);
                const el = createSprite(pick(d.emotes), size, d);
                const x = rand(size, W() - size);
                const drift = jitter(d, 40, 260);
                const sway = jitter(d, 10, 120);
                const from = direction < 0 ? H() + size : -size;
                const to = direction < 0 ? -size : H() + size;
                const at = function (p) { return from + (to - from) * p; };
                run(el, [
                    { x: x, y: from, o: 0 },
                    { x: x + drift * 0.3 + sway, y: at(0.2), o: 1, offset: 0.2 },
                    { x: x + drift * 0.6 - sway, y: at(0.55), o: 1, offset: 0.55 },
                    { x: x + drift * 0.85 + sway * 0.5, y: at(0.8), o: 1, offset: 0.8 },
                    { x: x + drift, y: to, o: d.fade ? 0 : 1 }
                ], d.duration * vary(d, 0.05, 0.3), i * rand(60, 60 + 300 * d.r), 'linear');
            }
        }

        const effects = {
            float: function (d, count) { floatPath(d, count, -1); },
            floatdown: function (d, count) { floatPath(d, count, 1); },
            rain: function (d, count) {
                const slant = rand(-1, 1) * 400 * d.r;
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const x = rand(-Math.abs(slant), W() + Math.abs(slant));
                    run(el, [
                        { x: x, y: -size, o: 1 },
                        { x: x + slant + jitter(d, 40, 200), y: H() + size, o: 1 }
                    ], d.duration * vary(d, 0.25, 0.45), rand(0, d.duration * 0.6), 'ease-in');
                }
            },
            fountain: function (d, count) {
                const seconds = d.duration / 1300;
                const gravity = (H() * 2.4) / (seconds * seconds);
                const originX = W() / 2 + jitter(d, 0, W() * 0.3);
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const vy = -vary(d, 0.1, 0.25) * 0.65 * gravity * seconds;
                    const vx = rand(-1, 1) * (0.15 + 0.35 * d.r) * W() / seconds;
                    const flight = (-vy + Math.sqrt(vy * vy + gravity * size)) / gravity;
                    const frames = ballistic(originX + jitter(d, 0, 60), H() + size / 2, vx, vy, gravity, flight, 10);
                    frames.forEach(function (frame, step) { frame.o = d.fade && step > 7 ? (10 - step) / 3 : 1; });
                    run(el, frames, flight * 1000, rand(0, d.duration * 0.4), 'linear');
                }
            },
            explode: function (d, count) {
                const spread = 0.2 + 0.25 * d.r;
                const cx = rand(W() * (0.5 - spread), W() * (0.5 + spread));
                const cy = rand(H() * (0.45 - spread), H() * (0.45 + spread));
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const angle = (Math.PI * 2 * i) / count + rand(-1, 1) * (0.1 + 1.5 * d.r);
                    const distance = vary(d, 0.2, 0.45) * 0.55 * Math.max(W(), H());
                    run(el, [
                        { x: cx, y: cy, s: 0.2, o: 1 },
                        { x: cx + Math.cos(angle) * distance * 0.7, y: cy + Math.sin(angle) * distance * 0.7, s: 1, o: 1, offset: 0.45 },
                        { x: cx + Math.cos(angle) * distance, y: cy + Math.sin(angle) * distance + H() * 0.15, s: 0.9, o: d.fade ? 0 : 1 }
                    ], d.duration * vary(d, 0.05, 0.25), rand(0, 150 * d.r), 'cubic-bezier(.12,.75,.35,1)');
                }
            },
            firework: function (d, count) {
                const x = rand(W() * 0.15, W() * 0.85);
                const apex = rand(H() * 0.15, H() * (0.3 + 0.2 * d.r));
                const rise = Math.min(1100, d.duration * 0.35);
                const rocket = createSprite(pick(d.emotes), sizeFor(d, 0.8), d);
                const sparks = count - 1;
                run(rocket, sparks > 0
                    ? [{ x: x, y: H() + 40, o: 1 }, { x: x + jitter(d, 10, 80), y: apex, o: 1 }]
                    : [{ x: x, y: H() + 40, o: 1 }, { x: x, y: apex, o: 1, offset: 0.7 }, { x: x, y: apex, s: 2.5, o: 0 }],
                    sparks > 0 ? rise : rise * 1.4, 0, 'cubic-bezier(.2,.6,.4,1)');
                const burst = d.duration - rise;
                const seconds = burst / 1000;
                for (let i = 0; i < sparks; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const angle = (Math.PI * 2 * i) / sparks + rand(-1, 1) * 0.4 * d.r;
                    const speed = vary(d, 0.1, 0.35) * 0.24 * W() / seconds;
                    const frames = ballistic(x, apex, Math.cos(angle) * speed, Math.sin(angle) * speed, H() * 0.5 / (seconds * seconds), seconds, 8);
                    frames[0].s = 0.2;
                    frames[frames.length - 1].o = 0;
                    run(el, frames, burst, rise, 'cubic-bezier(.1,.7,.4,1)');
                }
            },
            vortex: function (d, count) {
                const cx = W() / 2;
                const cy = H() / 2;
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const frames = spiral(cx, cy, Math.max(W(), H()) * rand(0.45, 0.65), (Math.PI * 2 * i) / count + jitter(d, 0, Math.PI), rand(1, 1.6 + d.r), 14);
                    frames[0].o = 0;
                    frames[frames.length - 1].o = 0;
                    run(el, frames, d.duration, rand(0, d.duration * 0.3), 'ease-in');
                }
            },
            orbit: function (d, count) {
                const cx = W() / 2;
                const cy = H() / 2;
                const baseRadius = Math.min(W(), H()) * 0.32;
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const radius = baseRadius * vary(d, 0, 0.35);
                    const start = (Math.PI * 2 * i) / count + jitter(d, 0, 0.6);
                    const frames = [];
                    for (let step = 0; step <= 24; step++) {
                        const p = step / 24;
                        const angle = start + p * Math.PI * 2 * Math.max(1, d.speed);
                        const r = radius * (p < 0.1 ? p / 0.1 : p > 0.9 ? (1 - p) / 0.1 : 1);
                        frames.push({ x: cx + Math.cos(angle) * r, y: cy + Math.sin(angle) * r, offset: p, o: p < 0.05 || p > 0.97 ? 0 : 1 });
                    }
                    run(el, frames, d.duration, 0, 'linear');
                }
            },
            wave: function (d, count) {
                const baseY = rand(H() * 0.3, H() * 0.7);
                const amplitude = H() * 0.12 * vary(d, 0, 0.5);
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const y = baseY + jitter(d, 0, H() * 0.15);
                    const phase = jitter(d, 0, Math.PI);
                    const frames = [];
                    for (let step = 0; step <= 16; step++) {
                        const p = step / 16;
                        frames.push({ x: -size + p * (W() + size * 2), y: y + Math.sin(p * Math.PI * 4 + phase) * amplitude, offset: p, o: 1 });
                    }
                    run(el, frames, d.duration * vary(d, 0, 0.2), (i * d.duration * 0.5) / count + rand(0, 300 * d.r), 'linear');
                }
            },
            spell: function (d, count) {
                const points = textPoints(d.text);
                const size = Math.max(8, Math.round(points.cell * 0.92));
                points.list.forEach(function (point, i) {
                    const el = createSprite(d.emotes[i % d.emotes.length], size, d);
                    const sx = rand(0, W());
                    const sy = Math.random() < 0.5 ? -size : H() + size;
                    run(el, [
                        { x: sx, y: sy, s: 0.4, o: 0 },
                        { x: point.x, y: point.y, s: 1, o: 1, offset: 0.25 },
                        { x: point.x, y: point.y, s: 1, o: 1, offset: 0.8 },
                        { x: point.x + jitter(d, 30, 200), y: point.y + H() * 0.3, s: 0.6, o: 0 }
                    ], d.duration, rand(0, 250 + 500 * d.r), 'ease-out');
                });
            },
            stamp: function (d) {
                const size = Math.round(Math.min(d.size * cfg.scale, Math.min(W(), H()) * 0.9));
                const el = createSprite(pick(d.emotes), size, d);
                const x = W() / 2 + jitter(d, 0, W() * 0.25);
                const y = H() / 2 + jitter(d, 0, H() * 0.2);
                run(el, [
                    { x: x, y: y, s: 3, o: 0 },
                    { x: x, y: y, s: 1, o: 1, offset: 0.12 },
                    { x: x, y: y, s: 1, o: 1, offset: 0.8 },
                    { x: x, y: y, s: 1.1, o: 0 }
                ], d.duration, 0, 'ease-in');
                const impact = d.duration * 0.12;
                stage.animate([
                    { transform: 'translate(0,0)' }, { transform: 'translate(-14px,8px)' }, { transform: 'translate(12px,-10px)' },
                    { transform: 'translate(-8px,6px)' }, { transform: 'translate(4px,-3px)' }, { transform: 'translate(0,0)' }
                ], { duration: 320, delay: impact, easing: 'ease-out' });
            },
            stampede: function (d, count) {
                const leftToRight = Math.random() < 0.5;
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const y = rand(H() * (0.55 - 0.35 * d.r), H() - size / 2);
                    const from = leftToRight ? -size : W() + size;
                    const to = leftToRight ? W() + size : -size;
                    const frames = [];
                    for (let step = 0; step <= 10; step++) {
                        const p = step / 10;
                        frames.push({ x: from + (to - from) * p, y: y - Math.abs(Math.sin(p * Math.PI * 6)) * size * 0.35, offset: p, o: 1 });
                    }
                    run(el, frames, d.duration * rand(0.85 - 0.3 * d.r, 1), rand(0, d.duration * (0.2 + 0.4 * d.r)), 'linear');
                }
            },
            bounce: function (d, count) {
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const speed = 250 * vary(d, 0.1, 0.5) * d.speed;
                    const angle = rand(0, Math.PI * 2);
                    el.style.opacity = '1';
                    addPhysics(el, {
                        kind: 'bounce', size: size, x: rand(0, W() - size), y: rand(0, H() - size),
                        vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed, endAt: performance.now() + d.duration
                    });
                }
            },
            balls: function (d, count) {
                const endAt = performance.now() + d.duration;
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    const fromLeft = Math.random() < 0.5;
                    const dropped = Math.random() < 0.3 + 0.2 * d.r;
                    const vx = (fromLeft ? 1 : -1) * (dropped ? rand(40, 160) : rand(220, 520) * vary(d, 0, 0.4)) * d.speed;
                    el.style.opacity = '1';
                    addPhysics(el, {
                        kind: 'balls', size: size, rot: 0.001,
                        x: dropped ? rand(0, W() - size) : (fromLeft ? -size : W()),
                        y: dropped ? -size - rand(0, H() * 0.5) : rand(H() * 0.05, H() * 0.45),
                        vx: vx, vy: dropped ? rand(0, 150) : rand(-450, -100) * d.speed,
                        bounce: rand(0.7, 0.85), endAt: endAt
                    });
                }
            },
            pile: function (d, count) {
                for (let i = 0; i < count; i++) {
                    const size = sizeFor(d);
                    const el = createSprite(pick(d.emotes), size, d);
                    el.style.opacity = '1';
                    addPhysics(el, {
                        kind: 'pile', size: size, x: rand(0, W() - size), y: -size - rand(0, H() * 0.8),
                        vx: 0, vy: rand(0, 120), endAt: performance.now() + d.duration
                    });
                }
            },
            // A spinning cube of emotes, seen in perspective, that bursts apart at the end.
            cube: function (d, count) {
                const cube = cubePoints(count);
                const size = sizeFor(d);
                const half = Math.min(cube.grid * size * 0.55, Math.min(W(), H()) * 0.3);
                const focal = half * 4;
                const cx = W() / 2 + jitter(d, 0, W() * 0.25);
                const cy = H() / 2 + jitter(d, 0, H() * 0.2);
                const turns = (1 + d.r) * (Math.random() < 0.5 ? -1 : 1);
                const tiltX = rand(0.3, 0.6);
                const spinEnd = 0.7;
                const steps = 24;
                cube.points.forEach(function (point) {
                    const el = createSprite(pick(d.emotes), size, d);
                    const at = function (t) {
                        const r = rotateXY(point, tiltX + Math.sin(t * Math.PI) * 0.4, t * Math.PI * 2 * turns);
                        const p = focal / (focal - r[2] * half);
                        return { x: cx + r[0] * half * p, y: cy + r[1] * half * p, s: p, z: Math.round(1000 + r[2] * 100), depth: r[2] };
                    };
                    const frames = [];
                    for (let i = 0; i <= steps; i++) {
                        const f = at(i / steps);
                        const grow = Math.min(1, i / 3);
                        frames.push({ x: f.x, y: f.y, s: f.s * Math.max(0.05, grow), z: f.z, o: (0.6 + 0.4 * (f.depth + 1) / 2) * (i === 0 ? 0 : 1), offset: (i / steps) * spinEnd });
                    }
                    const last = at(1);
                    const angle = Math.atan2(last.y - cy, last.x - cx) + jitter(d, 0.1, 0.6);
                    const distance = vary(d, 0.2, 0.4) * 0.6 * Math.max(W(), H());
                    frames.push({ x: last.x + Math.cos(angle) * distance, y: last.y + Math.sin(angle) * distance, s: last.s * 1.3, z: last.z, o: d.fade ? 0 : 1, offset: 1 });
                    run(el, frames, d.duration, 0, 'linear');
                });
            }
        };

        const GLYPHS = {
            'A': '01110,10001,10001,11111,10001,10001,10001',
            'B': '11110,10001,10001,11110,10001,10001,11110',
            'C': '01110,10001,10000,10000,10000,10001,01110',
            'D': '11110,10001,10001,10001,10001,10001,11110',
            'E': '11111,10000,10000,11110,10000,10000,11111',
            'F': '11111,10000,10000,11110,10000,10000,10000',
            'G': '01110,10001,10000,10111,10001,10001,01111',
            'H': '10001,10001,10001,11111,10001,10001,10001',
            'I': '01110,00100,00100,00100,00100,00100,01110',
            'J': '00111,00010,00010,00010,00010,10010,01100',
            'K': '10001,10010,10100,11000,10100,10010,10001',
            'L': '10000,10000,10000,10000,10000,10000,11111',
            'M': '10001,11011,10101,10101,10001,10001,10001',
            'N': '10001,10001,11001,10101,10011,10001,10001',
            'O': '01110,10001,10001,10001,10001,10001,01110',
            'P': '11110,10001,10001,11110,10000,10000,10000',
            'Q': '01110,10001,10001,10001,10101,10010,01101',
            'R': '11110,10001,10001,11110,10100,10010,10001',
            'S': '01111,10000,10000,01110,00001,00001,11110',
            'T': '11111,00100,00100,00100,00100,00100,00100',
            'U': '10001,10001,10001,10001,10001,10001,01110',
            'V': '10001,10001,10001,10001,10001,01010,00100',
            'W': '10001,10001,10001,10101,10101,10101,01010',
            'X': '10001,10001,01010,00100,01010,10001,10001',
            'Y': '10001,10001,01010,00100,00100,00100,00100',
            'Z': '11111,00001,00010,00100,01000,10000,11111',
            '0': '01110,10001,10011,10101,11001,10001,01110',
            '1': '00100,01100,00100,00100,00100,00100,01110',
            '2': '01110,10001,00001,00010,00100,01000,11111',
            '3': '11111,00010,00100,00010,00001,10001,01110',
            '4': '00010,00110,01010,10010,11111,00010,00010',
            '5': '11111,10000,11110,00001,00001,10001,01110',
            '6': '00110,01000,10000,11110,10001,10001,01110',
            '7': '11111,00001,00010,00100,01000,01000,01000',
            '8': '01110,10001,10001,01110,10001,10001,01110',
            '9': '01110,10001,10001,01111,00001,00010,01100',
            '!': '00100,00100,00100,00100,00100,00000,00100',
            '?': '01110,10001,00001,00010,00100,00000,00100'
        };

        // Each emote is one dot of a 5x7 letter, like a scoreboard, so the text reads with few emotes.
        function textPoints(text) {
            const width = function (line) { return line.length * 6 - 1; };
            const words = text.split(' ').filter(Boolean);
            let lines = [text];
            let bestCell = 0;
            for (let n = 1; n <= Math.min(3, words.length); n++) {
                const target = text.length / n;
                const candidate = [''];
                words.forEach(function (word) {
                    const last = candidate.length - 1;
                    if (candidate[last] && candidate.length < n && candidate[last].length + word.length / 2 > target) candidate.push(word);
                    else candidate[last] = candidate[last] ? candidate[last] + ' ' + word : word;
                });
                const cols = Math.max.apply(null, candidate.map(width));
                const rows = candidate.length * 9 - 2;
                const cell = Math.min(W() * 0.9 / cols, H() * 0.7 / rows);
                if (cell > bestCell) {
                    bestCell = cell;
                    lines = candidate;
                }
            }

            const rows = lines.length * 9 - 2;
            const originY = (H() - rows * bestCell) / 2 + bestCell / 2;
            const list = [];
            lines.forEach(function (line, lineIndex) {
                const originX = (W() - width(line) * bestCell) / 2 + bestCell / 2;
                Array.from(line).forEach(function (character, charIndex) {
                    const glyph = GLYPHS[character];
                    if (!glyph) return;
                    glyph.split(',').forEach(function (bits, row) {
                        for (let col = 0; col < 5; col++) {
                            if (bits[col] !== '1') continue;
                            list.push({
                                x: originX + (charIndex * 6 + col) * bestCell,
                                y: originY + (lineIndex * 9 + row) * bestCell
                            });
                        }
                    });
                });
            });
            return { list: list, cell: bestCell };
        }

        // ---- Physics (only runs while Bounce or Pile emotes are moving) ----

        let pileHeights = [];
        const COLUMN = 16;

        function addPhysics(el, body) {
            el.__body = body;
            el.dataset.endAt = String(body.endAt + 1000);
            physics.add(el);
            place(el);
            if (!rafId) {
                lastFrame = performance.now();
                rafId = global.requestAnimationFrame(tick);
            }
        }

        function place(el) {
            const b = el.__body;
            el.style.transform = 'translate3d(' + b.x.toFixed(1) + 'px,' + b.y.toFixed(1) + 'px,0)' + (b.rot ? ' rotate(' + b.rot.toFixed(1) + 'rad)' : '');
        }

        function settle(el) {
            const b = el.__body;
            const first = Math.max(0, Math.floor(b.x / COLUMN));
            const last = Math.min(Math.ceil(W() / COLUMN) - 1, Math.floor((b.x + b.size) / COLUMN));
            let top = 0;
            for (let c = first; c <= last; c++) top = Math.max(top, pileHeights[c] || 0);
            if (top > H() * 0.6) top = 0;
            b.y = H() - top - b.size;
            for (let c = first; c <= last; c++) pileHeights[c] = top + b.size * 0.8;
            place(el);
            physics.delete(el);
            fadeAt(el, b.endAt);
        }

        function fadeAt(el, endAt) {
            const remaining = Math.max(0, endAt - performance.now());
            const animation = el.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 600, delay: remaining, fill: 'forwards' });
            animation.onfinish = function () { release(el); };
        }

        function tick(now) {
            const dt = Math.min(0.05, (now - lastFrame) / 1000);
            lastFrame = now;
            physics.forEach(function (el) {
                const b = el.__body;
                if (b.kind === 'bounce') {
                    b.x += b.vx * dt;
                    b.y += b.vy * dt;
                    if (b.x < 0 || b.x > W() - b.size) { b.vx = -b.vx; b.x = clamp(b.x, 0, W() - b.size); }
                    if (b.y < 0 || b.y > H() - b.size) { b.vy = -b.vy; b.y = clamp(b.y, 0, H() - b.size); }
                    place(el);
                    if (now >= b.endAt && !b.fading) { b.fading = true; fadeAt(el, now); }
                } else if (b.kind === 'balls') {
                    stepBall(b, dt, H());
                    place(el);
                    if (b.x < -b.size * 2 || b.x > W() + b.size) release(el);
                    else if (now >= b.endAt && !b.fading) { b.fading = true; fadeAt(el, now); }
                } else {
                    b.vy += 1800 * dt;
                    b.y += b.vy * dt;
                    if (b.y + b.size >= H() - columnTop(b)) settle(el);
                    else place(el);
                }
            });
            if (physics.size > 0) rafId = global.requestAnimationFrame(tick);
            else {
                rafId = 0;
                if (!Array.from(sprites).some(function (el) { return el.__body && el.__body.kind === 'pile'; })) pileHeights = [];
            }
        }

        function columnTop(b) {
            const first = Math.max(0, Math.floor(b.x / COLUMN));
            const last = Math.floor((b.x + b.size) / COLUMN);
            let top = 0;
            for (let c = first; c <= last; c++) top = Math.max(top, pileHeights[c] || 0);
            return top > H() * 0.6 ? 0 : top;
        }

        // Safety net: anything past its end time goes, even if an animation event never fired.
        global.setInterval(function () {
            const now = performance.now();
            sprites.forEach(function (el) {
                const endAt = parseFloat(el.dataset.endAt || '0');
                if (endAt && now > endAt + 2000) release(el);
            });
        }, 2000);

        // ---- Combo counter ----

        function showCombo(data) {
            const position = cfg.counterPosition || data.position || 'top-right';
            let stack = comboStacks[position];
            if (!stack) {
                stack = doc.createElement('div');
                stack.className = 'combo-stack ' + position;
                doc.body.appendChild(stack);
                comboStacks[position] = stack;
            }
            let entry = combos.get(data.name);
            if (!entry) {
                if (combos.size >= 3) {
                    const oldest = combos.keys().next().value;
                    removeCombo(oldest);
                }
                const el = doc.createElement('div');
                el.className = 'combo';
                const img = doc.createElement('img');
                img.alt = '';
                img.src = hiResUrl(data.url, 48);
                const count = doc.createElement('span');
                count.className = 'count';
                const label = doc.createElement('span');
                label.className = 'label';
                label.textContent = 'COMBO';
                el.appendChild(img);
                el.appendChild(count);
                el.appendChild(label);
                stack.appendChild(el);
                entry = { el: el, count: count, timer: 0 };
                combos.set(data.name, entry);
            }
            entry.count.textContent = 'x' + data.count;
            entry.el.classList.remove('fading');
            entry.el.animate([{ transform: 'scale(1.25)' }, { transform: 'scale(1)' }], { duration: 220, easing: 'ease-out' });
            global.clearTimeout(entry.timer);
            entry.timer = global.setTimeout(function () { removeCombo(data.name); }, data.windowMs || 10000);
        }

        function removeCombo(name) {
            const entry = combos.get(name);
            if (!entry) return;
            combos.delete(name);
            global.clearTimeout(entry.timer);
            entry.el.classList.add('fading');
            global.setTimeout(function () { entry.el.remove(); }, 400);
        }

        // ---- Seasonal ambient layer ----

        let settingsVersion = 0;

        function applySettings(data) {
            freshness.calibrate(data.serverTime, Date.now());
            if (data.comboCounter === false) Array.from(combos.keys()).forEach(removeCombo);
            applySeason(data);
        }

        function applySeason(next) {
            season = Object.assign(season, next || {});
            season.season = seasonFor(season.season, new Date());
            ambientLayer.textContent = '';
            const spec = AMBIENT[season.season];
            if (!season.ambient || !spec) return;
            for (let i = 0; i < 28; i++) {
                const piece = doc.createElement('img');
                piece.className = 'ambient-piece';
                piece.alt = '';
                piece.src = svgUri(ambientSvg(spec.shape, pick(spec.colors)));
                const size = spec.shape === 'snow' ? rand(6, 14) : rand(12, 26);
                piece.style.width = size + 'px';
                piece.style.left = rand(0, 100) + 'vw';
                piece.style.opacity = String(rand(0.5, 0.9));
                piece.style.animationDuration = rand(9, 18) + 's';
                piece.style.animationDelay = -rand(0, 18) + 's';
                piece.style.setProperty('--drift', rand(-80, 80) + 'px');
                piece.style.setProperty('--turn', (spec.shape === 'snow' ? 0 : rand(-360, 360)) + 'deg');
                ambientLayer.appendChild(piece);
            }
        }

        // ---- Events ----

        let spellShowingUntil = 0;

        function spawn(data) {
            if (!cfg.sources[data.source]) return;
            const emotes = (data.emotes || []).filter(function (emote) { return emote && emote.url; });
            const effect = effects[data.effect];
            if (!effect || emotes.length === 0) return;
            const requested = data.effect === 'stamp' ? 1 : data.count || 1;
            // Spell Text needs every dot to be readable, so it skips Max on screen, but only one shows at a time.
            if (data.effect === 'spell' && performance.now() < spellShowingUntil) return;
            const count = data.effect === 'spell' ? requested : spriteBudget(requested, sprites.size, cfg.maxSprites);
            if (count <= 0) return;
            if (data.effect === 'spell') {
                spellShowingUntil = performance.now() + Math.max(500, (data.durationMs || 4000) / (data.speed || 1)) + 1000;
            }
            effect({
                emotes: emotes,
                duration: Math.max(500, (data.durationMs || 4000) / (data.speed || 1)),
                size: data.size || 64,
                sizeVariance: data.sizeVariance || 0,
                speed: data.speed || 1,
                spin: data.spin || 'off',
                wobble: !!data.wobble,
                pulse: !!data.pulse,
                fade: data.fade !== false,
                glow: !!data.glow,
                rainbow: !!data.rainbow,
                tilt: data.tilt || 0,
                r: Math.max(0, Math.min(100, data.randomness == null ? 50 : data.randomness)) / 100,
                seasonal: data.seasonal !== false,
                text: data.text || ''
            }, count);
        }

        function clearAll() {
            spellShowingUntil = 0;
            Array.from(sprites).forEach(release);
            pileHeights = [];
            Array.from(combos.keys()).forEach(removeCombo);
        }

        function onMessage(raw) {
            if (raw === 'ping') return;
            let message;
            try { message = JSON.parse(raw); } catch (_) { return; }
            if (!message || !message.event || message.event.source !== 'EmoteEffects') return;
            const data = message.data || {};
            switch (message.event.type) {
                case 'Spawn':
                    if (freshness.isFresh(data.sentAt, data.maxAgeMs, Date.now())) spawn(data);
                    break;
                case 'Combo':
                    if (cfg.showCounter && cfg.sources.combo && freshness.isFresh(data.sentAt, data.maxAgeMs, Date.now())) showCombo(data);
                    break;
                case 'Clear':
                    clearAll();
                    break;
                case 'Settings':
                    settingsVersion++;
                    applySettings(data);
                    break;
            }
        }

        const ws = global.createWsSocket('Emote Effects', [global.WS_TOPICS.events]);
        ws.addEventListener('open', function () {
            if (typeof global.wsStatusShow === 'function') global.wsStatusShow(true);
        });
        ws.addEventListener('close', function () {
            if (typeof global.wsStatusShow === 'function') global.wsStatusShow(false);
        });
        ws.addEventListener('message', function (event) { onMessage(event.data); });

        // The season follows the date, so OBS sources left open for days pick up the change.
        const loadSeason = function () {
            const startedAt = settingsVersion;
            fetch('/api/overlay/emote-effects-state?key=' + encodeURIComponent(key), { cache: 'no-store' })
                .then(function (response) { return response.ok ? response.json() : null; })
                .then(function (state) { if (state && startedAt === settingsVersion) applySettings(state); })
                .catch(function () { });
        };
        loadSeason();
        global.setInterval(loadSeason, 60 * 60 * 1000);
    }

    if (global.document && typeof global.document.getElementById === 'function' && global.document.getElementById('stage')) {
        start();
    }
}(typeof window !== 'undefined' ? window : this));
