let player;
let latest;
let active;
let ready = false;
let apiFailed = false;
let playbackFailed = false;
let reported;
let wasPaused = false;
let audioActivated = false;
let nextActivation = 0;
let appliedVolume;

window.syncCinema = (id, playbackId, seconds, paused, volume) => {
  if (!/^[a-zA-Z0-9_-]{11}$/.test(id) || !Number.isInteger(playbackId)) return;
  latest = { id, playbackId, seconds, paused, volume, updated: performance.now() };
  update();
};

function targetTime() {
  return latest.paused ? latest.seconds : latest.seconds + (performance.now() - latest.updated) / 1000;
}

function report(value) {
  if (!latest || reported === latest.playbackId) return;
  reported = latest.playbackId;
  fetch(`/report/${latest.playbackId}/${value}`, { cache: "no-store" }).catch(() => {});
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

  if (active !== playbackId) {
    active = playbackId;
    playbackFailed = false;
    if (audioActivated) player.unMute();
    else player.mute();
    wasPaused = paused;
    const video = { videoId: id, startSeconds: target };
    if (paused) player.cueVideoById(video);
    else player.loadVideoById(video);
    return;
  }
  if (playbackFailed) return;
  if (wasPaused && !paused) {
    wasPaused = false;
    reported = undefined;
    player.playVideo();
  }

  const state = player.getPlayerState();
  const duration = player.getDuration();
  const current = player.getCurrentTime();
  const drift = Math.abs(current - target);
  if (!paused && state === YT.PlayerState.PLAYING && player.isMuted() && performance.now() >= nextActivation) {
    nextActivation = performance.now() + 2000;
    fetch(`/report/${playbackId}/-5`, { cache: "no-store" }).catch(() => {});
  }
  if (paused) {
    wasPaused = true;
    if (state === YT.PlayerState.PLAYING || state === YT.PlayerState.BUFFERING) player.pauseVideo();
    return;
  }

  if (state === YT.PlayerState.ENDED && duration > 0 && target >= duration) {
    report(Math.ceil(duration));
  } else if (state === YT.PlayerState.PLAYING && drift > 0.75) {
    player.seekTo(duration > 0 ? Math.min(target, duration) : target, true);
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
        ready = true;
        update();
      },
      onStateChange: () => {
        if (latest && active === latest.playbackId) update();
      },
      onError: event => {
        if (!latest || active !== latest.playbackId) return;
        const code = event.data;
        fail([2, 5, 100, 101, 150, 153].includes(code) ? -1000 - code : -2);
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
  apiFailed = true;
  update();
}

const api = document.createElement("script");
const apiTimeout = setTimeout(apiUnavailable, 15000);
api.src = "https://www.youtube.com/iframe_api";
api.onerror = apiUnavailable;
document.head.append(api);
