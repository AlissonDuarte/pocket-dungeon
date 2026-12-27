"""Paints the quest marker art (red 3D question mark + off-screen pointer). Local, no credits."""
import os
import numpy as np
from PIL import Image

N = 1024
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "Pocket", "UI")
Y, X = np.mgrid[0:N, 0:N].astype(np.float32)
X = (X + .5) / N * 2 - 1
Y = 1 - (Y + .5) / N * 2  # up is positive

def blur(a, sigma):
    r = int(sigma * 3) + 1
    k = np.exp(-.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum()
    pad = lambda m: np.pad(m, r, mode="edge")
    a = pad(a)
    n = a.shape[0]
    f = np.fft.rfft2(a, s=(n, n))
    kk = np.zeros(n); kk[:2 * r + 1] = k; kk = np.roll(kk, -r)
    f *= np.fft.fft(kk)[:, None] * np.fft.rfft(kk)[None, :]
    return np.fft.irfft2(f, s=(n, n))[r:-r, r:-r].astype(np.float32)

def segment(a, b):
    px, py = X - a[0], Y - a[1]
    bx, by = b[0] - a[0], b[1] - a[1]
    h = np.clip((px * bx + py * by) / (bx * bx + by * by + 1e-9), 0, 1)
    return np.hypot(px - bx * h, py - by * h)

def polyline(pts):
    d = np.full(X.shape, 9, np.float32)
    for a, b in zip(pts, pts[1:]):
        d = np.minimum(d, segment(a, b))
    return d

def bezier(p0, p1, p2, p3, n=24):
    t = np.linspace(0, 1, n)[:, None]
    p = (1-t)**3*np.array(p0) + 3*(1-t)**2*t*np.array(p1) + 3*(1-t)*t**2*np.array(p2) + t**3*np.array(p3)
    return [tuple(v) for v in p]

def question_sdf():
    cy, r = .27, .285
    arc = [(r*np.cos(a), cy + r*np.sin(a)) for a in np.radians(np.linspace(178, -38, 56))]
    end = arc[-1]
    tail = bezier(end, (end[0]-.10, end[1]-.12), (0, -.02), (0, -.22))
    hook = polyline(arc + tail[1:]) - .125
    dot = np.hypot(X, Y + .545) - .14
    return np.minimum(hook, dot)

def cover(d):  # anti-aliased coverage of an sdf
    return np.clip(.5 - d * N / 2, 0, 1)

def over(img, color, alpha):
    a = alpha[..., None]
    c = np.broadcast_to(np.asarray(color, np.float32), img[..., :3].shape)
    out_a = a + img[..., 3:] * (1 - a)
    rgb = (c * a + img[..., :3] * img[..., 3:] * (1 - a)) / np.maximum(out_a, 1e-6)
    return np.concatenate([rgb, out_a], axis=2)

def lit(d, bevel, dark, mid, light, spec_power, spec):
    inside = np.clip(-d / bevel, 0, 1)
    height = blur(np.sqrt(np.clip(1 - (1 - inside) ** 2, 0, 1)) * bevel, 5)
    gy, gx = np.gradient(height, 2 / N)
    gy = -gy
    n = np.dstack([-gx, -gy, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    l = np.array([-.45, .68, .58]); l /= np.linalg.norm(l)
    diff = np.clip(n @ l, 0, 1)
    h = l + np.array([0, 0, 1]); h /= np.linalg.norm(h)
    s = np.clip(n @ h, 0, 1) ** spec_power * spec
    t = np.clip(diff * 1.15 + (Y * .18), 0, 1)[..., None]
    dark, mid, light = (np.array(c, np.float32) / 255 for c in (dark, mid, light))
    col = np.where(t < .55, dark + (mid - dark) * (t / .55), mid + (light - mid) * ((t - .55) / .45))
    rim = np.clip(n @ np.array([.55, -.75, .35]), 0, 1)[..., None] ** 2
    col = col + rim * np.array([.55, .12, .05], np.float32) * .6
    return np.clip(col + s[..., None], 0, 1)

def paint(d):
    img = np.zeros((N, N, 4), np.float32)
    glow = blur(cover(d - .09), 34)
    img = over(img, (1, .16, .10), np.clip(glow * .95, 0, 1))
    # extrusion: copies shifted down give the piece real thickness
    depth = 34
    deep = np.roll(cover(d - .072), depth + 14, axis=0)
    img = over(img, (0, 0, 0), blur(deep, 14) * .55)
    for i in range(depth, 0, -2):
        k = i / depth
        img = over(img, (.20 + .22*(1-k), .02 + .03*(1-k), .03), np.roll(cover(d - .058), i, axis=0))
    img = over(img, (.13, .01, .02), cover(d - .072))                          # outline
    img = over(img, lit(d - .052, .05, (120, 62, 10), (233, 168, 42), (255, 241, 170), 28, .85), cover(d - .052))  # gold rim
    img = over(img, (.24, .01, .03), cover(d - .006))                          # inner groove
    body = d + .008
    img = over(img, lit(body, .12, (104, 0, 16), (226, 22, 32), (255, 112, 88), 60, .9), cover(body))
    gloss = cover(d + .045) * np.clip((Y - np.roll(Y, 0)) + 1, 0, 1)
    shine = cover(d + .045) * cover(-(np.roll(d, 26, axis=0) + .045))
    img = over(img, (1, .86, .80), blur(shine * gloss, 4) * .55)
    return img

def star(cx, cy, size):
    dx, dy = np.abs(X - cx) / size, np.abs(Y - cy) / size
    return np.clip(1 - (np.sqrt(dx) + np.sqrt(dy)), 0, 1) ** .6

def save(img, name, size):
    rgba = (np.clip(img, 0, 1) * 255 + .5).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").resize((size, size), Image.LANCZOS).save(os.path.join(OUT, name))

mark = paint(question_sdf())
for cx, cy, s in ((-.27, .47, .17), (.05, -.50, .09)):
    mark = over(mark, (1, .98, .9), star(cx, cy, s))
save(mark, "quest_mark.png", 256)

# off-screen pointer: chevron pointing up (rotated at runtime)
chevron = polyline([(-.42, -.20), (0, .32), (.42, -.20)]) - .11
save(paint(chevron), "quest_pointer.png", 128)
