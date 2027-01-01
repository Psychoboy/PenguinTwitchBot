async function handleQueue() {
    if (queueProcessing || queue.length === 0) {
        return;
    }

    queueProcessing = true;
    try {
        while (queue.length > 0) {
            let event = queue[0];
            if (event.wheel !== undefined) {
                handleWheel(event);
            }
            queue.splice(0, 1);
        }
    } catch (ex) {
        console.log('Failed to process queue: ' + ex);
        queue = [];
    } finally {
        queueProcessing = false;
    }
}

function handleWheel(event) {
    switch (event.wheel) {
        case "show":
            showWheel(event);
            break;
        case "hide":
            hideWheel(event);
            break;
        case "spin":
            wheelSpin(event);
            break;
    }
}

function showWheel(event) {
    hideWheel(event);
    const container = document.querySelector('.wheel-container');
    const i = new Image();
    i.src = './img/wheel.svg'
    const props = {
        items: event.items.map(toWheelItem),
        itemLabelColors: ['#fff'],
        itemLabelBaselineOffset: -0.07,
        radius: 0.84,
        itemLabelRadius: 0.93,
        itemLabelRadiusMax: 0.35,
        itemBackgroundColors: ['#ffc93c', '#66bfbf', '#a2d5f2', '#515070', '#43658b', '#ed6663', '#d54062'],
        rotationSpeedMax: 500,
        rotationResistance: -100,
        lineWidth: 1,
        lineColor: '#fff',
        itemLabelFont: 'Rubik',
        overlayImage: i
    };
    window.wheel = new spinWheel.Wheel(container, props);
    window.wheel.onRest = function (item) {
        console.log('Wheel stopped at item: ' + item.currentIndex);
        socket.send(JSON.stringify({ wheel: 'stop', item: item.currentIndex }));
    }
    window.wheel.onCurrentIndexChange = playtick;
}

function toWheelItem(item) {
    if (!item.backgroundColor) return item;
    const [r, g, b] = [1, 3, 5].map(i => parseInt(item.backgroundColor.slice(i, i + 2), 16));
    const isLight = (r * 299 + g * 587 + b * 114) / 1000 > 160;
    return { ...item, labelColor: isLight ? '#222' : '#fff' };
}

function hideWheel(event) {
    const container = document.querySelector('.wheel-container');
    while (container.firstChild) {
        container.removeChild(container.firstChild);
    }
}

function wheelSpin(event) {
    tickVolume = event.soundEnabled ? event.volume : 0;
    const revolutions = Math.max(2, Math.round(event.durationMs / 2000));
    window.wheel.spinToItem(event.spinTo, event.durationMs, false, revolutions);
}

function getWebSocket() {
    return createWsSocket('Wheel', [WS_TOPICS.wheel]);
}

var socket;
let queueProcessing = false;
var scheme = document.location.protocol === "https:" ? "wss" : "ws";
var port = document.location.port ? (":" + document.location.port) : "";
let queue = [];
connectionUrl = scheme + "://" + document.location.hostname + port + "/ws";

socket = getWebSocket();

socket.onopen = function () {
    wsStatusShow(true);
};

socket.onclose = function () {
    wsStatusShow(false);
};

socket.onmessage = function (event) {
    try {
        let rawMessage = event.data;
        if (rawMessage == "ping") {
            socket.send("pong");
            return;
        }

        let message = JSON.parse(rawMessage);
        queue.push(message);
    } catch (ex) {
        console.log('Failed to parse socket message [' + event.data + ']: ' + event.stack)
    }
};
let tickVolume = 1;
let createJs = window.createjs;
createJs.Sound.registerSound({ src: "./sfx/wheel.ogg", id: "wheel" });
var playtick = function () {
    if (tickVolume <= 0) return;
    createjs.Sound.volume = tickVolume;
    createjs.Sound.play("wheel");
};
setInterval(handleQueue, 500);

