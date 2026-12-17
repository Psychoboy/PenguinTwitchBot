/**
 * Platforms Roulette overlay.
 * The bot decides the whole round; this script only plays the timeline it is sent.
 * A refreshed overlay asks /api/overlay/platform-state for the current round and picks up where it is.
 */
(function () {
    'use strict';

    const canvas = document.getElementById('platform-canvas');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    const overlayKey = new URLSearchParams(window.location.search).get('key') || '';

    let width = 0;
    let height = 0;
    let renderLoop = null;

    function resize() {
        const dpr = window.devicePixelRatio || 1;
        width = window.innerWidth;
        height = window.innerHeight;
        canvas.width = Math.round(width * dpr);
        canvas.height = Math.round(height * dpr);
        ctx.resetTransform();
        ctx.scale(dpr, dpr);
        if (renderLoop) renderLoop.wake();
    }
    window.addEventListener('resize', resize);
    resize();

    const imageLoader = DropGamesCommon.createImageLoader('Platform');
    const sounds = typeof DropGamesAudio !== 'undefined' ? DropGamesAudio.createSoundManager() : null;

    function play(key, isHighPriority) {
        if (!sounds || !round || !round.sounds) return;
        sounds.play(round.sounds[key], key, !!isHighPriority);
    }

    let round = null;
    const players = new Map();
    const particles = [];
    const ambientParticles = [];
    const activeOtherGames = new Set();
    let currentBannerY = null;

    function season() {
        return DropGamesCommon.getSeasonPreset(round && round.theme);
    }

    function applyState(msg, isLive) {
        const now = performance.now();
        const isNewRound = !round || round.roundId !== msg.roundId;
        if (isNewRound && msg.phase === 'idle' && !isLive) return;

        if (isNewRound) {
            players.clear();
            particles.length = 0;
            round = { roundId: msg.roundId, firedEvents: new Set(), sessionState: { isActive: true, endedAtMs: 0 } };
        }

        round.phase = msg.phase;
        round.padCount = msg.padCount;
        round.layout = msg.layout || {};
        round.theme = msg.theme || round.theme || {};
        round.headerConfig = msg.headerConfig || {};
        if (msg.sounds) {
            round.sounds = msg.sounds;
            if (sounds) sounds.updateBundle(msg.sounds);
        }
        if (msg.joining) {
            round.joiningEndsAt = now + msg.joining.remainingMs;
            round.joiningTotalMs = msg.joining.totalMs;
        }
        if (msg.plan && !round.plan) {
            round.plan = msg.plan;
            round.planStart = now - (msg.plan.elapsedMs || 0);
            msg.plan.events.forEach(function (e, i) {
                if (e.atMs < msg.plan.elapsedMs) round.firedEvents.add(i);
            });
        }

        const seen = new Set();
        (msg.players || []).forEach(function (p) {
            seen.add(p.id);
            const existing = players.get(p.id);
            if (existing) {
                Object.assign(existing, p);
            } else {
                const landing = isLive && msg.event === 'join' && msg.joinedPlayerId === p.id;
                players.set(p.id, Object.assign({ landedAt: landing ? now : 0, phase: Math.random() * Math.PI * 2 }, p));
                if (landing) play('platformLand');
            }
        });
        players.forEach(function (_, id) { if (!seen.has(id)) players.delete(id); });

        updateOtherGames(msg);

        if (msg.event === 'open' && isLive) play('start', true);
        if (msg.event === 'result' || msg.event === 'empty' || msg.event === 'stopped') {
            round.winningPad = msg.winningPad || null;
            round.endReason = msg.event;
            round.sessionState.isActive = false;
            round.sessionState.endedAtMs = now;
            if (msg.event === 'result' && round.winningPad) {
                celebrate(round.winningPad);
                if (isLive) play('win', true);
            } else if (isLive) {
                play('end', true);
            }
        }
        DropGamesCommon.broadcastGameStatus('platform', round.sessionState.isActive);
        if (renderLoop) renderLoop.wake();
    }

    function updateOtherGames(msg) {
        if (Array.isArray(msg.activeGames)) {
            activeOtherGames.clear();
            msg.activeGames.forEach(function (g) { if (String(g).toLowerCase() !== 'platform') activeOtherGames.add(String(g).toLowerCase()); });
        }
    }

    // ---------- Layout ----------

    function layout() {
        const strip = DropGamesCommon.getStripMetrics(width, height, {
            stripPosition: (round && round.layout.stripPosition) || 'Bottom',
            trackThicknessPercent: (round && round.layout.trackThicknessPercent) || 14
        });
        const count = Math.max(1, round ? round.padCount : 5);
        const slot = strip.length / count;
        const pads = [];
        for (let i = 0; i < count; i++) {
            if (strip.isHorizontal) {
                const padW = Math.min(slot * 0.78, strip.breadth * 2.6);
                const padH = Math.max(14, strip.breadth * 0.16);
                const cx = strip.x + slot * (i + 0.5);
                const cy = strip.pos === 'top' ? strip.y + strip.breadth * 0.7 : strip.y + strip.breadth * 0.8;
                pads.push({ number: i + 1, cx: cx, cy: cy, w: padW, h: padH, standHeight: strip.breadth * 0.62 });
            } else {
                const padW = strip.breadth * 0.8;
                const padH = Math.max(12, Math.min(slot * 0.12, strip.breadth * 0.14));
                const cx = strip.x + strip.breadth / 2;
                const cy = strip.y + slot * (i + 0.5) + slot * 0.3;
                pads.push({ number: i + 1, cx: cx, cy: cy, w: padW, h: padH, standHeight: slot * 0.55 });
            }
        }
        return { strip: strip, pads: pads };
    }

    // ---------- Timeline ----------

    function timelineState(now) {
        const result = { shaking: {}, fakeOuts: {}, falling: {}, fallen: new Set(), standoff: null, cracks: {} };
        if (!round || !round.plan) return result;
        const endedAt = round.sessionState.isActive ? now : round.sessionState.endedAtMs;
        const t = endedAt - round.planStart;
        let fallsSoFar = 0;
        round.plan.events.forEach(function (e, i) {
            if (t >= e.atMs && !round.firedEvents.has(i)) {
                round.firedEvents.add(i);
                onEventStart(e);
            }
            const inWindow = t >= e.atMs && t < e.atMs + e.durationMs;
            const progress = Math.max(0, Math.min(1, (t - e.atMs) / e.durationMs));
            if (e.type === 'shake' && inWindow) {
                e.pads.forEach(function (p) { result.shaking[p] = Math.max(result.shaking[p] || 0, 0.35 + progress * 0.65); });
            } else if (e.type === 'standoff' && inWindow) {
                result.standoff = { pads: e.pads, progress: progress };
                e.pads.forEach(function (p) { result.shaking[p] = Math.max(result.shaking[p] || 0, 0.4 + progress * 0.6); });
            } else if (e.type === 'fakeout' && inWindow) {
                result.fakeOuts[e.pads[0]] = progress;
            } else if (e.type === 'fall' && t >= e.atMs) {
                fallsSoFar++;
                if (progress < 1) result.falling[e.pads[0]] = { progress: progress, slow: e.durationMs > 1200 };
                else result.fallen.add(e.pads[0]);
            }
            if (e.type === 'fakeout' && t >= e.atMs) {
                result.cracks[e.pads[0]] = (result.cracks[e.pads[0]] || 0) + 0.35;
            }
        });
        for (let pad = 1; pad <= round.padCount; pad++) {
            result.cracks[pad] = Math.min(1, (result.cracks[pad] || 0) + fallsSoFar * 0.12);
        }
        return result;
    }

    function onEventStart(e) {
        if (e.type === 'shake') { play('platformWobble'); play('platformDrumroll'); }
        else if (e.type === 'standoff') play('platformDrumroll', true);
        else if (e.type === 'fakeout') play('platformFakeOut');
        else if (e.type === 'fall') {
            play('platformFall', true);
            const pad = currentPads().find(function (p) { return p.number === e.pads[0]; });
            if (pad) spawnBurst(pad.cx, pad.cy, 14, false);
        }
    }

    let cachedLayout = null;
    function currentPads() {
        return cachedLayout ? cachedLayout.pads : [];
    }

    // ---------- Drawing ----------

    function padOffset(pad, tl, now) {
        const shake = tl.shaking[pad.number] || 0;
        const fake = tl.fakeOuts[pad.number];
        const fall = tl.falling[pad.number];
        const bob = Math.sin(now / 700 + pad.number) * 3;
        let dx = 0;
        let dy = bob;
        let rot = 0;
        let alpha = 1;
        if (shake > 0) {
            dx += Math.sin(now / 28 + pad.number) * 5 * shake;
            rot += Math.sin(now / 40 + pad.number * 2) * 0.05 * shake;
        }
        if (typeof fake === 'number') {
            const dip = fake < 0.35 ? fake / 0.35 : Math.max(0, 1 - (fake - 0.35) / 0.65);
            dy += dip * 22;
            rot += Math.sin(now / 30) * 0.08 * dip;
        }
        if (fall) {
            const p = fall.slow ? Math.pow(fall.progress, 1.6) : fall.progress;
            const pos = (round.layout.stripPosition || 'Bottom').toLowerCase();
            const distance = pos === 'top' ? height * 0.18 : height * 0.6;
            if (pos === 'left' || pos === 'right') {
                dx += (pos === 'left' ? -1 : 1) * p * p * width * 0.2;
                dy += p * 40;
                rot += (pos === 'left' ? -1 : 1) * p * 0.9;
            } else {
                dy += p * p * distance;
                rot += (pad.number % 2 ? 1 : -1) * p * 0.5;
            }
            alpha = pos === 'bottom' ? 1 : Math.max(0, 1 - p * 1.1);
        }
        return { dx: dx, dy: dy, rot: rot, alpha: alpha };
    }

    function drawPad(pad, off, cracks, isWinner, now) {
        const theme = round.theme || {};
        const s = season();
        const w = pad.w;
        const h = pad.h;
        ctx.save();
        ctx.translate(pad.cx + off.dx, pad.cy + off.dy);
        ctx.rotate(off.rot);
        ctx.globalAlpha *= off.alpha * (round.layout.padAlpha || 1);

        if (isWinner) {
            ctx.shadowColor = theme.accentColor || '#FFD166';
            ctx.shadowBlur = 24 + Math.sin(now / 150) * 8;
        }

        const base = theme.primaryColor || '#FF8FA3';
        const rim = theme.secondaryColor || '#FFB7C5';
        const grad = ctx.createLinearGradient(0, -h / 2, 0, h / 2);
        grad.addColorStop(0, rim);
        grad.addColorStop(1, base);
        ctx.fillStyle = grad;
        ctx.beginPath();
        DropGamesCommon.drawRoundRect(ctx, -w / 2, -h / 2, w, h, Math.min(12, h / 2));
        ctx.fill();
        ctx.shadowBlur = 0;

        const capColor = s === 'winter' || s === 'christmas' ? '#F8FAFC' : (theme.targetColor || '#7BC67B');
        ctx.fillStyle = capColor;
        ctx.beginPath();
        DropGamesCommon.drawRoundRect(ctx, -w / 2, -h / 2, w, Math.max(4, h * 0.28), Math.min(8, h / 3));
        ctx.fill();

        if (cracks > 0.05) {
            ctx.strokeStyle = 'rgba(15, 23, 42, 0.55)';
            ctx.lineWidth = 1.5;
            const lines = Math.ceil(cracks * 4);
            for (let i = 0; i < lines; i++) {
                const sx = (((pad.number * 37 + i * 53) % 100) / 100 - 0.5) * w * 0.8;
                ctx.beginPath();
                ctx.moveTo(sx, -h / 2);
                ctx.lineTo(sx + (i % 2 ? 6 : -6), 0);
                ctx.lineTo(sx + (i % 2 ? -3 : 4), h / 2 * cracks);
                ctx.stroke();
            }
        }

        ctx.fillStyle = theme.textColor || '#FFFFFF';
        ctx.font = `700 ${Math.max(12, Math.min(22, h * 0.75))}px Fredoka, Rubik, sans-serif`;
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.shadowColor = 'rgba(0,0,0,0.8)';
        ctx.shadowBlur = 4;
        ctx.fillText(String(pad.number), 0, h * 0.1);
        ctx.restore();
    }

    function drawPlayers(pad, padPlayers, off, tl, standing, now) {
        if (padPlayers.length === 0) return;
        const count = padPlayers.length;
        const cols = Math.max(1, Math.ceil(Math.sqrt(count * 2.4)));
        const rows = Math.ceil(count / cols);
        const size = Math.max(14, Math.min(pad.w / cols, pad.standHeight / rows, 64));
        const fall = tl.falling[pad.number];
        const shake = tl.shaking[pad.number] || 0;
        const isWinner = round.winningPad === pad.number;
        const showNames = count <= 4 || (standing <= 2 && count <= 10);
        const fontSize = (round.headerConfig && round.headerConfig.nameFontSize) || 16;

        padPlayers.forEach(function (p, i) {
            const col = i % cols;
            const row = Math.floor(i / cols);
            const rowCount = Math.min(cols, count - row * cols);
            let x = pad.cx + off.dx + (col - (rowCount - 1) / 2) * size;
            let y = pad.cy + off.dy - pad.h / 2 - size / 2 - row * size * 0.8;
            let rot = 0;

            if (p.landedAt) {
                const age = (now - p.landedAt) / 450;
                if (age < 1) y -= (1 - age) * (1 - age) * 220;
                else if (age < 1.4) y -= Math.sin((age - 1) / 0.4 * Math.PI) * 10;
            }
            if (shake > 0) {
                x += Math.sin(now / 22 + p.phase) * 3 * shake;
            }
            if (fall) {
                rot = Math.sin(now / 60 + p.phase) * 0.9;
                y -= Math.sin(fall.progress * Math.PI) * 30;
            }
            if (isWinner) {
                y -= Math.abs(Math.sin(now / 180 + p.phase)) * 14;
            }

            ctx.save();
            ctx.globalAlpha *= off.alpha;
            ctx.translate(x, y);
            ctx.rotate(rot + off.rot * 0.5);
            const img = p.emoteUrl ? imageLoader.getLoadedImage(p.emoteUrl) : null;
            if (img) {
                ctx.drawImage(img, -size / 2, -size / 2, size, size);
            } else {
                DropGamesCommon.drawSeasonalDefaultPenguin(ctx, size * 0.45, season());
            }
            ctx.restore();

            if (showNames && !fall) {
                ctx.save();
                ctx.globalAlpha *= off.alpha;
                DropGamesCommon.drawOutlinedName(ctx, {
                    name: p.name,
                    userColor: p.color,
                    fontSize: fontSize,
                    score: typeof p.score === 'number' ? p.score : undefined,
                    completed: typeof p.score === 'number',
                    isLeader: isWinner,
                    radius: size / 2,
                    position: 'above',
                    x: x,
                    y: y - size / 2 - fontSize * 0.7
                });
                ctx.restore();
            }
        });
    }

    function drawSpotlight(standoff, pads, now) {
        const targets = pads.filter(function (p) { return standoff.pads.indexOf(p.number) >= 0; });
        if (targets.length < 2) return;
        const swing = (Math.sin(now / 260) + 1) / 2;
        const x = targets[0].cx + (targets[1].cx - targets[0].cx) * swing;
        const y = targets[0].cy + (targets[1].cy - targets[0].cy) * swing;
        const r = Math.max(targets[0].w, 80) * 0.75;
        ctx.save();
        const glow = ctx.createRadialGradient(x, y - r * 0.3, 0, x, y - r * 0.3, r);
        glow.addColorStop(0, 'rgba(255, 245, 200, 0.35)');
        glow.addColorStop(1, 'rgba(255, 245, 200, 0)');
        ctx.fillStyle = glow;
        ctx.beginPath();
        ctx.arc(x, y - r * 0.3, r, 0, Math.PI * 2);
        ctx.fill();
        ctx.restore();
    }

    function spawnBurst(x, y, count, isBig) {
        DropGamesCommon.spawnSeasonalBurst(particles, { x: x, y: y, season: season(), count: count, isBullseye: isBig, isLanding: isBig });
    }

    function celebrate(padNumber) {
        cachedLayout = layout();
        const pad = currentPads().find(function (p) { return p.number === padNumber; });
        if (pad) spawnBurst(pad.cx, pad.cy - pad.h, 60, true);
    }

    // ---------- Header ----------

    function drawHeader(now, standing, standingPlayers, fade) {
        const hc = round.headerConfig || {};
        if (hc.showBanner === false) return;
        let targetY = typeof hc.yOffset === 'number' ? hc.yOffset : 18;
        if (hc.autoAvoidOverlap !== false) targetY += DropGamesCommon.calculateBannerStackSlot('platform', activeOtherGames) * 54;
        currentBannerY = currentBannerY === null ? targetY : currentBannerY + (targetY - currentBannerY) * 0.15;

        let text;
        let progress = null;
        if (round.endReason === 'result' && round.winningPad) {
            const winners = Array.from(players.values()).filter(function (p) { return p.pad === round.winningPad; });
            text = `Pad ${round.winningPad} survives! ${winners.length === 1 ? winners[0].name + ' wins' : winners.length + ' winners'}`;
        } else if (round.endReason === 'result') {
            text = 'Nobody made it to the last pad!';
        } else if (round.endReason) {
            text = 'Round closed';
        } else if (round.phase === 'joining') {
            const remaining = Math.max(0, Math.ceil((round.joiningEndsAt - now) / 1000));
            const parts = [`Hop on: !platform [1-${round.padCount}]`];
            if (hc.showTimer !== false) parts.push(`${Math.floor(remaining / 60)}:${String(remaining % 60).padStart(2, '0')}`);
            if (hc.showCount !== false) parts.push(`Players: ${players.size}`);
            text = parts.join('  |  ');
            progress = round.joiningTotalMs ? Math.max(0, (round.joiningEndsAt - now) / round.joiningTotalMs) : null;
        } else {
            text = `Pads left: ${standing}  |  Still standing: ${standingPlayers}`;
        }

        const bannerW = Math.min(width * 0.72, 520);
        const bannerH = 46;
        const bannerX = DropGamesCommon.getBannerX(width, bannerW, hc.position);
        const y = Math.round(currentBannerY);
        const theme = round.theme || {};
        ctx.save();
        ctx.globalAlpha = fade;
        ctx.fillStyle = 'rgba(15, 23, 42, 0.8)';
        ctx.strokeStyle = round.endReason === 'result' && round.winningPad ? (theme.accentColor || '#FFE066') : (theme.primaryColor || '#FF8FA3');
        ctx.lineWidth = 2;
        ctx.beginPath();
        DropGamesCommon.drawRoundRect(ctx, bannerX, y, bannerW, bannerH, 23);
        ctx.fill();
        ctx.stroke();
        if (progress !== null) {
            ctx.fillStyle = theme.accentColor || '#FFE066';
            ctx.beginPath();
            DropGamesCommon.drawRoundRect(ctx, bannerX + 16, y + bannerH - 8, (bannerW - 32) * progress, 4, 2);
            ctx.fill();
        }
        ctx.font = '700 17px Fredoka, Rubik, sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillStyle = '#FFFFFF';
        ctx.shadowColor = 'rgba(0,0,0,0.85)';
        ctx.shadowBlur = 6;
        ctx.fillText(text, bannerX + bannerW / 2, y + bannerH / 2 - 2);
        ctx.restore();
    }

    // ---------- Frame ----------

    function isVisible(now) {
        if (!round) return false;
        if (round.sessionState.isActive) return true;
        return DropGamesCommon.roundEndAlpha(round.sessionState.endedAtMs, now) > 0;
    }

    function render(now) {
        ctx.clearRect(0, 0, width, height);
        if (!isVisible(now)) {
            if (round && !round.sessionState.isActive) {
                round = null;
                players.clear();
                particles.length = 0;
                ambientParticles.length = 0;
                DropGamesCommon.broadcastGameStatus('platform', false);
            }
            return;
        }

        cachedLayout = layout();
        const fade = DropGamesCommon.boardAlpha(round.sessionState, now, true, 0);
        const tl = timelineState(now);
        const pads = cachedLayout.pads;
        const standingPads = pads.filter(function (p) { return !tl.fallen.has(p.number) && !tl.falling[p.number]; });
        const byPad = {};
        players.forEach(function (p) { (byPad[p.pad] = byPad[p.pad] || []).push(p); });
        let standingPlayers = 0;
        standingPads.forEach(function (p) { standingPlayers += (byPad[p.number] || []).length; });

        DropGamesCommon.syncAmbientParticles(ambientParticles, { width: width, height: height, currentTheme: round.theme, isVisible: true, maxDensity: 30 });
        DropGamesCommon.updateAndDrawAmbientParticles(ctx, ambientParticles, { dtSec: 1 / 60, width: width, height: height, currentTheme: round.theme, isVisible: true, alpha: fade });

        ctx.save();
        ctx.globalAlpha = fade;
        if (tl.standoff) drawSpotlight(tl.standoff, pads, now);
        pads.forEach(function (pad) {
            if (tl.fallen.has(pad.number)) return;
            const off = padOffset(pad, tl, now);
            if (round.winningPad === pad.number && round.endReason === 'result') {
                const age = (now - round.sessionState.endedAtMs) / 1000;
                off.dy -= Math.min(1, age) * 30;
            }
            drawPad(pad, off, tl.cracks[pad.number] || 0, round.winningPad === pad.number, now);
            drawPlayers(pad, byPad[pad.number] || [], off, tl, standingPads.length, now);
        });
        DropGamesCommon.updateAndDrawParticles(ctx, particles, { dt: 1 / 60, width: width, height: height, gravity: 90 });
        ctx.restore();

        drawHeader(now, standingPads.length, standingPlayers, fade);
    }

    renderLoop = DropGamesCommon.createRenderLoop(render, function (now) { return isVisible(now) || particles.length > 0; }, 2);

    // ---------- Connection ----------

    let liveVersion = 0;

    function handleMessage(msg) {
        if (!msg || typeof msg !== 'object') return;
        if (msg.type === 'platform_state') {
            liveVersion++;
            applyState(msg, true);
        } else if (msg.type === 'other_game_status') {
            DropGamesCommon.updateActiveGameStateFromMessage(activeOtherGames, 'platform', msg);
        }
        renderLoop.wake();
    }

    async function loadState() {
        const versionAtRequest = liveVersion;
        try {
            const response = await fetch('/api/overlay/platform-state?key=' + encodeURIComponent(overlayKey), { cache: 'no-store' });
            if (!response.ok) return;
            const msg = await response.json();
            if (!msg || liveVersion !== versionAtRequest) return;
            if (msg.phase !== 'idle') {
                applyState(msg, false);
            } else if (round && round.sessionState.isActive) {
                round.sessionState.isActive = false;
                round.sessionState.endedAtMs = performance.now();
                renderLoop.wake();
            }
        } catch (_) { }
    }

    if (typeof window.createWsSocket === 'function') {
        const socket = window.createWsSocket('platform', [window.WS_TOPICS.platform]);
        const channel = DropGamesCommon.createCompletionChannel({
            game: 'platform',
            socket: socket,
            overlayKey: overlayKey,
            getActiveTokens: function () { return []; }
        });
        channel.attach(handleMessage);
        if (socket) socket.addEventListener('open', loadState);
    }
    loadState();

    window.__platformRoulette = { applyState: applyState, getRound: function () { return round; }, getPlayers: function () { return players; } };
})();
