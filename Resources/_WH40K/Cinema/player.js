const startupTimeoutMs = 25000;

let player;
let latest;
let active;
let ready = false;
let apiFailed = false;
let playbackFailed = false;
let retried = false;
let retryAt = null;
let startupDeadline = null;
let reported;
let wasPaused = false;
let audioActivated = false;
let nextActivation = 0;
let nextSeek = 0;
let appliedVolume;

window.syncCinema = (id, playbackId, seconds, paused, volume) => {
  if (!/^[a-zA-Z0-9_-]{11}$/.test(id) || !Number.isInteger(playbackId)) return;
  latest = { id, playbackId, seconds, paused, volume, updated: performance.now() };
  update();
};

function targetTime() {
  return latest.paused ? latest.seconds : latest.seconds + (performance.now() - latest.updated) / 1000;
}

function sendReport(value) {
  fetch(`/report/${latest.playbackId}/${value}`, { cache: "no-store" }).catch(() => {});
}

function report(value) {
  if (!latest || reported === latest.playbackId) return;
  reported = latest.playbackId;
  sendReport(value);
}

function fail(value) {
  if (!latest || reported === latest.playbackId) return;
  playbackFailed = true;
  report(value);
  if (ready) player.stopVideo();
}

function update() {
  if (!latest) return;
  if (apiFailed) {
    fail(-3);
    return;
  }
  if (!ready) return;

  const { id, playbackId, paused, volume } = latest;
  const target = targetTime();
  if (appliedVolume !== volume) {
    appliedVolume = volume;
    player.setVolume(volume);
  }

  const changed = active !== playbackId;
  if (changed) {
    active = playbackId;
    playbackFailed = false;
    retried = false;
    retryAt = null;
    if (audioActivated) player.unMute();
    else player.mute();
  }
  if (paused) {
    wasPaused = true;
  } else if (wasPaused && playbackFailed) {
    playbackFailed = false;
    retried = false;
    retryAt = performance.now();
    reported = undefined;
    wasPaused = false;
  }
  if (playbackFailed || (retryAt !== null && performance.now() < retryAt)) return;
  if (changed || retryAt !== null) {
    retryAt = null;
    nextSeek = performance.now() + 3000;
    wasPaused = paused;
    startupDeadline = paused ? null : performance.now() + startupTimeoutMs;
    const video = { videoId: id, startSeconds: target };
    if (paused) player.cueVideoById(video);
    else player.loadVideoById(video);
    return;
  }
  if (wasPaused && !paused) {
    wasPaused = false;
    reported = undefined;
    startupDeadline = performance.now() + startupTimeoutMs;
    player.playVideo();
  }

  const state = player.getPlayerState();
  const duration = player.getDuration();
  const current = player.getCurrentTime();
  const drift = Math.abs(current - target);
  if (!paused && state === YT.PlayerState.PLAYING && player.isMuted() && performance.now() >= nextActivation) {
    nextActivation = performance.now() + 2000;
    sendReport(-5);
  }
  if (paused) {
    wasPaused = true;
    startupDeadline = null;
    if (state === YT.PlayerState.PLAYING || state === YT.PlayerState.BUFFERING) player.pauseVideo();
    return;
  }

  if (state === YT.PlayerState.PLAYING) startupDeadline = null;
  if (state === YT.PlayerState.ENDED && duration > 0 && target >= duration) {
    startupDeadline = null;
    report(Math.ceil(duration));
  } else if (startupDeadline !== null && performance.now() >= startupDeadline) {
    startupDeadline = null;
    if (!retried) {
      retried = true;
      retryAt = performance.now();
    } else {
      fail(-2);
    }
  } else if (state === YT.PlayerState.PLAYING && drift > 0.75 &&
      (duration <= 0 || target < duration) && performance.now() >= nextSeek) {
    nextSeek = performance.now() + 3000;
    player.seekTo(target, true);
  }
}

window.addEventListener("keydown", event => {
  if (!["F15", "F14", "F13"].includes(event.key) || !event.isTrusted ||
      !navigator.userActivation.isActive || !ready || !latest || latest.paused || playbackFailed)
    return;

  event.preventDefault();
  audioActivated = true;
  player.unMute();
  player.playVideo();
});

window.onYouTubeIframeAPIReady = () => {
  player = new YT.Player("player", {
    width: 480,
    height: 270,
    playerVars: { origin: location.origin, playsinline: 1, controls: 0 },
    events: {
      onReady: () => {
        clearTimeout(apiTimeout);
        if (apiFailed && latest && reported === latest.playbackId) {
          reported = undefined;
          sendReport(-6);
        }
        apiFailed = false;
        ready = true;
        update();
      },
      onStateChange: () => {
        if (latest && active === latest.playbackId) update();
      },
      onError: event => {
        if (!latest || active !== latest.playbackId || playbackFailed) return;
        const code = event.data;
        const known = [2, 5, 100, 101, 150, 153].includes(code);
        if (code === 5 || !known) {
          if (retryAt !== null) return;
          if (!retried) {
            retried = true;
            retryAt = performance.now() + 2500;
            return;
          }
        }
        fail(known ? -1000 - code : -2);
      },
      onAutoplayBlocked: () => {
        if (!latest || active !== latest.playbackId || latest.paused || playbackFailed) return;
        if (audioActivated) {
          audioActivated = false;
          player.mute();
          player.playVideo();
          return;
        }
        fail(-1);
      }
    }
  });
};

function apiUnavailable() {
  if (ready) return;
  apiFailed = true;
  update();
}

const api = document.createElement("script");
const apiTimeout = setTimeout(apiUnavailable, 15000);
api.src = "https://www.youtube.com/iframe_api";
api.onerror = apiUnavailable;
document.head.append(api);
