"""Synthesises every sound of the creatures.   python make_sounds.py <output folder>"""
import os
import sys
import wave

import numpy as np

OUT, RATE = sys.argv[1], 32000
rng = np.random.default_rng(11)


def line(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(n, low, high):
    """Noise limited to a frequency band with soft edges."""
    f = np.fft.rfftfreq(n, 1 / RATE)
    s = np.fft.rfft(rng.standard_normal(n))
    s *= 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    x = np.fft.irfft(s, n)
    return x / (np.abs(x).max() + 1e-9)


def sweep_noise(t, start, end, width=0.5, steps=24):
    """Noise whose band moves: whooshes and breath."""
    n, out = len(t), np.zeros(len(t))
    for k in range(steps):
        c = start * (end / start) ** (k / (steps - 1))
        out += noise(n, c * (1 - width / 2), c * (1 + width / 2)) * np.exp(-((t / t[-1] * (steps - 1) - k) / 1.1) ** 2)
    return out / np.abs(out).max()


def modes(t, base, ratios, decays, gains, bend=0.0):
    """Struck object: a sum of ringing partials."""
    return sum(g * np.sin(2 * np.pi * base * r * (t + bend * (np.exp(-t * 18) - 1) / -18)) * np.exp(-t / d) for r, d, g in zip(ratios, decays, gains))


def tone(t, freq, shape=0.0):
    """Tone along a frequency curve; shape adds overtones like a throat."""
    phase = 2 * np.pi * np.cumsum(np.broadcast_to(freq, t.shape)) / RATE
    return np.sin(phase + shape * np.sin(phase) + shape * 0.6 * np.sin(2 * phase + 0.7))


def env(t, attack, hold, release):
    return np.clip(t / attack, 0, 1) * np.where(t < attack + hold, 1, np.exp(-(t - attack - hold) / release))


def echo(x, delays, tail):
    out = np.concatenate([x, np.zeros(int(tail * RATE))])
    for d, g in delays:
        k = int(d * RATE)
        out[k:k + len(x)] += x * g
    return out


def thump(t, start, end, decay):
    return np.sin(2 * np.pi * np.cumsum(end + (start - end) * np.exp(-t * 28)) / RATE) * np.exp(-t / decay)


def growl(t, base, shape, rough, breath):
    wobble = 1 + 0.05 * np.sin(2 * np.pi * 5.3 * t) + 0.09 * noise(len(t), 1, 18)
    voice = tone(t, base * wobble, 2.6) * (0.65 + 0.35 * np.sin(2 * np.pi * rough * t + 1.4 * noise(len(t), 2, 20)))
    return (voice + breath * noise(len(t), np.mean(base) * 4, np.mean(base) * 22) * (0.6 + 0.4 * voice)) * shape


def save(name, x, peak=0.8):
    x = np.tanh(1.3 * x / (np.abs(x).max() + 1e-9))
    fade = min(len(x) // 4, int(0.03 * RATE))
    x[-fade:] *= np.linspace(1, 0, fade)
    x[:24] *= np.linspace(0, 1, 24)
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, "snd_%s.wav" % name), "wb") as f:
        f.setnchannels(1), f.setsampwidth(2), f.setframerate(RATE)
        f.writeframes((x * 32767).astype("<i2").tobytes())


BELL = ((0.5, 1.0, 1.19, 1.5, 2.0, 2.51, 2.66, 3.01, 4.1), (3.2, 2.6, 1.9, 1.5, 1.2, 0.7, 0.6, 0.45, 0.25), (0.5, 0.75, 0.55, 0.35, 0.6, 0.3, 0.25, 0.22, 0.12))

# --- being hit
t = line(0.28)
save("hit_clay", modes(t, 620, (1, 1.62, 2.41, 3.3), (0.05, 0.04, 0.025, 0.015), (1, 0.6, 0.45, 0.3)) + 0.5 * noise(len(t), 900, 6000) * np.exp(-t / 0.012), 0.6)
save("hit_wood", modes(t, 310, (1, 2.57, 4.1), (0.05, 0.03, 0.015), (1, 0.55, 0.3)) + 0.45 * noise(len(t), 500, 3500) * np.exp(-t / 0.014), 0.6)
save("hit_gourd", modes(t, 170, (1, 1.9, 2.8), (0.07, 0.04, 0.02), (1, 0.5, 0.25), 0.35) + 0.5 * noise(len(t), 250, 1800) * np.exp(-t / 0.022), 0.6)
save("hit_ink", tone(t, 240 + 420 * np.exp(-t * 26), 0.7) * np.exp(-t / 0.05) + 0.7 * noise(len(t), 600, 3800) * np.exp(-t / 0.045) * (0.5 + 0.5 * np.sin(2 * np.pi * 37 * t)), 0.55)
save("hit_ice", modes(t, 1750, (1, 1.47, 2.09, 2.9), (0.09, 0.07, 0.05, 0.03), (0.8, 0.6, 0.5, 0.3)) + 0.4 * noise(len(t), 3000, 11000) * np.exp(-t / 0.02), 0.45)
save("hit_rock", modes(t, 135, (1, 1.8, 3.1), (0.06, 0.04, 0.02), (1, 0.6, 0.4)) + 0.9 * noise(len(t), 300, 2600) * np.exp(-t / 0.03), 0.65)
t = line(0.45)
save("hit_void", tone(t, 520 - 330 * t / t[-1], 1.5) * np.exp(-t / 0.10) * 0.7 + 0.5 * noise(len(t), 1500, 7000) * np.exp(-t / 0.03), 0.5)
t = line(0.9)
save("hit_bell", modes(t, 330, BELL[0], np.array(BELL[1]) * 0.12, BELL[2]) + 0.3 * noise(len(t), 1500, 7000) * np.exp(-t / 0.01), 0.55)

# --- their own attacks
t = line(0.34)
save("swing", sweep_noise(t, 380, 1500) * np.sin(np.pi * np.clip(t / 0.30, 0, 1)) ** 1.6, 0.45)
t = line(0.62)
save("swing_big", (sweep_noise(t, 130, 620, 0.7) + 0.5 * thump(t, 95, 50, 0.2)) * np.sin(np.pi * np.clip(t / 0.55, 0, 1)) ** 1.5, 0.65)
t = line(0.30)
save("stab", sweep_noise(t, 2600, 6400) * np.exp(-((t - 0.05) / 0.035) ** 2) + modes(np.maximum(t - 0.05, 0), 2900, (1, 1.51, 2.3), (0.06, 0.05, 0.03), (0.4, 0.3, 0.2)) * (t > 0.05), 0.4)
save("bite", sum(np.where(t > d, 1, 0) * modes(np.maximum(t - d, 0), f, (1, 2.2, 3.7), (0.02, 0.014, 0.01), (1, 0.6, 0.4)) for d, f in ((0.0, 520), (0.055, 430))) + 0.3 * noise(len(t), 800, 5000) * np.exp(-t / 0.05), 0.5)
t = line(0.40)
save("spit", tone(t, 180 + 700 * np.exp(-((t - 0.04) / 0.05) ** 2), 1.0) * np.exp(-t / 0.07) + 0.8 * sweep_noise(t, 2600, 700) * np.exp(-t / 0.09), 0.5)
save("splash", noise(len(t), 350, 4200) * np.exp(-t / 0.08) * (0.6 + 0.4 * noise(len(t), 15, 60)) + 0.5 * tone(t, 300 - 180 * t / t[-1], 0.4) * np.exp(-t / 0.05), 0.5)
t = line(1.0)
save("slam", thump(t, 150, 38, 0.24) * 1.3 + 0.8 * noise(len(t), 60, 900) * np.exp(-t / 0.12) + 0.25 * noise(len(t), 900, 5000) * np.exp(-t / 0.05), 0.9)
t = line(0.7)
save("step", thump(t, 90, 34, 0.13) + 0.45 * noise(len(t), 50, 420) * np.exp(-t / 0.09), 0.55)
t = line(2.6)
save("toll", modes(t, 147, BELL[0], np.array(BELL[1]) * 0.55, BELL[2]) + 0.5 * noise(len(t), 700, 4000) * np.exp(-t / 0.012) + 0.7 * thump(t, 110, 55, 0.12), 0.85)
t = line(0.55)
save("tongue", tone(t, 140 + 460 * np.sin(np.pi * np.clip(t / 0.4, 0, 1)), 1.3) * env(t, 0.02, 0.18, 0.06) + 0.7 * noise(len(t), 1800, 7000) * np.exp(-((t - 0.17) / 0.02) ** 2), 0.6)
t = line(0.9)
save("clap", (noise(len(t), 500, 5200) * np.exp(-t / 0.035) + thump(t, 210, 60, 0.12)) + 0.35 * tone(t, 90 + 60 * np.exp(-t * 6), 2) * np.exp(-t / 0.3), 0.85)

# --- abilities
t = line(0.9)
save("fuse", noise(len(t), 2500, 9000) * (0.45 + 0.55 * t / t[-1]) * (0.6 + 0.4 * noise(len(t), 20, 90)) + 0.5 * tone(t, 300 + 900 * (t / t[-1]) ** 2, 0.6) * (t / t[-1]) ** 2, 0.45)
t = line(1.5)
save("explode", echo(thump(t, 190, 30, 0.34) * 1.4 + noise(len(t), 40, 2400) * np.exp(-t / 0.20) + 0.5 * noise(len(t), 1200, 8000) * np.exp(-t / 0.05), ((0.11, 0.25), (0.23, 0.14)), 0.3), 0.95)
t = line(1.5)
save("mend", sum(np.where(t > d, 1, 0) * modes(np.maximum(t - d, 0), f, (1, 2.0, 3.01, 5.2), (0.5, 0.3, 0.16, 0.06), (1, 0.35, 0.2, 0.12)) for d, f in ((0, 523), (0.10, 659), (0.20, 784), (0.32, 1047), (0.44, 1319))) + 0.12 * sweep_noise(t, 1500, 7000) * np.exp(-t / 0.5), 0.5)
t = line(1.1)
save("curse", tone(t, 330 - 210 * (t / t[-1]) ** 0.6, 1.8) * env(t, 0.05, 0.45, 0.18) * (0.6 + 0.4 * np.sin(2 * np.pi * 13 * t)) + 0.5 * noise(len(t), 2400, 6500) * (np.sin(2 * np.pi * 9 * t) > 0) * env(t, 0.02, 0.5, 0.1), 0.5)
t = line(1.6)
save("roots", (noise(len(t), 90, 1400) * (noise(len(t), 12, 50) > 0.05) + 0.9 * thump(t, 120, 36, 0.4) + 0.5 * sum((t > d) * modes(np.maximum(t - d, 0), 260 + 90 * (i % 3), (1, 2.6), (0.03, 0.02), (1, 0.5)) for i, d in enumerate(np.linspace(0.02, 0.7, 11)))) * env(t, 0.004, 0.5, 0.3), 0.85)
t = line(1.8)
save("freeze", sum((t > d) * g * modes(np.maximum(t - d, 0), f, (1, 1.47, 2.09), (0.28, 0.2, 0.12), (1, 0.6, 0.4)) for d, f, g in zip(np.sort(rng.uniform(0, 0.7, 16)), rng.uniform(1300, 4200, 16), rng.uniform(0.3, 0.8, 16))) + 0.9 * sweep_noise(t, 5200, 700, 0.9) * np.exp(-t / 0.4) + 0.7 * thump(t, 130, 42, 0.25), 0.7)
t = line(1.9)
save("erupt", (noise(len(t), 28, 700) * (0.7 + 0.3 * noise(len(t), 6, 30)) + 0.8 * tone(t, 44 + 8 * noise(len(t), 1, 8), 1.6)) * env(t, 0.12, 0.8, 0.35) + 0.35 * noise(len(t), 900, 5200) * env(t, 0.25, 0.5, 0.3), 0.85)
t = line(1.4)
save("fall", sweep_noise(t, 2600, 380, 0.5) * (t / t[-1]) ** 1.3 + 0.4 * tone(t, 900 * (0.28 ** (t / t[-1])), 0.5) * (t / t[-1]) ** 1.5, 0.45)
t = line(1.5)
save("tear", tone(t, 70 + 340 * np.exp(-((t - 0.45) / 0.22) ** 2), 2.4) * env(t, 0.25, 0.4, 0.25) + 0.7 * sweep_noise(t, 500, 6800, 0.7) * np.sin(np.pi * np.clip(t / 0.9, 0, 1)) ** 2, 0.7)
t = line(0.8)
save("pop", tone(t, 260 + 600 * (1 - np.exp(-t * 16)), 0.6) * np.exp(-t / 0.07) + 0.35 * noise(len(t), 400, 3000) * np.exp(-t / 0.05), 0.45)

# --- voices of the bosses: arrival and end
t = line(2.4)
bow = np.sin(np.pi * np.clip(t / 2.3, 0, 1)) ** 0.7
save("roar_hollowhorn", echo(growl(t, 98 + 70 * np.exp(-((t - 0.8) / 0.5) ** 2), bow, 23, 0.4) + 0.4 * tone(t, 294 + 200 * np.exp(-((t - 0.8) / 0.5) ** 2), 1.1) * bow, ((0.19, 0.3), (0.41, 0.16)), 0.5), 0.9)
save("roar_rime", echo(growl(t, 150 - 55 * t / t[-1], bow, 41, 0.7) + 0.5 * tone(t, 1180 - 480 * t / t[-1] + 60 * np.sin(2 * np.pi * 7 * t), 0.7) * bow ** 2, ((0.17, 0.3), (0.37, 0.18)), 0.5), 0.85)
save("roar_caldera", echo(growl(t, 52 + 16 * np.exp(-((t - 0.5) / 0.3) ** 2), np.maximum(np.sin(2 * np.pi * 0.85 * t), 0) ** 0.5 * bow, 29, 0.5) + 0.5 * noise(len(t), 30, 260) * bow, ((0.21, 0.28),), 0.4), 0.95)
t = line(2.8)
bow = np.sin(np.pi * np.clip(t / 2.7, 0, 1)) ** 1.1
save("roar_eclipse", echo((tone(t, 73.4, 1.4) + tone(t, 77.8, 1.2) + 0.7 * tone(t, 110.6, 1) + 0.35 * tone(t, 466 + 9 * np.sin(2 * np.pi * 4 * t), 0.4) + 0.25 * tone(t, 494, 0.3)) * bow + 0.3 * sweep_noise(t, 300, 4200, 0.6) * bow ** 2, ((0.23, 0.35), (0.49, 0.2)), 0.6), 0.8)
t = line(2.2)
save("die_boss", echo(growl(t, 105 * 0.42 ** (t / t[-1]), np.exp(-t / 1.0) * np.clip(t / 0.05, 0, 1), 19, 0.5) + 1.1 * np.where(t > 1.15, 1, 0) * thump(np.maximum(t - 1.15, 0), 120, 32, 0.3), ((0.2, 0.25),), 0.4), 0.9)

files = [f for f in sorted(os.listdir(OUT)) if f.startswith("snd_")]
print(len(files), "sounds,", sum(os.path.getsize(os.path.join(OUT, f)) for f in files) // 1024, "KB")
