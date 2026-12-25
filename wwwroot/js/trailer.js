const Trailer = (() => {
  const W = 640,
    H = 360,
    LEN = 8;
  let stopCurrent = () => {};
  const video = (c) =>
    new Promise((done) => {
      if (!c.src) return done(null);
      const v = document.createElement("video");
      v.muted = true;
      v.loop = true;
      v.playsInline = true;
      v.preload = "auto";
      v.onloadeddata = () => {
        v.onseeked = () => done(v);
        v.currentTime = 0.01 + c.start * Math.max(0, v.duration - 3);
      };
      v.onerror = () => done(null);
      v.src = c.src;
    });
  function scene(g, c, v, p, alpha, dx) {
    g.save();
    g.globalAlpha = alpha;
    g.translate(W / 2 + dx, H / 2);
    const z = c.zoom + p * 0.12;
    g.scale(z, z);
    g.filter = c.filter;
    if (v) {
      const k = Math.max(W / v.videoWidth, H / v.videoHeight);
      g.drawImage(
        v,
        (-v.videoWidth * k) / 2,
        (-v.videoHeight * k) / 2,
        v.videoWidth * k,
        v.videoHeight * k,
      );
    } else {
      // fallback scene when no clips are installed
      g.fillStyle = `hsl(${c.hue},45%,22%)`;
      g.fillRect(-W / 2, -H / 2, W, H);
      for (let i = 0; i < 24; i++) {
        const x = ((i * 97 + c.hue) % W) - W / 2,
          h = 40 + ((i * 53 + c.hue) % 150);
        g.fillStyle = `hsl(${c.hue},30%,${6 + (i % 4) * 3}%)`;
        g.fillRect(x - p * (10 + (i % 3) * 20), H / 2 - h, 50, h);
      }
    }
    g.restore();
  }
  function caption(g, text, anim, p, font) {
    const e = Math.min(1, p * 2.5);
    g.save();
    g.translate(W / 2, H / 2);
    g.textAlign = "center";
    g.textBaseline = "middle";
    g.fillStyle = "#fff";
    g.shadowColor = "#000";
    g.shadowBlur = 16;
    g.globalAlpha = e;
    if (anim === 1) g.translate(0, (1 - e) * 90);
    if (anim === 2) g.scale(2 - e, 2 - e);
    if (anim === 3) text = text.slice(0, Math.ceil(text.length * e));
    g.font = `bold 46px "${font}"`;
    g.fillText(text, 0, 0, W - 60);
    g.restore();
  }
  function frame(g, spec, videos, t) {
    const n = spec.clips.length,
      part = LEN / n,
      i = Math.min(n - 1, Math.floor(t / part)),
      p = (t - i * part) / part;
    g.fillStyle = "#000";
    g.fillRect(0, 0, W, H);
    const mix = i > 0 ? Math.min(1, (p * part) / 0.5) : 1;
    if (mix < 1)
      scene(
        g,
        spec.clips[i - 1],
        videos[i - 1],
        1,
        spec.transition === 2 ? 1 - mix : 1,
        spec.transition === 1 ? -mix * W : 0,
      );
    scene(
      g,
      spec.clips[i],
      videos[i],
      p,
      spec.transition === 1 ? 1 : mix,
      spec.transition === 1 ? (1 - mix) * W : 0,
    );
    const c = Math.min(2, Math.floor(t / (LEN / 3)));
    caption(
      g,
      spec.captions[c],
      spec.anims[c],
      (t % (LEN / 3)) / (LEN / 3),
      spec.font,
    );
  }
  function music(spec) {
    const a = new AudioContext();
    const tone = (f, at, dur, type, vol) => {
      const o = a.createOscillator(),
        v = a.createGain();
      o.type = type;
      o.frequency.value = f;
      v.gain.setValueAtTime(vol, at);
      v.gain.exponentialRampToValueAtTime(0.001, at + dur);
      o.connect(v).connect(a.destination);
      o.start(at);
      o.stop(at + dur);
    };
    for (let i = 0; i * spec.beat < LEN; i++) {
      const at = a.currentTime + i * spec.beat;
      tone(spec.notes[i % 16], at, spec.beat, spec.wave, 0.08);
      if (i % 4 === 0) tone(55, at, 0.4, "sine", 0.3);
    }
    tone(40, a.currentTime + (LEN * 2) / 3, 2, "sawtooth", 0.25);
    return a;
  }
  async function mount(box, id) {
    const loading =
      '<div class="text-center py-5" role="status"><div class="spinner-border"></div><p class="mt-2">Loading the trailer. This can take several minutes.</p></div>';
    const unavailable = () => {
      box.innerHTML =
        '<div class="alert alert-secondary" role="alert">The trailer is unavailable</div>';
    };
    box.innerHTML = loading;
    try {
      let method = "POST",
        job,
        errors = 0;
      do {
        if (job) await new Promise((r) => setTimeout(r, 5000));
        if (!box.isConnected) return;
        try {
          const r = await fetch("/api/videos/" + id, { method });
          if (!r.ok) throw new Error();
          job = await r.json();
          errors = 0;
          method = "GET";
        } catch (e) {
          if (++errors > 3) throw e;
          job = { status: "generating" };
        }
      } while (
        job.status === "generating" ||
        (job.status === "none" && (method = "POST"))
      );
      if (job.status !== "completed") {
        console.warn("Trailer failed:", job.error);
        return unavailable();
      }
    } catch {
      return unavailable();
    }
    box.innerHTML =
      '<canvas width="640" height="360" class="w-100 rounded"></canvas><button type="button" class="btn btn-primary mt-2" disabled>▶</button>';
    const [canvas, button] = box.children,
      g = canvas.getContext("2d");
    const res = await fetch("/api/trailers/" + id);
    if (!res.ok) return unavailable();
    const spec = await res.json(),
      videos = await Promise.all(spec.clips.map(video));
    const freeze = () =>
      frame(
        g,
        {
          ...spec,
          captions: Array(3).fill(spec.captions[2]),
          anims: [0, 0, 0],
        },
        videos,
        1.5,
      );
    freeze();
    button.disabled = false;
    if (videos.some((v) => !v)) return unavailable();
    button.onclick = () => {
      stopCurrent();
      const audio = music(spec);
      let current = -1,
        raf,
        begin;
      const stop = () => {
        cancelAnimationFrame(raf);
        videos.forEach((v) => v?.pause());
        audio.close();
        freeze();
        stopCurrent = () => {};
      };
      const tick = (now) => {
        begin ??= now;
        const t = (now - begin) / 1000;
        if (t >= LEN || !canvas.isConnected) return stop();
        const i = Math.floor(t / (LEN / spec.clips.length));
        if (i !== current && videos[i]) {
          videos[i].playbackRate = spec.clips[i].speed;
          videos[i].play().catch(() => {});
        }
        current = i;
        frame(g, spec, videos, t);
        raf = requestAnimationFrame(tick);
      };
      stopCurrent = stop;
      raf = requestAnimationFrame(tick);
    };
  }
  return { mount, stop: () => stopCurrent() };
})();
