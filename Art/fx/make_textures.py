"""Draws the effect textures of the mod.   python make_textures.py <output folder>"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

OUT = sys.argv[1]
N = 128
y, x = np.mgrid[0:N, 0:N]
x, y = (x + 0.5) / N * 2 - 1, (y + 0.5) / N * 2 - 1
r, a = np.hypot(x, y), np.arctan2(y, x)
rng = np.random.default_rng(5)


def save(name, alpha, color=None):
    image = np.ones((N, N, 4))
    if color is not None:
        image[..., :3] = color[..., None]
    image[..., 3] = np.clip(alpha, 0, 1)
    # nothing may touch the border, or particles get square edges
    border = np.clip((1 - np.maximum(abs(x), abs(y))) * 12, 0, 1)
    image[..., 3] *= border
    Image.fromarray((np.clip(image, 0, 1) * 255).round().astype(np.uint8), "RGBA").save(os.path.join(OUT, "fx_%s.png" % name))


def noise(cells, seed):
    grid = np.random.default_rng(seed).random((cells + 1, cells + 1))
    u, v = (x + 1) / 2 * cells, (y + 1) / 2 * cells
    i, j = np.minimum(u.astype(int), cells - 1), np.minimum(v.astype(int), cells - 1)
    f, g = u - i, v - j
    f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g)
    return (grid[j, i] * (1 - f) + grid[j, i + 1] * f) * (1 - g) + (grid[j + 1, i] * (1 - f) + grid[j + 1, i + 1] * f) * g


cloud = noise(4, 1) * 0.5 + noise(8, 2) * 0.3 + noise(16, 3) * 0.2
cloud = np.asarray(Image.fromarray((cloud * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))) / 255
save("dot", np.clip(1 - r, 0, 1) ** 2.2 + 0.9 * np.exp(-(r / 0.16) ** 2))
save("puff", np.clip((1 - r * 1.05) * 1.5, 0, 1) ** 1.2 * np.clip(cloud * 2.4 - 0.45, 0, 1), 0.72 + 0.28 * np.clip((cloud - 0.3) * 2 - y * 0.4, 0, 1))
save("flame", np.clip(1 - np.hypot(x * 1.35, (y - 0.15) * (0.85 + 0.25 * (y < 0))), 0, 1) ** 1.1 * np.clip(cloud * 2.2 - 0.25, 0, 1) * 1.6)
star = np.exp(-abs(x) * 26) * np.clip(1 - abs(y), 0, 1) ** 2 + np.exp(-abs(y) * 26) * np.clip(1 - abs(x), 0, 1) ** 2
save("star", star + np.exp(-(r / 0.14) ** 2) + 0.35 * np.clip(1 - r, 0, 1) ** 3)
wobble = 0.86 + 0.025 * np.sin(a * 9) + 0.02 * np.sin(a * 17 + 1)
save("ring", np.exp(-((r - wobble) / 0.035) ** 2) + 0.55 * np.clip((r - 0.45) / 0.4, 0, 1) ** 2.2 * (r < wobble) * (0.6 + 0.4 * np.sin(a * 31 + cloud * 8) ** 2))
# branching cracks in the ground
crack = np.zeros((N, N))
for k in range(9):
    angle, p, width = 2 * np.pi * k / 9 + rng.uniform(-0.2, 0.2), np.zeros(2), 0.050
    heads = [(p, angle, width)]
    while heads:
        p, angle, width = heads.pop()
        while width > 0.006 and np.hypot(*p) < 0.92:
            angle += rng.uniform(-0.42, 0.42)
            q = p + 0.09 * np.array([np.cos(angle), np.sin(angle)])
            d = q - p
            s = np.clip(((x - p[0]) * d[0] + (y - p[1]) * d[1]) / (d @ d), 0, 1)
            crack = np.maximum(crack, np.clip(1.4 - np.hypot(x - p[0] - s * d[0], y - p[1] - s * d[1]) / width, 0, 1))
            p, width = q, width * 0.86
            if rng.random() < 0.16:
                heads.append((p, angle + rng.choice((-0.8, 0.8)), width * 0.75))
save("crack", crack * np.clip((1 - r) * 4, 0, 1))
edge = 0.62 + 0.16 * noise(6, 9) + 0.13 * np.sin(a * 5 + 1) * np.sin(a * 3)
save("splat", np.clip((edge - r) * 16, 0, 1))
save("leaf", np.clip((0.42 * np.clip(1 - y * y, 0, 1) - abs(x)) * 20, 0, 1), 0.75 + 0.25 * (abs(x) > 0.035))
flake = sum(np.exp(-abs(np.sin(a - k * np.pi / 3)) * r * 34) * (np.cos(a - k * np.pi / 3) > -2) for k in range(3))
save("flake", np.clip(flake, 0, 1) * np.clip((0.92 - r) * 6, 0, 1) + np.exp(-(r / 0.2) ** 2) * 0.8)
save("trail", np.clip(1 - abs(y), 0, 1) ** 1.6 + 0.8 * np.exp(-(y / 0.10) ** 2))
# circle of inward claws that marks where an area attack will land
claw = np.abs(((a / (2 * np.pi) * 12) % 1) - 0.5) * 2                 # 0 in the middle of a claw
rune = np.exp(-((r - 0.93) / 0.022) ** 2) + 0.85 * ((r > 0.70) & (r < 0.92) & (claw < (r - 0.70) / 0.22 * 0.55))
rune += 0.22 * (r < 0.93) * r ** 3
save("mark", rune)
