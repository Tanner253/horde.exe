"""Turns raw/<key>.wav into the command voice: a calm field AI over a clean radio.

    python -I process.py <outDir>
Band-limited like a headset, lightly doubled so it does not sound like a desktop reader, gently compressed,
a soft squelch before and after, and well under full scale so it sits beneath the fight.
"""
import os, sys, wave
import numpy as np
from scipy import signal

here = os.path.dirname(os.path.abspath(__file__))
out = sys.argv[1]
R = 22050


def read(p):
    with wave.open(p) as w:
        a = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64) / 32768
    return a


def write(p, a):
    a = np.clip(a, -1, 1)
    with wave.open(p, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((a * 32767).astype(np.int16).tobytes())


def squelch(n, seed):
    rng = np.random.default_rng(seed)
    t = np.arange(n) / R
    x = rng.standard_normal(n) * np.exp(-t * 60)
    b, a = signal.butter(2, [1800 / (R / 2), 4200 / (R / 2)], 'band')
    return signal.lfilter(b, a, x) * 0.05


for f in sorted(os.listdir(os.path.join(here, 'raw'))):
    if not f.endswith('.wav'): continue
    x = read(os.path.join(here, 'raw', f))
    nz = np.nonzero(np.abs(x) > 0.01)[0]
    x = x[max(0, nz[0] - 200): nz[-1] + 800]
    # a slightly lower, fuller voice than the reader's
    x = signal.resample(x, int(len(x) * 1.06))
    # doubled a few milliseconds late and a little detuned, for a synthetic but not cheap edge
    d = int(0.011 * R)
    y = x.copy()
    y[d:] += 0.35 * signal.resample(x, int(len(x) * 1.004))[:len(x) - d]
    b, a = signal.butter(2, [260 / (R / 2), 5200 / (R / 2)], 'band')
    y = signal.lfilter(b, a, y)
    # presence lift
    b2, a2 = signal.butter(1, 2400 / (R / 2), 'high')
    y = y + 0.35 * signal.lfilter(b2, a2, y)
    # soft compression
    y = np.tanh(y * 2.2) / np.tanh(2.2)
    y = y / max(1e-6, np.max(np.abs(y))) * 0.55
    pad = int(0.06 * R)
    y = np.concatenate([np.zeros(pad // 2), squelch(pad, 1), y, squelch(pad, 2), np.zeros(pad // 2)])
    fade = int(0.01 * R)
    y[:fade] *= np.linspace(0, 1, fade); y[-fade:] *= np.linspace(1, 0, fade)
    write(os.path.join(out, f), y)
print('processed')
