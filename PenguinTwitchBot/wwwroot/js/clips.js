isDebug = true;
let audioFormats = {
    maybe: [],
    probably: []
};

let videoFormats = {
    maybe: [],
    probably: []
};

queryMap = getQueryMap();

function populateSupportedAudioTypes() {
    let audio = new Audio();

    let formats = {
        mp3: 'audio/mpeg',
        wav: 'audio/wav',
        webm: 'audio/webm; codecs="vorbis"',
        ogg: 'audio/ogg; codecs="vorbis"',
        m4a: 'audio/mp4',
        aac: 'audio/aac',
        opus: 'audio/ogg; codecs="opus"',
        oga: 'audio/ogg; codecs="vorbis"',
        mp4: 'audio/mp4'
    };

    for (let x in formats) {
        let ret = audio.canPlayType(formats[x]);
        printDebug('supportsAudioType(' + x + '): ' + ret);

        if (ret === 'maybe') {
            audioFormats.maybe.push(x);
        } else if (ret === 'probably') {
            audioFormats.probably.push(x);
        }
    }
}
populateSupportedAudioTypes();

function populateSupportedVideoTypes() {
    let video = document.createElement('video');

    let formats = {
        ogg: 'video/ogg; codecs="theora"',
        ogv: 'video/ogg; codecs="theora"',
        webm: 'video/webm; codecs="vp8"',
        mp4: 'video/mp4'
    };

    for (let x in formats) {
        let ret = video.canPlayType(formats[x]);
        printDebug('supportsVideoType(' + x + '): ' + ret);

        if (ret === 'maybe') {
            videoFormats.maybe.push(x);
        } else if (ret === 'probably') {
            videoFormats.probably.push(x);
        }
    }
}
populateSupportedVideoTypes();

function getQueryMap() {
    let queryString = window.location.search, // Query string that starts with ?
        queryParts = queryString.slice(1).split('&'), // Split at each &, which is a new query.
        queryMap = new Map(); // Create a new map for save our keys and values.

    for (let i = 0; i < queryParts.length; i++) {
        let key = queryParts[i].substring(0, queryParts[i].indexOf('=')),
            value = queryParts[i].slice(queryParts[i].indexOf('=') + 1);

        if (key.length > 0 && value.length > 0) {
            queryMap.set(key, value);
        }
    }

    return queryMap;
}

async function handleQueue() {
    if (queueProcessing || queue.length === 0) {
        return;
    }

    queueProcessing = true;
    try {
        while (queue.length > 0) {
            let event = queue[0];
            if (isPlaying === false || event.stopclip !== undefined) {
                await sleep(100);
                isPlaying = true;
                lastPlaying = Date.now();

                if (event.clip !== undefined) {
                    handleClipAlert(event);
                } else if (event.stopclip !== undefined) {
                    handleStopClip();
                } else {
                    isPlaying = false;
                }
            } else {
                lastPlayingInSeconds = Math.floor((Date.now() - lastPlaying) / 1000);
                if (lastPlayingInSeconds > 180) {
                    printDebug('isPlaying is stuck, resetting');
                    isPlaying = false;
                }
                return;
            }
            queue.splice(0, 1);
        }
    } catch (ex) {
        console.log(ex)
        isPlaying = false;
        queue = [];
    } finally {
        queueProcessing = false;
    }
}

const CLIP_STYLES = ['classic', 'neon', 'glass', 'arcade', 'cinema', 'polaroid'];
const DEFAULT_THEME = {
    style: 'classic',
    accentColor: '#9146ff',
    textColor: '',
    frameColor: '',
    cornerRadius: null,
    font: '',
    captionScale: 100,
    avatarSize: 150,
    gameArtSize: 100,
    avatarCorner: 'top-left',
    gameArtCorner: 'bottom-right',
    animation: 'fade',
    showAvatar: true,
    showGameArt: true,
    showCaption: true,
    showProgressBar: false,
    introMedia: '',
    introImageSeconds: 3,
    outroMedia: '',
    outroImageSeconds: 3,
    mediaVolume: 80,
    mediaFullScreen: false
};
const CAPTION_FONTS = {
    sans: 'system-ui, sans-serif',
    serif: 'Georgia, "Times New Roman", serif',
    mono: '"Courier New", monospace',
    hand: '"Segoe Print", "Bradley Hand", "Comic Sans MS", cursive',
    impact: 'Impact, "Arial Black", sans-serif'
};
const MAX_STINGER_VIDEO_MS = 30000;

function readDisplay(display) {
    return { caption: '', volume: 80, ...display, theme: { ...DEFAULT_THEME, ...display?.theme } };
}

function captionPadding(theme, side, bottomOnly) {
    const sizes = [];
    const counts = corner => corner.endsWith(side) && (!bottomOnly || corner.startsWith('bottom'));
    if (theme.showAvatar && counts(theme.avatarCorner)) sizes.push(theme.avatarSize / 2);
    if (theme.showGameArt && counts(theme.gameArtCorner)) sizes.push(theme.gameArtSize / 2);
    return Math.max(0, ...sizes) + 'px';
}

function applyTheme(theme) {
    const container = document.querySelector('.container');
    container.dataset.theme = CLIP_STYLES.includes(theme.style) ? theme.style : 'classic';
    document.getElementById('avatar').dataset.corner = theme.avatarCorner;
    document.getElementById('box-art').dataset.corner = theme.gameArtCorner;

    const variables = {
        '--accent': theme.accentColor,
        '--text': theme.textColor,
        '--frame': theme.frameColor,
        '--radius': theme.cornerRadius === null ? '' : theme.cornerRadius + 'px',
        '--font': CAPTION_FONTS[theme.font] || '',
        '--caption-scale': theme.captionScale / 100,
        '--avatar-width': theme.avatarSize + 'px',
        '--game-width': theme.gameArtSize + 'px',
        '--pad-left': captionPadding(theme, 'left', false),
        '--pad-right': captionPadding(theme, 'right', false),
        '--pad-bottom-left': captionPadding(theme, 'left', true),
        '--pad-bottom-right': captionPadding(theme, 'right', true)
    };
    for (const [name, value] of Object.entries(variables)) {
        container.style.setProperty(name, value);
    }

    const main = container.querySelector('.main');
    delete main.dataset.animation;
    void main.offsetWidth; // Forces a reflow so the same entrance can replay.
    main.dataset.animation = theme.animation;
}

let playbackId = 0;
let cancelStinger = () => { };

function createStinger(url, imageSeconds) {
    if (!url) return null;
    const isVideo = /\.(webm|mp4|ogg|ogv)$/i.test(new URL(url, window.location.href).pathname);
    const element = document.createElement(isVideo ? 'video' : 'img');
    if (isVideo) element.preload = 'auto';
    element.src = url;
    return { element, isVideo, imageSeconds };
}

function playStinger(stinger, theme) {
    if (!stinger) return Promise.resolve();
    const { element, isVideo, imageSeconds } = stinger;
    const host = document.getElementById('stinger');

    return new Promise(resolve => {
        let timer;
        const finish = () => {
            clearTimeout(timer);
            cancelStinger = () => { };
            if (isVideo) element.pause();
            element.remove();
            resolve();
        };
        cancelStinger = finish;
        if (element.error || (!isVideo && element.complete && element.naturalWidth === 0)) {
            finish();
            return;
        }

        element.addEventListener('error', finish);
        host.classList.toggle('full-screen', theme.mediaFullScreen);
        host.replaceChildren(element);
        timer = setTimeout(finish, isVideo ? MAX_STINGER_VIDEO_MS : imageSeconds * 1000);

        if (isVideo) {
            element.addEventListener('ended', finish);
            element.volume = theme.mediaVolume / 100;
            element.play().catch(() => {
                element.muted = true;
                element.play().catch(finish);
            });
        }
    });
}

function showClipParts(display, media, avatarUrl, gameImageUrl, durationMs) {
    const theme = display.theme;
    applyTheme(theme);
    $('#alert').append(media);
    if (theme.showProgressBar) {
        $('#alert').append($('<div/>', { 'class': 'clip-progress' }).css('animation-duration', durationMs + 'ms'));
    }
    if (theme.showCaption && display.caption) $('#alert-text').append($('<p/>').text(display.caption));
    if (theme.showAvatar && avatarUrl) $('#avatar').append($('<img/>', { 'src': avatarUrl }));
    if (theme.showGameArt && gameImageUrl) $('#box-art').append($('<img/>', { 'src': gameImageUrl }));
}

async function handleClipAlert(json) {
    // Make sure we can allow alerts.
    let defaultPath = '/clips/',
        clipData = json.clip,
        clipDuration = 3000,
        display = readDisplay(json.display),
        id = ++playbackId,
        clipFile = '',
        clipAvatar = '',
        clipGameImage = '',
        htmlObj;

    // If a comma is found, that means there are custom settings.
    if (clipData.indexOf(',') !== -1) {
        let clipSettingParts = clipData.split(',');

        // Loop through each setting and set it if found.
        clipSettingParts.forEach(function (value, index) {
            switch (index) {
                case 0:
                    clipFile = value;
                    break;
                case 1:
                    clipDuration = (parseInt(value) * 1000);
                    break;
                case 3:
                    clipAvatar = value;
                    break;
                case 4:
                    clipGameImage = value;
                    break;
            }
        });
    } else {
        clipFile = clipData;
    }

    const intro = createStinger(display.theme.introMedia, display.theme.introImageSeconds);
    const outro = createStinger(display.theme.outroMedia, display.theme.outroImageSeconds);

    htmlObj = json._preloadedVideo || $('<video/>', {
        'src': defaultPath + clipFile,
        'preload': 'auto',
        'width': 854,
        'height': 480,
        'id':'clipplayer'
    });

    htmlObj.prop('volume', display.volume / 100);

    let ext = clipFile.substring(clipFile.lastIndexOf('.') + 1);
    if (!videoFormats.probably.includes(ext) && !videoFormats.maybe.includes(ext)) {
        printDebug('Video format ' + ext + ' was not supported by the browser!', true);
    }

    await sleep(500);

    let isReady = false;
    let loadFailed = false;
    const onVideoReady = () => { isReady = true; };
    const onVideoError = () => { loadFailed = true; isReady = true; };
    htmlObj[0].oncanplay = onVideoReady;
    htmlObj[0].oncanplaythrough = onVideoReady;
    htmlObj[0].onerror = onVideoError;
    htmlObj[0].onabort = onVideoError;
    const videoIsReady = () => isReady || htmlObj[0].readyState >= 3;
    try {
        if (!json._preloadedVideo) {
            htmlObj[0].load();
        }
        await promisePoll(() => videoIsReady(), { pollIntervalMs: 250 });
    } catch (err) {
        loadFailed = true;
    }
    if (id !== playbackId) return;
    if (loadFailed) {
        printDebug('Failed to load clip video: ' + clipFile, true);
        isPlaying = false;
        return;
    }

    await sleep(500);
    if (id !== playbackId) return;
    await playStinger(intro, display.theme);
    if (id !== playbackId) return;
    lastPlaying = Date.now();

    showClipParts(display, htmlObj, clipAvatar, clipGameImage, clipDuration);

    $('#alert').fadeIn(1e2, function () {
        htmlObj[0].play().catch(function () {
            // Ignore.
        });
    }).delay(clipDuration).fadeOut(1e2, async function () {
        $(this).empty();
        htmlObj[0].pause();
        htmlObj[0].currentTime = 0;
        await playStinger(outro, display.theme);
        if (id === playbackId) isPlaying = false;
    });

    $('#alert-text, #avatar, #box-art').fadeIn(1e2).delay(clipDuration).fadeOut(1e2, function () {
        $(this).empty();
    });
    scaleClipsToFit();
}

function handleStopClip() {
    playbackId++;
    cancelStinger();
    const player = document.getElementById('clipplayer');
    if (player && typeof player.pause === 'function') {
        try {
            player.pause();
            player.currentTime = 0;
        } catch (_) {}
    }
    $('#alert, #alert-text, #avatar, #box-art').stop(true, false).hide().empty();
    isPlaying = false;
}

function getOptionSetting(option, def) {
    if (queryMap.has(option)) {
        return queryMap.get(option);
    } else {
        return def;
    }
}

function findFirstFile(filePath, fileName, extensions) {
    let ret = '';

    if (!filePath.endsWith('/')) {
        filePath = filePath + '/';
    }

    for (let x in extensions) {
        if (ret.length > 0) {
            return ret;
        }

        $.ajax({
            async: false,
            method: 'HEAD',
            url: filePath + fileName + '.' + extensions[x],
            success: function () {
                ret = filePath + fileName + '.' + extensions[x];
            }
        });
    }

    return ret;
}

function sleep(ms) {
    return new Promise(resolve => setTimeout(resolve, ms));
}

function scaleClipsToFit() {
    const container = document.querySelector('.container');
    if (!container) return;
    container.style.transform = '';

    const style = getComputedStyle(container);
    const avatarWidth = parseFloat(style.getPropertyValue('--avatar-width')) || 200;
    const gameWidth = parseFloat(style.getPropertyValue('--game-width')) || 100;

    const containerW = container.offsetWidth;
    const containerH = container.offsetHeight;
    if (containerW === 0 || containerH === 0) return;

    // Container is flex-centered, so each side must fit within half the viewport.
    // Left: avatar overflows containerW/2 + avatarWidth/2  → scale ≤ vpW / (containerW + avatarWidth)
    // Right: box-art overflows containerW/2 + gameWidth/2  → scale ≤ vpW / (containerW + gameWidth)
    const scaleX = Math.min(
        window.innerWidth / (containerW + avatarWidth),
        window.innerWidth / (containerW + gameWidth)
    );
    const scaleY = Math.min(
        window.innerHeight / (containerH + avatarWidth),
        window.innerHeight / (containerH + gameWidth)
    );
    const scale = Math.min(scaleX, scaleY, 1);

    if (scale < 1) {
        container.style.transform = `scale(${scale})`;
    }
}

promisePoll = (promiseFunction, { pollIntervalMs = 2000 } = {}) => {
    try {
        const startPoll = async resolve => {
            const startTime = new Date();
            const result = await promiseFunction();

            if (result) {
                return resolve();
            }

            const timeUntilNext = Math.max(pollIntervalMs - (new Date() - startTime), 0);
            setTimeout(() => startPoll(resolve), timeUntilNext);
        };
        return new Promise(startPoll).catch(error => { console.log('Caught Promise Error: ' + error) });
    } catch (err) {
        return null;
    }
};

function preloadClipMessage(message) {
    if (!message || typeof message.clip !== 'string') return;
    try {
        const parts = message.clip.indexOf(',') !== -1 ? message.clip.split(',') : [message.clip];
        const clipFile = parts[0] || '';
        if (clipFile) {
            const videoObj = $('<video/>', {
                'src': '/clips/' + clipFile,
                'preload': 'auto',
                'width': 854,
                'height': 480,
                'id': 'clipplayer'
            });
            videoObj[0].load();
            message._preloadedVideo = videoObj;
        }
        if (parts[3]) {
            const img = new Image();
            img.src = parts[3];
        }
        if (parts[4]) {
            const img = new Image();
            img.src = parts[4];
        }
    } catch (_) { }
}

function handleBrowserInteraction() {
    if (document.getElementById('activate-audio-hooks-btn')) return;
    const audio = new Audio();

    // Try to play to see if we can interact.
    audio.play().catch(function (err) {
        // User need to interact with the page.
        if (err.toString().startsWith('NotAllowedError') && !document.getElementById('activate-audio-hooks-btn')) {
            $('.main-alert').append($('<button/>', {
                'id': 'activate-audio-hooks-btn',
                'html': 'Click me to activate audio hooks.',
                'style': 'top: 50%; position: absolute; font-size: 30px; font-weight: 30; cursor: pointer;'
            }).on('click', function () {
                $(this).remove();
            }));
        }
    });
}

function getWebSocket() {
    return createWsSocket('Clips', [WS_TOPICS.clips]);
}

var socket;

var scheme = document.location.protocol === "https:" ? "wss" : "ws";
var port = document.location.port ? (":" + document.location.port) : "";
let queue = [];
let queueProcessing = false;
let isPlaying = false;
let lastPlaying = 0;
let playingAudioFiles = [];

connectionUrl = scheme + "://" + document.location.hostname + port + "/ws";

function startSocket() {
    socket = getWebSocket();
    socket.onopen = function (event) {
        updateState();
        wsStatusShow(true);
    };
    socket.onclose = function (event) {
        updateState();
        wsStatusShow(false);
    };
    socket.onerror = updateState;
    socket.onmessage = function (event) {
        try {
            let rawMessage = event.data;
            if (rawMessage == "ping") {
                socket.send("pong");
                return;
            }
            handleBrowserInteraction();
            let message = JSON.parse(rawMessage);
            preloadClipMessage(message);
            queue.push(message);
        } catch (ex) {
            console.log('Failed to parse socket message [' + event.data + ']: ' + event.stack)
        }
    };

    setInterval(handleQueue, 500);
}

const PREVIEW_AVATAR = 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"><rect width="100" height="100" fill="#4a5fc1"/><circle cx="50" cy="40" r="19" fill="#fff"/><ellipse cx="50" cy="92" rx="34" ry="29" fill="#fff"/></svg>');
const PREVIEW_GAME_ART = 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"><rect width="100" height="100" fill="#1f8a70"/><rect x="18" y="34" width="64" height="34" rx="17" fill="#fff"/><path d="M33 43v16M25 51h16" stroke="#1f8a70" stroke-width="5"/><circle cx="62" cy="55" r="4" fill="#1f8a70"/><circle cx="71" cy="47" r="4" fill="#1f8a70"/></svg>');
const PREVIEW_DURATION_MS = 8000;
const PREVIEW_CLIP_BEFORE_OUTRO_MS = 3000;

function showPreviewClip(display) {
    $('#alert, #alert-text, #avatar, #box-art').empty();
    showClipParts(
        display,
        $('<div/>', { 'class': 'preview-video' }),
        PREVIEW_AVATAR,
        PREVIEW_GAME_ART,
        PREVIEW_DURATION_MS);
    scaleClipsToFit();
}

async function playPreviewSequence(display) {
    const id = playbackId;
    const theme = display.theme;
    const intro = createStinger(theme.introMedia, theme.introImageSeconds);
    const outro = createStinger(theme.outroMedia, theme.outroImageSeconds);

    if (intro) $('#alert, #alert-text, #avatar, #box-art').empty();
    await playStinger(intro, theme);
    if (id !== playbackId) return;
    showPreviewClip(display);
    if (!outro) return;

    await sleep(PREVIEW_CLIP_BEFORE_OUTRO_MS);
    if (id !== playbackId) return;
    $('#alert, #alert-text, #avatar, #box-art').empty();
    await playStinger(outro, theme);
    if (id === playbackId) showPreviewClip(display);
}

function startPreview() {
    window.addEventListener('message', function (event) {
        if (event.origin !== window.location.origin || event.source !== window.parent) return;
        if (!event.data || event.data.type !== 'clip_preview_display') return;
        const display = readDisplay(event.data.display);
        playbackId++;
        cancelStinger();
        if (event.data.playMedia) {
            playPreviewSequence(display);
        } else {
            showPreviewClip(display);
        }
    });
    window.addEventListener('resize', scaleClipsToFit);
    window.addEventListener('load', scaleClipsToFit);
    window.parent.postMessage({ type: 'clip_preview_ready' }, window.location.origin);
}

if (queryMap.get('preview') === '1') {
    startPreview();
} else {
    startSocket();
}

function updateState() {

}

function htmlEscape(str) {
    return str.toString()
        .replace(/&/g, '&amp;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;');
}

function printDebug(message, force) {
    if (isDebug || force) {
        console.log('%c[PenguinBot Log]', 'color: #6441a5; font-weight: 900;', message);
    }
}

