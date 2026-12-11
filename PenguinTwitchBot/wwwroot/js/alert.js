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
            if (isPlaying === false || event.stopclip !== undefined || event.ignoreIsPlaying === true) {
                await sleep(100);
                if (event.ignoreIsPlaying !== true) {
                    isPlaying = true;
                    lastPlaying = Date.now();
                }

                if (event.alert !== undefined || event.alert_image !== undefined) {
                    handleGifAlert(event);
                } else if (event.audio_panel_hook !== undefined) {
                    handleAudioHook(event);
                } else {
                    isPlaying = false;
                }
            } else {
                lastPlayingInSeconds = Math.floor((Date.now() - lastPlaying) / 1000);
                if (lastPlayingInSeconds > 60) {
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

async function handleGifAlert(json) {
    // Make sure we can allow alerts.
    let defaultPath = '/gifs/',
        alertData = json.alert,
        gifData = json.alert_image,
        gifDuration = 3000,
        gifVolume = '0.8',
        gifFile = '',
        gifCss = '',
        gifText = '',
        htmlObj,
        audio,
        isVideo = false,
        hasAudio = false;

    if (alertData && typeof alertData === 'object') {
        gifFile = alertData.file || '';
        gifDuration = Math.max(1, parseInt(alertData.duration, 10) || 3) * 1000;
        gifVolume = String(alertData.volume ?? '0.8');
        gifCss = alertData.css || '';
        gifText = alertData.text || '';
    } else if (typeof gifData === 'string' && gifData.indexOf(',') !== -1) {
        let gifSettingParts = gifData.split(',');

        // Loop through each setting and set it if found.
        gifSettingParts.forEach(function (value, index) {
            switch (index) {
                case 0:
                    gifFile = value;
                    break;
                case 1:
                    gifDuration = (parseInt(value) * 1000);
                    break;
                case 2:
                    gifVolume = value;
                    break;
                case 3:
                    gifCss = value;
                    break;
                case 4:
                    gifText = value;
                    break;
                default:
                    gifText = gifText + ',' + value;
                    break;
            }
        });
    } else {
        gifFile = gifData || '';
    }

    const isMediaLibraryFile = gifFile.startsWith('/media/');
    const mediaUrl = isMediaLibraryFile ? gifFile : defaultPath + gifFile;

    // Check if the file is a gif, or video.
    if (gifFile && gifFile.match(/\.(webm|mp4|ogg|ogv)$/) !== null) {
        htmlObj = $('<video/>', {
            'src': mediaUrl,
            'preload': 'auto'
        });

        htmlObj.prop('volume', gifVolume);
        isVideo = true;

        let ext = gifFile.substring(gifFile.lastIndexOf('.') + 1);
        if (!videoFormats.probably.includes(ext) && !videoFormats.maybe.includes(ext)) {
            printDebug('Video format ' + ext + ' was not supported by the browser!', true);
        }
    } else if (gifFile) {
        htmlObj = $('<img/>', {
            'src': mediaUrl,
            'alt': "Video"
        });
        try {
            await htmlObj[0].decode();
        } catch (e) {
            printDebug('Image decode failed for ' + gifFile + ': ' + e.message, true);
        }
    }

    const suppressAudio = Boolean(alertData && alertData.suppressAudio);
    const explicitAudioFile = !suppressAudio && alertData && typeof alertData.audioFile === 'string' ? alertData.audioFile : '';
    let audioPath = suppressAudio ? '' : (json._preloadedAudioUrl || explicitAudioFile);
    if (suppressAudio) {
        hasAudio = false;
    } else if (explicitAudioFile) {
        hasAudio = true;
    } else if (audioPath) {
        hasAudio = gifFile ? gifFile.substring(gifFile.lastIndexOf('.') + 1) !== audioPath.substring(audioPath.lastIndexOf('.') + 1) : true;
    } else if (gifFile && !isMediaLibraryFile) {
        audioPath = getAudioFile(gifFile.slice(0, gifFile.indexOf('.')), defaultPath);
        hasAudio = audioPath.length > 0 && gifFile.substring(gifFile.lastIndexOf('.') + 1) !== audioPath.substring(audioPath.lastIndexOf('.') + 1);
    }
    if (hasAudio) {
        audio = json._preloadedAudio || new Audio(audioPath);
    }

    // p object to hold custom gif alert text and style
    textObj = $('<p/>', {
        'style': gifCss
    }).text(gifText);

    await sleep(500);

    if (isVideo) {
        let isReady = false;
        const onVideoReady = () => { isReady = true; };
        htmlObj[0].oncanplay = onVideoReady;
        htmlObj[0].oncanplaythrough = onVideoReady;
        htmlObj[0].onerror = onVideoReady;
        htmlObj[0].onabort = onVideoReady;
        const videoIsReady = () => isReady || htmlObj[0].readyState >= 3;
        try {
            htmlObj[0].load();
            await promisePoll(() => videoIsReady(), { pollIntervalMs: 250, timeoutMs: 10000 });
        } catch (err) { }
    }
    if (hasAudio) {
        let isReady = false;
        const onAudioReady = () => { isReady = true; };
        const onAudioLoadFailure = () => {
            hasAudio = false;
            isReady = true;
        };
        audio.oncanplay = onAudioReady;
        audio.oncanplaythrough = onAudioReady;
        audio.onerror = onAudioLoadFailure;
        audio.onabort = onAudioLoadFailure;
        const audioIsReady = () => isReady || audio.readyState >= 3;

        if (hasAudio && !json._preloadedAudio) {
            audio.load();
        }
        await promisePoll(() => audioIsReady(), { pollIntervalMs: 250, timeoutMs: 10000 });
        if (hasAudio) audio.volume = gifVolume;
    }

    await sleep(500);

    if (alertPreviewMode && window.parent !== window) {
        window.parent.postMessage({ type: 'alert_preview_displaying' }, window.location.origin);
    }

    // Append the custom text object to the page
    $('#alert-text').append(textObj).fadeIn(1e2).delay(gifDuration)
        .fadeOut(1e2, function () { //Remove the text with a fade out.
            let t = $(this);

            // Remove the p tag
            t.find('p').remove();
        });

    // Append a new the image.
    if (htmlObj) {
        $('#alert').append(htmlObj).fadeIn(1e2, async function () {// Set the volume.
            if (isVideo) {
                // Play the sound.
                htmlObj[0].play().catch(function () {
                    // Ignore.
                });
            }
            if (hasAudio) {
                audio.play().catch(function () {
                    // Ignore.
                });
            }
        }).delay(gifDuration) // Wait this time before removing this image.
            .fadeOut(1e2, function () { // Remove the image with a fade out.
                let t = $(this);

                // Remove either the img tag or video tag.
                if (!isVideo) {
                    // Remove the image.
                    t.find('img').remove();
                } else {
                    // Remove the video.
                    t.find('video').remove();
                }

                if (hasAudio) {
                    // Stop the audio.
                    audio.pause();
                    // Reset the duration.
                    audio.currentTime = 0;
                }
                if (isVideo) {
                    htmlObj[0].pause();
                    htmlObj[0].currentTime = 0;
                }
                // Mark as done playing.
                isPlaying = false;
            });
    } else {
        if (hasAudio) {
            audio.play().catch(function () {
                // Ignore.
            });
        }
        window.setTimeout(function () {
            if (audio) {
                audio.pause();
                audio.currentTime = 0;
            }
            isPlaying = false;
        }, gifDuration + 200);
    }

}

async function handleClipAlert(json) {
    let clipData = json.clip,
        clipDuration = 30,
        clipUrl = '',
        htmlObj,
        clipVolume = '0.8';

    if (clipData.indexOf(',') !== -1) {
        let clipSettingsParts = clipData.split(',');
        clipSettingsParts.forEach(function (value, index) {
            switch (index) {
                case 0:
                    clipUrl = value + "&parent=localhost&autoplay=true"
                case 1:
                    clipDuration = (parseInt(value) * 1000);
            }
        });
    } else { return; }

    htmlObj = $('<iframe/>', {
        'src': clipUrl,
        'height': 480,
        'width': 854
    });
    htmlObj.attr('height', 480);
    htmlObj.attr('width', 854);
    htmlObj.attr('id', 'clipplayer');

    $('#alert').append(htmlObj).fadeIn(1e2, async function () { })
        .delay(clipDuration).fadeOut(1e2, function () {
            let t = $(this);
            t.find("iframe").remove();
        });
    isPlaying = false;
}

function handleStopClip() {
    $("#clipplayer").remove();
}

function getAudioFile(name, path) {
    let defaultPath = '/audio/',
        fileName = '';

    if (typeof name !== 'string' || name.length === 0) {
        return '';
    }

    if (name.startsWith('/media/') || name.startsWith('/audio/') || name.startsWith('http://') || name.startsWith('https://')) {
        return name;
    }

    if (path !== undefined) {
        defaultPath = path;
    }

    if (!defaultPath.endsWith('/')) {
        defaultPath = defaultPath + '/';
    }

    // If the filename already includes an audio extension, use it directly without HEAD probing.
    if (/\.(mp3|wav|webm|ogg|m4a|aac|opus|oga|mp4)$/i.test(name)) {
        return name.startsWith('/') ? name : defaultPath + name;
    }

    // Prioritize high-priority formats (mp3, wav, webm) first, then any other browser-supported formats.
    const priorityOrder = ['mp3', 'wav', 'webm'];
    const supported = []
        .concat(Array.isArray(audioFormats?.probably) ? audioFormats.probably : [])
        .concat(Array.isArray(audioFormats?.maybe) ? audioFormats.maybe : []);
    const orderedExtensions = [];
    for (let i = 0; i < priorityOrder.length; i++) {
        if (supported.includes(priorityOrder[i]) && !orderedExtensions.includes(priorityOrder[i])) {
            orderedExtensions.push(priorityOrder[i]);
        }
    }
    for (let i = 0; i < supported.length; i++) {
        if (!orderedExtensions.includes(supported[i])) {
            orderedExtensions.push(supported[i]);
        }
    }

    fileName = findFirstFile(defaultPath, name, orderedExtensions);

    if (fileName.length === 0) {
        printDebug(`Could not find a supported audio file for ${name}.`, true);
    }

    if (getOptionSetting('enableDebug', getOptionSetting('show-debug', 'false')) === 'true' && fileName.length === 0) {
        $('.main-alert').append('<br />getAudioFile(' + name + '): Unable to find file in a supported format');
    }

    return fileName;
}

function handleAudioHook(json) {
    // Make sure we can allow audio hooks.
    let audioFile = json._preloadedAudioUrl || getAudioFile(json.audio_panel_hook, json.path),
        audio;

    if (audioFile.length === 0) {
        printDebug('Failed to find audio file.', true);
        if (json.ignoreIsPlaying !== true) {
            isPlaying = false;
        }
        return;
    }

    // Reuse preloaded audio element if already buffered while queued.
    audio = json._preloadedAudio || new Audio(audioFile);
    // Set the volume.
    audio.volume = getOptionSetting('audioHookVolume', getOptionSetting('audio-hook-volume', '1'));

    if (json.hasOwnProperty("audio_panel_volume") && json.audio_panel_volume >= 0.0) {
        audio.volume = json.audio_panel_volume;
    }
    let finished = false;
    function finishAudioHook(sendComplete) {
        if (finished) return;
        finished = true;
        audio.currentTime = 0;
        const idx = playingAudioFiles.indexOf(audio);
        if (idx !== -1) {
            playingAudioFiles.splice(idx, 1);
        }
        if (json.ignoreIsPlaying !== true) {
            isPlaying = false;
        }
        if (sendComplete && socket && socket.readyState === WebSocket.OPEN) {
            socket.send("TTSComplete: " + json.audio_panel_hook);
        }
    }

    // Add event handlers so ended, error, and rejected playback never stall the queue.
    $(audio).on('ended', function () {
        finishAudioHook(true);
    });
    $(audio).on('error', function () {
        printDebug('Error loading/playing audio file: ' + audioFile, true);
        finishAudioHook(false);
    });
    playingAudioFiles.push(audio);
    // Play the audio.
    audio.play().catch(function (err) {
        console.log(err);
        finishAudioHook(false);
    });
}

function getOptionSetting(option, def) {
    if (queryMap.has(option)) {
        return queryMap.get(option);
    } else {
        return def;
    }
}

function findFirstFile(filePath, fileName, extensions) {
    if (!extensions || extensions.length === 0) {
        return '';
    }

    if (!filePath.endsWith('/')) {
        filePath = filePath + '/';
    }

    for (let i = 0; i < extensions.length; i++) {
        const candidate = filePath + fileName + '.' + extensions[i];
        let found = false;

        $.ajax({
            async: false,
            method: 'HEAD',
            url: candidate,
            success: function () {
                found = true;
            }
        });

        if (found) {
            return candidate;
        }
    }

    return '';
}

function sleep(ms) {
    return new Promise(resolve => setTimeout(resolve, ms));
}

promisePoll = (promiseFunction, { pollIntervalMs = 2000, timeoutMs = 0 } = {}) => {
    try {
        const pollStartedAt = Date.now();
        const startPoll = async resolve => {
            const startTime = new Date();
            const result = await promiseFunction();

            if (result || (timeoutMs > 0 && (Date.now() - pollStartedAt) >= timeoutMs)) {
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

function preloadAlertMessage(message) {
    if (!message || typeof message !== 'object') return;
    try {
        if (message.audio_panel_hook !== undefined) {
            const url = getAudioFile(message.audio_panel_hook, message.path);
            if (url && url.length > 0) {
                message._preloadedAudioUrl = url;
                const a = new Audio(url);
                a.preload = 'auto';
                a.load();
                message._preloadedAudio = a;
            }
            return;
        }

        if (message.alert !== undefined || message.alert_image !== undefined) {
            const alertData = message.alert;
            const gifData = message.alert_image;
            let gifFile = '';
            if (alertData && typeof alertData === 'object') {
                gifFile = alertData.file || '';
            } else if (typeof gifData === 'string') {
                gifFile = gifData.indexOf(',') !== -1 ? gifData.split(',')[0] : gifData;
            }

            const isMediaLibraryFile = gifFile.startsWith('/media/');
            const mediaUrl = isMediaLibraryFile ? gifFile : (gifFile ? '/gifs/' + gifFile : '');
            if (mediaUrl && !/\.(webm|mp4|ogg|ogv)$/i.test(gifFile)) {
                const img = new Image();
                img.src = mediaUrl;
                message._preloadedImage = img;
            }

            const explicitAudio = alertData && typeof alertData.audioFile === 'string' ? alertData.audioFile : '';
            const audioUrl = explicitAudio || (gifFile && !isMediaLibraryFile && gifFile.indexOf('.') !== -1
                ? getAudioFile(gifFile.slice(0, gifFile.indexOf('.')), '/gifs/')
                : '');
            if (audioUrl && audioUrl.length > 0) {
                message._preloadedAudioUrl = audioUrl;
                const a = new Audio(audioUrl);
                a.preload = 'auto';
                a.load();
                message._preloadedAudio = a;
            }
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
    return createWsSocket('Alerts', [WS_TOPICS.alerts]);
}

// var connectionUrl = document.getElementById("connectionUrl");
// var connectButton = document.getElementById("connectButton");
// var stateLabel = document.getElementById("stateLabel");
// var sendMessage = document.getElementById("sendMessage");
// var sendButton = document.getElementById("sendButton");
// var testBody = document.getElementById("testBody");
//var closeButton = document.getElementById("closeButton");
var socket;

var scheme = document.location.protocol === "https:" ? "wss" : "ws";
var port = document.location.port ? (":" + document.location.port) : "";
let queue = [];
let queueProcessing = false;
let isPlaying = false;
let lastPlaying = 0;
let playingAudioFiles = [];

connectionUrl = scheme + "://" + document.location.hostname + port + "/ws";

//stateLabel.innerHTML = "Connecting";
//socket = new WebSocket(connectionUrl);
const alertPreviewMode = new URLSearchParams(window.location.search).get('preview') === '1';
if (alertPreviewMode) {
    window.addEventListener('message', function (event) {
        if (event.origin !== window.location.origin || event.source !== window.parent || !event.data || event.data.type !== 'alert_preview') {
            return;
        }
        queue.length = 0;
        isPlaying = false;
        queue.push({ alert: event.data.alert });
    });
    if (window.parent !== window) {
        window.parent.postMessage({ type: 'alert_preview_ready' }, window.location.origin);
    }
} else {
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

            if (message.alert !== undefined || message.alert_image !== undefined) {
                const myChannel = queryMap.has('alertChannel') ? queryMap.get('alertChannel') : null;
                const msgChannel = message.alertChannel;
                const msgHasChannel = msgChannel !== undefined && msgChannel !== null && msgChannel !== '';

                if (msgHasChannel) {
                    if (myChannel === msgChannel) {
                        preloadAlertMessage(message);
                        queue.push(message);
                    } else {
                        printDebug('Discarded alert for channel "' + msgChannel + '" (listening on "' + (myChannel || 'default') + '")');
                    }
                } else {
                    if (myChannel === null || myChannel === '') {
                        preloadAlertMessage(message);
                        queue.push(message);
                    } else {
                        printDebug('Discarded default alert (listening on channel "' + myChannel + '")');
                    }
                }
            } else {
                preloadAlertMessage(message);
                queue.push(message);
            }
        } catch (ex) {
            console.log('Failed to parse socket message [' + event.data + ']: ' + ex.stack)
        }
    };
}

setInterval(handleQueue, 500);

function updateState() {
    // function disable() {
    //     sendMessage.disabled = true;
    //     sendButton.disabled = true;
    //     closeButton.disabled = true;
    // }
    // function enable() {
    //     sendMessage.disabled = false;
    //     sendButton.disabled = false;
    //     closeButton.disabled = false;
    // }

    // connectionUrl.disabled = true;
    // connectButton.disabled = true;

    // if (!socket) {
    //     disable();
    // } else {
    //     switch (socket.readyState) {
    //         case WebSocket.CLOSED:
    //             // stateLabel.innerHTML = "Closed";
    //             disable();
    //             // connectionUrl.disabled = false;
    //             // connectButton.disabled = false;
    //             break;
    //         case WebSocket.CLOSING:
    //             // stateLabel.innerHTML = "Closing...";
    //             disable();
    //             break;
    //         case WebSocket.CONNECTING:
    //             // stateLabel.innerHTML = "Connecting...";
    //             disable();
    //             break;
    //         case WebSocket.OPEN:
    //             // stateLabel.innerHTML = "Open";
    //             enable();
    //             break;
    //         default:
    //             // stateLabel.innerHTML = "Unknown WebSocket State: " + htmlEscape(socket.readyState);
    //             disable();
    //             break;
    //     }
    // }
}

// closeButton.onclick = function () {
//     if (!socket || socket.readyState !== WebSocket.OPEN) {
//         alert("socket not connected");
//     }
//     socket.close(1000, "Closing from client");
// };

// sendButton.onclick = function () {
//     if (!socket || socket.readyState !== WebSocket.OPEN) {
//         alert("socket not connected");
//     }
//     var data = sendMessage.value;
//     socket.send(data);
// };

// connectButton.onclick = function() {
//     stateLabel.innerHTML = "Connecting";
//     socket = new WebSocket(connectionUrl.value);
//     socket.onopen = function (event) {
//         updateState();
//     };
//     socket.onclose = function (event) {
//         updateState();
//     };
//     socket.onerror = updateState;
//     socket.onmessage = function (event) {
//         testBody.innerHTML = event.data;
//     };
// };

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

