"""Modelling and animation helpers for build_models.py.

Conventions: 1 unit = 1 game unit, up is +Z, models face -Y (forward, +Z, in Unity).
All models share one texture: every colour is a column that runs from its shadow tone (bottom) to its light tone (top).
"""
import math
import os
import random

import bpy
from mathutils import Euler, Matrix, Vector, noise

FPS = 30

# name: (r, g, b, glow)
PALETTE = {
    # Fusepot
    "clay": (0.74, 0.36, 0.22, 0), "clay_dark": (0.42, 0.19, 0.14, 0), "cream": (0.95, 0.84, 0.64, 0), "soot": (0.13, 0.10, 0.12, 0),
    "rope": (0.80, 0.63, 0.38, 0), "ember": (1.00, 0.40, 0.08, 1.0), "ember_hot": (1.00, 0.82, 0.32, 1.0),
    # Tollback
    "bronze": (0.72, 0.47, 0.20, 0), "bronze_dark": (0.38, 0.23, 0.13, 0), "patina": (0.27, 0.62, 0.55, 0), "gold": (1.00, 0.76, 0.26, 0.06),
    "hide": (0.55, 0.50, 0.53, 0), "hide_dark": (0.34, 0.29, 0.35, 0), "iron": (0.40, 0.43, 0.50, 0), "tusk": (0.95, 0.90, 0.76, 0), "rune": (0.45, 1.00, 0.88, 0.9),
    # Spindle Mender
    "thread": (0.20, 0.78, 0.42, 0.35), "thread_light": (0.62, 1.00, 0.58, 0.8), "wood": (0.55, 0.35, 0.21, 0), "wood_dark": (0.31, 0.19, 0.13, 0),
    "button": (0.93, 0.88, 0.80, 0), "patch_red": (0.72, 0.22, 0.27, 0), "patch_blue": (0.25, 0.36, 0.60, 0), "patch_cream": (0.86, 0.76, 0.58, 0), "steel": (0.80, 0.84, 0.92, 0),
    # Inkheron
    "ink": (0.12, 0.09, 0.22, 0), "ink_light": (0.27, 0.19, 0.47, 0), "ink_glow": (0.72, 0.28, 1.00, 1.0), "quill": (0.93, 0.89, 0.98, 0), "quill_dark": (0.55, 0.45, 0.76, 0),
    # Totterstack
    "teal": (0.10, 0.62, 0.62, 0), "teal_light": (0.45, 0.90, 0.80, 0), "coral": (0.98, 0.42, 0.36, 0), "coral_light": (1.00, 0.70, 0.52, 0),
    "teal_dark": (0.05, 0.42, 0.47, 0), "coral_dark": (0.80, 0.26, 0.27, 0), "sun_dark": (0.84, 0.52, 0.10, 0),
    "sun": (0.98, 0.72, 0.18, 0), "sun_light": (1.00, 0.92, 0.55, 0), "sprout": (0.45, 0.80, 0.25, 0), "mouth": (0.28, 0.06, 0.14, 0),
    # Hollowhorn
    "bark": (0.42, 0.28, 0.20, 0), "bark_dark": (0.23, 0.15, 0.13, 0), "moss": (0.40, 0.58, 0.22, 0), "leaf": (0.62, 0.84, 0.26, 0), "bone": (0.93, 0.88, 0.76, 0),
    "bone_dark": (0.66, 0.56, 0.45, 0), "heart": (0.55, 1.00, 0.42, 1.0), "lantern": (1.00, 0.86, 0.45, 1.0), "stone": (0.52, 0.54, 0.60, 0), "bloom": (0.98, 0.55, 0.72, 0),
    # Rime Mother
    "ice": (0.62, 0.86, 1.00, 0.12), "ice_deep": (0.22, 0.44, 0.80, 0.03), "ice_glow": (0.50, 0.95, 1.00, 1.0), "pearl": (0.90, 0.92, 1.00, 0), "kelp": (0.34, 0.24, 0.52, 0), "kelp_light": (0.62, 0.46, 0.80, 0),
    # Old Caldera
    "basalt": (0.21, 0.19, 0.24, 0), "basalt_light": (0.40, 0.35, 0.40, 0), "lava": (1.00, 0.30, 0.05, 1.0), "lava_hot": (1.00, 0.78, 0.22, 1.0), "belly": (0.86, 0.58, 0.36, 0), "tongue": (0.92, 0.26, 0.30, 0.1),
    # The Eclipse
    "night": (0.09, 0.08, 0.20, 0), "night_light": (0.21, 0.18, 0.44, 0), "void_glow": (0.58, 0.30, 1.00, 1.0), "corona": (1.00, 0.80, 0.42, 1.0), "star": (1.00, 0.96, 0.86, 1.0),
    "black": (0.04, 0.03, 0.06, 0), "eye": (1.00, 0.88, 0.35, 1.0), "white": (0.97, 0.97, 1.00, 0),
}
NAMES = list(PALETTE)
COLUMNS, COLUMN, HEIGHT = 80, 4, 64
assert len(NAMES) <= COLUMNS


def vec(*p):
    return Vector(p[0]) if len(p) == 1 else Vector(p)


def curve(points, count):
    """Smooth line (Catmull-Rom) through the points, resampled to count points."""
    points = [Vector(p) for p in points]
    ext = [points[0] * 2 - points[1]] + points + [points[-1] * 2 - points[-2]]
    result = []
    for i in range(count):
        x = i / (count - 1) * (len(points) - 1)
        k = min(int(x), len(points) - 2)
        t = x - k
        a, b, c, d = ext[k:k + 4]
        result.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return result


def lerp_list(values, count):
    if isinstance(values, (int, float)):
        return [values] * count
    result = []
    for i in range(count):
        x = i / (count - 1) * (len(values) - 1) if count > 1 else 0
        k = min(int(x), len(values) - 2) if len(values) > 1 else 0
        result.append(values[k] + (values[min(k + 1, len(values) - 1)] - values[k]) * (x - k))
    return result


def chain_weights(bones, s):
    """Weights at 0..1 along a chain of bones, blended around the joints."""
    n = len(bones)
    x = min(max(s, 0.0), 1.0) * n
    i = min(int(x), n - 1)
    f = x - i
    if f < 0.35 and i > 0:
        k = 0.5 + f / 0.7
        return ((bones[i], k), (bones[i - 1], 1 - k))
    if f > 0.65 and i < n - 1:
        k = 0.5 + (1 - f) / 0.7
        return ((bones[i], k), (bones[i + 1], 1 - k))
    return ((bones[i], 1.0),)


class Model:
    """Collects faces; every vertex has bone weights and a tone (-1 shadow .. 1 light) that moves it along its colour column."""

    def __init__(self):
        self.verts, self.weights, self.tones, self.faces, self.colors, self.smooth = [], [], [], [], [], []
        self.bone = "Root"
        self.matrix = Matrix.Identity(4)
        self.round = False      # smooth normals for the next faces

    def add(self, points, faces, colors, tones=None, weights=None):
        base = len(self.verts)
        self.verts += [self.matrix @ Vector(p) for p in points]
        self.tones += tones or [0.0] * len(points)
        self.weights += weights or [((self.bone, 1.0),)] * len(points)
        flip = self.matrix.determinant() < 0
        for i, face in enumerate(faces):
            face = tuple(base + v for v in face)
            self.faces.append(tuple(reversed(face)) if flip else face)
            self.colors.append(colors if isinstance(colors, str) else colors[i % len(colors)])
            self.smooth.append(self.round)

    def mirrored(self, build):
        """build(side, "L") and its mirror image build(side, "R")."""
        keep = self.matrix.copy()
        build(1, "L")
        self.matrix = keep @ Matrix.Scale(-1, 4, (1, 0, 0))
        build(-1, "R")
        self.matrix = keep

    # ------------------------------------------------------------ solids

    def chunk(self, center, size, color, rot=(0, 0, 0), taper=1.0, bevel=0.2, seed=None, tone=0.0):
        """Box with cut corners; seed makes it a rough stone."""
        turn = Euler([math.radians(a) for a in rot]).to_matrix()
        h = Vector(size) / 2
        b = min(h) * bevel * 2
        rng = random.Random(seed)
        points, index = [], {}
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    for axis in range(3):
                        p = Vector((sx * h.x, sy * h.y, sz * h.z))
                        for other in range(3):
                            if other != axis:
                                p[other] -= (sx, sy, sz)[other] * b
                        if sz > 0:
                            p.x *= taper
                            p.y *= taper
                        if seed is not None:
                            p *= 1 + rng.uniform(-0.09, 0.09)
                        index[(sx, sy, sz, axis)] = len(points)
                        points.append(Vector(center) + turn @ p)
        middle = Vector(center)
        faces = []
        for axis in range(3):
            u, v = (axis + 1) % 3, (axis + 2) % 3
            for s in (-1, 1):
                quad = []
                for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    key = [0, 0, 0]
                    key[axis], key[u], key[v] = s, a, c
                    quad.append(index[(*key, axis)])
                faces.append(quad)
        for axis in range(3):
            u, v = (axis + 1) % 3, (axis + 2) % 3
            for a in (-1, 1):
                for c in (-1, 1):
                    k0, k1 = [0, 0, 0], [0, 0, 0]
                    k0[axis], k0[u], k0[v] = -1, a, c
                    k1[axis], k1[u], k1[v] = 1, a, c
                    faces.append([index[(*k0, u)], index[(*k1, u)], index[(*k1, v)], index[(*k0, v)]])
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    faces.append([index[(sx, sy, sz, k)] for k in range(3)])
        fixed = []
        for face in faces:
            p = [points[i] for i in face]
            normal = (p[1] - p[0]).cross(p[2] - p[0])
            outward = sum(p, Vector()) / len(p) - middle
            fixed.append(tuple(face) if normal.dot(outward) > 0 else tuple(reversed(face)))
        self.add(points, fixed, color, [tone] * len(points))

    def tube(self, points, radii, sides, color, bones=None, tones=(0, 0), flat=1.0, spin=0.0, lumps=0.0, seed=0, caps=True):
        """Tube along a line. radii: value or list over the length; bones: chain that bends it; flat: second radius factor."""
        points = [Vector(p) for p in points]
        n = len(points)
        radii, tones = lerp_list(radii, n), lerp_list(tones, n)
        colors = [color] if isinstance(color, str) else list(color)
        tangents = [(points[min(i + 1, n - 1)] - points[max(i - 1, 0)]).normalized() for i in range(n)]
        side = Vector((1, 0, 0)) if abs(tangents[0].x) < 0.9 else Vector((0, 1, 0))
        verts, tone, weights, start = [], [], [], []
        rng = random.Random(seed)
        for i in range(n):
            side = (side - tangents[i] * side.dot(tangents[i])).normalized()
            other = tangents[i].cross(side)
            s = i / (n - 1)
            w = chain_weights(bones, s) if bones else ((self.bone, 1.0),)
            start.append(len(verts))
            if radii[i] < 1e-3:
                verts.append(points[i])
                tone.append(tones[i])
                weights.append(w)
                continue
            for k in range(sides):
                a = 2 * math.pi * k / sides + math.radians(spin)
                r = radii[i] * (1 + rng.uniform(-lumps, lumps))
                verts.append(points[i] + side * math.cos(a) * r + other * math.sin(a) * r * flat)
                tone.append(tones[i])
                weights.append(w)
        faces, tints = [], []
        for i in range(n - 1):
            a, b = start[i], start[i + 1]
            pa, pb = radii[i] < 1e-3, radii[i + 1] < 1e-3
            tint = colors[min(len(colors) - 1, int(i / (n - 1) * len(colors)))]
            for k in range(sides):
                j = (k + 1) % sides
                if pa and pb:
                    continue
                if pa:
                    faces.append((a, b + j, b + k))
                elif pb:
                    faces.append((a + k, a + j, b))
                else:
                    faces.append((a + k, a + j, b + j, b + k))
                tints.append(tint)
        if caps and radii[0] >= 1e-3:
            faces.append(tuple(reversed(range(start[0], start[0] + sides))))
            tints.append(colors[0])
        if caps and radii[-1] >= 1e-3:
            faces.append(tuple(range(start[-1], start[-1] + sides)))
            tints.append(colors[-1])
        self.add(verts, faces, tints, tone, weights)

    def lathe(self, profile, sides, colors, center=(0, 0, 0), axis=(0, 0, 1), ribs=0, rib_depth=0.0, lumps=0.0, seed=0, tones=None, stretch=(1, 1), bones=None):
        """Turned shape: profile is a list of (radius, height along the axis), from bottom to top on the outside."""
        turn = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()).to_matrix()
        n = len(profile)
        tones = lerp_list(tones or (0, 0), n)
        rng = random.Random(seed)
        verts, tone, weights, start = [], [], [], []
        for i, (r, z) in enumerate(profile):
            start.append(len(verts))
            w = bones[i] if bones else ((self.bone, 1.0),)
            count = 1 if r < 1e-3 else sides
            for k in range(count):
                a = 2 * math.pi * k / sides
                q = 0 if count == 1 else r * (1 + rng.uniform(-lumps, lumps) - rib_depth * (0.5 - 0.5 * math.cos(ribs * a)))
                verts.append(Vector(center) + turn @ Vector((math.cos(a) * q * stretch[0], math.sin(a) * q * stretch[1], z)))
                tone.append(tones[i])
                weights.append(w)
        faces, tints = [], []
        colors = [colors] if isinstance(colors, str) else colors
        for i in range(n - 1):
            a, b = start[i], start[i + 1]
            pa, pb = profile[i][0] < 1e-3, profile[i + 1][0] < 1e-3
            row = colors[min(i, len(colors) - 1)]
            for k in range(sides):
                j = (k + 1) % sides
                if pa and pb:
                    continue
                if pa:
                    faces.append((a, b + j, b + k))
                elif pb:
                    faces.append((a + k, a + j, b))
                else:
                    faces.append((a + k, a + j, b + j, b + k))
                tints.append(row if isinstance(row, str) else row[k % len(row)])
        self.add(verts, faces, tints, tone, weights)

    def ball(self, center, radii, color, detail=2, rough=0.0, seed=0, rot=(0, 0, 0), paint=None, frequency=1.3):
        """Rounded lump; paint(normal) may pick a colour for each face."""
        radii = (radii,) * 3 if isinstance(radii, (int, float)) else radii
        turn = Euler([math.radians(a) for a in rot]).to_matrix()
        points, faces = sphere(detail)
        verts = []
        shift = Vector((seed * 3.7, seed * 1.3, -seed * 2.1))
        for p in points:
            k = 1 + rough * noise.noise(p * frequency + shift) * 1.6
            verts.append(Vector(center) + turn @ Vector((p.x * radii[0] * k, p.y * radii[1] * k, p.z * radii[2] * k)))
        if paint:
            color = [paint((points[f[0]] + points[f[1]] + points[f[2]]).normalized()) for f in faces]
        self.add(verts, faces, color, [p.z * 0.35 for p in points])

    def blade(self, points, widths, thickness, color, side=(1, 0, 0), bones=None, tones=(0, 0), edge=None):
        """Flat leaf with a raised middle: feathers, fins, cloth, plates. points run along its middle line."""
        points = [Vector(p) for p in points]
        n = len(points)
        widths, tones = lerp_list(widths, n), lerp_list(tones, n)
        side = Vector(side).normalized()
        verts, tone, weights = [], [], []
        for i, p in enumerate(points):
            along = (points[min(i + 1, n - 1)] - points[max(i - 1, 0)]).normalized()
            across = (side - along * side.dot(along)).normalized()
            up = along.cross(across).normalized()
            w = chain_weights(bones, i / (n - 1)) if bones else ((self.bone, 1.0),)
            half = max(widths[i] / 2, 0.004)
            verts += [p - across * half, p + up * thickness / 2, p + across * half, p - up * thickness / 2]
            tone += [tones[i] - 0.25, tones[i] + 0.2, tones[i] - 0.25, tones[i]]
            weights += [w] * 4
        faces, tints = [], []
        colors = [color] if isinstance(color, str) else list(color)
        for i in range(n - 1):
            a, b = i * 4, i * 4 + 4
            tint = colors[min(len(colors) - 1, int(i / (n - 1) * len(colors)))]
            for k in range(4):
                j = (k + 1) % 4
                faces.append((a + k, b + k, b + j, a + j))
                tints.append((edge or tint) if k in (0, 3) and edge else tint)
        faces += [(0, 1, 2, 3), tuple(reversed(range((n - 1) * 4, n * 4)))]
        tints += [colors[0], colors[-1]]
        self.add(verts, faces, tints, tone, weights)

    def ring(self, center, radius, thickness, segments, sides, color, axis=(0, 0, 1), arc=360.0, start=0.0, flat=1.0, taper=False):
        """Torus, or an open horn-like arc."""
        turn = Vector((0, 0, 1)).rotation_difference(Vector(axis).normalized()).to_matrix()
        closed = arc >= 359.9
        count = segments if closed else segments + 1
        verts, tone = [], []
        for i in range(count):
            a = math.radians(start + arc * i / segments)
            out = Vector((math.cos(a), math.sin(a), 0))
            r = thickness * (math.sin(math.pi * min(max(i / segments, 0.02), 0.98)) if taper else 1.0)
            for k in range(sides):
                b = 2 * math.pi * k / sides
                verts.append(Vector(center) + turn @ (out * (radius + math.cos(b) * r) + Vector((0, 0, math.sin(b) * r * flat))))
                tone.append(math.sin(b) * 0.2)
        colors = [color] if isinstance(color, str) else list(color)
        faces, tints = [], []
        for i in range(segments):
            a, b = i * sides, ((i + 1) % count) * sides
            for k in range(sides):
                j = (k + 1) % sides
                faces.append((a + k, b + k, b + j, a + j))
                tints.append(colors[i % len(colors)])
        if not closed:
            faces += [tuple(range(sides)), tuple(reversed(range((count - 1) * sides, count * sides)))]
            tints += [colors[0], colors[-1]]
        self.add(verts, faces, tints, tone)

    def crystal(self, base, tip, radius, color, sides=5, lean=0.0, seed=0):
        base, tip = Vector(base), Vector(tip)
        middle = base.lerp(tip, 0.66)
        self.tube([base, middle, tip], [radius * 0.7, radius, 0], sides, color, tones=(-0.5, 0.1, 0.7), spin=seed * 37)

    def eye(self, center, radius, direction=(0, -1, 0), white="eye", pupil="black", slit=0.35, lid=None, tall=0.66, hood=0.42):
        """Eyeball with a slit pupil that looks along direction."""
        center, direction = Vector(center), Vector(direction).normalized()
        self.ball(center, radius, white, 1)
        side = direction.cross(Vector((0, 0, 1))).normalized()
        up = side.cross(direction)
        front = center + direction * radius * 0.97
        if pupil:
            outline = [front + side * math.cos(a) * radius * slit + up * math.sin(a) * radius * tall for a in (2 * math.pi * k / 8 for k in range(8))]
            self.add([front + direction * radius * 0.10] + outline, [(0, k + 1, (k + 1) % 8 + 1) for k in range(8)], pupil)
            self.add([front + direction * radius * 0.10] + outline, [(0, (k + 1) % 8 + 1, k + 1) for k in range(8)], pupil)
        if lid:
            self.ball(center + up * radius * hood - direction * radius * 0.1, (radius * 1.12, radius * 1.12, radius * 0.72), lid, 1)

    # ------------------------------------------------------------ finished mesh

    def object(self, name, armature=None):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        layer = mesh.uv_layers.new(name="UVMap")
        low, high = min(v.z for v in self.verts), max(v.z for v in self.verts)
        rng = random.Random(7)
        for polygon in mesh.polygons:
            u = (NAMES.index(self.colors[polygon.index]) + 0.5) / COLUMNS
            glowing = PALETTE[self.colors[polygon.index]][3] >= 0.8
            face_tone = 0.0 if glowing else polygon.normal.z * 0.13 + rng.uniform(-0.035, 0.035)
            for loop in polygon.loop_indices:
                index = mesh.loops[loop].vertex_index
                height = (self.verts[index].z - low) / max(0.01, high - low)
                shade = 0.52 + face_tone + self.tones[index] * 0.30 + (0 if glowing else (height - 0.5) * 0.16)
                layer.data[loop].uv = (u, min(max(shade, 0.03), 0.97))
            polygon.use_smooth = self.smooth[polygon.index]
        mesh.materials.append(material())
        mesh.update()
        result = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(result)
        if armature is not None:
            groups = {}
            for index, weights in enumerate(self.weights):
                for bone, weight in weights:
                    groups.setdefault(bone, []).append((index, weight))
            for bone, entries in groups.items():
                assert bone in armature.data.bones, "%s has no bone %s" % (name, bone)
                group = result.vertex_groups.new(name=bone)
                for index, weight in entries:
                    group.add([index], weight, "REPLACE")
            result.parent = armature
            result.modifiers.new("Armature", "ARMATURE").object = armature
        return result


_spheres = {}


def sphere(detail):
    if detail not in _spheres:
        g = (1 + 5 ** 0.5) / 2
        points = [Vector(p).normalized() for p in ((-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1))]
        faces = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
                 (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        for _ in range(detail - 1):
            middle, split = {}, []

            def half(a, b):
                key = (min(a, b), max(a, b))
                if key not in middle:
                    middle[key] = len(points)
                    points.append(((points[a] + points[b]) / 2).normalized())
                return middle[key]
            for a, b, c in faces:
                ab, bc, ca = half(a, b), half(b, c), half(c, a)
                split += [(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]
            faces = split
        _spheres[detail] = (points, faces)
    return _spheres[detail]


# ---------------------------------------------------------------- texture and material

_material = None


def material():
    global _material
    if _material is None:
        _material = bpy.data.materials.new("TDPalette")
        _material.use_nodes = True
        nodes, links = _material.node_tree.nodes, _material.node_tree.links
        shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Roughness"].default_value = 0.7
        for file, socket in (("td_palette", "Base Color"), ("td_glow", "Emission Color")):
            texture = nodes.new("ShaderNodeTexImage")
            texture.image = bpy.data.images[file]
            links.new(texture.outputs["Color"], shader.inputs[socket])
        shader.inputs["Emission Strength"].default_value = 1.3
    return _material


def tone(color, k):
    """Shadows drift towards violet, lights towards warm yellow."""
    r, g, b = color
    if k < 0.5:
        s = k / 0.5
        dark = (r * 0.34 + 0.02, g * 0.30 + 0.01, b * 0.46 + 0.05)
        return tuple(d + (c - d) * s for c, d in zip((r, g, b), dark))
    s = (k - 0.5) / 0.5
    light = (min(1, r * 1.22 + 0.10), min(1, g * 1.22 + 0.08), min(1, b * 1.12 + 0.03))
    return tuple(c + (d - c) * s for c, d in zip((r, g, b), light))


def make_palette(out):
    import numpy
    width = COLUMNS * COLUMN
    for file, glowing in (("td_palette", False), ("td_glow", True)):
        pixels = numpy.zeros((HEIGHT, width, 4), dtype=numpy.float32)
        pixels[..., 3] = 1
        for index, name in enumerate(NAMES):
            r, g, b, glow = PALETTE[name]
            for y in range(HEIGHT):
                k = y / (HEIGHT - 1)
                if glowing:
                    color = [c * glow * (0.45 + 0.75 * k) for c in (r, g, b)]
                else:
                    color = tone((r, g, b), k)
                pixels[y, index * COLUMN:(index + 1) * COLUMN, :3] = [min(1.0, c) for c in color]
        image = bpy.data.images.new(file, width, HEIGHT)
        image.pixels.foreach_set(pixels.ravel())
        image.filepath_raw = os.path.join(out, file + ".png")
        image.file_format = "PNG"
        image.save()


# ---------------------------------------------------------------- bones and animation

def make_armature(name, bones):
    """bones: name -> (head, parent). Every bone has the model's axes, so rotations read the same everywhere:
    +x leans forward, +z turns left, +y tips to the model's left side."""
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for bone, (head, parent) in bones.items():
        edit = data.edit_bones.new(bone)
        edit.head = head
        edit.tail = Vector(head) + Vector((0, 0.5, 0))
        edit.roll = 0
        if parent:
            edit.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pose in rig.pose.bones:
        pose.rotation_mode = "XYZ"
    return rig


def chain(bones, prefix, points, parent):
    """Adds bones prefix0.. with their joints at the points; returns the names."""
    names = []
    for i, p in enumerate(points):
        name = "%s%d" % (prefix, i)
        bones[name] = (tuple(p), parent if i == 0 else names[-1])
        names.append(name)
    return names


class Pose:
    """Adds up what several movements want from a bone."""

    def __init__(self, rig):
        self.rig, self.values = rig, {}

    def __call__(self, bone, rot=(0, 0, 0), loc=(0, 0, 0), scale=1.0):
        scale = (scale,) * 3 if isinstance(scale, (int, float)) else scale
        r, l, s = self.values.get(bone, ((0, 0, 0), (0, 0, 0), (1, 1, 1)))
        self.values[bone] = (tuple(a + b for a, b in zip(r, rot)), tuple(a + b for a, b in zip(l, loc)), tuple(a * b for a, b in zip(s, scale)))

    def apply(self):
        for pose in self.rig.pose.bones:
            r, l, s = self.values.get(pose.name, ((0, 0, 0), (0, 0, 0), (1, 1, 1)))
            pose.rotation_euler = [math.radians(a) for a in r]
            pose.location, pose.scale = l, s


def animate(rig, name, frames, keys, step=2):
    """keys(t, put) is called for t in 0..1; put(bone, rot=degrees, loc=, scale=) adds to the pose."""
    rig.animation_data_create()
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data.action = action
    for frame in list(range(0, frames, step)) + [frames]:
        put = Pose(rig)
        keys(frame / frames, put)
        put.apply()
        for pose in rig.pose.bones:
            for path in ("rotation_euler", "location", "scale"):
                pose.keyframe_insert(path, frame=frame)
    Pose(rig).apply()


def wave(t, turns=1.0, phase=0.0):
    return math.sin(2 * math.pi * (t * turns + phase))


def ease(t, a, b):
    """0 before a, 1 after b, smooth between."""
    k = max(0.0, min(1.0, (t - a) / (b - a)))
    return k * k * (3 - 2 * k)


def snap(t, a, b):
    """Like ease, but fast at first and with a small overshoot."""
    k = max(0.0, min(1.0, (t - a) / (b - a)))
    return 1 + 2.2 * (k - 1) ** 3 + 1.2 * (k - 1) ** 2


def hold(t, a, b, c, d):
    """Rises between a and b, falls between c and d."""
    return ease(t, a, b) * (1 - ease(t, c, d))


def sway(put, names, t, amount, turns=1, lag=0.13, axis=0, phase=0.0, grow=1.0):
    """Follow-through along a chain: every joint repeats the one before it a little later."""
    for i, name in enumerate(names):
        rot = [0, 0, 0]
        rot[axis] = amount * (grow ** i) * wave(t, turns, phase - i * lag)
        put(name, rot)


def step_leg(put, names, t, swing, bend, phase=0.0, turns=1, side=0.0):
    """One leg of a walk: hip swings, knee folds while the leg comes forward, foot stays level."""
    p = 2 * math.pi * (t * turns + phase)
    hip, fold = -swing * math.sin(p), bend * max(0.0, math.cos(p))
    put(names[0], (hip - fold * 0.35, side * fold * 0.2, 0))
    if len(names) > 1:
        put(names[1], (fold, 0, 0))
    if len(names) > 2:
        put(names[2], (-hip * 0.7 - fold * 0.6, 0, 0))


# ---------------------------------------------------------------- output

def clear():
    for collection in (bpy.data.objects, bpy.data.meshes, bpy.data.armatures, bpy.data.actions, bpy.data.cameras, bpy.data.lights):
        for item in list(collection):
            collection.remove(item)


def export(folder, name):
    animated = len(bpy.data.actions) > 0
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(folder, name + ".fbx"), use_selection=True, object_types={"MESH", "ARMATURE", "EMPTY"},
        axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=not animated,
        mesh_smooth_type="FACE", add_leaf_bones=False, use_armature_deform_only=False, path_mode="STRIP",
        bake_anim=animated, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0)


def preview(path, size=420, action=None, when=0.0, frame=None, direction=(0.55, -1.0, 0.32)):
    """Renders the model; frame=(center, radius) keeps the camera the same between pictures. Returns that frame."""
    scene = bpy.context.scene
    for rig in (o for o in bpy.data.objects if o.type == "ARMATURE"):
        if rig.animation_data:
            rig.animation_data.action = bpy.data.actions[action] if action else None
        if action:
            scene.frame_set(int(when * bpy.data.actions[action].frame_range[1]))
        else:
            Pose(rig).apply()
    bpy.context.view_layer.update()
    if frame is None:
        corners = [o.matrix_world @ Vector(c) for o in bpy.data.objects if o.type == "MESH" for c in o.bound_box]
        low = Vector([min(c[i] for c in corners) for i in range(3)])
        high = Vector([max(c[i] for c in corners) for i in range(3)])
        frame = ((low + high) / 2, (high - low).length / 2)
    center, radius = frame
    direction = Vector(direction).normalized()
    camera = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(camera)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = radius * 1.9
    camera.data.clip_end = 5000
    camera.location = center + direction * radius * 4
    camera.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera
    extra = [camera]
    for energy, rotation in ((3.4, (50, 8, 28)), (1.3, (70, 0, -120))):
        light = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        light.data.energy = energy
        light.rotation_euler = [math.radians(a) for a in rotation]
        scene.collection.objects.link(light)
        extra.append(light)
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.view_settings.view_transform = "Standard"
    scene.world.use_nodes = True
    background = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs[0].default_value = (0.32, 0.40, 0.55, 1)
    background.inputs[1].default_value = 0.75
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in extra:
        bpy.data.objects.remove(o)
    return frame
