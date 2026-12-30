"""Turns the frames and sound list from `CamStrikePreview.exe -trailer <folder> -fps 60` into a finished video.

    python Tools/make_trailer.py <folder> <out.mp4> [draft]

Needs Pillow, numpy and ffmpeg. Everything is a pure function of the frame number, so two runs give the same video.
"""
import json, math, subprocess, sys, wave
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
SRC, OUT = Path(sys.argv[1]), Path(sys.argv[2])
DRAFT = len(sys.argv) > 3
W, H, SR = 1920, 1080, 48000
INK, WHITE, YELLOW, RED = (13, 17, 22), (244, 247, 250), (255, 204, 26), (255, 77, 61)
BEAT = 0.75                                      # the music is 80 beats a minute; cuts land on beats

# scene, seconds into it, seconds shown, caption, caption from, caption to
CUT = [
    ('rifle', 0, 4, 'Your phone is the weapon', 0.75, 2.85),
    ('turn', 0, 4, 'The room is the map', 0.45, 2.7),
    ('guns', 0, 8, None, 0, 0),
    ('lobby', 0, 4, 'Two phones. Same Wi-Fi.', 0.2, 2.2),
    ('fight', 0, 8, None, 0, 0),
    ('hurt', 0, 6, 'They shoot back', 0.3, 1.8),
    ('results', 0, 3, None, 0, 0),
]
END_BEATS = 5

lines = [l.split() for l in (SRC / 'sounds.txt').read_text().splitlines()]
start = {l[1]: int(l[2]) for l in lines if l[0] == 'scene'}
total = next(int(l[1]) for l in lines if l[0] == 'end')
FPS = round((start['lobby'] - start['guns']) / 6.3)
FPS = min((10, 30, 60), key=lambda f: abs(f - FPS))
frames = lambda beats: round(beats * BEAT * FPS)

display = lambda s: ImageFont.truetype(str(ROOT / 'Assets/Resources/Fonts/Display.ttf'), s)
body = lambda s: ImageFont.truetype(str(ROOT / 'Assets/Resources/Fonts/Body.ttf'), s)
ease = lambda x: 1 - (1 - min(1, max(0, x))) ** 3


def caption(text):
    """A plate with cut corners, like the ones in the game, with a yellow edge."""
    f = display(76)
    tw = int(f.getlength(text)); w, h = tw + 84, 124
    big = Image.new('RGBA', (w * 2, h * 2), (0, 0, 0, 0)); d = ImageDraw.Draw(big); c = 44
    d.polygon([(0, 0), (w * 2 - c, 0), (w * 2, c), (w * 2, h * 2), (0, h * 2)], fill=INK + (225,))
    d.rectangle((0, 0, 19, h * 2), fill=YELLOW + (255,))
    im = big.resize((w, h), Image.LANCZOS)
    ImageDraw.Draw(im).text((44, h / 2 - 2), text, font=f, fill=WHITE + (255,), anchor='lm')
    return im


def end_card():
    gun = Image.open(SRC / f'f{start["guns"] + round(4.4 * FPS):05d}.jpg').convert('RGB').crop((210, 170, 1066, 700))   # the rifle
    bg = Image.new('RGB', (W, H), INK)
    y, x = np.mgrid[0:H, 0:W]
    glow = np.exp(-(((x - W / 2) / 620) ** 2 + ((y - 640) / 330) ** 2)) * 0.62
    bg = Image.composite(Image.new('RGB', (W, H), (62, 76, 88)), bg, Image.fromarray((glow * 255).astype('uint8')))
    m = np.minimum.reduce([np.linspace(0, 12, gun.width)[None].repeat(gun.height, 0), np.linspace(12, 0, gun.width)[None].repeat(gun.height, 0),
                           np.linspace(0, 8, gun.height)[:, None].repeat(gun.width, 1), np.linspace(8, 0, gun.height)[:, None].repeat(gun.width, 1)]).clip(0, 1)
    bg.paste(gun, ((W - gun.width) // 2, 390), Image.fromarray((m * 255).astype('uint8')))
    return bg


def draw_end(card, t):
    im = card.copy(); d = ImageDraw.Draw(im)
    f = display(250); a, b = f.getlength('CAM'), f.getlength('STRIKE'); x = (W - a - b) / 2
    d.text((x, 235), 'CAM', font=f, fill=WHITE, anchor='lm'); d.text((x + a, 235), 'STRIKE', font=f, fill=YELLOW, anchor='lm')
    grow = (1 - ease(t / 0.45)) * 170                    # the aim brackets close in on the gun
    l, r, tp, bt, n = 470 - grow, W - 470 + grow, 410 - grow * .6, 890 + grow * .6, 84
    for cx, sx in ((l, 1), (r, -1)):
        for cy, sy in ((tp, 1), (bt, -1)):
            d.rectangle(sorted_box(cx, cy, cx + sx * n, cy + sy * 8), fill=RED); d.rectangle(sorted_box(cx, cy, cx + sx * 8, cy + sy * n), fill=RED)
    k = ease((t - 0.35) / 0.35)
    if k > 0:
        mix = lambda c, base: tuple(int(base[i] + (c[i] - base[i]) * k) for i in range(3))
        d.text((W / 2, 950), 'Camera laser tag for two Android phones', font=body(50), fill=mix(WHITE, INK), anchor='mm')
        d.text((W / 2, 1022), 'Recorded in the game with a virtual room and a practice dummy', font=body(26), fill=mix((140, 152, 164), INK), anchor='mm')
    return im


def sorted_box(x0, y0, x1, y1):
    return min(x0, x1), min(y0, y1), max(x0, x1), max(y0, y1)


# ---------------------------------------------------------------- plan
plan, at = [], 0
for name, off, beats, text, t0, t1 in CUT:
    n = frames(beats); first = start[name] + round(off * FPS)
    after = min([v for v in start.values() if v > start[name]] + [total])
    assert first + n <= after or name == 'lobby', f'{name}: only {after - first} of {n} frames recorded'
    plan.append((name, first, n, at, text, t0, t1)); at += n
length = at + frames(END_BEATS)

# ---------------------------------------------------------------- sound
def load(name):
    with wave.open(str(ROOT / f'Assets/Resources/Sounds/{name}.wav')) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(np.float32) / 32768
        ch, sr = w.getnchannels(), w.getframerate()
    x = x.reshape(-1, ch); x = x if ch == 2 else np.repeat(x, 2, 1)
    return x, sr

def put(mix, name, at, gain, pitch=1.0):
    x, sr = load(name); step = pitch * sr / SR
    pos = np.arange(0, len(x) - 1, step); i = pos.astype(int); fr = (pos - i)[:, None]
    y = (x[i] * (1 - fr) + x[i + 1] * fr) * gain
    s = int(at * SR); y = y[:max(0, len(mix) - s)]
    mix[s:s + len(y)] += y

secs = length / FPS
effects, music = np.zeros((int(secs * SR) + 1, 2), np.float32), np.zeros((int(secs * SR) + 1, 2), np.float32)
for l in sorted({tuple(l) for l in lines if l[0] == 'sound'}, key=lambda l: int(l[1])):
    fr, name, vol, pitch, delay = int(l[1]), l[2], *map(float, l[3:6])
    for _, first, n, out, *_ in plan:
        if first <= fr < first + n: put(effects, name, (out + fr - first) / FPS + delay, vol, pitch); break
put(effects, 'fire_shotgun_1', at / FPS, 0.8)                                            # the logo lands
for k in range(math.ceil(secs / 24)): put(music, 'music', k * 24, 1.0)
env = np.abs(effects).max(1); win = SR // 50
env = env[:len(env) // win * win].reshape(-1, win).max(1); lvl = np.zeros_like(env); v = 0.0
for i, e in enumerate(env): v = max(e, v * 0.955); lvl[i] = v                             # music steps back under the shots
duck = np.interp(np.arange(len(music)), (np.arange(len(lvl)) + .5) * win, 1 / (1 + 1.6 * lvl))
mix = effects * 0.8 + music * duck[:, None] * 0.95
fade = np.clip((secs - np.arange(len(mix)) / SR) / 1.2, 0, 1)[:, None]; mix *= fade
mix /= max(1.0, np.abs(mix).max() / 0.97)
wav = OUT.with_suffix('.wav')
with wave.open(str(wav), 'wb') as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mix * 32767).astype('<i2').tobytes())

# ---------------------------------------------------------------- picture
size = (960, 540) if DRAFT else (W, H)
ff = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', '%dx%d' % size, '-r', str(FPS), '-i', '-', '-i', str(wav),
                       '-af', 'loudnorm=I=-15:TP=-2.5:LRA=11', '-ar', '48000', '-c:v', 'libx264', '-preset', 'veryfast' if DRAFT else 'medium', '-crf', '20' if DRAFT else '18',
                       '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-vf', 'scale=out_color_matrix=bt709:out_range=tv',
                       '-c:a', 'aac', '-b:a', '192k', '-movflags', '+faststart', '-t', f'{secs:.3f}', str(OUT)], stdin=subprocess.PIPE)
for name, first, n, out, text, t0, t1 in plan:
    plate = caption(text) if text else None
    for k in range(n):
        im = Image.open(SRC / f'f{first + k:05d}.jpg').convert('RGB'); t = k / FPS
        if plate and t0 <= t <= t1:
            show = ease((t - t0) / 0.22) * ease((t1 - t) / 0.16)
            p = plate if show >= 1 else Image.merge('RGBA', (*plate.split()[:3], plate.getchannel('A').point(lambda a: int(a * show))))
            im.paste(p, (48 - int(60 * (1 - show)), 160 if name == 'lobby' else 742), p)   # the lobby has text lower down
        ff.stdin.write((im.resize(size, Image.BILINEAR) if DRAFT else im).tobytes())
card = end_card()
for k in range(length - at):
    im = draw_end(card, k / FPS)
    ff.stdin.write((im.resize(size, Image.BILINEAR) if DRAFT else im).tobytes())
ff.stdin.close()
assert ff.wait() == 0, 'ffmpeg failed'
wav.unlink()
print(json.dumps({'fps': FPS, 'seconds': round(secs, 2), 'cuts': [(p[0], round(p[3] / FPS, 2)) for p in plan] + [('end card', round(at / FPS, 2))]}))
