(function (global) {
    'use strict';

    var PLAYER_STATE_ENDED = 0;
    var PLAYER_STATE_PLAYING = 1;
    var PLAYER_STATE_PAUSED = 2;
    var WATCHDOG_INTERVAL_MS = 250;
    var NEAR_END_STALL_THRESHOLD_TICKS = 8; // 2 seconds at 250ms polling
    var RETRY_COOLDOWN_MS = 2000;

    function createPlaybackTracker() {
        var state = {
            generation: 0,
            currentVideoId: null,
            hasStartedPlaying: false,
            maxObservedTime: 0,
            lastObservedTime: 0,
            nearEndStallTicks: 0,
            endReportedGeneration: -1,
            pendingAdvanceGeneration: -1,
            lastAdvanceAttemptMs: 0
        };

        return {
            getState: function () {
                return {
                    generation: state.generation,
                    currentVideoId: state.currentVideoId,
                    hasStartedPlaying: state.hasStartedPlaying,
                    maxObservedTime: state.maxObservedTime,
                    lastObservedTime: state.lastObservedTime,
                    nearEndStallTicks: state.nearEndStallTicks,
                    endReportedGeneration: state.endReportedGeneration,
                    pendingAdvanceGeneration: state.pendingAdvanceGeneration
                };
            },

            onVideoLoaded: function (videoId) {
                state.generation += 1;
                state.currentVideoId = videoId || null;
                state.hasStartedPlaying = false;
                state.maxObservedTime = 0;
                state.lastObservedTime = 0;
                state.nearEndStallTicks = 0;
                state.endReportedGeneration = -1;
                state.pendingAdvanceGeneration = -1;
                state.lastAdvanceAttemptMs = 0;
                return state.generation;
            },

            shouldReportEnded: function (nowMs) {
                if (state.generation === 0) {
                    return false;
                }
                if (state.endReportedGeneration === state.generation) {
                    return false;
                }
                if (state.pendingAdvanceGeneration === state.generation &&
                    nowMs - state.lastAdvanceAttemptMs < RETRY_COOLDOWN_MS) {
                    return false;
                }
                state.endReportedGeneration = state.generation;
                state.pendingAdvanceGeneration = state.generation;
                state.lastAdvanceAttemptMs = nowMs;
                return true;
            },

            onAdvanceFailed: function (generation) {
                if (state.generation === generation) {
                    state.endReportedGeneration = -1;
                    state.pendingAdvanceGeneration = generation;
                }
            },

            onAdvanceSucceeded: function (generation) {
                if (state.generation === generation) {
                    state.pendingAdvanceGeneration = -1;
                }
            },

            hasPendingAdvance: function () {
                return state.generation > 0 && state.pendingAdvanceGeneration === state.generation;
            },

            /**
             * Evaluates a periodic player snapshot and returns the reason to advance
             * ('ended', 'loop', 'stalled', 'retry') or null when playback should continue.
             */
            evaluateTick: function (snapshot, nowMs) {
                if (!snapshot || state.generation === 0) {
                    return null;
                }

                if (state.endReportedGeneration === state.generation) {
                    return null;
                }

                if (state.pendingAdvanceGeneration === state.generation) {
                    if (nowMs - state.lastAdvanceAttemptMs >= RETRY_COOLDOWN_MS) {
                        return 'retry';
                    }
                    return null;
                }

                var playerState = snapshot.playerState;
                var currentTime = typeof snapshot.currentTime === 'number' ? snapshot.currentTime : 0;
                var duration = typeof snapshot.duration === 'number' ? snapshot.duration : 0;
                var activeVideoId = snapshot.videoId || null;

                // Ignore ticks while the iframe is still reporting the previous video's ID.
                if (state.currentVideoId && activeVideoId && activeVideoId !== state.currentVideoId) {
                    return null;
                }

                if (playerState === PLAYER_STATE_ENDED) {
                    return 'ended';
                }

                if (playerState === PLAYER_STATE_PAUSED) {
                    state.nearEndStallTicks = 0;
                    return null;
                }

                if (duration <= 0 || !isFinite(duration) || !isFinite(currentTime) || currentTime < 0) {
                    return null;
                }

                if (!state.hasStartedPlaying) {
                    if (playerState === PLAYER_STATE_PLAYING) {
                        // Wait until playback is actually near the start of the loaded video
                        // (or if it's a very short clip, any valid position below duration).
                        if (currentTime < Math.max(5.0, duration * 0.5) || duration <= 5.0) {
                            state.hasStartedPlaying = true;
                            state.maxObservedTime = currentTime;
                            state.lastObservedTime = currentTime;
                            state.nearEndStallTicks = 0;
                        }
                    }
                    return null;
                }

                // Threshold defining "the video has played close enough to the end to loop".
                var nearEndThreshold = Math.max(duration - 2.0, duration * 0.75);
                var wrapStartLimit = Math.min(2.5, duration * 0.5);

                // Detect YouTube Shorts / native iframe loop: playback was near the end
                // and suddenly wrapped back to the start without emitting ENDED (0).
                if (state.maxObservedTime >= nearEndThreshold &&
                    currentTime < state.lastObservedTime - 0.5 &&
                    currentTime <= wrapStartLimit) {
                    return 'loop';
                }

                // Detect playback stalling at the very end without emitting ENDED (0).
                if (duration >= 1.0 &&
                    currentTime >= duration - 0.35 &&
                    Math.abs(currentTime - state.lastObservedTime) < 0.05) {
                    state.nearEndStallTicks += 1;
                    if (state.nearEndStallTicks >= NEAR_END_STALL_THRESHOLD_TICKS) {
                        return 'stalled';
                    }
                } else {
                    state.nearEndStallTicks = 0;
                }

                if (currentTime > state.maxObservedTime) {
                    state.maxObservedTime = currentTime;
                }
                state.lastObservedTime = currentTime;
                return null;
            }
        };
    }

    // Export tracker factory for automated tests.
    global.YtPlayerPlaybackTracker = {
        create: createPlaybackTracker,
        PLAYER_STATE_ENDED: PLAYER_STATE_ENDED,
        PLAYER_STATE_PLAYING: PLAYER_STATE_PLAYING,
        PLAYER_STATE_PAUSED: PLAYER_STATE_PAUSED,
        NEAR_END_STALL_THRESHOLD_TICKS: NEAR_END_STALL_THRESHOLD_TICKS,
        RETRY_COOLDOWN_MS: RETRY_COOLDOWN_MS
    };

    // Only wire browser DOM / SignalR globals when running in a browser environment.
    if (typeof document === 'undefined') {
        return;
    }

    var tracker = createPlaybackTracker();
    var watchdogTimerId = null;

    global.ytAPIReady = Boolean(global.ytAPIReady || (global.YT && global.YT.Player));
    global.playerReady = false;
    global.player = null;
    global.connection = null;

    function stopWatchdog() {
        if (watchdogTimerId !== null) {
            clearInterval(watchdogTimerId);
            watchdogTimerId = null;
        }
    }

    function reportSongEnded(reason) {
        var nowMs = Date.now();
        if (!tracker.shouldReportEnded(nowMs)) {
            return;
        }

        var snapshot = tracker.getState();
        var generation = snapshot.generation;
        var videoId = snapshot.currentVideoId;

        if (reason === 'loop' || reason === 'stalled') {
            console.warn('YouTube player did not emit ENDED (' + reason + '); forcing advance for video:', videoId);
            try {
                if (global.player && typeof global.player.pauseVideo === 'function') {
                    global.player.pauseVideo();
                }
            } catch (e) {
                // Ignore player pause errors during forced advance.
            }
        }

        if (!global.connection || global.connection.state !== 'Connected') {
            tracker.onAdvanceFailed(generation);
            return;
        }

        global.connection.invoke('SongEnded', videoId).then(function () {
            tracker.onAdvanceSucceeded(generation);
        }).catch(function (err) {
            tracker.onAdvanceFailed(generation);
            console.error('SongEnded invoke failed:', err ? err.toString() : err);
        });
    }

    function startWatchdog() {
        stopWatchdog();
        watchdogTimerId = setInterval(function () {
            if (!global.player || !global.playerReady) {
                return;
            }

            try {
                var playerState = typeof global.player.getPlayerState === 'function'
                    ? global.player.getPlayerState()
                    : null;
                var currentTime = typeof global.player.getCurrentTime === 'function'
                    ? global.player.getCurrentTime()
                    : 0;
                var duration = typeof global.player.getDuration === 'function'
                    ? global.player.getDuration()
                    : 0;
                var videoData = typeof global.player.getVideoData === 'function'
                    ? global.player.getVideoData()
                    : null;

                var reason = tracker.evaluateTick({
                    playerState: playerState,
                    currentTime: currentTime,
                    duration: duration,
                    videoId: videoData && videoData.video_id ? videoData.video_id : null
                }, Date.now());

                if (reason) {
                    reportSongEnded(reason);
                }
            } catch (err) {
                console.error('YouTube player watchdog error:', err ? err.toString() : err);
            }
        }, WATCHDOG_INTERVAL_MS);
    }

    function loadVideoInPlayer(ytId) {
        if (!ytId || !global.player) {
            return;
        }
        tracker.onVideoLoaded(ytId);
        global.player.loadVideoById(ytId, 0);
    }

    function stopExistingConnection() {
        if (global.connection) {
            var oldConnection = global.connection;
            global.connection = null;
            try {
                oldConnection.stop().catch(function () { });
            } catch (e) {
                // Ignore stop errors on stale connections.
            }
        }
    }

    global.initializeYouTubePlayer = function () {
        stopWatchdog();
        global.playerReady = false;
        if (global.player && typeof global.player.destroy === 'function') {
            try {
                global.player.destroy();
            } catch (e) {
                // Ignore destroy errors.
            }
        }
        global.player = null;

        if (global.YT && typeof global.YT.Player === 'function') {
            global.ytAPIReady = true;
            return;
        }

        var existingScript = document.querySelector('script[src="https://www.youtube.com/iframe_api"]');
        if (!existingScript) {
            var tag = document.createElement('script');
            tag.src = 'https://www.youtube.com/iframe_api';
            var firstScriptTag = document.getElementsByTagName('script')[0];
            if (firstScriptTag && firstScriptTag.parentNode) {
                firstScriptTag.parentNode.insertBefore(tag, firstScriptTag);
            } else {
                document.head.appendChild(tag);
            }
        }
    };

    global.createPlayer = function () {
        global.playerReady = false;
        global.player = new YT.Player('player', {
            videoId: '',
            height: '390',
            width: '640',
            playerVars: {
                autoplay: 1,
                iv_load_policy: 3,
                loop: 0
            },
            events: {
                'onReady': global.onPlayerReady,
                'onStateChange': global.onPlayerStateChange,
                'onError': global.songError
            }
        });
    };

    global.playVideo = function (videoId) {
        if (!global.player) {
            return;
        }

        stopExistingConnection();

        var connection = new signalR.HubConnectionBuilder()
            .withUrl('/ythub')
            .withAutomaticReconnect()
            .build();
        global.connection = connection;

        connection.on('PlayVideo', function (ytId) {
            loadVideoInPlayer(ytId);
        });

        connection.on('Play', function () {
            if (global.player && typeof global.player.playVideo === 'function') {
                global.player.playVideo();
            }
        });

        connection.on('Pause', function () {
            if (global.player && typeof global.player.pauseVideo === 'function') {
                global.player.pauseVideo();
            }
        });

        connection.on('LoadVideo', function (ytId) {
            if (global.player && typeof global.player.cueVideoByUrl === 'function') {
                global.player.cueVideoByUrl(ytId);
            }
        });

        connection.onreconnecting(function () {
            console.log('Reconnecting to /ythub');
        });

        connection.onreconnected(function () {
            console.log('Reconnected to /ythub');
            if (tracker.hasPendingAdvance()) {
                reportSongEnded('retry');
            }
        });

        startWatchdog();

        connection.start().then(function () {
            if (videoId) {
                loadVideoInPlayer(videoId);
            } else {
                global.loadNextSong();
            }
        }).catch(function (err) {
            return console.error(err.toString());
        });
    };

    global.disposeYouTubePlayer = function () {
        stopWatchdog();
        stopExistingConnection();
        global.playerReady = false;
        if (global.player && typeof global.player.destroy === 'function') {
            try {
                global.player.destroy();
            } catch (e) {
                // Ignore destroy errors during navigation cleanup.
            }
        }
        global.player = null;
        tracker = createPlaybackTracker();
    };

    global.songError = function (event) {
        console.log(event);
        if (global.connection && global.connection.state === 'Connected') {
            global.connection.invoke('SongError', event.data).catch(function (err) {
                return console.error(err.toString());
            });
        }
    };

    global.onYouTubeIframeAPIReady = function () {
        global.ytAPIReady = true;
    };

    global.onPlayerReady = function () {
        global.playerReady = true;
    };

    global.checkAPIReady = function () {
        return Boolean(global.ytAPIReady);
    };

    global.checkPlayer = function () {
        return Boolean(global.player && global.playerReady);
    };

    global.playNextVideo = function () {
        if (global.connection && global.connection.state === 'Connected') {
            global.connection.invoke('PlayNextVideo').catch(function (err) {
                return console.error(err.toString());
            });
        }
    };

    global.updateState = function (state) {
        if (state === PLAYER_STATE_ENDED) {
            reportSongEnded('ended');
            return;
        }
        if (global.connection && global.connection.state === 'Connected') {
            global.connection.invoke('UpdateState', state).catch(function (err) {
                return console.error(err.toString());
            });
        }
    };

    global.loadNextSong = function () {
        if (global.connection && global.connection.state === 'Connected') {
            global.connection.invoke('LoadNextSong').catch(function (err) {
                return console.error(err.toString());
            });
        }
    };

    global.onPlayerStateChange = function (event) {
        global.updateState(event.data);
    };
})(typeof window !== 'undefined' ? window : globalThis);
