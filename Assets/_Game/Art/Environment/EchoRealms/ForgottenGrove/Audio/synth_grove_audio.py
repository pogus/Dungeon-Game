"""B5b-2 Forgotten Grove audio, synthesised from seeded noise and sines (no samples, so CC0 by construction).
Run: py synth_grove_audio.py   (numpy only). Writes the WAVs next to this file.
Loops are filtered in the frequency domain over the whole loop length (circular), and every modulation curve is
periodic over the loop, so the loops are seamless without a crossfade.
No birdsong anywhere (brief: wind, leaves, stream; birds none or very sparse -> none)."""
import os, wave
import numpy as np

SR = 44100
OUT = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(20261204)


def shaped_noise(n, lo, hi, tilt=0.0, ch=1):
    """Circular band-limited noise: |H(f)| = band(lo..hi) * f^-tilt."""
    out = []
    for _ in range(ch):
        spec = np.fft.rfft(rng.standard_normal(n))
        f = np.fft.rfftfreq(n, 1 / SR)
        f[0] = 1
        band = 1 / (1 + (lo / f) ** 4) / (1 + (f / hi) ** 4)
        spec *= band * f ** -tilt
        x = np.fft.irfft(spec, n)
        out.append(x / np.max(np.abs(x)))
    return np.array(out)


def periodic_curve(n, cycles, seed):
    """Smooth random curve that is periodic over n samples (sum of integer-cycle sines), range ~0..1."""
    r = np.random.default_rng(seed)
    t = np.arange(n) / n
    c = np.zeros(n)
    for k in cycles:
        c += r.uniform(.4, 1) / k ** .5 * np.sin(2 * np.pi * k * t + r.uniform(0, 2 * np.pi))
    c -= c.min(); c /= c.max()
    return c


def write(name, x, peak_db=-3.0):
    x = np.atleast_2d(x)
    x = x / np.max(np.abs(x)) * 10 ** (peak_db / 20)
    data = (np.clip(x.T, -1, 1) * 32767).astype('<i2')
    with wave.open(os.path.join(OUT, name), 'wb') as w:
        w.setnchannels(x.shape[0]); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data.tobytes())
    print(name, x.shape, f"{x.shape[1] / SR:.2f}s")


def env(n, a, r):
    e = np.ones(n)
    ia, ir = int(a * SR), int(r * SR)
    if ia: e[:ia] = np.linspace(0, 1, ia) ** 2
    if ir: e[-ir:] = np.linspace(1, 0, ir) ** 2
    return e


# 1. Wind + leaves bed: 30 s stereo loop.
n = 30 * SR
wind = shaped_noise(n, 40, 700, tilt=0.6, ch=2)
gust = periodic_curve(n, [1, 2, 3, 5, 7], 11)              # slow swells (0.03-0.23 Hz)
wind *= 0.45 + 0.55 * gust
leaves = shaped_noise(n, 2200, 9000, ch=2)
flutter = periodic_curve(n, list(range(180, 420, 23)), 12)   # 6-14 Hz rustle grain
leaves *= (gust ** 2) * (0.35 + 0.65 * flutter) * 0.32
write("grove_wind_leaves_loop.wav", wind * 0.9 + leaves, -8)

# 2. Stream: 20 s mono loop, broadband water + small bubble chirps (wrapped circularly).
n = 20 * SR
water = shaped_noise(n, 250, 3200, tilt=0.3)[0] * (0.75 + 0.25 * periodic_curve(n, [3, 5, 8, 13], 21))
bub = np.zeros(n)
for _ in range(int(20 * 22)):
    t0 = rng.integers(0, n); dur = rng.uniform(.015, .045); m = int(dur * SR)
    tt = np.arange(m) / SR
    f0 = rng.uniform(380, 1100)
    chirp = np.sin(2 * np.pi * (f0 * tt + 0.5 * f0 * 3.0 * tt ** 2)) * np.exp(-tt / (dur / 3))
    idx = (t0 + np.arange(m)) % n
    bub[idx] += chirp * rng.uniform(.2, .6)
write("grove_stream_loop.wav", water * 0.8 + bub * 0.35, -6)

# 3. Survey plate press: low stone thump + grit.
n = int(0.6 * SR); tt = np.arange(n) / SR
thump = np.sin(2 * np.pi * (85 - 25 * tt) * tt) * np.exp(-tt / 0.09)
grit = shaped_noise(n, 300, 2200)[0] * np.exp(-tt / 0.05)
write("survey_plate_press.wav", thump + 0.5 * grit, -4)

# 4. Reveal ripple: soft airy swell with a low detuned hum (2.6 s), slow attack/release (no transient).
n = int(2.6 * SR); tt = np.arange(n) / SR
air = shaped_noise(n, 500, 4000)[0]
hum = np.sin(2 * np.pi * 110 * tt) + 0.6 * np.sin(2 * np.pi * 164.5 * tt)
write("survey_reveal_ripple.wav", (0.5 * air + 0.5 * hum) * env(n, 0.7, 1.4), -12)

# 5. Shrine latch: drawn bolt (scrape) then a clunk at 0.16 s.
n = int(0.6 * SR); tt = np.arange(n) / SR
scrape = shaped_noise(n, 900, 5000)[0] * ((tt < 0.16) * np.sin(np.clip(tt / 0.16, 0, 1) * np.pi))
k = np.clip(tt - 0.16, 0, None)
clunk = (np.sin(2 * np.pi * 140 * k) * np.exp(-k / 0.05) + 0.6 * shaped_noise(n, 200, 1800)[0] * np.exp(-k / 0.03)) * (tt >= 0.16)
write("shrine_latch.wav", 0.4 * scrape + clunk, -4)

# 6. Slab sinking: 3.6 s stone grind (stick-slip amplitude), settles with a soft thud at 3.25 s.
n = int(3.6 * SR); tt = np.arange(n) / SR
grind = shaped_noise(n, 70, 900, tilt=0.4)[0]
stick = 0.55 + 0.45 * np.abs(np.sin(2 * np.pi * 7.3 * tt + 2 * np.sin(2 * np.pi * 1.1 * tt)))
genv = np.clip(tt / 0.25, 0, 1) * np.clip((3.25 - tt) / 0.5, 0, 1)
k = np.clip(tt - 3.25, 0, None)
thud = np.sin(2 * np.pi * (70 - 20 * k) * k) * np.exp(-k / 0.1) * (tt >= 3.25)
write("shrine_slab_sink.wav", grind * stick * genv * 0.8 + thud, -4)
