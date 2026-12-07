"""The sergeant: gideon/<key>.wav, trimmed, with a light field-radio edge, into the game's Announcer folder.

    python process_gideon.py <outDir>
Kept natural: a gentle band limit and a little compression so it cuts through the fight, a short squelch before and
after, and a peak well under full scale so it sits beneath the guns.
"""
import os, sys, wave
import numpy as np
from scipy import signal

here = os.path.dirname(os.path.abspath(__file__))
out = sys.argv[1]
for f in os.listdir(out):
    if f.endswith('.wav'): os.remove(os.path.join(out, f))
for f in sorted(os.listdir(os.path.join(here, 'gideon'))):
    if not f.endswith('.wav'): continue
    with wave.open(os.path.join(here, 'gideon', f)) as w:
        R = w.getframerate(); ch = w.getnchannels()
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64) / 32768
    if ch > 1: x = x.reshape(-1, ch).mean(1)
    env = np.convolve(np.abs(x), np.ones(int(0.02 * R)) / int(0.02 * R), 'same')
    on = np.nonzero(env > 0.02 * env.max())[0]
    x = x[max(0, on[0] - int(0.04 * R)): on[-1] + int(0.12 * R)]
    b, a = signal.butter(2, [150 / (R / 2), 7000 / (R / 2)], 'band')
    y = signal.lfilter(b, a, x)
    b2, a2 = signal.butter(1, 2000 / (R / 2), 'high')
    y = y + 0.2 * signal.lfilter(b2, a2, y)
    y = np.tanh(y / np.max(np.abs(y)) * 1.6) / np.tanh(1.6)
    rng = np.random.default_rng(len(f))
    n = int(0.045 * R); t = np.arange(n) / R
    b3, a3 = signal.butter(2, [1500 / (R / 2), 5000 / (R / 2)], 'band')
    sq = signal.lfilter(b3, a3, rng.standard_normal(n)) * np.exp(-t * 70) * 0.06
    y = np.concatenate([sq, y * 0.72, sq[::-1] * 0.7])
    fade = int(0.008 * R); y[:fade] *= np.linspace(0, 1, fade); y[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(os.path.join(out, f), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype(np.int16).tobytes())
print('processed', len(os.listdir(out)))
