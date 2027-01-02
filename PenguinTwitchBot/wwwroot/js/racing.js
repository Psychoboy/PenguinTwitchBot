/**
 * Racing Minigame Overlay Client
 * Non-intrusive stream overlay featuring:
 * - Perimeter Border Ring, Edge Strip Oval, Figure-8, and Drag Strip track layouts
 * - Mass-start Grand Prix with configurable lobby countdown, Solo Time Trial with Ghost Car, and Elimination Mode
 * - Vehicle-to-vehicle drafting/slipstream boosts, bump collisions, and rubber-banding
 * - Interactive debris & hazards (oil slicks / ice spinouts, traffic cones, turbo boost pads)
 * - Driver emote integration with seasonal vector penguin fallback
 * - Client as authoritative source of truth reporting authenticated completion tokens
 */
(function (global) {
    'use strict';

    const canvas = document.getElementById('racing-canvas');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');

    const urlParams = new URLSearchParams(window.location.search);
    const overlayKey = urlParams.get('key') || '';

    let dpr = window.devicePixelRatio || 1;
    let width = window.innerWidth;
    let height = window.innerHeight;
    let renderLoop = null;

    function resize() {
        dpr = window.devicePixelRatio || 1;
        width = window.innerWidth;
        height = window.innerHeight;
        canvas.width = Math.floor(width * dpr);
        canvas.height = Math.floor(height * dpr);
        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        if (renderLoop) renderLoop.wake();
    }
    window.addEventListener('resize', resize);
    resize();

    // Audio & Common dependencies
    const soundManager = (typeof DropGamesAudio !== 'undefined' && DropGamesAudio.createSoundManager)
        ? DropGamesAudio.createSoundManager() : null;
    const commonModule = typeof DropGamesCommon !== 'undefined' ? DropGamesCommon : null;

    // WebSocket connection & completion queue
    const socket = (typeof window !== 'undefined' && typeof window.createWsSocket === 'function' && window.WS_TOPICS)
        ? window.createWsSocket('racing', [window.WS_TOPICS.racing || 'racing'])
        : null;

    const completionChannel = (commonModule && typeof commonModule.createCompletionChannel === 'function')
        ? commonModule.createCompletionChannel({
            game: 'racing',
            socket: socket,
            overlayKey: overlayKey,
            fields: ['dropToken', 'racePlacement', 'lapTimeSeconds', 'wreckCount', 'score', 'isWin', 'racingMode', 'lapsCompleted', 'knockoutCount', 'killerDropToken', 'isTotaled'],
            getActiveTokens: () => Array.isArray(activeRacers)
                ? activeRacers.filter(r => r && r.dropToken && !r.finished).map(r => r.dropToken)
                : []
        }) : null;

    if (completionChannel) {
        completionChannel.attach(msg => handleWsMessage(msg));
    }

    // Game state
    let gameState = 'idle'; // 'idle', 'lobby', 'countdown', 'racing', 'podium'
    let overlayAlpha = 0.0;
    let targetOverlayAlpha = 0.0;

    let currentSettings = {
        trackType: 'Perimeter',
        stripPosition: 'Bottom',
        totalLaps: 2,
        gameMode: 'GrandPrix',
        trackAlpha: 0.55,
        showTrackBorders: true,
        trackThickness: 44,
        baseSpeed: 0.5,
        enableCollisions: true,
        enableDrafting: true,
        enableDebris: true,
        debrisDensity: 6,
        enableRubberBanding: true,
        rubberBandStrength: 0.25,
        enableVehicleDamage: false,
        enableItemPickups: true,
        startingHealth: 100,
        ramDamageMultiplier: 1.0,
        leaderboardPosition: 'TopCenter',
        leaderboardRows: 6
    };

    let currentTheme = null;
    let currentSounds = null;
    let currentMessages = null;

    // Lobby state
    let lobbyRemainingMs = 0;

    // Active race state
    let activeRacers = [];
    let finishedRacers = [];
    let nextFrontPlacement = 1;
    let nextBackPlacement = 1;
    let trackHazards = [];
    let particles = [];
    let detachedParts = [];
    let raceStartTime = 0;
    let raceElapsedTime = 0;
    let countdownStep = 0; // 3, 2, 1, GO
    let countdownTimer = 0;
    let podiumTimer = 0;
    let eliminatedLaps = new Set();
    let eliminationBanner = null;

    // Time trial state & ghost
    let timeTrialGhost = null;
    let lastRecordedLapMs = null;
    let currentHeatInfo = null;

    function getBestLapStorageKey(track) {
        return 'racing_best_lap_' + (track || 'perimeter').toLowerCase();
    }
    function loadBestLap(track) {
        try {
            const raw = localStorage.getItem(getBestLapStorageKey(track));
            if (raw) {
                const parsed = JSON.parse(raw);
                if (parsed && typeof parsed.timeMs === 'number') return parsed;
            }
        } catch (e) {}
        return null;
    }
    function saveBestLap(track, timeMs, racerName) {
        try {
            localStorage.setItem(getBestLapStorageKey(track), JSON.stringify({
                timeMs: timeMs,
                racerName: racerName || 'Racer',
                date: Date.now()
            }));
        } catch (e) {}
    }

    // Preloaded image cache
    const imageCache = new Map();
    function getImage(url) {
        if (!url) return null;
        if (imageCache.has(url)) return imageCache.get(url);
        const img = new Image();
        img.crossOrigin = 'anonymous';
        img.src = url;
        imageCache.set(url, img);
        return img;
    }

    // Sound player helper
    function playSound(type) {
        try {
            // 1. Resolve sound configuration DTO from currentSounds bundle
            let soundDto = null;
            let isHighPriority = false;

            if (currentSounds) {
                if (type === 'countdown_beep') {
                    soundDto = currentSounds.racingCountdown;
                } else if (type === 'start' || type === 'countdown_go') {
                    soundDto = currentSounds.racingStart || currentSounds.start;
                    isHighPriority = true;
                } else if (type === 'end') {
                    soundDto = currentSounds.racingEnd || currentSounds.end;
                    isHighPriority = true;
                } else if (type === 'engine') {
                    soundDto = currentSounds.racingEngine;
                } else if (type === 'screech') {
                    soundDto = currentSounds.racingScreech;
                } else if (type === 'bump' || type === 'crash') {
                    soundDto = currentSounds.racingCrash;
                } else if (type === 'boost') {
                    soundDto = currentSounds.racingBoost;
                } else if (type === 'win') {
                    soundDto = currentSounds.racingWin || currentSounds.win;
                    isHighPriority = true;
                }
            }

            // Respect explicit mute in settings
            if (soundDto && soundDto.enabled === false) {
                return;
            }

            // 2. Play configured audio asset URL via soundManager or Audio
            if (soundDto && soundDto.enabled && soundDto.url) {
                if (soundManager && typeof soundManager.play === 'function') {
                    soundManager.play(soundDto, type, isHighPriority);
                    return;
                } else if (typeof Audio !== 'undefined') {
                    const linear = Math.max(0, Math.min(1, (typeof soundDto.volume === 'number' ? soundDto.volume : 70) / 100));
                    const volFraction = (typeof DropGamesAudio !== 'undefined' && typeof DropGamesAudio.soundDtoToGain === 'function')
                        ? DropGamesAudio.soundDtoToGain(soundDto, 70)
                        : (typeof soundDto.volumeDb === 'number' && isFinite(soundDto.volumeDb)
                            ? (soundDto.volumeDb <= -100 ? 0 : Math.pow(10, Math.min(0, soundDto.volumeDb) / 20))
                            : (linear * linear));
                    if (volFraction <= 0) return;
                    const audio = new Audio(soundDto.url);
                    audio.volume = volFraction;
                    audio.play().catch(() => {});
                    return;
                }
            }
        } catch (_) { }
    }

    // ================= TRACK & STANDINGS =================
    const { CAR_SCALE, LABEL_HEIGHT } = RacingCore;
    const px = value => value * CAR_SCALE;
    const ARENA_END = 0.999;
    const EXIT_MS = 1200;
    const START_GRACE_MS = 2000;
    const SPOTLIGHT_MS = 2500;
    const STANDINGS_REFRESH_MS = 250;
    const RANK_CHANGE_MS = 1500;
    const LABEL_HOLD_MS = 900;
    const CAR_GAP = px(36);
    const PANEL_WIDTH = 264;
    const PANEL_ROW = 27;
    const PANEL_HEADER = 40;

    let track = null;
    let trackKey = '';
    function getTrack() {
        const { trackType: type, stripPosition: strip, trackThickness: thickness } = currentSettings;
        const racerCount = activeRacers.length;
        const key = [type, strip, thickness, width, height, type === 'DragStrip' ? racerCount : ''].join('|');
        if (key !== trackKey) {
            track = RacingCore.createTrack({ type, strip, thickness, width, height, racerCount });
            trackKey = key;
        }
        return track;
    }

    // On an open track every lap starts again from the left, but the last one runs on past the finish.
    function trackPosition(progress) {
        const extra = progress - (currentSettings.totalLaps || 1);
        if (!getTrack().closed && extra >= 0) return 1 + extra;
        return ((progress % 1) + 1) % 1;
    }

    function pushBack(racer, pixels) {
        const progress = racer.progress - pixels / getTrack().length;
        racer.progress = getTrack().closed ? progress : Math.max(Math.floor(racer.progress), progress);
    }

    function pixelsAhead(from, to) {
        const t = getTrack();
        let gap = to - from;
        if (t.closed) {
            if (gap > 0.5) gap -= 1;
            else if (gap < -0.5) gap += 1;
        }
        return gap * t.length;
    }

    function placeOnTrack(t, laneOffset) {
        const pt = getTrack().point(t);
        return { pt, x: pt.x + pt.normalX * laneOffset, y: pt.y + pt.normalY * laneOffset };
    }

    function carPlace(racer) {
        return placeOnTrack(trackPosition(racer.progress), racer.laneOffset);
    }

    function carAngle(racer, pt) {
        return pt.angle + (racer.dir === -1 ? Math.PI : 0);
    }

    function racerName(racer) {
        return racer.displayName || racer.username || 'Driver';
    }

    function getMaxLaneOffset() {
        return currentSettings.trackThickness * (currentSettings.gameMode === 'DestructionDerby' ? 0.44 : 0.35);
    }

    function hasCombat() {
        return currentSettings.enableVehicleDamage || currentSettings.gameMode === 'DestructionDerby';
    }

    function spotlight(racer) {
        racer.spotlightUntil = performance.now() + SPOTLIGHT_MS;
    }

    let standings = [];
    let standingsAt = 0;
    let standingsFinished = -1;
    function refreshStandings(now) {
        const isSameField = standings.length === activeRacers.length && standings.every(r => activeRacers.includes(r));
        if (isSameField && standingsFinished === finishedRacers.length && now - standingsAt < STANDINGS_REFRESH_MS) return;

        standings = RacingCore.sortStandings(activeRacers, currentSettings.gameMode);
        standingsAt = now;
        standingsFinished = finishedRacers.length;
        standings.forEach((r, i) => {
            const rank = i + 1;
            if (gameState === 'racing' && r.rank && r.rank !== rank) {
                r.rankMove = rank < r.rank ? 1 : -1;
                r.rankMoveUntil = now + RANK_CHANGE_MS;
            }
            r.rank = rank;
        });
    }

    function getRacerInDanger() {
        if (currentSettings.gameMode !== 'Elimination') return null;
        const running = standings.filter(r => !r.finished);
        return running.length > 1 ? running[running.length - 1] : null;
    }

    // ================= VEHICLE DAMAGE & DETACHABLE PARTS =================
    function spawnDetachedPart(x, y, angle, type, color) {
        const speed = 40 + Math.random() * 60;
        const partAngle = angle + (Math.random() * 1.4 - 0.7);
        detachedParts.push({
            x: x,
            y: y,
            vx: Math.cos(partAngle) * speed,
            vy: Math.sin(partAngle) * speed,
            rot: angle,
            vRot: (Math.random() * 8 - 4),
            type: type, // 'bumper', 'spoiler', 'wheel'
            color: color || '#1e232a',
            alpha: 1.0,
            life: 14.0 // stays on track for 14 seconds
        });
    }

    function checkPartLoss(racer, x, y, angle) {
        const maxHp = racer.maxHp || 100;
        const curHp = racer.hp ?? maxHp;
        const hpPercent = curHp / maxHp;

        if (hpPercent <= 0.75 && !racer.lostFrontBumper) {
            racer.lostFrontBumper = true;
            spawnDetachedPart(x, y, angle, 'bumper', '#1e232a');
        }
        if (hpPercent <= 0.50 && !racer.lostSpoiler) {
            racer.lostSpoiler = true;
            spawnDetachedPart(x, y, angle + Math.PI, 'spoiler', '#1e232a');
        }
        if (hpPercent <= 0.25 && !racer.lostWheel) {
            racer.lostWheel = true;
            spawnDetachedPart(x, y, angle + Math.PI / 2, 'wheel', '#111315');
        }
    }

    function drawDetachedParts() {
        if (detachedParts.length === 0) return;
        ctx.save();
        detachedParts.forEach(p => {
            ctx.save();
            ctx.globalAlpha = p.alpha;
            ctx.translate(p.x, p.y);
            ctx.rotate(p.rot);
            ctx.scale(CAR_SCALE, CAR_SCALE);
            ctx.fillStyle = p.color;
            if (p.type === 'wheel') {
                ctx.beginPath();
                ctx.roundRect(-4, -2, 8, 4, 2);
                ctx.fill();
            } else if (p.type === 'bumper') {
                ctx.beginPath();
                ctx.roundRect(-2, -8, 4, 16, 2);
                ctx.fill();
            } else if (p.type === 'spoiler') {
                ctx.beginPath();
                ctx.roundRect(-2, -9, 4, 18, 2);
                ctx.fill();
            }
            ctx.restore();
        });
        ctx.restore();
    }

    // Spawns debris, power-ups and boost pads along the track
    function generateHazards(density) {
        const list = [];
        if (density <= 0) return list;
        const count = Math.min(16, density);
        const isDerby = currentSettings.gameMode === 'DestructionDerby';
        const from = getTrack().startAt + 0.08;
        for (let i = 0; i < count; i++) {
            const t = from + (i + 0.5) / count * (0.92 - from) + (Math.random() * 0.04 - 0.02);
            let types = ['oil', 'cone', 'boost', 'cone'];
            if (isDerby) {
                // Demolition Derby hazards: no shields and no repair wrenches (heals are disabled)
                types = ['boost', 'oil', 'bomb', 'spike', 'oil', 'bomb'];
            } else if (currentSettings.enableItemPickups) {
                types = ['oil', 'cone', 'boost', 'wrench', 'cone', 'shield'];
            }
            const type = types[i % types.length];
            const laneOffset = (Math.random() * 2 - 1) * (currentSettings.trackThickness * (isDerby ? 0.38 : 0.32));
            list.push({
                t: t % 1.0,
                type: type,
                laneOffset: laneOffset,
                active: true,
                respawnTimer: 0
            });
        }
        return list;
    }

    // ================= THEMED STYLING UTILITIES =================

    function getThemeTrackStyle() {
        const season = (currentTheme && currentTheme.seasonPreset) ? currentTheme.seasonPreset.toLowerCase() : 'spring';
        const pColor = (currentTheme && (currentTheme.primaryColor || currentTheme.PrimaryColor)) || '#FF5252';
        const sColor = (currentTheme && (currentTheme.secondaryColor || currentTheme.SecondaryColor)) || '#FFFFFF';

        switch (season) {
            case 'winter':
                return {
                    surfaceColor: '#344754',
                    innerGlow: 'rgba(180, 230, 255, 0.35)',
                    curb1: '#FFFFFF',
                    curb2: '#00D2D3',
                    dashColor: 'rgba(230, 248, 255, 0.8)',
                    dashPattern: [10, 10],
                    finishColor1: '#344754',
                    finishColor2: '#B3E5FC',
                    season
                };
            case 'halloween':
                return {
                    surfaceColor: '#1a1424',
                    innerGlow: 'rgba(128, 0, 128, 0.32)',
                    curb1: '#FF7518',
                    curb2: '#39FF14',
                    dashColor: 'rgba(255, 117, 24, 0.75)',
                    dashPattern: [8, 12],
                    finishColor1: '#1a1424',
                    finishColor2: '#FF7518',
                    season
                };
            case 'christmas':
                return {
                    surfaceColor: '#1b2920',
                    innerGlow: 'rgba(0, 255, 128, 0.18)',
                    curb1: '#FF2A4B',
                    curb2: '#FFFFFF',
                    dashColor: 'rgba(255, 230, 150, 0.8)',
                    dashPattern: [12, 8],
                    finishColor1: '#FF2A4B',
                    finishColor2: '#FFFFFF',
                    season
                };
            case 'fall':
                return {
                    surfaceColor: '#362a20',
                    innerGlow: 'rgba(220, 110, 30, 0.22)',
                    curb1: '#E65100',
                    curb2: '#FFD54F',
                    dashColor: 'rgba(255, 200, 100, 0.7)',
                    dashPattern: [8, 12],
                    finishColor1: '#362a20',
                    finishColor2: '#FFD54F',
                    season
                };
            case 'summer':
                return {
                    surfaceColor: '#1d2730',
                    innerGlow: 'rgba(0, 210, 255, 0.2)',
                    curb1: '#FFD166',
                    curb2: '#06D6A0',
                    dashColor: 'rgba(255, 255, 255, 0.65)',
                    dashPattern: [8, 12],
                    finishColor1: '#1d2730',
                    finishColor2: '#06D6A0',
                    season
                };
            case 'spring':
                return {
                    surfaceColor: '#26202a',
                    innerGlow: 'rgba(255, 143, 163, 0.25)',
                    curb1: '#FF8FA3',
                    curb2: '#FFF0F5',
                    dashColor: 'rgba(255, 255, 255, 0.6)',
                    dashPattern: [8, 12],
                    finishColor1: '#26202a',
                    finishColor2: '#FF8FA3',
                    season
                };
            default:
                return {
                    surfaceColor: '#22272e',
                    innerGlow: null,
                    curb1: pColor,
                    curb2: sColor || '#FFFFFF',
                    dashColor: 'rgba(255, 255, 255, 0.5)',
                    dashPattern: [8, 12],
                    finishColor1: '#000000',
                    finishColor2: '#FFFFFF',
                    season
                };
        }
    }

    function spawnTireSpray(racer, pt, angle, season) {
        season = (season || 'spring').toLowerCase();
        const rx = racer.currentX || (pt.x + pt.normalX * racer.laneOffset);
        const ry = racer.currentY || (pt.y + pt.normalY * racer.laneOffset);

        const cos = Math.cos(angle);
        const sin = Math.sin(angle);

        // Pick left or right rear tire
        const side = (Math.random() < 0.5 ? px(7) : -px(7));
        const spawnX = rx - cos * px(14) - sin * side;
        const spawnY = ry - sin * px(14) + cos * side;

        const baseSpeed = -(14 + Math.random() * 20);
        const spread = (Math.random() - 0.5) * 12;
        const vx = (cos * baseSpeed - sin * spread) * 0.05;
        const vy = (sin * baseSpeed + cos * spread) * 0.05;

        let color, shape, size, fade;
        switch (season) {
            case 'winter':
                color = Math.random() < 0.65 ? '#FFFFFF' : '#B3E5FC';
                shape = 'snow';
                size = 1.6 + Math.random() * 2.2;
                fade = 0.035 + Math.random() * 0.02;
                break;
            case 'fall':
                const autumnColors = ['#FF6F00', '#D84315', '#FBC02D', '#8D6E63'];
                color = autumnColors[Math.floor(Math.random() * autumnColors.length)];
                shape = 'leaf';
                size = 2.4 + Math.random() * 2.4;
                fade = 0.028 + Math.random() * 0.015;
                break;
            case 'halloween':
                color = Math.random() < 0.5 ? '#BF55EC' : '#39FF14';
                shape = 'spark';
                size = 1.6 + Math.random() * 2.0;
                fade = 0.032 + Math.random() * 0.018;
                break;
            case 'spring':
                color = Math.random() < 0.7 ? '#FFB7C5' : '#FFF0F5';
                shape = 'petal';
                size = 2.0 + Math.random() * 2.0;
                fade = 0.028 + Math.random() * 0.015;
                break;
            case 'christmas':
                color = Math.random() < 0.4 ? '#FF2A4B' : (Math.random() < 0.5 ? '#00E676' : '#FFFFFF');
                shape = 'snow';
                size = 1.6 + Math.random() * 2.2;
                fade = 0.035 + Math.random() * 0.02;
                break;
            default:
                color = Math.random() < 0.5 ? '#718096' : '#A0AEC0';
                shape = 'smoke';
                size = 2.0 + Math.random() * 2.5;
                fade = 0.04 + Math.random() * 0.02;
                break;
        }

        particles.push({
            x: spawnX,
            y: spawnY,
            vx,
            vy,
            color,
            shape,
            size,
            alpha: 0.85,
            fade,
            rotation: Math.random() * Math.PI * 2,
            rotSpeed: (Math.random() - 0.5) * 0.15
        });
    }

    // ================= DRAWING UTILITIES =================

    function drawTrack() {
        const thickness = currentSettings.trackThickness || 44;
        const track = getTrack();
        const samples = Math.ceil(track.length / 12);
        const points = [];
        for (let i = 0; i <= samples; i++) {
            points.push(track.point(track.drawFrom + (track.drawTo - track.drawFrom) * i / samples));
        }

        const trackStyle = getThemeTrackStyle();

        ctx.save();
        ctx.globalAlpha = currentSettings.trackAlpha || 0.55;

        // 1. Road Surface (themed or custom track texture)
        const trackImgUrl = currentTheme && (currentTheme.racingTrackImageUrl || currentTheme.RacingTrackImageUrl);
        const customTrack = getImage(trackImgUrl);

        ctx.beginPath();
        points.forEach((p, idx) => {
            if (idx === 0) ctx.moveTo(p.x, p.y);
            else ctx.lineTo(p.x, p.y);
        });
        ctx.lineWidth = thickness;
        let surfaceStyle = trackStyle.surfaceColor;
        if (customTrack && customTrack.complete && customTrack.naturalWidth > 0) {
            try {
                const pattern = ctx.createPattern(customTrack, 'repeat');
                if (pattern) surfaceStyle = pattern;
            } catch (_) { }
        }
        ctx.strokeStyle = surfaceStyle;
        ctx.lineCap = 'round';
        ctx.lineJoin = 'round';
        ctx.stroke();

        // 1b. Themed Inner Road Glow (e.g. frost sheen, neon glow, evergreen tint)
        if (trackStyle.innerGlow && (!customTrack || !customTrack.complete || customTrack.naturalWidth === 0)) {
            ctx.beginPath();
            points.forEach((p, idx) => {
                if (idx === 0) ctx.moveTo(p.x, p.y);
                else ctx.lineTo(p.x, p.y);
            });
            ctx.lineWidth = Math.max(8, thickness - 10);
            ctx.strokeStyle = trackStyle.innerGlow;
            ctx.stroke();
        }

        // 2. Curbs / Rumble Strips (Outer & Inner edges)
        if (currentSettings.showTrackBorders) {
            const curbThick = 4;
            const pColor = trackStyle.curb1;
            const sColor = trackStyle.curb2;

            // Each color is one path: 3-sample stripes, alternating, along both edges
            ctx.lineWidth = curbThick;
            ctx.lineCap = 'butt';
            [pColor, sColor].forEach((color, parity) => {
                ctx.beginPath();
                for (let start = parity * 3; start < samples; start += 6) {
                    for (const side of [-thickness / 2, thickness / 2]) {
                        for (let i = start; i <= Math.min(start + 3, samples); i++) {
                            const p = points[i];
                            ctx[i === start ? 'moveTo' : 'lineTo'](p.x + p.normalX * side, p.y + p.normalY * side);
                        }
                    }
                }
                ctx.strokeStyle = color;
                ctx.stroke();
            });
        }

        // 3. Center Dashed Line
        ctx.beginPath();
        points.forEach((p, idx) => {
            if (idx === 0) ctx.moveTo(p.x, p.y);
            else ctx.lineTo(p.x, p.y);
        });
        ctx.lineWidth = 2;
        ctx.setLineDash(trackStyle.dashPattern || [8, 12]);
        ctx.strokeStyle = trackStyle.dashColor || 'rgba(255, 255, 255, 0.4)';
        ctx.stroke();
        ctx.setLineDash([]);

        if (currentSettings.gameMode !== 'DestructionDerby') {
            drawCheckeredLine(track.point(track.finishAt), thickness, trackStyle);
        }
        ctx.restore();
    }

    function drawCheckeredLine(finishPt, thickness, trackStyle) {
        ctx.save();
        ctx.translate(finishPt.x, finishPt.y);
        ctx.rotate(finishPt.angle);

        // Checkered line strip
        const checkW = 14;
        const checkH = thickness;
        const sq = 4;
        for (let r = -checkH / 2; r < checkH / 2; r += sq) {
            for (let c = -checkW / 2; c < checkW / 2; c += sq) {
                const isFirstCol = (Math.floor(r / sq) + Math.floor(c / sq)) % 2 === 0;
                ctx.fillStyle = isFirstCol ? trackStyle.finishColor1 : trackStyle.finishColor2;
                ctx.fillRect(c, r, sq, sq);
            }
        }
        ctx.restore();
    }

    function drawHazards() {
        ctx.save();
        trackHazards.forEach(h => {
            if (!h.active) return;
            const { pt, x: hx, y: hy } = placeOnTrack(h.t, h.laneOffset);

            ctx.save();
            ctx.translate(hx, hy);
            ctx.scale(CAR_SCALE, CAR_SCALE);

            const themeSeason = (currentTheme && currentTheme.seasonPreset) ? currentTheme.seasonPreset.toLowerCase() : 'spring';
            const hazardImgUrl = currentTheme && (currentTheme.racingHazardImageUrl || currentTheme.RacingHazardImageUrl);
            const customHazard = getImage(hazardImgUrl);

            if (h.type === 'oil') {
                if (customHazard && customHazard.complete && customHazard.naturalWidth > 0) {
                    ctx.drawImage(customHazard, -14, -14, 28, 28);
                } else if (themeSeason === 'winter') {
                    // Ice Slick: Transparent crystalline frost patch with crack detail
                    ctx.fillStyle = 'rgba(180, 235, 255, 0.78)';
                    ctx.shadowColor = '#B3E5FC';
                    ctx.shadowBlur = 6;
                    ctx.beginPath();
                    ctx.ellipse(0, 0, 16, 10, 0.25, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.shadowBlur = 0;
                    ctx.lineWidth = 1.5;
                    ctx.strokeStyle = '#FFFFFF';
                    ctx.stroke();
                    ctx.strokeStyle = 'rgba(255, 255, 255, 0.85)';
                    ctx.beginPath();
                    ctx.moveTo(-6, -2); ctx.lineTo(0, 1); ctx.lineTo(6, -3);
                    ctx.stroke();
                } else if (themeSeason === 'halloween') {
                    // Toxic Slime Puddle: Bubbling neon slime
                    ctx.fillStyle = 'rgba(57, 255, 20, 0.82)';
                    ctx.shadowColor = '#39FF14';
                    ctx.shadowBlur = 8;
                    ctx.beginPath();
                    ctx.ellipse(0, 0, 16, 10, -0.2, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.shadowBlur = 0;
                    ctx.fillStyle = '#FFFFFF';
                    ctx.beginPath();
                    ctx.arc(-4, -2, 2.5, 0, Math.PI * 2);
                    ctx.arc(5, 3, 2, 0, Math.PI * 2);
                    ctx.fill();
                } else if (themeSeason === 'fall') {
                    // Autumn Leaf Pile
                    const leafCols = ['#FF6F00', '#D84315', '#FBC02D', '#BF360C'];
                    for (let li = 0; li < 6; li++) {
                        const ang = (li / 6) * Math.PI * 2 + 0.3;
                        const dist = (li % 2 === 0 ? 8 : 4);
                        ctx.fillStyle = leafCols[li % leafCols.length];
                        ctx.beginPath();
                        ctx.ellipse(Math.cos(ang) * dist, Math.sin(ang) * dist, 6, 3, ang, 0, Math.PI * 2);
                        ctx.fill();
                    }
                } else if (themeSeason === 'christmas') {
                    // Dropped holiday coal / fruitcake
                    ctx.fillStyle = '#212121';
                    ctx.beginPath();
                    ctx.roundRect(-10, -8, 20, 16, 4);
                    ctx.fill();
                    ctx.fillStyle = '#FF2A4B';
                    ctx.fillRect(-2, -8, 4, 16);
                } else {
                    // Standard Oil Slick
                    ctx.fillStyle = 'rgba(20, 20, 25, 0.88)';
                    ctx.beginPath();
                    ctx.ellipse(0, 0, 15, 9, 0.3, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.lineWidth = 1.5;
                    ctx.strokeStyle = '#3d3d44';
                    ctx.stroke();
                }
            } else if (h.type === 'cone') {
                if (customHazard && customHazard.complete && customHazard.naturalWidth > 0) {
                    ctx.drawImage(customHazard, -12, -12, 24, 24);
                } else if (themeSeason === 'winter') {
                    // Mini Snowman Hazard
                    ctx.fillStyle = '#FFFFFF';
                    ctx.beginPath();
                    ctx.arc(0, 4, 7, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.beginPath();
                    ctx.arc(0, -4, 5, 0, Math.PI * 2);
                    ctx.fill();
                    // Carrot nose
                    ctx.fillStyle = '#FF9100';
                    ctx.beginPath();
                    ctx.moveTo(0, -4); ctx.lineTo(5, -3); ctx.lineTo(0, -2);
                    ctx.fill();
                    // Coal eyes
                    ctx.fillStyle = '#000000';
                    ctx.fillRect(-2, -6, 1.5, 1.5);
                    ctx.fillRect(1, -6, 1.5, 1.5);
                } else if (themeSeason === 'halloween') {
                    // Mini Jack-o'-lantern Hazard
                    ctx.fillStyle = '#FF7518';
                    ctx.beginPath();
                    ctx.arc(0, 1, 8, 0, Math.PI * 2);
                    ctx.fill();
                    // Green stem
                    ctx.fillStyle = '#39FF14';
                    ctx.fillRect(-1.5, -8, 3, 3);
                    // Carved eyes
                    ctx.fillStyle = '#000000';
                    ctx.beginPath();
                    ctx.moveTo(-4, -1); ctx.lineTo(-2, -4); ctx.lineTo(0, -1);
                    ctx.moveTo(4, -1); ctx.lineTo(2, -4); ctx.lineTo(0, -1);
                    ctx.moveTo(-4, 3); ctx.lineTo(0, 5); ctx.lineTo(4, 3);
                    ctx.fill();
                } else if (themeSeason === 'christmas') {
                    // Wrapped Present Box Hazard
                    ctx.fillStyle = '#FF2A4B';
                    ctx.fillRect(-7, -7, 14, 14);
                    ctx.fillStyle = '#FFD166';
                    ctx.fillRect(-2, -7, 4, 14);
                    ctx.fillRect(-7, -2, 14, 4);
                } else {
                    // Road Cone
                    ctx.fillStyle = '#FF6B00';
                    ctx.beginPath();
                    ctx.moveTo(0, -11);
                    ctx.lineTo(8, 7);
                    ctx.lineTo(-8, 7);
                    ctx.closePath();
                    ctx.fill();
                    ctx.fillStyle = '#FFFFFF';
                    ctx.fillRect(-5, 0, 10, 3);
                }
            } else if (h.type === 'boost') {
                // Turbo Boost Arrow
                ctx.rotate(pt.angle);
                const boostImgUrl = currentTheme && (currentTheme.racingBoostImageUrl || currentTheme.RacingBoostImageUrl);
                const customBoost = getImage(boostImgUrl);
                if (customBoost && customBoost.complete && customBoost.naturalWidth > 0) {
                    ctx.drawImage(customBoost, -14, -14, 28, 28);
                } else {
                    let boostCol = '#00E676';
                    if (themeSeason === 'winter') boostCol = '#00E5FF';
                    else if (themeSeason === 'halloween') boostCol = '#BF55EC';
                    else if (themeSeason === 'christmas') boostCol = '#FF2A4B';
                    else if (themeSeason === 'spring') boostCol = '#FF4081';

                    ctx.fillStyle = boostCol;
                    ctx.shadowColor = boostCol;
                    ctx.shadowBlur = 10;
                    ctx.beginPath();
                    ctx.moveTo(9, 0);
                    ctx.lineTo(-4, -9);
                    ctx.lineTo(-4, -3.5);
                    ctx.lineTo(-11, -3.5);
                    ctx.lineTo(-11, 3.5);
                    ctx.lineTo(-4, 3.5);
                    ctx.lineTo(-4, 9);
                    ctx.closePath();
                    ctx.fill();
                    ctx.shadowBlur = 0;

                    // Themed inner insignia
                    ctx.fillStyle = '#FFFFFF';
                    if (themeSeason === 'winter') {
                        ctx.font = 'bold 8px sans-serif';
                        ctx.textAlign = 'center';
                        ctx.textBaseline = 'middle';
                        ctx.fillText('❄', -4, 0);
                    } else if (themeSeason === 'christmas') {
                        ctx.fillStyle = '#00E676';
                        ctx.fillRect(-9, -2, 4, 4);
                    } else {
                        ctx.fillRect(-8, -1.5, 3, 3);
                    }
                }
            } else if (h.type === 'wrench') {
                // Repair Kit Wrench
                ctx.fillStyle = '#00E676';
                ctx.shadowColor = '#00E676';
                ctx.shadowBlur = 8;
                ctx.beginPath();
                ctx.arc(0, 0, 11, 0, Math.PI * 2);
                ctx.fill();
                ctx.shadowBlur = 0;
                ctx.fillStyle = '#FFFFFF';
                ctx.font = 'bold 12px sans-serif';
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                ctx.fillText('🔧', 0, 1);
            } else if (h.type === 'shield') {
                // Spiked Shield Power-up
                ctx.fillStyle = '#00E5FF';
                ctx.shadowColor = '#00E5FF';
                ctx.shadowBlur = 10;
                ctx.beginPath();
                ctx.arc(0, 0, 11, 0, Math.PI * 2);
                ctx.fill();
                ctx.shadowBlur = 0;
                ctx.fillStyle = '#FFFFFF';
                ctx.font = 'bold 12px sans-serif';
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                ctx.fillText('🛡️', 0, 1);
            } else if (h.type === 'bomb') {
                // Explosive TNT / Bomb Barrel (Derby Mode)
                ctx.fillStyle = '#D50000';
                ctx.shadowColor = '#FF3D00';
                ctx.shadowBlur = 10;
                ctx.beginPath();
                ctx.arc(0, 0, 11, 0, Math.PI * 2);
                ctx.fill();
                ctx.shadowBlur = 0;
                ctx.fillStyle = '#FFFFFF';
                ctx.font = 'bold 12px sans-serif';
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                ctx.fillText('💣', 0, 1);
            } else if (h.type === 'spike') {
                // Caltrop / Spike Trap (Derby Mode)
                ctx.fillStyle = '#37474F';
                ctx.shadowColor = '#FF5252';
                ctx.shadowBlur = 8;
                ctx.beginPath();
                ctx.arc(0, 0, 10, 0, Math.PI * 2);
                ctx.fill();
                ctx.shadowBlur = 0;
                ctx.fillStyle = '#FF5252';
                ctx.font = 'bold 12px sans-serif';
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                ctx.fillText('⚠️', 0, 1);
            }

            ctx.restore();
        });
        ctx.restore();
    }

    function drawDriver(racer, x, y, radius) {
        ctx.beginPath();
        ctx.arc(x, y, radius, 0, Math.PI * 2);
        ctx.fillStyle = '#FFFFFF';
        ctx.fill();

        const emoteImg = getImage(racer.emoteUrl);
        ctx.save();
        ctx.translate(x, y);
        if (emoteImg && emoteImg.complete && emoteImg.naturalWidth > 0) {
            ctx.beginPath();
            ctx.arc(0, 0, radius - 1, 0, Math.PI * 2);
            ctx.clip();
            ctx.drawImage(emoteImg, 1 - radius, 1 - radius, (radius - 1) * 2, (radius - 1) * 2);
        } else if (commonModule && commonModule.drawSeasonalDefaultPenguin) {
            ctx.scale(0.035 * radius, 0.035 * radius);
            commonModule.drawSeasonalDefaultPenguin(ctx, 22, (currentTheme && currentTheme.seasonPreset) || 'spring');
        }
        ctx.restore();
    }

    // Draws an individual vehicle (Kart with driver emote / penguin)
    function drawVehicle(racer) {
        if (racer.exitAge >= EXIT_MS) return;
        const { pt, x: vx, y: vy } = carPlace(racer);
        racer.currentX = vx;
        racer.currentY = vy;
        const headingAngle = carAngle(racer, pt);

        ctx.save();
        ctx.globalAlpha = racer.isTotaled ? 0.35 : 1 - (racer.exitAge || 0) / EXIT_MS;
        ctx.save();
        ctx.translate(vx, vy);
        ctx.rotate(headingAngle + racer.spinAngle + racer.driftAngle + (racer.steerAngle || 0));
        ctx.scale(CAR_SCALE, CAR_SCALE);

        const chassisLen = 34;
        const chassisWid = 20;

        // Spiked Shield Aura
        if (racer.shieldTimer > 0) {
            ctx.save();
            ctx.strokeStyle = '#00E5FF';
            ctx.shadowColor = '#00E5FF';
            ctx.shadowBlur = 12;
            ctx.lineWidth = 2.5;
            ctx.beginPath();
            ctx.arc(0, 0, 24, 0, Math.PI * 2);
            ctx.stroke();
            ctx.restore();
        }

        // Exhaust Particles
        const themeSeason = (currentTheme && currentTheme.seasonPreset) ? currentTheme.seasonPreset.toLowerCase() : 'spring';
        if (racer.isBoosting) {
            let flameCol = '#00E5FF';
            if (themeSeason === 'halloween') flameCol = '#BF55EC';
            else if (themeSeason === 'christmas') flameCol = '#FF2A4B';
            else if (themeSeason === 'fall') flameCol = '#FF6D00';
            else if (themeSeason === 'spring') flameCol = '#FF4081';

            ctx.fillStyle = flameCol;
            ctx.shadowColor = flameCol;
            ctx.shadowBlur = 12;
            ctx.beginPath();
            ctx.moveTo(-chassisLen / 2 - 2, -4);
            ctx.lineTo(-chassisLen / 2 - 14, 0);
            ctx.lineTo(-chassisLen / 2 - 2, 4);
            ctx.fill();
        } else if (racer.isDrafting) {
            ctx.fillStyle = '#FF9100';
            ctx.beginPath();
            ctx.arc(-chassisLen / 2 - 4, 0, 4, 0, Math.PI * 2);
            ctx.fill();
        }

        // Custom Vehicle Sprite or Procedural Kart Chassis
        const vehicleImgUrl = currentTheme && (currentTheme.racingVehicleImageUrl || currentTheme.RacingVehicleImageUrl);
        const customVehicle = getImage(vehicleImgUrl);
        let drewCustomVehicle = false;

        if (customVehicle && customVehicle.complete && customVehicle.naturalWidth > 0) {
            ctx.save();
            if (racer.isTotaled) {
                ctx.filter = 'grayscale(100%) brightness(35%)';
            } else if ((racer.hitCooldown || 0) > 0.65) {
                ctx.filter = 'brightness(200%)';
            }
            const vW = 38;
            const vH = 22;
            ctx.drawImage(customVehicle, -vW / 2, -vH / 2, vW, vH);
            ctx.restore();
            drewCustomVehicle = true;
        }

        if (!drewCustomVehicle) {
            // 1. Kart Chassis (charred if totaled, white flash on impact)
            let primaryColor = racer.isTotaled ? '#26282e' : racer.carColor;
            if (!racer.isTotaled && (racer.hitCooldown || 0) > 0.65) {
                primaryColor = '#FFFFFF';
            }
            ctx.fillStyle = primaryColor;
            ctx.shadowColor = 'rgba(0,0,0,0.4)';
            ctx.shadowBlur = 6;

            ctx.beginPath();
            ctx.roundRect(-chassisLen / 2, -chassisWid / 2, chassisLen, chassisWid, [6, 10, 10, 6]);
            ctx.fill();
            ctx.shadowBlur = 0;

            // Front bumper (if not detached)
            if (!racer.lostFrontBumper && !racer.isTotaled) {
                ctx.fillStyle = '#1e232a';
                ctx.fillRect(chassisLen / 2 - 4, -chassisWid / 2 - 2, 5, chassisWid + 4);
            }

            // Rear spoiler (if not detached)
            if (!racer.lostSpoiler && !racer.isTotaled) {
                ctx.fillStyle = '#1e232a';
                ctx.fillRect(-chassisLen / 2 - 2, -chassisWid / 2 - 3, 4, chassisWid + 6);
            }

            // Seasonal Kart Roof / Spoiler Toppers
            if (!racer.isTotaled && !racer.lostSpoiler) {
                if (themeSeason === 'christmas') {
                    // Mini Santa Hat on spoiler!
                    ctx.fillStyle = '#FF2A4B';
                    ctx.beginPath();
                    ctx.moveTo(-chassisLen / 2 + 1, -chassisWid / 2 + 2);
                    ctx.lineTo(-chassisLen / 2 - 6, -chassisWid / 2 - 4);
                    ctx.lineTo(-chassisLen / 2 + 3, -chassisWid / 2 - 6);
                    ctx.fill();
                    ctx.fillStyle = '#FFFFFF';
                    ctx.beginPath();
                    ctx.arc(-chassisLen / 2 - 6, -chassisWid / 2 - 4, 2, 0, Math.PI * 2);
                    ctx.fill();
                } else if (themeSeason === 'halloween') {
                    // Mini Bat Wings on rear spoiler
                    ctx.fillStyle = '#BF55EC';
                    ctx.beginPath();
                    ctx.moveTo(-chassisLen / 2, -chassisWid / 2 - 1);
                    ctx.lineTo(-chassisLen / 2 - 5, -chassisWid / 2 - 6);
                    ctx.lineTo(-chassisLen / 2 + 1, -chassisWid / 2 - 4);
                    ctx.moveTo(-chassisLen / 2, chassisWid / 2 + 1);
                    ctx.lineTo(-chassisLen / 2 - 5, chassisWid / 2 + 6);
                    ctx.lineTo(-chassisLen / 2 + 1, chassisWid / 2 + 4);
                    ctx.fill();
                } else if (themeSeason === 'winter') {
                    // Snow dusting on rear spoiler
                    ctx.fillStyle = 'rgba(255, 255, 255, 0.9)';
                    ctx.fillRect(-chassisLen / 2 - 2, -chassisWid / 2 - 3, 4, 3);
                    ctx.fillRect(-chassisLen / 2 - 2, chassisWid / 2, 4, 3);
                } else if (themeSeason === 'spring') {
                    // Tiny Sakura Flower on spoiler
                    ctx.fillStyle = '#FF8FA3';
                    ctx.beginPath();
                    ctx.arc(-chassisLen / 2 - 1, -chassisWid / 2 - 2, 2.5, 0, Math.PI * 2);
                    ctx.fill();
                } else if (themeSeason === 'fall') {
                    // Tiny Autumn Leaf on spoiler
                    ctx.fillStyle = '#FF6F00';
                    ctx.beginPath();
                    ctx.ellipse(-chassisLen / 2 - 1, -chassisWid / 2 - 2, 3, 1.8, 0.4, 0, Math.PI * 2);
                    ctx.fill();
                }
            }

            // 4 Wheels (omit wheel 3 if detached)
            ctx.fillStyle = '#111315';
            const wheelLen = 8;
            const wheelWid = 4;
            const wheelCoords = [
                [-chassisLen / 2 + 5, -chassisWid / 2 - 2],
                [-chassisLen / 2 + 5, chassisWid / 2 - 2],
                [chassisLen / 2 - 10, -chassisWid / 2 - 2],
                [chassisLen / 2 - 10, chassisWid / 2 - 2]
            ];
            wheelCoords.forEach(([wx, wy], widx) => {
                if (racer.lostWheel && widx === 3) return;
                ctx.fillRect(wx, wy, wheelLen, wheelWid);
            });
        }

        // 2. Driver Emote / Mascot in Cockpit
        const driverR = 10;
        drawDriver(racer, 2, 0, driverR);

        // Helmet Visor Overlay
        ctx.lineWidth = 2;
        ctx.strokeStyle = '#22272e';
        ctx.beginPath();
        ctx.arc(2, 0, driverR, -Math.PI / 3, Math.PI / 3);
        ctx.stroke();

        ctx.restore();

        drawHealthBar(racer, vx, vy);
        if (gameState === 'racing' && racer.rank && !racer.finished) {
            drawRankBadge(racer, vx - Math.cos(headingAngle) * px(16), vy - Math.sin(headingAngle) * px(16));
        }

        ctx.restore();
    }

    const MEDAL_COLORS = ['#FFD700', '#DDE3EA', '#E39A55'];

    function drawRankBadge(racer, x, y) {
        const medal = MEDAL_COLORS[racer.rank - 1];
        ctx.beginPath();
        ctx.arc(x, y, 10, 0, Math.PI * 2);
        ctx.fillStyle = medal || '#12161C';
        ctx.fill();
        ctx.lineWidth = 2;
        ctx.strokeStyle = medal ? '#12161C' : racer.carColor;
        ctx.stroke();
        ctx.fillStyle = medal ? '#12161C' : '#FFFFFF';
        ctx.font = 'bold 13px "Fredoka", "Rubik", sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(String(racer.rank), x, y + 1);
    }

    function healthFraction(racer) {
        const maxHp = racer.maxHp || 100;
        return Math.max(0, Math.min(1, (racer.hp ?? maxHp) / maxHp));
    }

    function fillHealthBar(racer, x, y, w, h) {
        const frac = healthFraction(racer);
        ctx.fillStyle = 'rgba(15, 18, 24, 0.85)';
        ctx.beginPath();
        ctx.roundRect(x, y, w, h, h / 2);
        ctx.fill();
        ctx.fillStyle = frac > 0.5 ? '#00E676' : (frac > 0.25 ? '#FFD166' : '#FF5252');
        ctx.beginPath();
        ctx.roundRect(x, y, w * frac, h, h / 2);
        ctx.fill();
    }

    function drawHealthBar(racer, x, y) {
        if (!hasCombat() || racer.finished || healthFraction(racer) >= 1) return;
        fillHealthBar(racer, x - 20, Math.min(height - 8, y + px(18)), 40, 5);
    }

    function drawNames(now) {
        const isRacing = gameState === 'racing';
        if (!isRacing && gameState !== 'lobby' && gameState !== 'countdown') return;

        const t = getTrack();
        const inDanger = getRacerInDanger();
        const maxName = 14;
        const labels = [];
        ctx.save();
        ctx.font = 'bold 14px "Fredoka", "Rubik", sans-serif';
        for (const r of standings) {
            const inSpotlight = (r.spotlightUntil || 0) > now;
            if (r.finished && !inSpotlight) continue;

            const isOut = r.isTotaled || r.isEliminated;
            const prefix = isOut ? '💀 ' : (r === inDanger ? '⚠️ ' : (r.kills > 0 ? `💥${r.kills} ` : ''));
            const text = prefix + RacingCore.shortName(racerName(r), maxName);
            const textWidth = ctx.measureText(text).width + 14;
            const car = carPlace(r);
            const direction = t.labelDirection(car.pt);
            const anchor = RacingCore.labelAnchor(car, car.pt, r.laneOffset, direction, textWidth, currentSettings.trackThickness);
            const importance = inSpotlight ? 0 : (r === inDanger ? 1 : 2);
            labels.push({
                racer: r, car, text, direction, importance, isOut, inDanger: r === inDanger,
                width: textWidth, x: anchor.x, y: anchor.y, slot: (r.labelHeldUntil || 0) > now ? r.labelSlot : 0,
                required: isRacing && (importance < 2 || r.rank <= 3)
            });
        }

        // Standings order is kept within each importance, so leaders pick their spot first.
        labels.sort((a, b) => a.importance - b.importance);
        RacingCore.placeLabels(labels, width, height, getHudBoxes());

        for (const label of labels) {
            const r = label.racer;
            if (r.labelSlot !== label.slot) {
                r.labelSlot = label.slot;
                r.labelHeldUntil = now + LABEL_HOLD_MS;
            }
            const isShown = label.slot >= 0;
            r.labelAlpha = Math.max(0, Math.min(1, (r.labelAlpha || 0) + (isShown ? 0.15 : -0.15)));
            if (!isShown) {
                r.labelShift = null;
                continue;
            }

            const shift = { x: label.x - label.car.x, y: label.y - label.car.y };
            const last = r.labelShift || shift;
            r.labelShift = { x: last.x + (shift.x - last.x) * 0.5, y: last.y + (shift.y - last.y) * 0.5 };
            label.x = label.car.x + r.labelShift.x;
            label.y = label.car.y + r.labelShift.y;
        }
        const shown = labels.filter(label => label.slot >= 0);
        shown.forEach(drawNameLine);
        shown.forEach(label => drawName(label, label.x, label.y));
        ctx.restore();
    }

    function getHudBoxes() {
        if (gameState !== 'racing') return [];
        const panel = getPanelPlace();
        const { titleTop, alertTop } = getBannerPlace(panel);
        const boxes = [];
        if (panel) boxes.push({ x: panel.x + panel.width / 2, y: panel.y + panel.height / 2, width: panel.width, height: panel.height });
        if (currentHeatInfo && currentHeatInfo.title) boxes.push({ x: width / 2, y: titleTop + 16, width: 400, height: 32 });
        if (eliminationBanner) boxes.push({ x: width / 2, y: alertTop + 18, width: 420, height: 36 });
        return boxes;
    }

    function nameAccent(label) {
        return label.inDanger || label.isOut ? '#FF5252' : label.racer.carColor;
    }

    function drawNameLine(label) {
        ctx.globalAlpha = label.racer.labelAlpha;
        ctx.strokeStyle = nameAccent(label);
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(label.car.x, label.car.y);
        ctx.lineTo(label.x, label.y);
        ctx.stroke();
    }

    function drawName(label, x, y) {
        ctx.globalAlpha = label.racer.labelAlpha;
        ctx.strokeStyle = nameAccent(label);
        ctx.lineWidth = 1.5;
        ctx.fillStyle = 'rgba(18, 22, 28, 0.9)';
        ctx.beginPath();
        ctx.roundRect(x - label.width / 2, y - LABEL_HEIGHT / 2, label.width, LABEL_HEIGHT, 6);
        ctx.fill();
        ctx.stroke();

        ctx.fillStyle = '#FFFFFF';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(label.text, x, y + 1);
    }

    // Draws Ghost Car for Time Trial
    function drawGhostCar() {
        if (!timeTrialGhost) return;
        const pt = getTrack().point(trackPosition(timeTrialGhost.progress));
        ctx.save();
        ctx.globalAlpha = 0.45;
        ctx.translate(pt.x, pt.y);
        ctx.rotate(pt.angle);
        ctx.scale(CAR_SCALE, CAR_SCALE);
        ctx.fillStyle = timeTrialGhost.isPacer ? '#FFD166' : '#00E5FF';
        ctx.beginPath();
        ctx.roundRect(-16, -9, 32, 18, 5);
        ctx.fill();
        ctx.fillStyle = '#FFFFFF';
        ctx.font = 'bold 10px sans-serif';
        ctx.textAlign = 'center';
        const label = timeTrialGhost.isPacer ? 'PACER' : `GHOST: ${(timeTrialGhost.racerName || 'RECORD').substring(0, 8)}`;
        ctx.fillText(label, 0, -14);
        ctx.restore();
    }

    // Draws Lobby UI on Starting Grid
    function drawLobbyUI() {
        if (gameState !== 'lobby') return;
        ctx.save();

        const bannerW = Math.min(460, width * 0.75);
        const bannerH = 74;
        const bx = (width - bannerW) / 2;
        const by = getTrack().hudArea(true).top;

        ctx.fillStyle = 'rgba(18, 22, 28, 0.88)';
        ctx.shadowColor = 'rgba(0,0,0,0.5)';
        ctx.shadowBlur = 12;
        ctx.beginPath();
        ctx.roundRect(bx, by, bannerW, bannerH, 10);
        ctx.fill();
        ctx.shadowBlur = 0;

        const trackStyle = getThemeTrackStyle();
        ctx.strokeStyle = trackStyle.curb1 || '#FF5252';
        ctx.lineWidth = 2.5;
        ctx.stroke();

        ctx.fillStyle = '#FFFFFF';
        ctx.font = 'bold 20px "Fredoka", "Rubik", sans-serif';
        ctx.textAlign = 'center';
        const titleTpl = currentMessages?.overlayLobbyTitle ?? currentMessages?.OverlayLobbyTitle ?? '🏁 RACE LOBBY: {mode}';
        const lobbyTitle = titleTpl ? titleTpl.replace('{mode}', currentSettings.gameMode.toUpperCase()) : '';
        if (lobbyTitle) {
            ctx.fillText(lobbyTitle, width / 2, by + 26);
        }

        const secLeft = Math.max(0, Math.ceil(lobbyRemainingMs / 1000));
        ctx.font = '14px "Fredoka", "Rubik", sans-serif';
        ctx.fillStyle = '#FFD166';
        const subTpl = currentMessages?.overlayLobbySubtitle ?? currentMessages?.OverlayLobbySubtitle ?? 'Starting in {seconds}s  •  Type !race [emote] to join! ({count} racers)';
        const hasMax = currentSettings.maxRacers && currentSettings.maxRacers > 0;
        let lobbySubtitle = subTpl
            ? subTpl
                .replace('{seconds}', secLeft.toString())
                .replace('{count}', activeRacers.length.toString())
            : '';
        if (lobbySubtitle) {
            if (hasMax) {
                if (lobbySubtitle.includes('{max}')) {
                    lobbySubtitle = lobbySubtitle.replace('{max}', currentSettings.maxRacers.toString());
                } else if (lobbySubtitle.includes(`(${activeRacers.length} racers)`)) {
                    lobbySubtitle = lobbySubtitle.replace(`(${activeRacers.length} racers)`, `(${activeRacers.length}/${currentSettings.maxRacers})`);
                }
            } else {
                lobbySubtitle = lobbySubtitle
                    .replace(`(${activeRacers.length}/{max})`, `(${activeRacers.length} racers)`)
                    .replace('/{max}', '')
                    .replace('{max}', '');
            }
        }
        if (lobbySubtitle) {
            ctx.fillText(lobbySubtitle, width / 2, by + 52);
        }

        ctx.restore();
    }

    // Draws 3-2-1-GO Lights Countdown
    function drawCountdownUI() {
        if (gameState !== 'countdown') return;
        ctx.save();

        const cx = width / 2;
        const cy = height / 2;

        if (currentHeatInfo && currentHeatInfo.title) {
            ctx.fillStyle = 'rgba(18, 22, 28, 0.88)';
            ctx.beginPath();
            ctx.roundRect(cx - 160, cy - 130, 320, 38, 8);
            ctx.fill();
            ctx.fillStyle = '#FFD166';
            ctx.font = 'bold 16px "Fredoka", sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText(currentHeatInfo.title, cx, cy - 105);
        }

        ctx.fillStyle = 'rgba(18, 22, 28, 0.85)';
        ctx.beginPath();
        ctx.arc(cx, cy, 70, 0, Math.PI * 2);
        ctx.fill();
        ctx.lineWidth = 4;
        const countdownStyle = getThemeTrackStyle();
        ctx.strokeStyle = countdownStep === 0 ? '#00E676' : (countdownStyle.curb1 || '#FF5252');
        ctx.stroke();

        ctx.font = 'bold 44px "Fredoka", "Rubik", sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillStyle = countdownStep === 0 ? '#00E676' : '#FFFFFF';
        ctx.fillText(countdownStep === 0 ? 'GO!' : countdownStep.toString(), cx, cy);

        ctx.restore();
    }

    // Draws Live Stopwatch & Leaderboard
    function drawRaceHUD() {
        if (gameState !== 'racing') return;
        ctx.save();

        const panel = getPanelPlace();
        const { titleTop, alertTop } = getBannerPlace(panel);

        // Heat title banner top center
        if (currentHeatInfo && currentHeatInfo.title) {
            ctx.fillStyle = 'rgba(18, 22, 28, 0.78)';
            ctx.beginPath();
            ctx.roundRect((width - 400) / 2, titleTop, 400, 32, 6);
            ctx.fill();
            ctx.fillStyle = '#FFD166';
            ctx.font = 'bold 15px "Fredoka", sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText(currentHeatInfo.title, width / 2, titleTop + 22, 384);
        }

        // Elimination alert banner
        if (eliminationBanner && eliminationBanner.timer > 0) {
            const ebW = Math.min(420, width * 0.85);
            ctx.fillStyle = 'rgba(18, 22, 28, 0.92)';
            ctx.shadowColor = eliminationBanner.color || '#FF5252';
            ctx.shadowBlur = 14;
            ctx.beginPath();
            ctx.roundRect((width - ebW) / 2, alertTop, ebW, 36, 6);
            ctx.fill();
            ctx.shadowBlur = 0;
            ctx.strokeStyle = eliminationBanner.color || '#FF5252';
            ctx.lineWidth = 2;
            ctx.stroke();

            ctx.fillStyle = eliminationBanner.color || '#FF5252';
            ctx.font = 'bold 16px "Fredoka", "Rubik", sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText(eliminationBanner.text, width / 2, alertTop + 23);
        }

        if (!panel) {
            ctx.restore();
            return;
        }

        if (currentSettings.gameMode === 'TimeTrial') {
            const timeSec = (raceElapsedTime / 1000).toFixed(2);
            const savedRecord = loadBestLap(currentSettings.trackType);
            const bestText = savedRecord ? `${(savedRecord.timeMs / 1000).toFixed(2)}s` : '--';
            const prevText = lastRecordedLapMs ? `${(lastRecordedLapMs / 1000).toFixed(2)}s` : '--';

            ctx.fillStyle = 'rgba(18, 22, 28, 0.82)';
            ctx.beginPath();
            ctx.roundRect(panel.x, panel.y, panel.width, panel.height, 8);
            ctx.fill();
            ctx.strokeStyle = '#00E5FF';
            ctx.lineWidth = 1.5;
            ctx.stroke();

            ctx.fillStyle = '#00E5FF';
            ctx.font = 'bold 17px monospace';
            ctx.textAlign = 'left';
            ctx.fillText(`⏱️ ${timeSec}s`, panel.x + 12, panel.y + 22);

            ctx.font = '12px "Fredoka", sans-serif';
            ctx.fillStyle = '#FFD166';
            ctx.fillText(`🏆 Best: ${bestText}`, panel.x + 12, panel.y + 42);

            ctx.fillStyle = '#B0BEC5';
            ctx.fillText(`⏮️ Prev: ${prevText}`, panel.x + 12, panel.y + 60);

            ctx.restore();
            return;
        }

        drawLeaderboard(panel);
        ctx.restore();
    }

    function getRaceStatusText() {
        const totalLaps = currentSettings.totalLaps || 2;
        const running = standings.filter(r => !r.finished);
        if (currentSettings.gameMode === 'DestructionDerby') return `💥 ${running.length}/${standings.length} ALIVE`;

        const leaderProgress = activeRacers.reduce((max, r) => Math.max(max, r.progress), 0);
        const lap = Math.min(totalLaps, Math.floor(leaderProgress) + 1);
        if (currentSettings.gameMode === 'Elimination') return `⚡ LAP ${lap}/${totalLaps}`;
        return `LAP ${lap}/${totalLaps}`;
    }

    function getPanelPlace() {
        const position = currentSettings.leaderboardPosition;
        if (position === 'Hidden') return null;
        const size = currentSettings.gameMode === 'TimeTrial'
            ? { rows: 1, columnWidth: 175, headerHeight: 0, rowHeight: 78 }
            : { rows: getLeaderboardRacers().length, columnWidth: PANEL_WIDTH, headerHeight: PANEL_HEADER + 6, rowHeight: PANEL_ROW };
        return RacingCore.placePanel(getTrack(), position, size);
    }

    function getBannerPlace(panel) {
        const isBelowPanel = panel && currentSettings.leaderboardPosition === 'TopCenter';
        const titleTop = isBelowPanel ? panel.y + panel.height + 8 : getTrack().hudArea(true).top;
        return { titleTop, alertTop: titleTop + (currentHeatInfo && currentHeatInfo.title ? 38 : 0) };
    }

    // The racer about to go out is always listed, in the last row if they aren't near the front.
    function getLeaderboardRacers() {
        const shown = standings.slice(0, currentSettings.leaderboardRows);
        const inDanger = getRacerInDanger();
        if (inDanger && shown.length > 1 && !shown.includes(inDanger)) shown[shown.length - 1] = inDanger;
        return shown;
    }

    function drawLeaderboard({ x, y, width: panelW, height: panelH, columns }) {
        const inDanger = getRacerInDanger();

        ctx.fillStyle = 'rgba(18, 22, 28, 0.82)';
        ctx.beginPath();
        ctx.roundRect(x, y, panelW, panelH, 10);
        ctx.fill();

        ctx.textBaseline = 'middle';
        ctx.font = 'bold 17px "Fredoka", "Rubik", sans-serif';
        ctx.fillStyle = '#FFD166';
        ctx.textAlign = 'left';
        ctx.fillText(getRaceStatusText(), x + 12, y + 21);
        ctx.fillStyle = '#00E5FF';
        ctx.textAlign = 'right';
        ctx.fillText(`${(raceElapsedTime / 1000).toFixed(1)}s`, x + panelW - 12, y + 21);

        getLeaderboardRacers().forEach((r, i) => {
            const row = Math.floor(i / columns);
            drawLeaderboardRow(r, x + (i % columns) * PANEL_WIDTH, y + PANEL_HEADER + row * PANEL_ROW, r === inDanger);
        });
    }

    function drawLeaderboardRow(r, x, y, isInDanger) {
        const mid = y + PANEL_ROW / 2;
        const isOut = r.isTotaled || r.isEliminated;
        ctx.save();
        if (isOut) ctx.globalAlpha = 0.55;
        if (isInDanger) {
            ctx.fillStyle = 'rgba(255, 82, 82, 0.35)';
            ctx.fillRect(x, y, PANEL_WIDTH, PANEL_ROW);
        }

        ctx.fillStyle = r.carColor;
        ctx.fillRect(x, y + 3, 5, PANEL_ROW - 6);

        ctx.font = 'bold 16px "Fredoka", "Rubik", sans-serif';
        ctx.textAlign = 'right';
        ctx.fillStyle = MEDAL_COLORS[r.rank - 1] || '#FFFFFF';
        ctx.fillText(String(r.rank), x + 30, mid + 1);

        if (!r.finished && (r.rankMoveUntil || 0) > performance.now()) {
            const up = r.rankMove > 0 ? -1 : 1;
            ctx.fillStyle = r.rankMove > 0 ? '#00E676' : '#FF5252';
            ctx.beginPath();
            ctx.moveTo(x + 39, mid + up * 5);
            ctx.lineTo(x + 34, mid - up * 4);
            ctx.lineTo(x + 44, mid - up * 4);
            ctx.fill();
        }

        drawDriver(r, x + 58, mid, 11);

        const hasHealth = hasCombat() && !r.finished;
        const status = isOut ? 'OUT' : (r.finished ? `${(r.lapTime || 0).toFixed(1)}s` : (r.kills > 0 ? `💥${r.kills}` : ''));
        const statusRight = x + PANEL_WIDTH - 10 - (hasHealth ? 42 : 0);
        ctx.textAlign = 'right';
        ctx.textBaseline = 'middle';
        ctx.font = 'bold 14px "Fredoka", "Rubik", sans-serif';
        ctx.fillStyle = isOut ? '#FF8A80' : (r.finished ? '#00E5FF' : '#FFD166');
        ctx.fillText(status, statusRight, mid + 1);
        if (hasHealth) fillHealthBar(r, x + PANEL_WIDTH - 46, mid - 3, 36, 6);

        ctx.textAlign = 'left';
        ctx.font = 'bold 16px "Fredoka", "Rubik", sans-serif';
        ctx.fillStyle = '#FFFFFF';
        const nameSpace = statusRight - (x + 75) - (status ? 40 : 4);
        ctx.fillText(RacingCore.shortName(racerName(r), 14), x + 75, mid + 1, nameSpace);
        ctx.restore();
    }

    function ordinal(place) {
        const suffix = place % 100 >= 11 && place % 100 <= 13 ? 'th' : (['th', 'st', 'nd', 'rd'][place % 10] || 'th');
        return `${place}${suffix}`;
    }

    // Draws Finish Podium
    function drawPodiumUI() {
        if ((gameState !== 'podium' && gameState !== 'idle') || finishedRacers.length === 0) return;
        finishedRacers.sort((a, b) => (a.placement || 999) - (b.placement || 999));
        ctx.save();

        if (currentSettings.gameMode === 'TimeTrial') {
            const r = finishedRacers[0];
            const pw = Math.min(500, width * 0.88);
            const ph = 160;
            const left = (width - pw) / 2;
            const py = height / 2 - ph / 2;

            ctx.fillStyle = 'rgba(18, 22, 28, 0.94)';
            ctx.shadowColor = 'rgba(0,0,0,0.6)';
            ctx.shadowBlur = 18;
            ctx.beginPath();
            ctx.roundRect(left, py, pw, ph, 12);
            ctx.fill();
            ctx.shadowBlur = 0;

            ctx.strokeStyle = r.isNewRecord ? '#00E676' : '#00E5FF';
            ctx.lineWidth = 3;
            ctx.stroke();

            ctx.fillStyle = '#FFFFFF';
            ctx.font = 'bold 18px "Fredoka", "Rubik", sans-serif';
            ctx.textAlign = 'center';
            const ttTitle = currentMessages?.overlayTimeTrialTitle ?? currentMessages?.OverlayTimeTrialTitle ?? '⏱️ TIME TRIAL RESULT';
            if (ttTitle) {
                ctx.fillText(ttTitle, width / 2, py + 32, pw - 30);
            }

            ctx.fillStyle = r.carColor;
            ctx.font = 'bold 16px "Fredoka", sans-serif';
            ctx.fillText(r.displayName || r.username, width / 2, py + 62, pw - 40);

            ctx.fillStyle = '#00E5FF';
            ctx.font = 'bold 24px monospace';
            ctx.fillText(`${(r.lapTime || 0).toFixed(2)}s`, width / 2, py + 94, pw - 40);

            if (r.isNewRecord) {
                ctx.fillStyle = '#00E676';
                ctx.font = 'bold 14px "Fredoka", sans-serif';
                const newRec = currentMessages?.overlayNewRecord ?? currentMessages?.OverlayNewRecord ?? '🏆 NEW TRACK RECORD! 🏆';
                if (newRec) {
                    ctx.fillText(newRec, width / 2, py + 124, pw - 30);
                }
            } else if (r.prevBestMs) {
                const diff = (r.lapTime - (r.prevBestMs / 1000)).toFixed(2);
                ctx.fillStyle = '#FF8A80';
                ctx.font = '13px "Fredoka", sans-serif';
                ctx.fillText(`Track Record: ${(r.prevBestMs / 1000).toFixed(2)}s (+${diff}s)`, width / 2, py + 124, pw - 30);
            }

            ctx.restore();
            return;
        }

        // If this was a preliminary heat (not final)
        if (currentHeatInfo && !currentHeatInfo.isFinal) {
            const advanceCount = currentHeatInfo.advanceCount;
            const displayCount = Math.min(finishedRacers.length, Math.max(4, advanceCount));
            const columns = Math.min(4, displayCount);
            const rowHeight = 92;
            const pw = Math.min(580, width * 0.9);
            const ph = 93 + Math.ceil(displayCount / columns) * rowHeight;
            const left = (width - pw) / 2;
            const py = height / 2 - ph / 2;

            ctx.fillStyle = 'rgba(18, 22, 28, 0.94)';
            ctx.shadowColor = 'rgba(0,0,0,0.6)';
            ctx.shadowBlur = 18;
            ctx.beginPath();
            ctx.roundRect(left, py, pw, ph, 12);
            ctx.fill();
            ctx.shadowBlur = 0;

            ctx.strokeStyle = '#448AFF';
            ctx.lineWidth = 3;
            ctx.stroke();

            ctx.fillStyle = '#FFD166';
            ctx.font = 'bold 20px "Fredoka", "Rubik", sans-serif';
            ctx.textAlign = 'center';
            const heatTitle = `🏁 ${currentHeatInfo.title ? currentHeatInfo.title.toUpperCase() : 'HEAT'} RESULTS`;
            ctx.fillText(heatTitle, width / 2, py + 36, pw - 32);

            const colWidth = (pw - 24) / columns;

            finishedRacers.slice(0, displayCount).forEach((r, idx) => {
                const rx = left + 12 + colWidth * (idx % columns) + colWidth / 2;
                const top = py + Math.floor(idx / columns) * rowHeight;
                ctx.fillStyle = idx < advanceCount ? '#00E676' : '#FFD166';
                ctx.font = 'bold 13px "Fredoka", sans-serif';
                ctx.fillText(idx < advanceCount ? 'QUALIFIED 🟢' : ordinal(idx + 1), rx, top + 76, colWidth - 10);

                ctx.fillStyle = r.carColor;
                ctx.font = '13px "Fredoka", sans-serif';
                ctx.fillText((r.displayName || r.username).substring(0, 12), rx, top + 104, colWidth - 10);

                ctx.fillStyle = '#00E5FF';
                ctx.font = '11px monospace';
                ctx.fillText(`${(r.lapTime || 0).toFixed(2)}s`, rx, top + 130, colWidth - 10);
            });

            ctx.restore();
            return;
        }

        // Championship Grand Final Podium
        const pw = Math.min(580, width * 0.9);
        const ph = 185;
        const left = (width - pw) / 2;
        const py = height / 2 - ph / 2;

        ctx.fillStyle = 'rgba(18, 22, 28, 0.94)';
        ctx.shadowColor = 'rgba(0,0,0,0.6)';
        ctx.shadowBlur = 18;
        ctx.beginPath();
        ctx.roundRect(left, py, pw, ph, 12);
        ctx.fill();
        ctx.shadowBlur = 0;

        ctx.strokeStyle = '#FFD166';
        ctx.lineWidth = 3;
        ctx.stroke();

        let podTitle = currentMessages?.overlayPodiumTitle ?? currentMessages?.OverlayPodiumTitle ?? '🏆 CHAMPIONSHIP FINAL PODIUM 🏆';
        if (currentSettings.gameMode === 'Elimination') {
            podTitle = '🏆 ELIMINATION CHAMPION 🏆';
        } else if (currentSettings.gameMode === 'DestructionDerby') {
            podTitle = currentMessages?.overlayDerbyPodiumTitle ?? currentMessages?.OverlayDerbyPodiumTitle ?? '🏆 DEMOLITION DERBY CHAMPION 🏆';
        }

        if (podTitle) {
            ctx.fillStyle = '#FFD166';
            ctx.font = 'bold 20px "Fredoka", "Rubik", sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText(podTitle, width / 2, py + 36, pw - 32);
        }

        const displayCount = Math.min(3, finishedRacers.length);
        const colWidth = (pw - 24) / Math.max(1, displayCount);
        const medals = ['🥇 1st', '🥈 2nd', '🥉 3rd'];

        finishedRacers.slice(0, displayCount).forEach((r, idx) => {
            const rx = left + 12 + colWidth * idx + colWidth / 2;

            ctx.fillStyle = '#FFFFFF';
            ctx.font = 'bold 15px "Fredoka", sans-serif';
            ctx.fillText(medals[idx], rx, py + 78, colWidth - 10);

            ctx.fillStyle = r.carColor;
            ctx.font = '14px "Fredoka", sans-serif';
            ctx.fillText(r.displayName || r.username, rx, py + 106, colWidth - 12);

            ctx.fillStyle = '#00E5FF';
            ctx.font = '12px monospace';
            let statText = `${(r.lapTime || 0).toFixed(2)}s`;
            if (currentSettings.gameMode === 'DestructionDerby') {
                statText = r.isTotaled
                    ? `TOTALED (${r.kills || 0} KO${(r.kills || 0) === 1 ? '' : 's'})`
                    : `SURVIVED (${r.kills || 0} KO${(r.kills || 0) === 1 ? '' : 's'})`;
            } else if (r.kills && r.kills > 0) {
                statText = `${(r.lapTime || 0).toFixed(2)}s • ${r.kills} KO${r.kills === 1 ? '' : 's'}`;
            }
            ctx.fillText(statText, rx, py + 132, colWidth - 10);
        });

        ctx.restore();
    }

    // ================= MAIN GAME LOOP =================
    let lastTime = performance.now();

    // Distance from a candidate lane to the nearest other car
    function getLaneClearance(racer, targetLane) {
        const spot = placeOnTrack(trackPosition(racer.progress), targetLane);
        let nearest = 999;
        for (const other of activeRacers) {
            if (other === racer || other.finished) continue;
            const place = carPlace(other);
            nearest = Math.min(nearest, Math.hypot(spot.x - place.x, spot.y - place.y));
        }
        return nearest;
    }

    // Finds the safest clear lane closest to the preferred lane
    function pickSafestClearLane(racer, preferredLane, maxLane) {
        const candidates = [
            preferredLane, preferredLane * 0.6, 0, -preferredLane * 0.6, -preferredLane,
            maxLane * 0.7, -maxLane * 0.7, maxLane * 0.35, -maxLane * 0.35
        ];
        const tooClose = px(26);
        let bestLane = racer.laneOffset;
        let bestScore = -Infinity;
        for (const candidate of candidates) {
            const lane = Math.max(-maxLane * 0.8, Math.min(maxLane * 0.8, candidate));
            const clearance = getLaneClearance(racer, lane);
            const dangerPenalty = clearance < tooClose ? (tooClose - clearance) * 100 : 0;
            const score = clearance * 2 - Math.abs(lane - preferredLane) - dangerPenalty;
            if (score > bestScore) {
                bestScore = score;
                bestLane = lane;
            }
        }
        return bestLane;
    }

    function showBanner(text, color, seconds) {
        eliminationBanner = { text, color, timer: seconds };
    }

    function celebrate(count) {
        if (!commonModule || !commonModule.spawnSeasonalBurst) return;
        const burst = [];
        commonModule.spawnSeasonalBurst(burst, {
            x: width / 2,
            y: height / 2,
            season: (currentTheme && currentTheme.seasonPreset) || 'spring',
            count: count,
            isBullseye: true
        });
        // Shared bursts move per second; this overlay's particles move per frame.
        burst.forEach(p => particles.push({ ...p, vx: p.vx / 60, vy: p.vy / 60 }));
    }

    function spawnSparks(x, y, count, spread, size, colors) {
        for (let i = 0; i < count; i++) {
            particles.push({
                x, y,
                vx: (Math.random() - 0.5) * spread * 0.05,
                vy: (Math.random() - 0.5) * spread * 0.05,
                alpha: 1.0,
                size,
                color: colors[Math.floor(Math.random() * colors.length)]
            });
        }
    }

    function finishRacer(racer, placement) {
        racer.finished = true;
        racer.lapTime = raceElapsedTime / 1000;
        racer.placement = placement;
        finishedRacers.push(racer);
        reportRacerCompletion(racer, placement);
    }

    function totalRacer(racer, bannerText, killer) {
        racer.isTotaled = true;
        if (killer) {
            racer.killerToken = killer.dropToken;
            killer.kills = (killer.kills || 0) + 1;
            spotlight(killer);
        }
        spotlight(racer);
        finishRacer(racer, nextBackPlacement--);
        playSound('screech');
        showBanner(bannerText, '#FF3D00', 3.5);

        const { pt, x, y } = carPlace(racer);
        const angle = carAngle(racer, pt);
        spawnDetachedPart(x, y, angle, 'bumper', '#1e232a');
        spawnDetachedPart(x, y, angle + Math.PI, 'spoiler', '#1e232a');
        spawnDetachedPart(x, y, angle + Math.PI / 2, 'wheel', '#111315');
    }

    function crownEliminationWinner(racer) {
        finishRacer(racer, nextFrontPlacement++);
        playSound('win');
        showBanner(`🏆 ${racerName(racer)} WINS!`, '#00E676', 4.5);
        celebrate(45);
    }

    function updateElimination() {
        const running = RacingCore.sortStandings(activeRacers, 'Elimination').filter(r => !r.finished);
        if (running.length === 1 && activeRacers.length > 1) {
            crownEliminationWinner(running[0]);
            return;
        }
        if (running.length < 2) return;

        const lap = Math.floor(running[0].progress);
        if (lap < 1 || eliminatedLaps.has(lap)) return;
        eliminatedLaps.add(lap);

        const last = running[running.length - 1];
        last.isEliminated = true;
        spotlight(last);
        finishRacer(last, nextBackPlacement--);
        playSound('screech');
        showBanner(`💀 ${racerName(last)} ELIMINATED!`, '#FF5252', 3.5);
        if (running.length === 2) crownEliminationWinner(running[0]);
    }

    function updateDetachedParts(dtSec) {
        for (let i = detachedParts.length - 1; i >= 0; i--) {
            const p = detachedParts[i];
            p.x += p.vx * dtSec;
            p.y += p.vy * dtSec;
            p.vx *= Math.pow(0.85, dtSec * 60);
            p.vy *= Math.pow(0.85, dtSec * 60);
            p.rot += p.vRot * dtSec;
            p.vRot *= Math.pow(0.88, dtSec * 60);
            p.life -= dtSec;
            if (p.life < 1.0) p.alpha = Math.max(0, p.life);
            if (p.life <= 0) detachedParts.splice(i, 1);
        }
    }

    function checkSoleSurvivor() {
        if (!hasCombat() || activeRacers.length < 2) return;
        const alive = activeRacers.filter(r => !r.isTotaled);
        if (alive.length === 1 && !alive[0].finished) {
            const champion = alive[0];
            champion.isChampionReported = true;
            finishRacer(champion, nextFrontPlacement++);
            playSound('win');
            showBanner(`🏆 ${racerName(champion)} DEMOLITION CHAMPION!`, '#FFD166', 5.0);
            celebrate(50);
        } else if (alive.length === 0 && finishedRacers.length > 0 && !finishedRacers.some(r => r.isChampionReported)) {
            finishedRacers.sort((a, b) => (a.placement || 999) - (b.placement || 999));
            const champion = finishedRacers[0];
            champion.isChampionReported = true;
            reportRacerCompletion(champion, champion.placement || 1);
            playSound('win');
        }
    }

    // Cars all driving the same way would never meet, so turn half of them around
    function keepDerbyTrafficOpposed() {
        const alive = activeRacers.filter(r => !r.finished);
        if (alive.length < 2) return;
        const firstDir = alive[0].dir || 1;
        if (!alive.every(r => (r.dir || 1) === firstDir)) return;
        for (let k = 0; k < alive.length; k += 2) {
            alive[k].dir = -firstDir;
            alive[k].driftAngle = Math.random() < 0.5 ? 0.35 : -0.35;
            alive[k].laneChangeTimer = 0.4;
            playSound('screech');
        }
    }

    function respawnHazards(dtSec, maxLaneOffset) {
        trackHazards.forEach(h => {
            if (h.active) return;
            h.respawnTimer = (h.respawnTimer || 0) - dtSec;
            if (h.respawnTimer <= 0) {
                h.active = true;
                h.laneOffset = (Math.random() * 2 - 1) * maxLaneOffset * 0.85;
            }
        });
    }

    // Finished cars coast past the line and fade so they don't pile up on it. Wrecks and derby winners stay.
    function updateExitingCars(dt) {
        const isDerby = currentSettings.gameMode === 'DestructionDerby';
        activeRacers.forEach(r => {
            if (!r.finished || r.isTotaled || isDerby || r.exitAge >= EXIT_MS) return;
            r.exitAge = (r.exitAge || 0) + dt;
            r.progress += 0.28 * currentSettings.baseSpeed * (dt / 1000);
        });
    }

    function steerToLane(r, rate, maxAngle, angleScale) {
        if (r.targetLaneOffset == null) return;
        r.laneOffset += (r.targetLaneOffset - r.laneOffset) * rate;
        r.steerAngle = Math.max(-maxAngle, Math.min(maxAngle, (r.targetLaneOffset - r.laneOffset) * angleScale));
    }

    // Hunts the nearest opponent. Returns the speed multiplier.
    function steerDerbyCar(r, dtSec, maxLaneOffset) {
        let boost = 1;
        const here = carPlace(r);
        let target = null;
        let targetDistance = Infinity;
        for (const other of activeRacers) {
            if (other === r || other.finished) continue;
            const place = carPlace(other);
            const distance = Math.hypot(here.x - place.x, here.y - place.y);
            if (distance < targetDistance) {
                targetDistance = distance;
                target = other;
            }
        }

        if (target && targetDistance < px(180)) {
            r.targetLaneOffset = target.laneOffset;
            r.laneChangeTimer = 0.35;
            if (targetDistance < px(90)) boost = (r.dir || 1) === (target.dir || 1) ? 1.35 : 1.25;
        } else {
            r.laneChangeTimer = (r.laneChangeTimer || 0) - dtSec;
            if (r.laneChangeTimer <= 0) {
                r.laneChangeTimer = 0.8 + Math.random() * 1.2;
                r.targetLaneOffset = (Math.random() * 2 - 1) * maxLaneOffset * 0.85;
            }
        }

        r.uTurnTimer = (r.uTurnTimer || (5 + Math.random() * 5)) - dtSec;
        if (r.uTurnTimer <= 0) {
            r.uTurnTimer = 6 + Math.random() * 6;
            if (Math.random() < 0.4) {
                r.dir = -(r.dir || 1);
                r.driftAngle = Math.random() < 0.5 ? 0.3 : -0.3;
                playSound('screech');
            }
        }

        steerToLane(r, 4.8 * dtSec, 0.2, 0.02 / CAR_SCALE);
        return boost;
    }

    // Avoids traffic and hazards, and goes for useful pickups. Returns the speed multiplier.
    function steerRaceCar(r, dtSec, maxLaneOffset) {
        let boost = 1;
        let isAvoiding = false;
        const here = carPlace(r);
        const moveTo = (preferred, seconds) => {
            r.targetLaneOffset = pickSafestClearLane(r, preferred, maxLaneOffset);
            r.laneChangeTimer = seconds;
        };

        r.laneChangeTimer = (r.laneChangeTimer || 0) - dtSec;
        if (r.laneChangeTimer <= 0) {
            const lanes = [-0.7, -0.35, 0, 0.35, 0.7];
            moveTo(lanes[Math.floor(Math.random() * lanes.length)] * maxLaneOffset, 2.5 + Math.random() * 3.0);
        }

        for (const other of activeRacers) {
            if (other === r || other.finished) continue;
            const place = carPlace(other);
            const distance = Math.hypot(here.x - place.x, here.y - place.y);
            if (distance >= px(48)) continue;
            const ahead = pixelsAhead(trackPosition(r.progress), trackPosition(other.progress));

            if (distance < px(34)) {
                if ((r.shieldTimer || 0) > 0) continue;
                if (ahead > -px(10)) boost *= 0.93;
                const away = (other.laneOffset >= r.laneOffset ? -0.75 : 0.75) * maxLaneOffset;
                const lane = pickSafestClearLane(r, away, maxLaneOffset);
                if (Math.abs(lane - r.laneOffset) > px(2)) {
                    r.targetLaneOffset = lane;
                    r.laneChangeTimer = 0.8;
                    isAvoiding = true;
                }
            } else if (ahead > px(20) && Math.abs(other.laneOffset - r.laneOffset) < px(16)) {
                const lane = pickSafestClearLane(r, (other.laneOffset >= 0 ? -0.7 : 0.7) * maxLaneOffset, maxLaneOffset);
                if (Math.abs(lane - r.laneOffset) > px(3)) {
                    r.targetLaneOffset = lane;
                    r.laneChangeTimer = 1.0;
                    isAvoiding = true;
                } else {
                    boost *= 0.94;
                }
            }
        }

        if (currentSettings.enableDebris) {
            for (const h of trackHazards) {
                if (!h.active) continue;
                const ahead = pixelsAhead(trackPosition(r.progress), h.t);
                if (ahead < 40 || ahead > 220) continue;
                const isWanted = (h.type === 'wrench' && (r.hp ?? 100) < 85) || (h.type === 'shield' && (r.shieldTimer || 0) <= 0);
                if (isWanted) {
                    moveTo(h.laneOffset, 0.8);
                    break;
                }
                if ((h.type === 'oil' || h.type === 'cone') && Math.abs(h.laneOffset - r.laneOffset) < px(14)) {
                    moveTo((h.laneOffset >= 0 ? -0.75 : 0.75) * maxLaneOffset, 0.8);
                    break;
                }
            }
        }

        steerToLane(r, (isAvoiding ? 5.2 : 2.8) * dtSec, 0.15, 0.015 / CAR_SCALE);
        return boost;
    }

    function updateDrafting(r, dtSec, maxLaneOffset) {
        const lapPixels = getTrack().length;
        const leader = activeRacers.find(other => {
            if (other === r || other.finished) return false;
            const ahead = (other.progress - r.progress) * lapPixels;
            return ahead > px(36) && ahead < px(190) && Math.abs(other.laneOffset - r.laneOffset) < px(14);
        });
        r.isDrafting = !!leader;
        if (!leader) {
            r.draftCharge = Math.max(0, (r.draftCharge || 0) - dtSec * 0.6);
            return;
        }

        r.laneOffset += (leader.laneOffset - r.laneOffset) * (1.8 * dtSec);
        r.draftCharge = (r.draftCharge || 0) + dtSec;
        if (r.draftCharge > 0.9) {
            r.isBoosting = true;
            r.boostTimer = 1.3;
            r.draftCharge = 0;
            r.targetLaneOffset = pickSafestClearLane(r, (leader.laneOffset >= 0 ? -0.75 : 0.75) * maxLaneOffset, maxLaneOffset);
            playSound('boost');
        }
    }

    function applyImpact(r, other) {
        const isDerby = currentSettings.gameMode === 'DestructionDerby';
        r.hitCooldown = other.hitCooldown = isDerby ? 0.7 : 0.85;
        playSound('bump');

        const a = carPlace(r);
        const b = carPlace(other);
        const isHeadOn = (r.dir || 1) !== (other.dir || 1);
        spawnSparks((a.x + b.x) / 2, (a.y + b.y) / 2, isHeadOn ? 12 : 6, isHeadOn ? 100 : 60, isHeadOn ? 3.2 : 2.5, ['#FFD166', '#FF5252']);

        const base = (isDerby ? 6 + Math.random() * 5 : 4 + Math.random() * 3) * (currentSettings.ramDamageMultiplier ?? 1.0) * (isHeadOn ? 1.4 : 1);
        const damageTo = (victim, attacker) => {
            if ((victim.shieldTimer || 0) > 0) return 0;
            return base * (victim.isWrecked ? 1.2 : 1) * (attacker.isBoosting ? 1.3 : 1) * ((attacker.shieldTimer || 0) > 0 ? 2 : 1);
        };
        const damageToR = damageTo(r, other);
        const damageToOther = damageTo(other, r);
        const startingHealth = currentSettings.startingHealth || 100;
        r.hp = Math.max(0, (r.hp ?? startingHealth) - damageToR);
        other.hp = Math.max(0, (other.hp ?? startingHealth) - damageToOther);
        checkPartLoss(r, a.x, a.y, carAngle(r, a.pt));
        checkPartLoss(other, b.x, b.y, carAngle(other, b.pt));

        if (other.hp <= 0) totalRacer(other, `💥 ${racerName(other)} TOTALED by ${racerName(r)}!`, r);
        if (r.hp <= 0) totalRacer(r, `💥 ${racerName(r)} TOTALED by ${racerName(other)}!`, other);
    }

    // Returns the speed multiplier
    function collideWithCars(r, index, maxLaneOffset) {
        const isCombat = hasCombat();
        if (!isCombat && r.isWrecked) return 1;
        const isDerby = currentSettings.gameMode === 'DestructionDerby';
        const here = carPlace(r);
        for (let j = index + 1; j < activeRacers.length; j++) {
            const other = activeRacers[j];
            if (other.finished || (!isCombat && other.isWrecked)) continue;
            const place = carPlace(other);
            if (Math.hypot(here.x - place.x, here.y - place.y) >= px(isCombat ? 27 : 21)) continue;

            const clampLane = lane => Math.max(-maxLaneOffset, Math.min(maxLaneOffset, lane));
            const push = r.laneOffset <= other.laneOffset ? -px(8) : px(8);
            r.laneOffset = r.targetLaneOffset = clampLane(r.laneOffset + push);
            other.laneOffset = other.targetLaneOffset = clampLane(other.laneOffset - push);
            r.laneChangeTimer = other.laneChangeTimer = isDerby ? 0.35 : 1.2;
            r.driftAngle = push > 0 ? 0.22 : -0.22;
            other.driftAngle = -r.driftAngle;

            if (!isCombat) {
                playSound('bump');
            } else if (raceElapsedTime >= START_GRACE_MS && (r.hitCooldown || 0) <= 0 && (other.hitCooldown || 0) <= 0) {
                applyImpact(r, other);
            }
            return 0.92;
        }
        return 1;
    }

    function wreck(r, seconds) {
        r.isWrecked = true;
        r.wreckTimer = seconds;
        r.wrecks = (r.wrecks || 0) + 1;
        spotlight(r);
        playSound('screech');
    }

    function hitHazard(r, h, here) {
        const maxHp = r.maxHp || 100;
        const angle = carAngle(r, here.pt);
        h.active = false;
        h.respawnTimer = 4.5 + Math.random() * 3.0;
        switch (h.type) {
            case 'oil':
                wreck(r, 1.4);
                break;
            case 'bomb':
                r.hp = Math.max(0, (r.hp ?? maxHp) - (10 + Math.random() * 5));
                wreck(r, 1.2);
                checkPartLoss(r, here.x, here.y, angle);
                spawnSparks(here.x, here.y, 12, 90, 3.5, ['#FF3D00', '#FFD166']);
                if (r.hp <= 0) totalRacer(r, `💥 ${racerName(r)} BLOWN UP by a bomb!`);
                break;
            case 'spike':
                r.hp = Math.max(0, (r.hp ?? maxHp) - (6 + Math.random() * 4));
                r.wrecks = (r.wrecks || 0) + 1;
                r.driftAngle = Math.random() < 0.5 ? 0.3 : -0.3;
                playSound('bump');
                checkPartLoss(r, here.x, here.y, angle);
                if (r.hp <= 0) totalRacer(r, `💥 ${racerName(r)} SHREDDED by spikes!`);
                break;
            case 'cone':
                pushBack(r, px(18));
                r.wrecks = (r.wrecks || 0) + 1;
                r.driftAngle = Math.random() > 0.5 ? 0.22 : -0.22;
                playSound('bump');
                break;
            case 'boost':
                r.isBoosting = true;
                r.boostTimer = 1.5;
                playSound('boost');
                break;
            case 'wrench':
                if (currentSettings.gameMode !== 'DestructionDerby') r.hp = Math.min(maxHp, (r.hp ?? maxHp) + 35);
                playSound('boost');
                spawnSparks(here.x, here.y, 8, 40, 3, ['#00E676']);
                break;
            case 'shield':
                r.shieldTimer = 5.0;
                playSound('boost');
                spawnSparks(here.x, here.y, 10, 50, 3.5, ['#00E5FF']);
                break;
        }
    }

    function collideWithHazards(r) {
        const here = carPlace(r);
        const angle = carAngle(r, here.pt);
        const frontX = here.x + Math.cos(angle) * px(14);
        const frontY = here.y + Math.sin(angle) * px(14);
        for (const h of trackHazards) {
            if (!h.active || Math.abs(pixelsAhead(trackPosition(r.progress), h.t)) > px(40)) continue;
            if (raceElapsedTime < START_GRACE_MS && (h.type === 'bomb' || h.type === 'spike')) continue;
            const spot = placeOnTrack(h.t, h.laneOffset);
            const isTouching = Math.hypot(frontX - spot.x, frontY - spot.y) < px(15) || Math.hypot(here.x - spot.x, here.y - spot.y) < px(18);
            if (isTouching) hitHazard(r, h, here);
            if (r.finished || r.isWrecked) return;
        }
    }

    function finishRace(r) {
        if (currentSettings.gameMode === 'Elimination') {
            crownEliminationWinner(r);
            RacingCore.sortStandings(activeRacers, 'Elimination').filter(x => !x.finished)
                .forEach(x => finishRacer(x, nextFrontPlacement++));
            return;
        }

        finishRacer(r, nextFrontPlacement++);
        if (currentSettings.gameMode === 'TimeTrial') {
            const savedRecord = loadBestLap(currentSettings.trackType);
            r.isNewRecord = !savedRecord || raceElapsedTime < savedRecord.timeMs;
            r.prevBestMs = savedRecord ? savedRecord.timeMs : null;
            lastRecordedLapMs = raceElapsedTime;
            if (r.isNewRecord) saveBestLap(currentSettings.trackType, raceElapsedTime, racerName(r));
        }
        if (r.placement === 1) {
            playSound('win');
            celebrate(45);
        }
    }

    // Cars sharing a lane queue up instead of driving through each other
    function keepCarsApart(dtSec) {
        const maxStep = 260 * dtSec;
        const running = activeRacers.filter(r => !r.finished && !r.isWrecked);
        for (const r of running) {
            let overlap = 0;
            for (const other of running) {
                if (other === r || Math.abs(other.laneOffset - r.laneOffset) > px(18)) continue;
                const ahead = pixelsAhead(trackPosition(r.progress), trackPosition(other.progress));
                if (ahead > 0 && ahead < CAR_GAP) overlap = Math.max(overlap, CAR_GAP - ahead);
            }
            pushBack(r, Math.min(overlap, maxStep));
        }
    }

    function updateRacer(r, index, dtSec, leaderProgress, maxLaneOffset) {
        const isDerby = currentSettings.gameMode === 'DestructionDerby';
        r.shieldTimer = Math.max(0, (r.shieldTimer || 0) - dtSec);
        r.hitCooldown = Math.max(0, (r.hitCooldown || 0) - dtSec);

        let speed = 0.28 * currentSettings.baseSpeed * (1.0 + Math.sin(r.progress * 16.0 + (r.seed || (index * 17))) * 0.06);
        if (r.gridHandicap && r.progress < r.handicapLaps) speed *= 1 + r.gridHandicap;

        if (r.isBoosting) {
            speed *= 1.55;
            r.boostTimer -= dtSec;
            if (r.boostTimer <= 0) r.isBoosting = false;
        } else if (r.isDrafting) {
            speed *= 1.25;
        }

        if (currentSettings.enableRubberBanding && leaderProgress > r.progress) {
            speed *= 1.0 + Math.min(1.0, leaderProgress - r.progress) * (currentSettings.rubberBandStrength || 0.25);
        }

        if (r.isWrecked) {
            speed *= 0.15;
            r.spinAngle += Math.PI * 4 * dtSec;
            r.wreckTimer -= dtSec;
            if (r.wreckTimer <= 0) {
                r.isWrecked = false;
                r.spinAngle = 0;
            }
        }

        if (!r.isWrecked && !r.isBoosting) {
            speed *= isDerby ? steerDerbyCar(r, dtSec, maxLaneOffset) : steerRaceCar(r, dtSec, maxLaneOffset);
        } else if (r.isBoosting && !r.isWrecked) {
            steerToLane(r, 5.2 * dtSec, 0.15, 0.015 / CAR_SCALE);
        } else if (r.steerAngle) {
            r.steerAngle *= Math.max(0, 1 - dtSec * 6);
        }

        if (currentSettings.enableDrafting && !r.isBoosting && !r.isWrecked) updateDrafting(r, dtSec, maxLaneOffset);
        if (currentSettings.enableCollisions) speed *= collideWithCars(r, index, maxLaneOffset);
        if (r.driftAngle) r.driftAngle *= Math.max(0, 1 - dtSec * 6);
        if (currentSettings.enableDebris && !r.isWrecked && !r.finished) collideWithHazards(r);
        r.laneOffset = Math.max(-maxLaneOffset, Math.min(maxLaneOffset, r.laneOffset));
        if (r.finished) return;

        r.progress += (r.dir || 1) * (speed * dtSec);
        if (isDerby && !getTrack().closed) {
            if (r.progress <= 0) r.dir = 1;
            else if (r.progress >= ARENA_END) r.dir = -1;
            r.progress = Math.max(0, Math.min(ARENA_END, r.progress));
        }

        const isHighActivity = r.isBoosting || r.isDrafting || r.isWrecked || Math.abs(r.driftAngle) > 0.04;
        if (Math.random() < (isHighActivity ? 0.5 : 0.1)) {
            const { pt } = carPlace(r);
            spawnTireSpray(r, pt, carAngle(r, pt) + r.spinAngle + r.driftAngle + (r.steerAngle || 0), currentTheme && currentTheme.seasonPreset);
        }

        if (!isDerby && r.progress >= (currentSettings.totalLaps || 2)) finishRace(r);
    }

    function updatePhysics(dt) {
        if (gameState === 'lobby') {
            lobbyRemainingMs = Math.max(0, lobbyRemainingMs - dt);
            return;
        }

        if (gameState === 'countdown') {
            countdownTimer -= dt;
            if (countdownTimer <= 0) {
                if (countdownStep > 1) {
                    countdownStep--;
                    countdownTimer = 1000;
                    playSound('countdown_beep');
                } else if (countdownStep === 1) {
                    countdownStep = 0;
                    countdownTimer = 600;
                    playSound('countdown_go');
                } else {
                    gameState = 'racing';
                    raceStartTime = performance.now();
                    const maxVoices = (currentSounds && typeof currentSounds.maxConcurrentSounds === 'number')
                        ? currentSounds.maxConcurrentSounds
                        : 1;
                    if (!soundManager || maxVoices > 1 || soundManager.getActiveCount() === 0) {
                        playSound('engine');
                    }
                }
            }
            return;
        }

        if (gameState === 'podium') {
            updateExitingCars(dt);
            podiumTimer -= dt;
            if (podiumTimer <= 0) {
                gameState = 'idle';
                targetOverlayAlpha = 0.0;
            }
            return;
        }

        if (gameState !== 'racing') return;

        raceElapsedTime = performance.now() - raceStartTime;
        const dtSec = dt / 1000;
        const maxLaneOffset = getMaxLaneOffset();

        if (eliminationBanner) {
            eliminationBanner.timer -= dtSec;
            if (eliminationBanner.timer <= 0) eliminationBanner = null;
        }

        if (timeTrialGhost) {
            const ghostSpeed = timeTrialGhost.targetLapMs ? 1000 / timeTrialGhost.targetLapMs : (timeTrialGhost.speed || 0);
            timeTrialGhost.progress += ghostSpeed * dtSec;
        }

        updateExitingCars(dt);
        updateDetachedParts(dtSec);
        if (currentSettings.gameMode === 'Elimination') updateElimination();
        checkSoleSurvivor();
        if (currentSettings.gameMode === 'DestructionDerby') keepDerbyTrafficOpposed();
        if (currentSettings.enableDebris) respawnHazards(dtSec, maxLaneOffset);

        const leaderProgress = activeRacers.reduce((max, r) => Math.max(max, Math.min(r.progress, currentSettings.totalLaps || 2)), 0);
        activeRacers.forEach((r, i) => {
            if (!r.finished) updateRacer(r, i, dtSec, leaderProgress, maxLaneOffset);
        });

        if (currentSettings.enableCollisions && currentSettings.gameMode !== 'DestructionDerby') keepCarsApart(dtSec);

        if (activeRacers.length > 0 && activeRacers.every(r => r.finished)) {
            playSound('end');
            gameState = 'podium';
            podiumTimer = 12000;
        }
    }

    // Reports completed racer back to WebSocket server
    function reportRacerCompletion(racer, placement) {
        if (!racer || !racer.dropToken) return;
        racer.placement = placement;

        let score = 2;
        if (placement === 1) score = 25;
        else if (placement === 2) score = 18;
        else if (placement === 3) score = 15;

        const payload = {
            dropToken: racer.dropToken,
            overlayKey: overlayKey,
            racePlacement: placement,
            lapTimeSeconds: racer.lapTime || 0.0,
            wreckCount: racer.wrecks || 0,
            score: score,
            isWin: (placement === 1),
            racingMode: currentSettings.gameMode || 'GrandPrix',
            lapsCompleted: currentSettings.totalLaps || 2,
            knockoutCount: racer.kills || 0,
            killerDropToken: racer.killerToken || null,
            isTotaled: !!racer.isTotaled
        };

        if (completionChannel && typeof completionChannel.send === 'function') {
            completionChannel.send(payload);
        } else if (socket && socket.readyState === WebSocket.OPEN) {
            socket.send(JSON.stringify(payload));
        } else if (typeof window.WS !== 'undefined' && window.WS.send) {
            window.WS.send(JSON.stringify(payload));
        }
    }

    function clearRace() {
        overlayAlpha = 0;
        activeRacers = [];
        finishedRacers = [];
        trackHazards = [];
        particles = [];
        detachedParts = [];
        eliminationBanner = null;
        timeTrialGhost = null;
    }

    function gameLoop(now) {
        const dt = Math.min(100, now - lastTime);
        lastTime = now;

        updatePhysics(dt);

        // Smooth fade in / fade out of entire overlay
        overlayAlpha += (targetOverlayAlpha - overlayAlpha) * 0.08;
        canvas.style.opacity = String(overlayAlpha);
        if (gameState === 'idle' && overlayAlpha <= 0.01) clearRace();
        refreshStandings(now);

        ctx.clearRect(0, 0, width, height);

        if (overlayAlpha > 0.01) {
            drawTrack();
            drawHazards();
            drawDetachedParts();
            drawGhostCar();

            // Render all active racers
            activeRacers.forEach(r => drawVehicle(r));
            drawNames(now);

            // Render particles
            for (let i = particles.length - 1; i >= 0; i--) {
                const p = particles[i];
                p.x += (p.vx || 0);
                p.y += (p.vy || 0);
                p.alpha = (p.alpha || 1.0) - (p.fade || 0.02);
                if (p.alpha <= 0) {
                    particles.splice(i, 1);
                } else {
                    ctx.save();
                    ctx.globalAlpha = p.alpha;
                    ctx.fillStyle = p.color || '#FFD166';
                    if (p.shape === 'leaf') {
                        ctx.translate(p.x, p.y);
                        ctx.rotate(p.rotation || 0);
                        p.rotation = (p.rotation || 0) + (p.rotSpeed || 0.05);
                        ctx.beginPath();
                        ctx.ellipse(0, 0, p.size || 3.5, (p.size || 3.5) * 0.5, 0, 0, Math.PI * 2);
                        ctx.fill();
                    } else if (p.shape === 'petal') {
                        ctx.translate(p.x, p.y);
                        ctx.rotate(p.rotation || 0);
                        p.rotation = (p.rotation || 0) + (p.rotSpeed || 0.04);
                        ctx.beginPath();
                        ctx.ellipse(0, 0, p.size || 3.2, (p.size || 3.2) * 0.65, 0.4, 0, Math.PI * 2);
                        ctx.fill();
                    } else if (p.shape === 'snow') {
                        ctx.beginPath();
                        ctx.arc(p.x, p.y, p.size || 2.2, 0, Math.PI * 2);
                        ctx.fill();
                    } else if (p.shape === 'spark') {
                        ctx.beginPath();
                        ctx.arc(p.x, p.y, p.size || 1.8, 0, Math.PI * 2);
                        ctx.fill();
                    } else {
                        ctx.beginPath();
                        ctx.arc(p.x, p.y, p.size || 3, 0, Math.PI * 2);
                        ctx.fill();
                    }
                    ctx.restore();
                }
            }

            drawLobbyUI();
            drawCountdownUI();
            drawRaceHUD();
            drawPodiumUI();
        }

    }

    let fallbackLoopStarted = false;
    const fallbackRenderLoop = {
        wake: function () {
            if (fallbackLoopStarted) return;
            fallbackLoopStarted = true;
            function renderFallbackFrame(now) {
                try {
                    gameLoop(now);
                } finally {
                    requestAnimationFrame(renderFallbackFrame);
                }
            }
            requestAnimationFrame(renderFallbackFrame);
        }
    };

    renderLoop = commonModule && typeof commonModule.createRenderLoop === 'function'
        ? commonModule.createRenderLoop(gameLoop, function () {
            return gameState !== 'idle' || overlayAlpha > 0;
        }, 24)
        : fallbackRenderLoop;
    renderLoop.wake();

    // ================= WEBSOCKET MESSAGE HANDLER =================
    const RACE_SETTINGS = ['trackType', 'stripPosition', 'totalLaps', 'gameMode', 'trackAlpha', 'showTrackBorders', 'baseSpeed',
        'enableCollisions', 'enableDrafting', 'enableDebris', 'enableRubberBanding', 'rubberBandStrength', 'enableVehicleDamage',
        'enableItemPickups', 'startingHealth', 'ramDamageMultiplier', 'leaderboardPosition', 'leaderboardRows'];

    function applyRaceSettings(msg) {
        currentTheme = msg.theme;
        currentSounds = msg.sounds;
        if (msg.messages) currentMessages = msg.messages;
        if (soundManager && msg.sounds) soundManager.updateBundle(msg.sounds);
        for (const name of RACE_SETTINGS) {
            if (msg[name] != null) currentSettings[name] = msg[name];
        }
        if (msg.trackThicknessPercent != null) {
            currentSettings.trackThickness = Math.max(40, Math.min(width, height) * (msg.trackThicknessPercent / 100) * CAR_SCALE);
        }
    }

    function resetRace(racers) {
        activeRacers = racers;
        RacingCore.assignCarColors(activeRacers);
        finishedRacers = [];
        nextFrontPlacement = 1;
        nextBackPlacement = racers.length;
        detachedParts = [];
        eliminatedLaps.clear();
        eliminationBanner = null;
        timeTrialGhost = null;
        raceElapsedTime = 0;
    }

    function createRacer(source) {
        const startingHealth = currentSettings.startingHealth || 100;
        return {
            dropToken: source.dropToken,
            username: source.username,
            displayName: source.displayName,
            userColor: source.userColor,
            emoteUrl: source.emoteUrl,
            progress: 0,
            dir: 1,
            laneOffset: 0,
            laneChangeTimer: 1.5 + Math.random() * 2.5,
            steerAngle: 0,
            driftAngle: 0,
            spinAngle: 0,
            finished: false,
            wrecks: 0,
            seed: Math.random() * 200,
            hp: startingHealth,
            maxHp: startingHealth,
            kills: 0
        };
    }

    // Grid slots aren't equal, so joining early or late shouldn't decide who gets which.
    function shuffle(racers) {
        const shuffled = [...racers];
        for (let i = shuffled.length - 1; i > 0; i--) {
            const j = Math.floor(Math.random() * (i + 1));
            [shuffled[i], shuffled[j]] = [shuffled[j], shuffled[i]];
        }
        return shuffled;
    }

    // Two staggered columns, far enough apart that no cars touch at the green flag.
    function lineUpGrid() {
        const { closed, startAt, length, gridGap } = getTrack();
        const gap = gridGap(activeRacers.length) / length;
        const lane = getMaxLaneOffset() * 0.8;
        const handicapLaps = currentSettings.gameMode === 'Elimination' ? 1 : currentSettings.totalLaps || 2;
        activeRacers.forEach((r, i) => {
            r.progress = closed ? startAt - gap * i : Math.max(0, startAt - gap * i);
            r.laneOffset = r.targetLaneOffset = i % 2 === 0 ? -lane : lane;
            // The extra distance from further back is made up over the race.
            r.gridHandicap = gap * i / (handicapLaps - startAt);
            r.handicapLaps = handicapLaps;
        });
    }

    function spreadAroundArena() {
        activeRacers.forEach((r, i) => {
            r.progress = (i + (getTrack().closed ? 0 : 0.5)) / activeRacers.length;
            r.dir = i % 2 === 0 ? 1 : -1;
            r.laneOffset = r.targetLaneOffset = i % 2 === 0 ? -px(8) : px(8);
            r.laneChangeTimer = 0.6 + Math.random() * 0.8;
        });
    }

    function handleWsMessage(msg) {
        if (!msg || !msg.type) return;
        if (renderLoop) renderLoop.wake();

        if (msg.type === 'race_lobby_start') {
            applyRaceSettings(msg);
            currentSettings.maxRacers = msg.maxRacers ?? null;
            lobbyRemainingMs = (msg.lobbyDurationSeconds ?? 60) * 1000;
            resetRace([]);
            trackHazards = [];
            gameState = 'lobby';
            targetOverlayAlpha = 1.0;
            playSound('countdown_beep');
        } else if (msg.type === 'race_grid_update') {
            if ('maxRacers' in msg) currentSettings.maxRacers = msg.maxRacers;
            const incoming = [msg.newRacer, ...(Array.isArray(msg.racers) ? msg.racers : [])];
            for (const racer of incoming) {
                if (!racer || !racer.dropToken || activeRacers.some(r => r.dropToken === racer.dropToken)) continue;
                activeRacers.push(createRacer(racer));
            }
            if (gameState === 'lobby') {
                RacingCore.assignCarColors(activeRacers);
                lineUpGrid();
            }
        } else if (msg.type === 'race_start') {
            applyRaceSettings(msg);
            resetRace(shuffle(msg.racers && msg.racers.length > 0 ? msg.racers.map(createRacer) : activeRacers));
            if (currentSettings.gameMode === 'DestructionDerby') spreadAroundArena();
            else lineUpGrid();
            currentHeatInfo = {
                title: msg.heatTitle || '',
                advanceCount: msg.advanceCount || 2,
                isFinal: msg.isFinal !== false
            };
            trackHazards = generateHazards(msg.debrisDensity || 6);
            gameState = 'countdown';
            countdownStep = 3;
            countdownTimer = 1000;
            targetOverlayAlpha = 1.0;
            playSound('countdown_beep');
        } else if (msg.type === 'timetrial_start') {
            applyRaceSettings(msg);
            currentSettings.totalLaps = 1;
            currentSettings.gameMode = 'TimeTrial';
            currentSettings.enableCollisions = false;
            currentSettings.enableDrafting = false;
            currentSettings.enableRubberBanding = false;
            currentSettings.enableVehicleDamage = false;
            currentHeatInfo = null;
            resetRace([createRacer(msg)]);
            trackHazards = generateHazards(msg.debrisDensity || 5);

            const savedRecord = loadBestLap(currentSettings.trackType);
            timeTrialGhost = savedRecord && savedRecord.timeMs
                ? { progress: 0.0, targetLapMs: savedRecord.timeMs, racerName: savedRecord.racerName, isPacer: false }
                : { progress: 0.0, speed: 0.28 * currentSettings.baseSpeed, isPacer: true };
            gameState = 'racing';
            targetOverlayAlpha = 1.0;
            raceStartTime = performance.now();
            playSound('countdown_go');
        } else if (msg.type === 'race_end' && gameState !== 'podium' && gameState !== 'idle') {
            targetOverlayAlpha = 0.0;
            gameState = 'idle';
            finishedRacers = [];
        }
    }

    window.addEventListener('drop_game_ws_message', function (e) {
        if (e && e.detail) handleWsMessage(e.detail);
    });

})(typeof window !== 'undefined' ? window : this);
