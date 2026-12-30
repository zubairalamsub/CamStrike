"""
Makes every CamStrike sound from scratch (no recordings) and writes WAV files to Assets/Resources/Sounds.

Guns are built the way a real shot is: a pressure wave, a supersonic crack for the fast rounds, a gas roar whose
bass lasts longer than its treble, the gun's own moving metal, then echoes from the ground, walls and distance.
Each gun has several takes so rapid fire does not repeat.

    python Tools/make_sounds.py            (needs only numpy)

To use a real recording instead, put it in the same folder under the same name.
"""
import os, sys, wave
import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "Sounds")


# ------------------------------------------------------------------ building blocks

def T(sec): return np.arange(int(sec * SR)) / SR


def band(x, lo, hi, order=3):
    """Smooth band-pass of a noise bed (applied before any envelope, so onsets stay sharp)."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.ones_like(f)
    if lo: g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    if hi: g *= 1 / np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x) * g, n)


def noise(rng, n, lo=None, hi=None):
    x = band(rng.standard_normal(n), lo, hi)
    return x / (np.sqrt(np.mean(x ** 2)) + 1e-12)


def lowpass(x, hz):
    a = 1 - np.exp(-2 * np.pi * hz / SR)
    y, s = np.empty_like(x), 0.0
    for i, v in enumerate(x):
        s += a * (v - s)
        y[i] = s
    return y


def highpass(x, hz):
    return x - lowpass(x, hz)


def add(dst, src, at, gain=1.0):
    i = int(at * SR)
    m = min(len(src), len(dst) - i)
    if m > 0: dst[i:i + m] += src[:m] * gain


def convolve(x, h):
    n = len(x) + len(h) - 1
    size = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(h, size), size)[:n]


def fade(x, out=0.03):
    n = min(int(out * SR), x.shape[0])
    ramp = 0.5 + 0.5 * np.cos(np.linspace(0, np.pi, n))
    x = x.copy()
    x[-n:] *= ramp if x.ndim == 1 else ramp[:, None]
    return x


def save(name, x, peak=0.95):
    x = np.asarray(x, dtype=float)
    x = x - x.mean(axis=0)
    x = fade(x)
    x = x / (np.abs(x).max() + 1e-12) * peak
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1 if x.ndim == 1 else x.shape[1])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


# ------------------------------------------------------------------ space

def space(rng, length, early, bands, slap=()):
    """Stereo echo pattern. early: (delay s, gain); bands: (lo, hi, decay s, gain); slap: distant returns."""
    n = int(length * SR)
    h = np.zeros((n, 2))
    for d, g in early:
        for c in range(2):
            i = int(d * (1 + rng.uniform(-0.12, 0.12)) * SR)
            k = np.exp(-np.arange(60) / rng.uniform(4, 14))
            m = min(60, n - i)
            if m > 0: h[i:i + m, c] += k[:m] * g * rng.choice([-1, 1]) / k.sum()
    t = np.arange(n) / SR
    onset = np.clip(t / 0.018, 0, 1) ** 1.5
    for lo, hi, decay, g in bands:
        for c in range(2):
            h[:, c] += noise(rng, n, lo, hi) * np.exp(-t / decay) * onset * g / np.sqrt(decay * SR)
    for d, g, hi in slap:
        for c in range(2):
            m = int(0.16 * SR)
            i = int((d + rng.uniform(-0.01, 0.01)) * SR)
            e = noise(rng, m, 90, hi) * np.exp(-np.arange(m) / SR / 0.05) * np.clip(np.arange(m) / SR / 0.006, 0, 1)
            m = min(m, n - i)
            if m > 0: h[i:i + m, c] += e[:m] * g / np.sqrt(0.05 * SR)
    return h


def place(dry, h, wet):
    L, R = convolve(dry, h[:, 0]), convolve(dry, h[:, 1])
    out = np.stack([L, R], 1) * wet
    out[:len(dry)] += dry[:, None]
    return out


# ------------------------------------------------------------------ guns

def blast(rng, length, positive_ms, crack, bands, drive):
    """The shot itself, dry and mono."""
    t = T(length)
    x = np.zeros_like(t)
    # Friedlander pressure wave: a sudden rise, a fast fall, then a longer suction phase
    p = positive_ms / 1000 * rng.uniform(0.92, 1.08)
    x += (1 - t / p) * np.exp(-1.1 * t / p) * 3.2
    # its reflection off the ground a moment later
    d = int(rng.uniform(0.0028, 0.0042) * SR)
    x[d:] += x[:-d] * -0.45
    if crack:  # N-shaped shock of a supersonic round, just ahead of the blast
        m = int(0.00035 * SR)
        add(x, np.linspace(1, -1, m), 0.0, crack)
        add(x, highpass(noise(rng, int(0.012 * SR), 2500, None) * np.exp(-T(0.012)[:int(0.012 * SR)] / 0.0022), 2500), 0.0002, crack * 0.5)
    for lo, hi, decay, g in bands:
        att = np.clip(t / 0.0006, 0, 1)
        wobble = 1 + 0.25 * band(rng.standard_normal(len(t)), None, 60) / 0.05 * 0.05
        x += noise(rng, len(t), lo, hi) * np.exp(-t / (decay * rng.uniform(0.93, 1.07))) * att * g * wobble
    # Close microphones overload on gunfire; that squash is a big part of how a shot sounds on record.
    x = np.tanh(x * drive) + 0.18 * np.tanh(x * drive * 0.35)
    return highpass(x, 45)


def ring(rng, freqs, decay, length):
    """Struck metal: a set of unrelated partials that die at different speeds."""
    t = T(length)
    x = np.zeros_like(t)
    for f in freqs:
        f *= rng.uniform(0.97, 1.03)
        x += np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t / (decay * rng.uniform(0.5, 1.3) * (freqs[0] / f) ** 0.5)) * rng.uniform(0.4, 1.0)
    return x / len(freqs) ** 0.5


def clack(rng, weight=0.5, bright=1.0, decay=0.012, length=0.16, bounces=2):
    """Metal part hitting a stop. weight 0 = small latch, 1 = heavy bolt."""
    base = 2100 - 1350 * weight
    freqs = base * np.array([1.0, 1.47, 2.09, 2.83, 3.71, 5.03])
    x = np.zeros(int(length * SR))
    at, g = 0.0, 1.0
    for _ in range(bounces + 1):
        m = int(0.03 * SR)
        contact = noise(rng, m, 500 + 900 * (1 - weight), 5500 + 5000 * bright) * np.exp(-np.arange(m) / SR / (0.0016 + 0.0030 * weight))
        thud = np.sin(2 * np.pi * (150 + 170 * (1 - weight)) * np.arange(m) / SR) * np.exp(-np.arange(m) / SR / 0.007)
        add(x, contact, at, 0.55 * g)
        add(x, thud, at, (0.25 + 0.75 * weight) * g)
        add(x, ring(rng, freqs, decay, length - at if length > at else 0.01), at, 0.42 * bright * g)
        at += rng.uniform(0.007, 0.017)
        g *= rng.uniform(0.22, 0.42)
    return np.tanh(x * 1.5)


def scrape(rng, length, lo, hi, rise=0.3, grain=90):
    """One part sliding along another: noise with a rough, grainy level."""
    n = int(length * SR)
    t = np.linspace(0, 1, n)
    env = np.clip(t / rise, 0, 1) * np.clip((1 - t) / 0.18, 0, 1)
    rough = np.clip(1 + 0.8 * noise(rng, n, None, grain), 0.05, 3)
    return noise(rng, n, lo, hi) * env * rough * 0.3


def spring(rng, length=0.09, f0=1900, f1=3100):
    t = T(length)
    f = np.linspace(f0, f1, len(t))
    x = np.sin(np.cumsum(2 * np.pi * f / SR)) + 0.5 * np.sin(np.cumsum(2 * np.pi * f * 2.31 / SR))
    return x * np.exp(-t / 0.03) * (1 + 0.4 * noise(rng, len(t), None, 300)) * 0.25


def room(rng, x, tail=0.22, wet=0.30, early=((0.004, 0.5), (0.011, 0.35), (0.019, 0.25))):
    """Close-up handling sounds in an ordinary room."""
    x = np.concatenate([x, np.zeros(int(0.12 * SR))])
    h = space(rng, tail, early, [(250, 1200, tail * 0.24, 0.8), (1200, 6000, tail * 0.15, 0.7)])
    y = place(x, h, wet)
    return y[:int(len(x) + 0.05 * SR)]


GUNS = {
    #            len  wave  crack bands(lo, hi, decay, gain)                                                                         drive wet
    "fire_pistol": dict(bite=2.2, length=0.42, wave=0.55, crack=0.0, drive=1.9, wet=0.55, tail=1.0,
        bands=[(55, 190, .050, .75), (190, 700, .036, 1.0), (700, 2600, .021, 1.0), (2600, 8000, .011, .70), (8000, 16000, .006, .35)],
        early=[(.0065, .40), (.013, .32), (.024, .24), (.041, .17)], decays=[(90, 500, .20, .75), (500, 2500, .15, .75), (2500, 9000, .07, .40)], slap=[(.19, .20, 2600)],
        action=[(.028, .35, .32), (.062, .45, .30)]),
    "fire_shotgun": dict(bite=2.0, length=0.75, wave=1.45, crack=0.0, drive=2.5, wet=0.62, tail=1.7,
        bands=[(38, 150, .135, 1.35), (150, 520, .085, 1.25), (520, 2000, .046, 1.0), (2000, 6500, .022, .65), (6500, 14000, .009, .28)],
        early=[(.007, .42), (.017, .36), (.031, .28), (.052, .20)], decays=[(60, 380, .40, 1.0), (380, 2000, .26, .80), (2000, 7000, .10, .35)], slap=[(.27, .30, 1800)],
        action=[]),
    "fire_rifle": dict(bite=2.6, length=0.40, wave=0.62, crack=2.6, drive=2.3, wet=0.50, tail=1.05,
        bands=[(55, 210, .052, .90), (210, 800, .036, 1.05), (800, 3000, .021, 1.1), (3000, 9000, .011, .90), (9000, 17000, .006, .45)],
        early=[(.006, .38), (.014, .30), (.027, .22), (.046, .16)], decays=[(80, 500, .23, .80), (500, 2800, .16, .75), (2800, 9000, .07, .38)], slap=[(.21, .22, 2400)],
        action=[(.022, .55, .34), (.058, .65, .30)]),
    "fire_sniper": dict(bite=2.4, length=0.95, wave=1.30, crack=3.6, drive=2.8, wet=0.75, tail=2.7,
        bands=[(34, 140, .170, 1.35), (140, 560, .095, 1.20), (560, 2300, .044, 1.1), (2300, 8000, .018, .95), (8000, 17000, .008, .50)],
        early=[(.008, .36), (.021, .32), (.043, .26), (.071, .20)], decays=[(50, 350, .75, 1.10), (350, 1700, .46, .80), (1700, 6000, .15, .30)],
        slap=[(.31, .42, 1700), (.58, .27, 1100), (.93, .16, 700)],
        action=[]),
}


def phone(x, bite):
    """Phone speakers play almost nothing under 250 Hz: trim what they waste, lift the crack that they do play."""
    f = np.fft.rfftfreq(len(x), 1 / SR)
    g = 1 / np.sqrt(1 + (110 / np.maximum(f, 1)) ** 2)
    g = g * (1 + bite * f ** 2 / (f ** 2 + 1300.0 ** 2)) / np.sqrt(1 + (f / 15000) ** 6)
    shape = g if x.ndim == 1 else g[:, None]
    return np.fft.irfft(np.fft.rfft(x, axis=0) * shape, len(x), axis=0)


def gun(name, take):
    g = GUNS[name]
    rng = np.random.default_rng(1000 + 37 * take + 1009 * list(GUNS).index(name))
    dry = blast(rng, g["length"], g["wave"], g["crack"], g["bands"], g["drive"])
    for at, weight, gain in g["action"]:
        add(dry, clack(rng, weight, 0.9, 0.010), at * rng.uniform(0.95, 1.05), gain)
    dry = dry / np.abs(dry).max()
    x = place(dry, space(rng, g["tail"], g["early"], g["decays"], g["slap"]), g["wet"] * 0.42)
    x = phone(x, g["bite"])
    x = np.tanh(x / np.abs(x).max() * 1.9)
    n = len(x)
    x *= np.clip((np.arange(n)[::-1] / SR) / (0.35 * n / SR), 0, 1)[:, None] ** 1.3
    return x[:int((g["length"] * 0.35 + g["tail"]) * SR)]


# ------------------------------------------------------------------ handling (timings follow the gun animations)

def seq(length, *parts):
    x = np.zeros(int(length * SR))
    for at, sig, g in parts: add(x, sig, at, g)
    return x


def mag_out(r): return room(r, seq(0.30, (0, clack(r, .10, 1.0, .006), .45), (.025, scrape(r, .15, 900, 5200, .15), .9), (.16, clack(r, .45, .35, .006), .40)))
def mag_in(r): return room(r, seq(0.34, (0, scrape(r, .085, 800, 4600, .5), .8), (.085, clack(r, .70, .55, .009), 1.0), (.108, clack(r, .15, 1.1, .008), .55)))
def rack(r): return room(r, seq(0.42, (0, scrape(r, .10, 1300, 7000, .3), .8), (.10, clack(r, .50, .9, .011), .70), (.15, spring(r), .5), (.19, clack(r, .75, 1.0, .015), 1.0)))
def shell_in(r): return room(r, seq(0.26, (0, scrape(r, .085, 600, 3600, .5), .7), (.07, spring(r, .05, 1500, 2300), .35), (.092, clack(r, .40, .55, .007), .9), (.118, clack(r, .05, .9, .005), .35)))
def pump(r): return room(r, seq(0.62, (0, scrape(r, .15, 500, 4200, .25), .9), (.145, clack(r, .85, .8, .014, bounces=3), .95), (.215, scrape(r, .16, 600, 4800, .35), .9), (.372, clack(r, .95, .95, .016, bounces=3), 1.0), (.392, clack(r, .20, 1.1, .008), .35)), .26, .34)
def bolt(r): return room(r, seq(0.98, (0, clack(r, .30, 1.0, .010), .45), (.02, scrape(r, .11, 1500, 6500, .4), .35), (.16, scrape(r, .16, 900, 6000, .3), .85), (.318, clack(r, .75, .95, .018), .90), (.42, scrape(r, .18, 900, 6400, .4), .85), (.60, clack(r, .65, .9, .013), .80), (.63, scrape(r, .09, 1500, 6000, .4), .30), (.755, clack(r, .55, 1.0, .015), .95)), .26, .34)
def empty(r): return room(r, seq(0.14, (0, clack(r, .15, 1.0, .007, bounces=1), 1.0), (.012, spring(r, .05, 2600, 3300), .25)))
def switch(r): return room(r, seq(0.34, (0, scrape(r, .20, 350, 2600, .35, 40), .9), (.11, clack(r, .35, .7, .008), .40), (.21, clack(r, .55, .6, .008), .55)))


def casing(r):
    """Brass on a hard floor: bright rings, each bounce sooner and softer."""
    x, at, gap, g = np.zeros(int(0.75 * SR)), 0.0, r.uniform(.12, .16), 1.0
    f = r.uniform(3300, 4200)
    while at < 0.6 and g > 0.04:
        hit = ring(r, f * np.array([1, 1.52, 2.17, 2.74]) * r.uniform(.98, 1.02), .030, .16)
        add(x, hit, at, g)
        m = int(.006 * SR)
        add(x, noise(r, m, 3000, None) * np.exp(-np.arange(m) / SR / .001), at, .5 * g)
        at += gap
        gap *= r.uniform(.55, .72)
        g *= r.uniform(.45, .62)
    return room(r, x, .3, .35)


def hull(r):
    """Plastic shotgun shell on the floor."""
    x, at, gap, g = np.zeros(int(0.6 * SR)), 0.0, r.uniform(.11, .15), 1.0
    while at < 0.45 and g > 0.05:
        t = T(.05)
        f = r.uniform(620, 900)
        add(x, (np.sin(2 * np.pi * f * t) + .6 * np.sin(2 * np.pi * f * 2.4 * t)) * np.exp(-t / .006) + noise(r, len(t), 800, 5000) * np.exp(-t / .002) * .5, at, g)
        at += gap
        gap *= r.uniform(.55, .7)
        g *= r.uniform(.4, .6)
    return room(r, x, .25, .35)


# ------------------------------------------------------------------ people and feedback

def impact(r, low, snap, length=0.20):
    t = T(length)
    f = low * (0.55 + 0.45 * np.exp(-t / .02))
    x = np.sin(np.cumsum(2 * np.pi * f / SR)) * np.exp(-t / .045) * 1.2
    x += noise(r, len(t), 250, 1600) * np.exp(-t / .024) * 1.0
    x += noise(r, len(t), 1500, 7000) * np.exp(-t / .006) * snap
    return np.tanh(x * 1.8)


def hit(r): return room(r, seq(.16, (0, impact(r, 260, 1.6, .14), 1.0), (.001, clack(r, .1, .8, .006, .1, 0), .45)), .12, .15)
def headshot(r):
    x = seq(.45, (0, impact(r, 260, 1.2, .16), .9), (.002, clack(r, .30, 1.2, .030, .3, 1), .75))
    add(x, ring(r, np.array([1850, 2790, 4130, 5480]), .085, .4), .002, .42)
    return room(r, x, .3, .3)
def damage(r):
    x = seq(.40, (0, impact(r, 115, .5, .34), 1.0), (.012, impact(r, 80, .1, .3), .7), (.03, scrape(r, .16, 250, 1800, .1, 40), .5))
    return room(r, x, .16, .2)


def breath(r, length, lo, hi, rise):
    n = int(length * SR)
    t = np.linspace(0, 1, n)
    env = np.minimum(t / rise, 1) * (1 - np.clip((t - rise) / (1 - rise), 0, 1)) ** 1.6
    return (noise(r, n, lo, hi) + .6 * noise(r, n, lo * 2.4, hi * 1.9)) * env * .35


def death(r):
    x = seq(1.35, (0, impact(r, 100, .6, .4), 1.0), (.06, breath(r, .45, 380, 1300, .12), .8), (.50, impact(r, 75, .25, .4), .85), (.56, impact(r, 95, .15, .3), .45), (.52, scrape(r, .30, 200, 1500, .1, 30), .5))
    return lowpass_stereo(room(r, x, .5, .4), 5200)


def lowpass_stereo(x, hz): return np.stack([lowpass(x[:, 0], hz), lowpass(x[:, 1], hz)], 1)


def heartbeat(r):
    """Lub-dub as heard inside the head. Upper harmonics keep it audible on phone speakers."""
    x = np.zeros(int(.86 * SR))
    for at, f, g in ((.0, 62, 1.0), (.29, 78, .7)):
        t = T(.24)
        w = np.sin(np.cumsum(2 * np.pi * f * (1 + .5 * np.exp(-t / .015)) / SR)) * np.exp(-t / .055) * np.clip(t / .008, 0, 1)
        knock = np.sin(2 * np.pi * f * 3.1 * t) * np.exp(-t / .040) + .7 * np.sin(2 * np.pi * f * 5.2 * t) * np.exp(-t / .026)
        add(x, np.tanh(w * 2.5) * .6 + knock * np.clip(t / .004, 0, 1) + noise(r, len(t), 180, 700) * np.exp(-t / .025) * .30, at, g)
    return phone(lowpass(x, 1100), 6)


def tick(r, f, length=.05, decay=.008):
    t = T(length)
    return (np.sin(2 * np.pi * f * t) + .4 * np.sin(2 * np.pi * f * 2.76 * t)) * np.exp(-t / decay) + noise(r, len(t), 1500, 8000) * np.exp(-t / .0012) * .35


def click(r): return tick(r, 1150, .04, .005)


def horn(f, length, decay):
    """Match signals: a soft electronic tone with a real attack, like a range timer."""
    t = T(length)
    x = sum(np.sin(2 * np.pi * f * k * t) / k ** 1.6 for k in (1, 2, 3, 4, 5))
    return np.tanh(x * 1.4) * np.clip(t / .004, 0, 1) * np.exp(-np.clip(t - length * .45, 0, None) / decay)


def beep(r): return room(r, horn(784, .16, .03), .3, .22)
def go(r): return room(r, horn(1175, .50, .07), .6, .28)


def drum(r, f, length=.9, decay=.22):
    t = T(length)
    w = np.sin(np.cumsum(2 * np.pi * f * (1 + 1.3 * np.exp(-t / .018)) / SR)) * np.exp(-t / decay)
    skin = np.sin(2 * np.pi * f * 3.3 * t) * np.exp(-t / (decay * .45)) + .6 * np.sin(2 * np.pi * f * 5.6 * t) * np.exp(-t / (decay * .25))
    return np.tanh((w * .7 + skin * .6 + noise(r, len(t), 250, 2200) * np.exp(-t / .025) * .35) * 1.6) * .7


def brass(f, length, swell=.05):
    t = T(length)
    vib = 1 + .003 * np.sin(2 * np.pi * 5.1 * t) * np.clip(t / .3, 0, 1)
    env = np.clip(t / swell, 0, 1) * np.exp(-np.clip(t - length * .55, 0, None) / (length * .16))
    ph = np.cumsum(2 * np.pi * f * vib / SR)
    x = sum(np.sin(ph * k * d + k) * env ** (1 + .22 * k) / k ** 1.05 for k in range(1, 9) for d in (1, 1.004))
    return x * env * .6


def hall(r, x, wet=.45, tail=1.9):
    h = space(r, tail, [(.013, .3), (.027, .25), (.049, .2)], [(120, 700, tail * .24, .8), (700, 4000, tail * .16, .6)])
    return place(x, h, wet)


def kill(r):
    x = seq(.75, (0, drum(r, 62, .7, .16), 1.0), (0, brass(293.7, .5, .012), .22), (0, brass(440, .5, .012), .20), (.004, clack(r, .8, .7, .02), .35))
    return phone(hall(r, x, .30, .8), 4)


def win(r):
    x = np.zeros(int(2.9 * SR))
    for at, notes in ((0, (196, 293.7)), (.24, (246.9, 392)), (.48, (293.7, 392, 493.9, 784))):
        for f in notes: add(x, brass(f, .42 if at < .4 else 1.9), at, .30)
        add(x, drum(r, 58), at, .75)
    return hall(r, x)


def lose(r):
    x = np.zeros(int(2.9 * SR))
    for at, notes in ((0, (220, 261.6)), (.42, (174.6, 220)), (.84, (110, 146.8, 174.6))):
        for f in notes: add(x, brass(f, .6 if at < .8 else 1.8, .09), at, .30)
    add(x, drum(r, 44, 1.4, .4), .84, .9)
    return phone(hall(r, x, .5), 5)


def music(r):
    """24-second menu loop at 80 bpm: low strings, a slow pulse and distant drums. Echoes wrap round, so it loops cleanly."""
    n = 24 * SR
    t = np.arange(n) / SR
    beat = .75
    dry = np.zeros((n, 2))

    def wrap(sig, at, g, pan=0.0):
        i = (int(at * SR) + np.arange(len(sig))) % n
        dry[i, 0] += sig * g * (1 - max(pan, 0))
        dry[i, 1] += sig * g * (1 + min(pan, 0))

    chords = [(73.42, 110.0, 146.83, 174.61), (58.27, 116.54, 146.83, 174.61), (65.41, 98.0, 130.81, 164.81), (55.0, 110.0, 138.59, 164.81)]
    for c, chord in enumerate(chords):
        s = np.arange(int(7.4 * SR)) / SR
        env = np.sin(np.clip(s / 7.4, 0, 1) * np.pi) ** .7
        for v, f in enumerate(chord):
            x = np.zeros(len(s))
            for det in (-.0031, 0, .0027):
                ph = 2 * np.pi * f * (1 + det) * s + r.uniform(0, 6.28)
                x += sum(np.sin(ph * k + .3 * k) / k ** 1.7 for k in range(1, 7))
            wrap(x * env, c * 6 - .7, .060, (-.5, .4, -.25, .5)[v])
        for b in range(16):  # muted string pulse, eighth notes
            q = T(.30)
            f = chord[0] * 2
            p = sum(np.sin(2 * np.pi * f * k * q) * np.exp(-q * (9 + 6 * k)) / k for k in range(1, 7))
            wrap(p * np.clip(q / .004, 0, 1), c * 6 + b * beat / 2, .13 * (1.0 if b % 4 == 0 else .62), .25 if b % 2 else -.25)
        wrap(drum(r, 46, 1.2, .30), c * 6, .42)
        wrap(drum(r, 46, 1.0, .24), c * 6 + beat * 2.5, .22)
        wrap(drum(r, 70, .5, .10), c * 6 + beat * 6, .20, .4)
        wrap(drum(r, 62, .5, .10), c * 6 + beat * 7, .26, -.4)
    h = space(r, 2.6, [(.021, .3), (.043, .25)], [(120, 600, .75, .9), (600, 3000, .42, .55)])
    hh = np.zeros((n, 2))
    hh[:len(h)] = h
    wet = np.stack([np.fft.irfft(np.fft.rfft(dry[:, c]) * np.fft.rfft(hh[:, c]), n) for c in range(2)], 1)
    return np.tanh(phone(dry + wet * .55, 5) * 1.2)


def save_loop(name, x, peak):
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(x.shape[1]); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())


def glass(r):
    """A screen cracking: one sharp snap, then small splinters settling."""
    x = seq(.55, (0, noise(r, int(.02 * SR), 1800, None) * np.exp(-T(.02) / .003), 1.0), (.001, clack(r, .1, 1.3, .012, .12, 0), .6))
    for i in range(16):
        f = r.uniform(2600, 7200)
        add(x, ring(r, f * np.array([1, 1.41, 1.93]), r.uniform(.008, .030), .12), .004 + r.exponential(.07), r.uniform(.12, .5))
    return room(r, x, .2, .25)


# name: (maker, takes, peak level)
SOUNDS = {
    "mag_out": (mag_out, 2, .50), "mag_in": (mag_in, 2, .62), "rack": (rack, 2, .66), "shell_in": (shell_in, 3, .55),
    "pump": (pump, 2, .72), "bolt": (bolt, 2, .66), "empty": (empty, 2, .50), "switch": (switch, 2, .45),
    "casing": (casing, 4, .26), "hull": (hull, 3, .30),
    "hit": (hit, 3, .70), "headshot": (headshot, 2, .80), "damage": (damage, 3, .90), "death": (death, 1, .90), "heartbeat": (heartbeat, 1, .80),
    "kill": (kill, 1, .75), "beep": (beep, 1, .50), "go": (go, 1, .60), "click": (click, 1, .40), "win": (win, 1, .80), "lose": (lose, 1, .75),
    "glass": (glass, 3, .60),
}


def main():
    os.makedirs(OUT, exist_ok=True)
    for name in GUNS:
        for take in range(4 if name == "fire_rifle" else 3):
            save(f"{name}_{take + 1}", gun(name, take), .97)
    for i, (name, (make, takes, peak)) in enumerate(SOUNDS.items()):
        for take in range(takes):
            save(f"{name}_{take + 1}" if takes > 1 else name, make(np.random.default_rng(7000 + 101 * i + take)), peak)
    save_loop("music", music(np.random.default_rng(3)), .70)
    print(len(os.listdir(OUT)), "files in", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
