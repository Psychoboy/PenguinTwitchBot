/**
 * Racing overlay rules that don't draw anything: track shape, starting grid, standings, car colors and name placement.
 */
(function () {
    'use strict';

    const CAR_SCALE = 1.5;
    const GRID_GAP = 35;
    const GRID_ROOM_RACERS = { min: 6, max: 12 };
    const TRACK_POINTS = 1440;
    const DRAG_RUNOFF = 110;
    const SCREEN_MARGIN = 20;
    const MAX_PANEL_COLUMNS = 3;
    const LABEL_ROOM = { x: 130, y: 74 };
    const LABEL_HEIGHT = 20;
    const LABEL_STEP = LABEL_HEIGHT + 2;
    const LABEL_SLOTS = 5;

    // ---------- Track ----------

    const inward = pt => ({ x: pt.normalX, y: pt.normalY });

    // Clockwise from the left end of the top straight
    function roundedRectangle(left, top, w, h, r) {
        const straightW = w - 2 * r;
        const straightH = h - 2 * r;
        const arc = Math.PI * r / 2;
        const right = left + w;
        const bottom = top + h;
        const corner = (cx, cy, from) => d => ({ x: cx + Math.cos(from + d / r) * r, y: cy + Math.sin(from + d / r) * r });
        const segments = [
            [straightW, d => ({ x: left + r + d, y: top })],
            [arc, corner(right - r, top + r, -Math.PI / 2)],
            [straightH, d => ({ x: right, y: top + r + d })],
            [arc, corner(right - r, bottom - r, 0)],
            [straightW, d => ({ x: right - r - d, y: bottom })],
            [arc, corner(left + r, bottom - r, Math.PI / 2)],
            [straightH, d => ({ x: left, y: bottom - r - d })],
            [arc, corner(left + r, top + r, Math.PI)]
        ];
        const total = segments.reduce((sum, segment) => sum + segment[0], 0);
        return (u, start = 0) => {
            let d = (u * total + start) % total;
            for (const [length, at] of segments) {
                if (d <= length) return at(d);
                d -= length;
            }
            return segments[0][1](0);
        };
    }

    function perimeterShape(width, height, thickness) {
        const pad = thickness / 2 + 14;
        const w = width - pad * 2;
        const h = height - pad * 2;
        const edge = pad + thickness / 2;
        return {
            shape: roundedRectangle(pad, pad, w, h, Math.min(Math.max(80, thickness), Math.min(w, h) * 0.25)),
            labelDirection: inward,
            hudArea: () => ({
                left: edge + LABEL_ROOM.x, right: width - edge - LABEL_ROOM.x,
                top: edge + LABEL_ROOM.y, bottom: height - edge - LABEL_ROOM.y
            })
        };
    }

    function edgeOvalShape(width, height, thickness, strip) {
        const isVertical = strip === 'Left' || strip === 'Right';
        const r = thickness;
        const pad = thickness / 2 + 14;
        const w = isVertical ? r * 2 : width * 0.88;
        const h = isVertical ? height * 0.88 : r * 2;
        const left = strip === 'Left' ? pad : (strip === 'Right' ? width - pad - w : (width - w) / 2);
        const top = isVertical ? (height - h) / 2 : (strip === 'Top' ? pad : height - pad - h);
        const outline = roundedRectangle(left, top, w, h, r);
        // The start line belongs in the middle of a long straight.
        const start = isVertical ? Math.PI * r / 2 + (h - 2 * r) / 2 : (w - 2 * r) / 2;
        return {
            shape: u => outline(u, start),
            hudArea: stripHudArea(width, height, strip, pad + r * 2 + thickness / 2)
        };
    }

    function figure8Shape(width, height) {
        const scaleX = Math.min(width * 0.42, 600);
        const scaleY = Math.min(height * 0.32, 320);
        const start = 0.14;
        return {
            shape: u => {
                const a = (u + start) * Math.PI * 2;
                return { x: width / 2 + Math.sin(a) * scaleX, y: height / 2 + Math.sin(a * 2) / 2 * scaleY };
            },
            // Above the road, except around the ends, where that would cover the cars ahead
            labelDirection: pt => Math.abs(pt.normalX) > 0.75 ? { x: Math.sign(pt.x - width / 2), y: 0 } : { x: 0, y: -1 },
            hudArea: () => screenArea(width, height)
        };
    }

    function derbyBowlShape(width, height, thickness) {
        const rx = Math.min(width * 0.44, 700);
        const ry = Math.min(height * 0.38, 420);
        return {
            shape: u => {
                const a = u * Math.PI * 2;
                const mod = 1 - 0.16 * Math.cos(a * 2);
                return { x: width / 2 + Math.cos(a) * rx * mod, y: height / 2 + Math.sin(a) * ry * mod };
            },
            labelDirection: inward,
            // The center is inside the bowl, the sides are outside it
            hudArea: isCentered => {
                if (!isCentered) return screenArea(width, height);
                const reach = ry * 1.16 - thickness / 2 - LABEL_ROOM.y;
                return { left: width / 2 - rx * 0.4, right: width / 2 + rx * 0.4, top: height / 2 - reach, bottom: height / 2 + reach };
            }
        };
    }

    function screenArea(width, height) {
        return { left: SCREEN_MARGIN, right: width - SCREEN_MARGIN, top: SCREEN_MARGIN, bottom: height - SCREEN_MARGIN };
    }

    function stripHudArea(width, height, strip, depth) {
        const area = screenArea(width, height);
        switch (strip) {
            case 'Top': area.top = depth + LABEL_ROOM.y; break;
            case 'Left': area.left = depth + LABEL_ROOM.x; break;
            case 'Right': area.right = width - depth - LABEL_ROOM.x; break;
            default: area.bottom = height - depth - LABEL_ROOM.y;
        }
        return () => area;
    }

    /** Fits rows into the part of the screen the track leaves free, adding columns when they don't fit in one. */
    function placePanel(track, position, size) {
        const isCentered = position.endsWith('Center');
        const area = track.hudArea(isCentered);
        const room = Math.floor((area.right - area.left) / size.columnWidth);
        const rowsThatFit = Math.max(1, Math.floor((area.bottom - area.top - size.headerHeight) / size.rowHeight));
        const columns = Math.max(1, Math.min(MAX_PANEL_COLUMNS, room, isCentered ? size.rows : Math.ceil(size.rows / rowsThatFit)));
        const width = columns * size.columnWidth;
        const height = size.headerHeight + Math.ceil(size.rows / columns) * size.rowHeight;

        let x = (area.left + area.right - width) / 2;
        if (position.endsWith('Left')) x = area.left;
        else if (position.endsWith('Right')) x = area.right - width;

        let y = (area.top + area.bottom - height) / 2;
        if (position.startsWith('Top')) y = area.top;
        else if (position.startsWith('Bottom')) y = area.bottom - height;
        return { x, y, width, height, columns };
    }

    function stripLabelDirection(strip) {
        switch (strip) {
            case 'Top': return { x: 0, y: 1 };
            case 'Left': return { x: 1, y: 0 };
            case 'Right': return { x: -1, y: 0 };
            default: return { x: 0, y: -1 };
        }
    }

    function createDragStrip(width, height, thickness, strip, racerCount) {
        const side = strip === 'Top' ? 'Top' : 'Bottom';
        const inset = thickness / 2 + 40;
        const y = side === 'Top' ? inset : height - inset;
        const gridRacers = Math.max(GRID_ROOM_RACERS.min, Math.min(GRID_ROOM_RACERS.max, racerCount || 0));
        const from = 40;
        const length = Math.max(100, width - DRAG_RUNOFF - from);
        const gridSpan = Math.min((gridRacers - 1) * GRID_GAP, length / 2);
        const labelDirection = stripLabelDirection(side);
        return {
            closed: false,
            length,
            drawFrom: -from / length,
            drawTo: 1 + DRAG_RUNOFF / length,
            // The grid lines up on the first stretch of lap 1, so every car starts on screen
            startAt: gridSpan / length,
            finishAt: 1,
            gridGap: count => Math.min(GRID_GAP, gridSpan / Math.max(1, count - 1)),
            point: t => ({ x: from + t * length, y, angle: 0, normalX: 0, normalY: 1 }),
            labelDirection: () => labelDirection,
            hudArea: stripHudArea(width, height, side, inset + thickness / 2)
        };
    }

    function samplePoints(shape) {
        const raw = [];
        const distance = [0];
        for (let i = 0; i <= TRACK_POINTS; i++) {
            raw.push(shape(i / TRACK_POINTS));
            if (i > 0) distance.push(distance[i - 1] + Math.hypot(raw[i].x - raw[i - 1].x, raw[i].y - raw[i - 1].y));
        }
        const length = distance[TRACK_POINTS];
        const points = [];
        let k = 0;
        for (let i = 0; i < TRACK_POINTS; i++) {
            const d = i / TRACK_POINTS * length;
            while (k < TRACK_POINTS - 1 && distance[k + 1] < d) k++;
            const f = (d - distance[k]) / Math.max(1e-9, distance[k + 1] - distance[k]);
            points.push({ x: raw[k].x + (raw[k + 1].x - raw[k].x) * f, y: raw[k].y + (raw[k + 1].y - raw[k].y) * f });
        }
        return { points, length };
    }

    /** A track measured by distance, so equal steps of t cover equal ground. t = 0 is the start line. */
    function createTrack(options) {
        const { type, width, height, thickness } = options;
        const strip = options.strip || 'Bottom';
        if (type === 'DragStrip') return createDragStrip(width, height, thickness, strip, options.racerCount);

        const layout = type === 'EdgeOval' ? edgeOvalShape(width, height, thickness, strip)
            : type === 'Figure8' ? figure8Shape(width, height)
                : type === 'DerbyBowl' ? derbyBowlShape(width, height, thickness)
                    : perimeterShape(width, height, thickness);
        const { points, length } = samplePoints(layout.shape);
        const fixedDirection = stripLabelDirection(strip);

        function point(t) {
            const at = (((t % 1) + 1) % 1) * TRACK_POINTS;
            const i = Math.floor(at) % TRACK_POINTS;
            const f = at - Math.floor(at);
            const a = points[i];
            const b = points[(i + 1) % TRACK_POINTS];
            const before = points[(i + TRACK_POINTS - 1) % TRACK_POINTS];
            const after = points[(i + 2) % TRACK_POINTS];
            const angle = Math.atan2(after.y - before.y, after.x - before.x);
            return { x: a.x + (b.x - a.x) * f, y: a.y + (b.y - a.y) * f, angle, normalX: -Math.sin(angle), normalY: Math.cos(angle) };
        }

        return {
            closed: true,
            length,
            drawFrom: 0,
            drawTo: 1,
            startAt: 0,
            finishAt: 0,
            gridGap: () => GRID_GAP,
            point,
            labelDirection: layout.labelDirection || (() => fixedDirection),
            hudArea: layout.hudArea
        };
    }

    // ---------- Standings ----------

    function standingsGroup(racer) {
        if (racer.isTotaled || racer.isEliminated) return 2;
        return racer.finished ? 0 : 1;
    }

    /** Finished cars by place, then cars still running, then cars that are out. */
    function sortStandings(racers, gameMode) {
        const isDerby = gameMode === 'DestructionDerby';
        return [...racers].sort((a, b) => {
            const group = standingsGroup(a) - standingsGroup(b);
            if (group !== 0) return group;
            if (standingsGroup(a) !== 1) return (a.placement || 999) - (b.placement || 999);
            if (isDerby) return (b.kills || 0) - (a.kills || 0) || (b.hp || 0) - (a.hp || 0);
            return b.progress - a.progress;
        });
    }

    // ---------- Car colors ----------

    const PALETTE = ['#FF5252', '#40C4FF', '#FFD740', '#69F0AE', '#E040FB', '#FF9100', '#7C8CFF',
        '#FF80AB', '#B2FF59', '#00BFA5', '#C69C6D', '#B39DDB', '#FFAB91', '#90A4AE', '#EEFF41'];
    const MIN_COLOR_DISTANCE = 210;

    function parseHex(color) {
        const match = /^#([0-9a-f]{6})$/i.exec(color || '');
        if (!match) return null;
        const value = parseInt(match[1], 16);
        return [value >> 16, (value >> 8) & 255, value & 255];
    }

    function colorDistance(a, b) {
        const mean = (a[0] + b[0]) / 2;
        const [r, g, bl] = [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
        return Math.sqrt((2 + mean / 256) * r * r + 4 * g * g + (2 + (255 - mean) / 256) * bl * bl);
    }

    /** Keeps each racer's chat color unless it's too dark to see or too close to a car already on the grid. */
    function assignCarColors(racers) {
        const used = [];
        const gap = rgb => used.reduce((min, other) => Math.min(min, colorDistance(rgb, other)), Infinity);
        for (const racer of racers) {
            const own = parseHex(racer.userColor);
            const isVisible = own && own[0] * 0.3 + own[1] * 0.59 + own[2] * 0.11 > 70;
            let chosen = isVisible && gap(own) >= MIN_COLOR_DISTANCE ? racer.userColor : null;
            if (!chosen) {
                const free = PALETTE.filter(c => gap(parseHex(c)) >= MIN_COLOR_DISTANCE);
                chosen = free.length > 0 && own
                    ? free.reduce((best, c) => colorDistance(own, parseHex(c)) < colorDistance(own, parseHex(best)) ? c : best)
                    : free[0] || PALETTE.reduce((best, c) => gap(parseHex(c)) > gap(parseHex(best)) ? c : best);
            }
            racer.carColor = chosen;
            used.push(parseHex(chosen));
        }
    }

    // ---------- Name placement ----------

    function shortName(name, max) {
        const letters = Array.from(name || '');
        return letters.length > max ? letters.slice(0, max - 1).join('') + '…' : letters.join('');
    }

    /** Where a name sits next to its car: clear of the road, in the direction the track keeps free. */
    function labelAnchor(car, pt, laneOffset, direction, textWidth, thickness) {
        const facing = direction.x * pt.normalX + direction.y * pt.normalY;
        const roadEdge = (thickness / 2 + 6) / Math.max(0.5, Math.abs(facing));
        const reach = roadEdge - laneOffset * facing + Math.abs(direction.x) * textWidth / 2 + Math.abs(direction.y) * LABEL_HEIGHT / 2;
        return { x: car.x + direction.x * reach, y: car.y + direction.y * reach };
    }

    function slotShift(slot, direction) {
        if (Math.abs(direction.y) >= Math.abs(direction.x)) return slot * LABEL_STEP * (direction.y < 0 ? -1 : 1);
        return Math.ceil(slot / 2) * LABEL_STEP * (slot % 2 === 0 ? 1 : -1);
    }

    function overlapArea(a, b) {
        const w = (a.width + b.width) / 2 + 4 - Math.abs(a.x - b.x);
        const h = (a.height + b.height) / 2 + 1 - Math.abs(a.y - b.y);
        return w > 0 && h > 0 ? w * h : 0;
    }

    /**
     * Places names so none overlap each other or an obstacle. A label with a slot tries that one first.
     * Labels come in order of importance. One without a free slot gets slot -1, unless it is required.
     */
    function placeLabels(labels, width, height, obstacles) {
        const placed = [...(obstacles || [])];
        for (const label of labels) {
            const slots = Array.from({ length: LABEL_SLOTS }, (_, i) => i);
            if (label.slot > 0) slots.unshift(label.slot);
            let best = null;
            for (const slot of slots) {
                const spot = {
                    slot,
                    width: label.width,
                    height: LABEL_HEIGHT,
                    x: Math.max(label.width / 2 + 4, Math.min(width - label.width / 2 - 4, label.x)),
                    y: Math.max(LABEL_HEIGHT / 2 + 4, Math.min(height - LABEL_HEIGHT / 2 - 4, label.y + slotShift(slot, label.direction)))
                };
                spot.overlap = placed.reduce((sum, other) => sum + overlapArea(spot, other), 0);
                if (!best || spot.overlap < best.overlap) best = spot;
                if (spot.overlap === 0) break;
            }
            if (best.overlap > 0 && !label.required) {
                label.slot = -1;
                continue;
            }
            label.slot = best.slot;
            label.x = best.x;
            label.y = best.y;
            placed.push(best);
        }
    }

    globalThis.RacingCore = {
        CAR_SCALE, LABEL_HEIGHT, createTrack, placePanel, sortStandings, assignCarColors, shortName, labelAnchor, placeLabels
    };
})();
