# Trims the generated death screams to their first burst, fades them out and writes mono 22 kHz wavs.
import soundfile as sf, numpy as np, glob, os
from scipy.signal import butter, sosfilt, resample_poly
src = os.path.join(os.path.dirname(__file__), 'scream')
dst = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'Audio', 'Scream')
for f in sorted(glob.glob(os.path.join(src, 'scream*.mp3'))):
    d, sr = sf.read(f)
    if d.ndim > 1: d = d.mean(1)
    win = int(sr * 0.02)
    env = np.array([np.sqrt(np.mean(d[i:i + win] ** 2)) for i in range(0, len(d) - win, win)])
    loud = env > env.max() * 0.12
    start = max(0, np.argmax(loud) - 2)
    # end: the first gap of 150 ms after at least 0.4 s of voice, or 1.5 s
    end = len(env); quiet = 0
    for k in range(start, len(env)):
        quiet = quiet + 1 if not loud[k] else 0
        if (k - start) * 0.02 > 0.4 and quiet >= 8: end = k - quiet + 4; break
    end = min(end, start + int(1.5 / 0.02))
    x = d[start * win:end * win].copy()
    fade = min(len(x) // 3, int(sr * 0.22))
    x[-fade:] *= np.linspace(1, 0, fade) ** 1.5
    x[:int(sr * 0.01)] *= np.linspace(0, 1, int(sr * 0.01))
    x = sosfilt(butter(2, 120, 'hp', fs=sr, output='sos'), x)
    x = resample_poly(x, 1, 2)
    x *= 0.9 / np.abs(x).max()
    name = os.path.splitext(os.path.basename(f))[0]
    sf.write(os.path.join(dst, name + '.wav'), x.astype(np.float32), sr // 2, subtype='PCM_16')
    print(name, round(len(x) / (sr / 2), 2), 's')
