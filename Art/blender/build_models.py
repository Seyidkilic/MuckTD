"""Builds the MuckTD creatures and bosses (low-poly, one shared palette texture, armature animations) as FBX files.

    blender -b --factory-startup -P build_models.py -- <output folder> [preview folder or -] [part/parts]

Conventions: 1 unit = 1 game unit, up is +Z, models face -Y (forward, +Z, in Unity).
"""
import math
import os
import random
import sys

import bpy
from mathutils import Euler, Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = ARGS[0]
PREVIEW = ARGS[1] if len(ARGS) > 1 and ARGS[1] != "-" else None
PART, PARTS = (int(n) for n in ARGS[2].split("/")) if len(ARGS) > 2 else (0, 1)
FPS = 30

# name: (r, g, b, glow)
PALETTE = {
    "shell": (0.20, 0.13, 0.14, 0), "shell_light": (0.34, 0.21, 0.20, 0), "ember": (1.00, 0.42, 0.10, 1.0), "ember_hot": (1.00, 0.80, 0.30, 1.0),
    "iron": (0.52, 0.55, 0.61, 0), "iron_dark": (0.27, 0.29, 0.35, 0), "steel": (0.76, 0.80, 0.87, 0), "rust": (0.58, 0.30, 0.17, 0),
    "gold": (1.00, 0.74, 0.20, 0.1), "gold_dark": (0.70, 0.45, 0.12, 0),
    "bark": (0.36, 0.24, 0.16, 0), "bark_dark": (0.24, 0.16, 0.11, 0), "bark_light": (0.52, 0.37, 0.24, 0),
    "leaf": (0.33, 0.62, 0.24, 0), "leaf_light": (0.52, 0.78, 0.30, 0), "leaf_dark": (0.19, 0.42, 0.20, 0), "moss": (0.42, 0.56, 0.24, 0),
    "heal": (0.45, 1.00, 0.45, 1.0), "bone": (0.90, 0.86, 0.74, 0), "bone_dark": (0.70, 0.64, 0.52, 0),
    "cloth": (0.25, 0.17, 0.42, 0), "cloth_dark": (0.15, 0.10, 0.27, 0), "cloth_light": (0.39, 0.27, 0.62, 0), "hex": (0.80, 0.35, 1.00, 1.0), "hex_light": (0.95, 0.72, 1.00, 1.0),
    "slime": (0.30, 0.82, 0.62, 0.15), "slime_light": (0.55, 0.96, 0.75, 0.25), "slime_dark": (0.16, 0.55, 0.47, 0.05), "slime_core": (0.95, 1.00, 0.45, 1.0),
    "white": (0.96, 0.96, 0.98, 0), "black": (0.06, 0.06, 0.09, 0),
    "stone": (0.52, 0.54, 0.58, 0), "stone_dark": (0.36, 0.38, 0.43, 0), "stone_light": (0.70, 0.72, 0.76, 0),
    "ice": (0.62, 0.86, 1.00, 0.2), "ice_deep": (0.30, 0.56, 0.86, 0.05), "ice_glow": (0.55, 0.95, 1.00, 1.0), "chitin": (0.17, 0.24, 0.40, 0), "chitin_light": (0.29, 0.40, 0.60, 0),
    "void": (0.10, 0.07, 0.18, 0), "void_light": (0.22, 0.15, 0.38, 0), "void_glow": (0.60, 0.25, 1.00, 1.0), "void_eye": (1.00, 0.30, 0.55, 1.0),
    "eye": (1.00, 0.85, 0.30, 1.0),
}
NAMES = list(PALETTE)
CELLS = 8


def cell_uv(color):
    index = NAMES.index(color)
    return ((index % CELLS + 0.5) / CELLS, (index // CELLS + 0.5) / CELLS)


class Model:
    """Collects flat-coloured faces; every face belongs to one bone."""

    def __init__(self):
        self.verts, self.faces, self.colors, self.bones = [], [], [], []
        self.bone = None
        self.matrix = Matrix.Identity(4)

    def add(self, points, faces, colors):
        base = len(self.verts)
        self.verts += [tuple(self.matrix @ Vector(p)) for p in points]
        flip = self.matrix.determinant() < 0
        for i, face in enumerate(faces):
            face = tuple(base + v for v in face)
            self.faces.append(tuple(reversed(face)) if flip else face)
            self.colors.append(colors if isinstance(colors, str) else colors[i % len(colors)])
            self.bones.append(self.bone)

    def box(self, center, size, color, rot=(0, 0, 0), taper=1.0, top=None):
        """taper scales the top face; top is an optional colour for it."""
        turn = Euler([math.radians(a) for a in rot]).to_matrix()
        x, y, z = (s / 2 for s in size)
        points = []
        for sz, k in ((-z, 1.0), (z, taper)):
            for sx, sy in ((-x, -y), (x, -y), (x, y), (-x, y)):
                points.append(Vector(center) + turn @ Vector((sx * k, sy * k, sz)))
        faces = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        self.add(points, faces, [color, top or color, color, color, color, color])

    def prism(self, start, end, r1, r2, sides, color, spin=0.0, cap=None):
        start, end = Vector(start), Vector(end)
        axis = (end - start).normalized()
        side = axis.orthogonal().normalized()
        if abs(axis.z) > 0.99:
            side = Vector((1, 0, 0))
        other = axis.cross(side)
        points = []
        for center, radius in ((start, r1), (end, r2)):
            for i in range(sides):
                a = 2 * math.pi * i / sides + math.radians(spin)
                points.append(center + (side * math.cos(a) + other * math.sin(a)) * radius)
        faces = [(i, (i + 1) % sides, sides + (i + 1) % sides, sides + i) for i in range(sides)]
        colors = [color] * sides if isinstance(color, str) else [color[i % len(color)] for i in range(sides)]
        if r1 > 1e-4:
            faces.append(tuple(reversed(range(sides))))
            colors.append(cap or colors[0])
        if r2 > 1e-4:
            faces.append(tuple(range(sides, 2 * sides)))
            colors.append(cap or colors[0])
        self.add(points, faces, colors)

    def crystal(self, base, tip, radius, colors, sides=5):
        base, tip = Vector(base), Vector(tip)
        middle = base.lerp(tip, 0.62)
        self.prism(base, middle, radius * 0.72, radius, sides, colors)
        self.prism(middle, tip, radius, 0.0, sides, colors)

    def gem(self, center, radius, height, colors, sides=6):
        center = Vector(center)
        self.prism(center, center + Vector((0, 0, height)), radius, 0.0, sides, colors)
        self.prism(center, center - Vector((0, 0, height)), radius, 0.0, sides, colors)

    def ring(self, center, radius, width, depth, segments, colors, axis="Y", arc=360.0, start=0.0):
        """Flat ring with a square cross-section around the given axis."""
        turn = {"Y": Matrix.Identity(3), "Z": Euler((math.pi / 2, 0, 0)).to_matrix(), "X": Euler((0, 0, math.pi / 2)).to_matrix()}[axis]
        closed = arc >= 359.9
        count = segments if closed else segments + 1
        points = []
        for i in range(count):
            a = math.radians(start + arc * i / segments)
            for r, d in ((radius - width / 2, -depth / 2), (radius + width / 2, -depth / 2), (radius + width / 2, depth / 2), (radius - width / 2, depth / 2)):
                points.append(Vector(center) + turn @ Vector((math.cos(a) * r, d, math.sin(a) * r)))
        faces, tints = [], []
        for i in range(segments):
            a, b = i * 4, ((i + 1) % count) * 4
            tint = colors if isinstance(colors, str) else colors[i % len(colors)]
            for k in range(4):
                faces.append((a + k, a + (k + 1) % 4, b + (k + 1) % 4, b + k))
                tints.append(tint)
        if not closed:
            faces += [(3, 2, 1, 0), tuple((count - 1) * 4 + k for k in range(4))]
            tints += [tints[0], tints[-1]]
        self.add(points, faces, tints)

    def blob(self, center, radius, colors, squash=1.0, seed=0, rough=0.12):
        """Low-poly sphere for foliage and clouds."""
        colors = (colors,) if isinstance(colors, str) else colors
        rng = random.Random(seed)
        rings, sides = 4, 7
        points = [Vector((0, 0, -radius * squash))]
        for r in range(1, rings):
            polar = math.pi * r / rings
            for s in range(sides):
                a = 2 * math.pi * (s + 0.5 * (r % 2)) / sides
                k = radius * (1 + rng.uniform(-rough, rough))
                points.append(Vector((math.sin(polar) * math.cos(a) * k, math.sin(polar) * math.sin(a) * k, -math.cos(polar) * k * squash)))
        points.append(Vector((0, 0, radius * squash)))
        points = [Vector(center) + p for p in points]
        faces, tints = [], []
        def ring_index(r, s):
            return 1 + (r - 1) * sides + s % sides
        for s in range(sides):
            faces.append((0, ring_index(1, s + 1), ring_index(1, s)))
            tints.append(colors[0])
            for r in range(1, rings - 1):
                off = r % 2
                a, b = ring_index(r, s), ring_index(r, s + 1)
                c, d = ring_index(r + 1, s), ring_index(r + 1, s + 1)
                if off:
                    faces += [(a, b, d), (a, d, c)]
                else:
                    faces += [(a, b, c), (b, d, c)]
                shade = colors[min(len(colors) - 1, r)]
                tints += [shade, shade]
            faces.append((ring_index(rings - 1, s), ring_index(rings - 1, s + 1), len(points) - 1))
            tints.append(colors[-1])
        self.add(points, faces, tints)

    def plate(self, outline, thickness, color, back=None, bulge=0.0):
        """Extruded polygon in the XZ plane facing -Y; bulge pushes the middle forward (shields, feathers)."""
        n = len(outline)
        cx, cz = sum(p[0] for p in outline) / n, sum(p[1] for p in outline) / n
        points = [(x, -thickness / 2, z) for x, z in outline] + [(x, thickness / 2, z) for x, z in outline]
        points += [(cx, -thickness / 2 - bulge, cz), (cx, thickness / 2 - bulge, cz)]
        area = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
        faces, tints = [], []
        for i in range(n):
            j = (i + 1) % n
            group = [(i, j, 2 * n), (n + j, n + i, 2 * n + 1), (j, i, n + i, n + j)]
            if area < 0:
                group = [tuple(reversed(f)) for f in group]
            faces += group
            tints += [color if isinstance(color, str) else color[i % len(color)], back or (color if isinstance(color, str) else color[0]), back or (color if isinstance(color, str) else color[0])]
        self.add(points, faces, tints)

    def object(self, name, armature=None):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        layer = mesh.uv_layers.new(name="UVMap")
        for polygon in mesh.polygons:
            uv = cell_uv(self.colors[polygon.index])
            for loop in polygon.loop_indices:
                layer.data[loop].uv = uv
            polygon.use_smooth = False
        mesh.materials.append(material())
        mesh.update()
        result = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(result)
        if armature is not None:
            groups = {}
            for polygon in mesh.polygons:
                bone = self.bones[polygon.index] or "Root"
                groups.setdefault(bone, set()).update(polygon.vertices)
            for bone, vertices in groups.items():
                result.vertex_groups.new(name=bone).add(list(vertices), 1.0, "REPLACE")
            result.parent = armature
            result.modifiers.new("Armature", "ARMATURE").object = armature
        return result


_material = None


def material():
    global _material
    if _material is None:
        _material = bpy.data.materials.new("TDPalette")
        _material.use_nodes = True
        nodes, links = _material.node_tree.nodes, _material.node_tree.links
        shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        shader.inputs["Roughness"].default_value = 0.75
        for file, socket in (("td_palette", "Base Color"), ("td_glow", "Emission Color")):
            texture = nodes.new("ShaderNodeTexImage")
            texture.image = bpy.data.images[file]
            texture.interpolation = "Closest"
            links.new(texture.outputs["Color"], shader.inputs[socket])
        shader.inputs["Emission Strength"].default_value = 1.6
    return _material


def make_palette():
    size = CELLS * 4
    for file, glowing in (("td_palette", False), ("td_glow", True)):
        image = bpy.data.images.new(file, size, size)
        pixels = [0.0, 0.0, 0.0, 1.0] * (size * size)
        for index, name in enumerate(NAMES):
            r, g, b, glow = PALETTE[name]
            k = glow if glowing else 1.0
            for y in range(4):
                for x in range(4):
                    at = ((index // CELLS * 4 + y) * size + index % CELLS * 4 + x) * 4
                    pixels[at:at + 3] = [r * k, g * k, b * k]
        image.pixels = pixels
        image.filepath_raw = os.path.join(OUT, file + ".png")
        image.file_format = "PNG"
        image.save()


def make_armature(name, bones):
    """bones: name -> (head, parent). All bones point up, so rotations are in model axes."""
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


def animate(rig, name, frames, keys, step=2):
    """keys(t, set) is called for t in 0..1; set(bone, rot=(x, y, z) degrees, loc=(x, y, z), scale=k)."""
    rig.animation_data_create()
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data.action = action
    for frame in list(range(0, frames, step)) + [frames]:
        for pose in rig.pose.bones:
            pose.rotation_euler, pose.location, pose.scale = (0, 0, 0), (0, 0, 0), (1, 1, 1)

        def put(bone, rot=(0, 0, 0), loc=(0, 0, 0), scale=1.0):
            pose = rig.pose.bones[bone]
            pose.rotation_euler = [math.radians(a) for a in rot]
            pose.location = loc
            pose.scale = (scale, scale, scale) if isinstance(scale, (int, float)) else scale

        keys(frame / frames, put)
        for pose in rig.pose.bones:
            for path in ("rotation_euler", "location", "scale"):
                pose.keyframe_insert(path, frame=frame)
    for pose in rig.pose.bones:
        pose.rotation_euler, pose.location, pose.scale = (0, 0, 0), (0, 0, 0), (1, 1, 1)


def marker(name, position):
    empty = bpy.data.objects.new(name, None)
    empty.location = position
    bpy.context.scene.collection.objects.link(empty)


def wave(t, turns=1.0, phase=0.0):
    return math.sin(2 * math.pi * (t * turns + phase))


def ease(t, a, b):
    """0 before a, 1 after b, smooth between."""
    k = max(0.0, min(1.0, (t - a) / (b - a)))
    return k * k * (3 - 2 * k)


# ---------------------------------------------------------------- shared movements

def die_forward(rig, frames=42, drop=0.0):
    def death(t, put):
        kneel, fall = ease(t, 0, 0.4), ease(t, 0.4, 0.85)
        put("Root", (84 * fall, 0, 0), (0, 0, -drop * kneel * (1 - fall) + 0.2 * fall))
        put("Body", (12 * kneel, 0, 0))
        put("Head", (26 * kneel, 0, 0))
        put("ArmL", (30 * kneel, 0, 20 * fall))
        put("ArmR", (-34 * kneel, 0, -20 * fall))
        if "LegL" in rig.pose.bones:
            put("LegL", (-46 * kneel * (1 - fall), 0, 0))
            put("LegR", (42 * kneel * (1 - fall), 0, 0))
    animate(rig, "Death", frames, death)


def humanoid_walk(put, t, swing, bounce, lean=4):
    put("Body", (lean, 0, 4 * wave(t)), (0, 0, bounce * abs(wave(t))))
    put("LegL", (swing * wave(t), 0, 0))
    put("LegR", (-swing * wave(t), 0, 0))
    put("ArmL", (-swing * 0.6 * wave(t), 0, 0))
    put("ArmR", (swing * 0.4 * wave(t), 0, 0))


def tripod(put, t, swing, lift, pairs):
    """Insect legs: the two groups swing in opposite directions and lift while moving forward."""
    for group, bones in enumerate(pairs):
        phase = 0.5 * group
        for bone in bones:
            put(bone, (0, 0, swing * wave(t, 1, phase)), (0, 0, lift * max(0.0, wave(t, 1, phase + 0.25))))


# ---------------------------------------------------------------- creatures

def ember_mite():
    """Small beetle carrying a burning sac: runs to buildings and explodes."""
    rig = make_armature("ember_mite_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, 0.55), "Root"), "Head": ((0, -0.62, 0.6), "Body"), "Sac": ((0, 0.45, 0.85), "Body"),
        "LegsA": ((0, 0, 0.45), "Root"), "LegsB": ((0, 0, 0.45), "Root")})
    m = Model()
    m.bone = "Body"
    m.blob((0, 0.05, 0.62), 0.62, ("shell", "shell_light", "shell"), 0.62, 3)
    for side in (-1, 1):
        m.box((side * 0.30, -0.12, 0.93), (0.34, 0.62, 0.10), "shell_light", (0, side * 22, side * 8), 0.8)
        m.box((side * 0.12, -0.10, 0.99), (0.05, 0.62, 0.06), "ember", (0, side * 12, 0))
    m.bone = "Sac"
    m.blob((0, 0.55, 0.95), 0.50, ("ember", "ember_hot", "ember"), 0.95, 5, 0.06)
    m.ring((0, 0.42, 0.92), 0.46, 0.09, 0.12, 8, "shell")
    m.crystal((0, 0.72, 1.30), (0.05, 0.95, 1.85), 0.11, ("ember_hot", "ember"))
    m.bone = "Head"
    m.blob((0, -0.72, 0.58), 0.30, ("shell_light", "shell"), 0.85, 8)
    for side in (-1, 1):
        m.box((side * 0.15, -0.95, 0.68), (0.10, 0.08, 0.09), "eye")
        m.prism((side * 0.13, -0.92, 0.48), (side * 0.10, -1.28, 0.42), 0.07, 0.0, 4, "bone")
        m.prism((side * 0.10, -0.85, 0.80), (side * 0.32, -1.15, 1.20), 0.03, 0.02, 4, "shell_light")
        m.gem((side * 0.32, -1.15, 1.22), 0.06, 0.08, ("ember", "ember_hot"), 4)
    for i, y in enumerate((-0.38, 0.05, 0.48)):
        for side in (-1, 1):
            m.bone = "LegsA" if (i + (side > 0)) % 2 else "LegsB"
            m.prism((side * 0.42, y, 0.52), (side * 0.85, y * 1.25, 0.70), 0.07, 0.06, 5, "shell_light")
            m.prism((side * 0.85, y * 1.25, 0.72), (side * 1.05, y * 1.4, 0.0), 0.06, 0.02, 5, "shell")
    m.object("ember_mite", rig)

    def idle(t, put):
        put("Body", (0, 0, 0), (0, 0, 0.03 * wave(t)))
        put("Sac", scale=1.0 + 0.07 * wave(t, 2))
        put("Head", (0, 0, 9 * wave(t)))

    def walk(t, put):
        put("Body", (0, 3 * wave(t), 5 * wave(t)), (0, 0, 0.05 * abs(wave(t, 1))))
        put("Sac", (6 * wave(t, 2), 0, 0), scale=1.0 + 0.10 * wave(t, 2))
        put("Head", (0, 0, -6 * wave(t)))
        tripod(put, t, 20, 0.10, (("LegsA",), ("LegsB",)))

    def attack(t, put):
        swell = ease(t, 0, 0.85)
        put("Body", (-10 * swell, 0, 7 * wave(t, 9) * swell), (0, 0, 0.12 * swell))
        put("Sac", (0, 0, 0), scale=1.0 + 0.85 * swell + 0.08 * wave(t, 6))
        put("Head", (18 * swell, 0, 0))

    def death(t, put):
        k = ease(t, 0, 0.5)
        put("Root", (0, 172 * k, 0), (0, 0, 1.0 * k + 0.35 * math.sin(math.pi * k)))
        put("Sac", scale=max(0.15, 1 - 0.85 * k))
        put("LegsA", (0, 0, 14 * wave(t, 3) * (1 - t)))
        put("LegsB", (0, 0, -14 * wave(t, 3) * (1 - t)))

    animate(rig, "Idle", 40, idle)
    animate(rig, "Walk", 12, walk, 1)
    animate(rig, "Attack", 24, attack, 1)
    animate(rig, "Death", 24, death)


def siege_beetle():
    """Iron-clad ram: ignores players, wrecks towers and the Core."""
    rig = make_armature("siege_beetle_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, 1.5), "Root"), "Head": ((0, -1.6, 1.5), "Body"),
        "LegsA": ((0, 0, 1.2), "Root"), "LegsB": ((0, 0, 1.2), "Root")})
    m = Model()
    m.bone = "Body"
    m.blob((0, 0.25, 1.65), 1.55, ("shell", "shell_light", "shell"), 0.68, 11, 0.05)
    for i, (y, w, z, h) in enumerate(((-0.95, 2.3, 2.15, -16), (-0.05, 2.75, 2.45, 0), (0.95, 2.35, 2.25, 18))):
        m.box((0, y, z), (w, 0.98, 0.42), ("iron", "steel", "iron")[i], (h, 0, 0), 0.72, "steel")
        for side in (-1, 1):
            m.box((side * (w * 0.5 + 0.02), y, z - 0.48), (0.34, 0.86, 0.95), "iron_dark", (0, side * -20, 0), 0.8)
            m.prism((side * w * 0.28, y, z + 0.15), (side * w * 0.34, y + 0.1, z + 0.75), 0.17, 0, 5, ("rust", "iron_dark"))
    m.box((0, 0.0, 2.72), (0.32, 2.5, 0.18), "gold_dark")
    m.bone = "Head"
    m.box((0, -1.85, 1.5), (1.35, 0.95, 1.05), "iron_dark", (0, 0, 0), 0.85)
    m.box((0, -2.36, 1.55), (1.05, 0.16, 0.75), "iron", (0, 0, 0), 0.8)
    for side in (-1, 1):
        m.box((side * 0.36, -2.46, 1.62), (0.26, 0.08, 0.12), "ember", (0, side * 14, 0))
        m.prism((side * 0.62, -1.95, 1.35), (side * 1.02, -2.75, 1.15), 0.20, 0.0, 5, ("bone", "bone_dark"))
    m.prism((0, -2.2, 1.95), (0, -3.0, 2.25), 0.38, 0.30, 6, ("steel", "iron"))
    m.prism((0, -3.0, 2.25), (0, -3.75, 2.95), 0.30, 0.0, 6, ("steel", "iron"))
    for i, y in enumerate((-0.85, 0.2, 1.2)):
        for side in (-1, 1):
            m.bone = "LegsA" if (i + (side > 0)) % 2 else "LegsB"
            m.prism((side * 1.05, y, 1.35), (side * 1.85, y * 1.12, 1.55), 0.25, 0.21, 6, "shell_light")
            m.prism((side * 1.85, y * 1.12, 1.62), (side * 2.15, y * 1.2, 0.15), 0.23, 0.14, 6, ("iron_dark", "iron"))
            m.box((side * 2.15, y * 1.2 - 0.08, 0.1), (0.42, 0.55, 0.2), "shell")
    m.object("siege_beetle", rig)

    def idle(t, put):
        put("Body", (0, 0, 0), (0, 0, 0.05 * wave(t)))
        put("Head", (3 * wave(t), 0, 6 * wave(t, 1, 0.2)))

    def walk(t, put):
        put("Body", (0, 2.5 * wave(t), 2 * wave(t)), (0, 0, 0.07 * abs(wave(t))))
        put("Head", (4 * wave(t, 2), 0, 0))
        tripod(put, t, 14, 0.20, (("LegsA",), ("LegsB",)))

    def attack(t, put):
        back, ram = ease(t, 0, 0.4), ease(t, 0.42, 0.54)
        fade = 1 - ease(t, 0.7, 1)
        put("Root", (0, 0, 0), (0, (0.75 * back * (1 - ram) - 1.1 * ram) * fade, 0))
        put("Body", (-7 * back * (1 - ram) + 10 * ram * fade, 0, 0))
        put("Head", ((26 * back * (1 - ram) - 34 * ram) * fade, 0, 0))

    def death(t, put):
        k = ease(t, 0.05, 0.5)
        put("Body", (0, 0, 0), (0, 0, -0.75 * k))
        put("Head", (24 * k, 0, 10 * k))
        put("LegsA", (0, 0, 24 * k), (0, 0, -0.1 * k))
        put("LegsB", (0, 0, -24 * k), (0, 0, -0.1 * k))

    animate(rig, "Idle", 50, idle)
    animate(rig, "Walk", 24, walk, 1)
    animate(rig, "Attack", 38, attack)
    animate(rig, "Death", 30, death)


def moss_shaman():
    """Hunched forest priest: heals the wave around it."""
    rig = make_armature("moss_shaman_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, 1.0), "Root"), "Head": ((0, -0.35, 2.05), "Body"), "ArmL": ((0.55, -0.1, 1.85), "Body"),
        "ArmR": ((-0.55, -0.1, 1.85), "Body"), "LegL": ((0.25, 0, 1.0), "Root"), "LegR": ((-0.25, 0, 1.0), "Root")})
    m = Model()
    m.bone = "Body"
    m.prism((0, 0.05, 0.55), (0, -0.05, 2.1), 0.78, 0.46, 8, ("leaf_dark", "moss", "leaf_dark", "leaf"))
    for i in range(10):
        a = 2 * math.pi * i / 10
        m.box((math.cos(a) * 0.72, math.sin(a) * 0.72 + 0.05, 0.72), (0.34, 0.10, 0.62), ("leaf", "leaf_light", "moss")[i % 3], (-14, 0, math.degrees(a) + 90), 1.3)
    for i in range(8):
        a = 2 * math.pi * i / 8
        m.box((math.cos(a) * 0.58, math.sin(a) * 0.55, 1.95), (0.36, 0.12, 0.42), ("leaf_light", "leaf")[i % 2], (-28, 0, math.degrees(a) + 90), 1.35)
    m.box((0, -0.62, 1.35), (0.30, 0.08, 0.34), "bone", (8, 0, 0), 0.7)
    m.bone = "Head"
    m.box((0, -0.45, 2.30), (0.62, 0.62, 0.66), "bark", taper=0.8)
    m.box((0, -0.79, 2.28), (0.52, 0.10, 0.62), "bone", (0, 0, 0), 0.8)
    for side in (-1, 1):
        m.box((side * 0.13, -0.86, 2.36), (0.13, 0.05, 0.10), "heal")
        m.prism((side * 0.25, -0.35, 2.58), (side * 0.62, -0.20, 3.15), 0.08, 0.06, 5, "bark_light")
        m.prism((side * 0.62, -0.20, 3.15), (side * 0.52, -0.30, 3.70), 0.06, 0.0, 5, "bark_light")
        m.prism((side * 0.50, -0.25, 2.98), (side * 0.95, -0.35, 3.25), 0.05, 0.0, 5, "bark_light")
        m.box((side * 0.75, -0.28, 3.12), (0.20, 0.05, 0.22), "leaf_light", (0, side * 40, 0))
    for side, bone in ((1, "ArmL"), (-1, "ArmR")):
        m.bone = bone
        m.prism((side * 0.55, -0.1, 1.88), (side * 0.80, -0.35, 1.30), 0.15, 0.12, 6, "bark")
        m.prism((side * 0.80, -0.35, 1.32), (side * 0.78, -0.85, 1.15), 0.12, 0.10, 6, "bark_light")
        m.blob((side * 0.78, -0.92, 1.14), 0.15, "bark_light", 1, 4)
    m.bone = "ArmR"
    m.prism((-0.78, -0.92, 0.0), (-0.78, -0.92, 2.85), 0.06, 0.07, 6, ("bark_dark", "bark"))
    m.crystal((-0.78, -0.92, 2.85), (-0.78, -0.92, 3.65), 0.20, ("heal", "leaf_light", "heal"))
    for i in range(3):
        a = 2 * math.pi * i / 3
        m.prism((-0.78, -0.92, 2.70), (-0.78 + math.cos(a) * 0.32, -0.92 + math.sin(a) * 0.32, 3.20), 0.05, 0.02, 4, "bark")
    for side, bone in ((1, "LegL"), (-1, "LegR")):
        m.bone = bone
        m.prism((side * 0.25, 0, 1.0), (side * 0.28, 0, 0.12), 0.16, 0.13, 6, "bark_dark")
        m.box((side * 0.28, -0.10, 0.08), (0.28, 0.46, 0.16), "bark")
    m.object("moss_shaman", rig)

    def idle(t, put):
        put("Body", (2 * wave(t), 0, 0), (0, 0, 0.03 * wave(t)))
        put("Head", (0, 6 * wave(t), 8 * wave(t, 1, 0.25)))
        put("ArmL", (6 * wave(t), 0, 0))

    def cast(t, put):
        up = ease(t, 0, 0.35) * (1 - ease(t, 0.75, 1))
        put("Body", (-10 * up, 0, 0), (0, 0, 0.10 * up))
        put("Head", (-18 * up, 0, 0))
        put("ArmR", (-38 * up, 0, 6 * wave(t, 4) * up), (0, 0, 0.55 * up))
        put("ArmL", (-120 * up, 0, 20 * up))

    def attack(t, put):
        lift, hit = ease(t, 0, 0.4), ease(t, 0.45, 0.58)
        fade = 1 - ease(t, 0.75, 1)
        put("Body", ((-10 * lift + 26 * hit) * fade, 0, 0))
        put("ArmR", ((-50 * lift + 72 * hit) * fade, 0, 0))

    animate(rig, "Idle", 56, idle)
    animate(rig, "Walk", 26, lambda t, put: humanoid_walk(put, t, 30, 0.07, 8))
    animate(rig, "Attack", 32, attack)
    animate(rig, "Cast", 40, cast)
    die_forward(rig, 36, 0.3)


def hex_wraith():
    """Floating hooded spirit: curses towers so that they stop firing."""
    rig = make_armature("hex_wraith_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, 1.6), "Root"), "Head": ((0, -0.05, 2.75), "Body"), "ArmL": ((0.5, 0, 2.45), "Body"), "ArmR": ((-0.5, 0, 2.45), "Body"),
        "Tail": ((0, 0.05, 1.5), "Body"), "Orbit": ((0, 0, 2.0), "Body")})
    m = Model()
    m.bone = "Body"
    m.prism((0, 0, 1.45), (0, 0, 2.6), 0.50, 0.56, 8, ("cloth", "cloth_light", "cloth", "cloth_dark"))
    m.gem((0, -0.52, 2.05), 0.17, 0.26, ("hex", "hex_light"))
    for side in (-1, 1):
        m.box((side * 0.55, 0, 2.58), (0.52, 0.60, 0.26), "cloth_light", (0, side * 24, 0), 0.7)
        m.prism((side * 0.62, 0, 2.66), (side * 1.0, 0.1, 3.15), 0.10, 0, 4, "bone")
    m.bone = "Tail"
    m.prism((0, 0, 1.5), (0, 0.22, 0.85), 0.52, 0.40, 8, ("cloth", "cloth_dark"))
    for i in range(7):
        a = 2 * math.pi * i / 7
        m.prism((math.cos(a) * 0.28, 0.22 + math.sin(a) * 0.28, 0.98), (math.cos(a) * 0.42, 0.50 + math.sin(a) * 0.36, 0.12 + 0.12 * (i % 3)), 0.19, 0.0, 4, ("cloth_dark", "cloth"))
    m.bone = "Head"
    m.prism((0, 0.05, 2.62), (0, 0.12, 3.35), 0.44, 0.26, 7, ("cloth", "cloth_light"))
    m.prism((0, 0.12, 3.33), (0, 0.55, 3.72), 0.26, 0.0, 7, "cloth_dark")
    m.box((0, -0.33, 2.98), (0.46, 0.14, 0.52), "black", taper=0.8)
    for side in (-1, 1):
        m.box((side * 0.11, -0.42, 3.03), (0.11, 0.05, 0.07), "hex_light", (0, side * 22, 0))
    for side, bone in ((1, "ArmL"), (-1, "ArmR")):
        m.bone = bone
        m.prism((side * 0.58, 0, 2.45), (side * 0.90, -0.42, 1.95), 0.15, 0.24, 6, ("cloth", "cloth_light"))
        m.blob((side * 0.92, -0.50, 1.90), 0.12, "bone", 1, 2)
        for k in (-1, 0, 1):
            m.prism((side * 0.92 + k * 0.07, -0.55, 1.88), (side * 0.94 + k * 0.12, -0.92, 1.72), 0.035, 0.0, 4, "bone")
    m.bone = "Orbit"
    for i in range(3):
        a = 2 * math.pi * i / 3
        m.gem((math.cos(a) * 1.15, math.sin(a) * 1.15, 2.0 + 0.15 * (i - 1)), 0.11, 0.22, ("hex", "hex_light"), 4)
    m.object("hex_wraith", rig)

    def drift(t, put, lean):
        put("Body", (lean, 0, 3 * wave(t)), (0, 0, 0.14 * wave(t)))
        put("Tail", (lean * 1.4 + 8 * wave(t, 1, 0.3), 0, 6 * wave(t)))
        put("Head", (-lean * 0.5, 0, 5 * wave(t, 1, 0.2)))
        put("ArmL", (-10 - lean + 6 * wave(t), 0, 0))
        put("ArmR", (-10 - lean - 6 * wave(t), 0, 0))
        put("Orbit", (0, 0, 120 * t))

    def cast(t, put):
        up = ease(t, 0, 0.4) * (1 - ease(t, 0.72, 1))
        put("Body", (-12 * up, 0, 0), (0, 0, 0.35 * up))
        put("ArmL", (-10 - 95 * up, 0, -14 * up))
        put("ArmR", (-10 - 95 * up, 0, 14 * up))
        put("Head", (10 * up, 0, 0))
        put("Orbit", (0, 0, 360 * t), scale=1 + 0.5 * up)

    def death(t, put):
        k = ease(t, 0, 0.9)
        put("Body", (-30 * k, 0, 200 * k), (0, 0, 0.8 * math.sin(math.pi * k) - 1.1 * k), max(0.05, 1 - 0.9 * k))
        put("ArmL", (-120 * k, 0, 0))
        put("ArmR", (-120 * k, 0, 0))
        put("Orbit", (0, 0, 500 * t), scale=1 + 2 * k)

    animate(rig, "Idle", 60, lambda t, put: drift(t, put, 0))
    animate(rig, "Walk", 40, lambda t, put: drift(t, put, 20))
    animate(rig, "Attack", 34, cast)
    animate(rig, "Cast", 34, cast)
    animate(rig, "Death", 34, death)


def gloop():
    """Slime that splits into small ones."""
    rig = make_armature("gloop_rig", {"Root": ((0, 0, 0), None), "Body": ((0, 0, 0), "Root"), "Head": ((0, -0.7, 1.0), "Body"), "Core": ((0, 0.1, 1.0), "Body")})
    m = Model()
    m.bone = "Body"
    m.blob((0, 0, 0.92), 1.08, ("slime_dark", "slime", "slime_light", "slime_light"), 0.86, 21, 0.05)
    m.prism((0, 0, 0.0), (0, 0, 0.42), 1.22, 0.95, 9, ("slime_dark", "slime"))
    for x, y, r in ((0.85, 0.55, 0.24), (-0.75, 0.75, 0.30), (-1.0, -0.35, 0.20)):
        m.blob((x, y, r * 0.6), r, ("slime", "slime_light"), 0.8, int(r * 100))
    m.bone = "Core"
    for x, y, z, r in ((0.05, 0.35, 1.86, 0.17), (0.5, 0.1, 1.62, 0.12), (-0.45, 0.3, 1.62, 0.13)):
        m.blob((x, y, z), r, "slime_core", 1, 3)
    m.bone = "Head"
    for side in (-1, 1):
        m.blob((side * 0.34, -0.88, 1.28), 0.23, "white", 1, 6, 0.03)
        m.box((side * 0.32, -1.10, 1.28), (0.15, 0.06, 0.20), "black")
    m.box((0, -1.06, 0.84), (0.56, 0.12, 0.15), "black")
    for side in (-1, 1):
        m.prism((side * 0.18, -1.12, 0.91), (side * 0.18, -1.12, 0.77), 0.05, 0, 4, "white")
    m.object("gloop", rig)

    def squash(put, k, z=0.0, tilt=0.0):
        put("Body", (tilt, 0, 0), (0, 0, z), (1 + k * 0.5, 1 + k * 0.5, 1 - k))

    def hop(t, put):
        air = math.sin(math.pi * ease(t, 0.2, 0.8)) if 0.2 < t < 0.8 else 0.0
        land = math.exp(-((t - 0.88) / 0.07) ** 2) + math.exp(-((t - 0.10) / 0.09) ** 2)
        squash(put, 0.26 * land - 0.16 * air, 0.75 * air)

    def attack(t, put):
        crouch, leap = ease(t, 0, 0.35), ease(t, 0.38, 0.52)
        fade = 1 - ease(t, 0.72, 1)
        squash(put, (0.34 * crouch * (1 - leap) - 0.18 * leap) * fade, 0.45 * leap * fade, 24 * leap * fade)
        put("Head", (0, 0, 0), (0, -0.12 * leap * fade, 0), 1 + 0.3 * leap * fade)

    animate(rig, "Idle", 40, lambda t, put: squash(put, 0.06 * wave(t)))
    animate(rig, "Walk", 20, hop, 1)
    animate(rig, "Attack", 28, attack, 1)
    animate(rig, "Death", 20, lambda t, put: squash(put, 0.9 * ease(t, 0, 0.7)))


# ---------------------------------------------------------------- bosses

def grove_titan():
    """Day 5: walking oak. Stomps with roots."""
    rig = make_armature("grove_titan_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, 3.0), "Root"), "Head": ((0, -0.9, 5.8), "Body"), "ArmL": ((1.9, 0, 5.6), "Body"), "ArmR": ((-1.9, 0, 5.6), "Body"),
        "LegL": ((0.95, 0, 3.0), "Root"), "LegR": ((-0.95, 0, 3.0), "Root")})
    m = Model()
    m.bone = "Body"
    m.prism((0, 0.1, 2.7), (0, 0, 4.3), 1.25, 1.55, 9, ("bark", "bark_dark", "bark_light"))
    m.prism((0, 0, 4.3), (0, 0.1, 6.0), 1.55, 1.95, 9, ("bark", "bark_light", "bark_dark"))
    m.gem((0, -1.62, 4.75), 0.42, 0.62, ("heal", "leaf_light"))
    m.ring((0, -1.52, 4.75), 0.62, 0.16, 0.2, 8, "bark_dark")
    for side in (-1, 1):
        m.box((side * 1.75, 0.1, 5.95), (1.5, 1.7, 0.9), "stone", (0, side * 18, 8), 0.75, "moss")
        m.box((side * 0.85, -1.35, 3.55), (0.5, 0.3, 1.5), "stone_dark", (0, side * 12, 0), 0.7)
    for i, (x, y, z, r) in enumerate(((0, 0.6, 8.3, 1.75), (1.45, 0.4, 7.5, 1.25), (-1.45, 0.5, 7.6, 1.3), (0.3, 1.6, 7.3, 1.35), (0.7, -0.35, 8.0, 1.0), (-0.8, -0.2, 8.1, 1.05))):
        m.blob((x, y, z), r, ("leaf_dark", "leaf", "leaf_light"), 0.8, i + 30)
    m.prism((0, 0.4, 5.9), (0, 0.6, 7.6), 0.75, 0.5, 7, "bark")
    m.bone = "Head"
    m.box((0, -1.35, 6.05), (1.35, 1.2, 1.25), "bark_light", (6, 0, 0), 0.85)
    m.box((0, -1.98, 5.72), (0.95, 0.12, 0.26), "black", (6, 0, 0))
    for side in (-1, 1):
        m.box((side * 0.34, -1.97, 6.25), (0.34, 0.14, 0.18), "heal", (6, side * 18, 0))
        m.box((side * 0.36, -2.0, 6.46), (0.52, 0.22, 0.16), "bark_dark", (6, side * 18, 0))
        m.prism((side * 0.3, -1.95, 5.5), (side * 0.42, -2.25, 4.95), 0.14, 0.0, 5, "leaf_dark")
    m.prism((0, -1.95, 5.5), (0, -2.35, 4.7), 0.18, 0.0, 5, "moss")
    for side, bone in ((1, "ArmL"), (-1, "ArmR")):
        m.bone = bone
        m.prism((side * 2.0, 0, 5.7), (side * 2.75, -0.25, 3.9), 0.58, 0.48, 7, ("bark", "bark_dark"))
        m.prism((side * 2.75, -0.25, 4.0), (side * 2.85, -0.75, 2.0), 0.55, 0.78, 7, ("bark_light", "bark"))
        m.box((side * 2.85, -0.85, 1.55), (1.5, 1.4, 1.15), "stone", (0, 0, side * 8), 1.1, "stone_dark")
        for k in range(3):
            m.box((side * 2.85 + (k - 1) * 0.48, -1.55, 1.35), (0.42, 0.45, 0.75), "stone_light", (0, 0, 0), 0.85)
        m.blob((side * 2.95, 0.05, 4.6), 0.55, ("moss", "leaf"), 0.8, 9)
    for side, bone in ((1, "LegL"), (-1, "LegR")):
        m.bone = bone
        m.prism((side * 0.95, 0, 3.1), (side * 1.15, 0, 0.7), 0.68, 0.82, 7, ("bark_dark", "bark"))
        for a in range(5):
            b = math.radians(-160 + a * 35 + (0 if side > 0 else 0))
            m.prism((side * 1.15, 0, 0.75), (side * 1.15 + math.cos(b) * 1.15, math.sin(b) * 1.25, 0.05), 0.42, 0.10, 5, ("bark", "bark_light"))
    m.object("grove_titan", rig)

    def idle(t, put):
        put("Body", (2 * wave(t), 0, 0), (0, 0, 0.08 * wave(t)))
        put("Head", (0, 0, 9 * wave(t, 1, 0.2)))
        put("ArmL", (4 * wave(t), 0, 0))
        put("ArmR", (-4 * wave(t), 0, 0))

    def attack(t, put):
        lift, hit = ease(t, 0, 0.42), ease(t, 0.46, 0.57)
        fade = 1 - ease(t, 0.75, 1)
        put("Body", ((-14 * lift + 40 * hit) * fade, 0, 0), (0, 0, -0.4 * hit * fade))
        put("ArmL", ((-150 * lift + 105 * hit) * fade, 0, 0))
        put("ArmR", ((-150 * lift + 105 * hit) * fade, 0, 0))
        put("Head", ((-10 * lift) * fade, 0, 0))

    def cast(t, put):
        lift, stomp = ease(t, 0, 0.45), ease(t, 0.5, 0.58)
        fade = 1 - ease(t, 0.75, 1)
        put("LegR", ((-62 * lift + 62 * stomp), 0, 0), (0, 0, 0.9 * lift * (1 - stomp)))
        put("Body", ((-9 * lift + 18 * stomp) * fade, (7 * lift * (1 - stomp)), 0), (0, 0, -0.3 * stomp * fade))
        put("ArmL", (-40 * lift * fade, 24 * lift * fade, 0))
        put("ArmR", (-40 * lift * fade, -24 * lift * fade, 0))

    animate(rig, "Idle", 70, idle)
    animate(rig, "Walk", 44, lambda t, put: humanoid_walk(put, t, 24, 0.2))
    animate(rig, "Attack", 48, attack)
    animate(rig, "Cast", 48, cast)
    die_forward(rig, 60, 1.0)


def frost_matriarch():
    """Day 10: ice spider. Freezes towers and hatches a brood."""
    legs = [(side, i) for side in (1, -1) for i in range(4)]
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0, 2.5), "Root"), "Head": ((0, -1.3, 2.6), "Body"), "Abdomen": ((0, 1.0, 2.8), "Body")}
    for side, i in legs:
        bones["Leg%s%d" % ("L" if side > 0 else "R", i)] = ((side * 0.8, -0.75 + i * 0.5, 2.4), "Root")
    rig = make_armature("frost_matriarch_rig", bones)
    m = Model()
    m.bone = "Body"
    m.blob((0, 0, 2.5), 1.25, ("chitin", "chitin_light", "chitin"), 0.72, 13, 0.05)
    for i in range(5):
        m.crystal((0.0 + (i - 2) * 0.38, 0.1, 3.1), ((i - 2) * 0.62, 0.35, 4.2 - abs(i - 2) * 0.35), 0.19, ("ice", "ice_glow", "ice_deep"))
    m.bone = "Abdomen"
    m.blob((0, 2.45, 3.25), 1.95, ("chitin", "chitin_light", "ice_deep"), 0.85, 14, 0.05)
    for i in range(4):
        for side in (-1, 0, 1):
            y, z = 1.45 + i * 0.75, 4.65 - abs(i - 1.2) * 0.35 - abs(side) * 0.45
            m.crystal((side * 0.75, y, z - 0.25), (side * 1.35, y + 0.45, z + 1.25 - abs(side) * 0.3), 0.27, ("ice", "ice_deep", "ice_glow"))
    m.box((0, 1.05, 3.9), (0.5, 0.12, 1.0), "ice_glow", (-40, 0, 0), 0.4)
    m.prism((0, 4.1, 2.9), (0, 4.9, 2.4), 0.35, 0.0, 6, "chitin")
    m.bone = "Head"
    m.blob((0, -1.75, 2.55), 0.82, ("chitin_light", "chitin", "chitin_light"), 0.8, 15, 0.05)
    for side in (-1, 1):
        for x, z, s in ((0.24, 2.92, 0.20), (0.50, 2.78, 0.15), (0.20, 2.62, 0.12)):
            m.box((side * x, -2.44 + x * 0.35, z), (s, 0.10, s), "ice_glow", (0, 0, side * 24))
        m.prism((side * 0.28, -2.25, 2.25), (side * 0.42, -2.70, 1.75), 0.20, 0.15, 6, "chitin")
        m.prism((side * 0.42, -2.70, 1.78), (side * 0.18, -2.85, 0.95), 0.15, 0.0, 6, ("ice", "ice_glow"))
        m.crystal((side * 0.35, -1.55, 3.05), (side * 0.75, -1.25, 4.15), 0.17, ("ice_glow", "ice"))
    m.crystal((0, -1.6, 3.1), (0, -1.45, 4.6), 0.20, ("ice_glow", "ice"))
    for side, i in legs:
        m.bone = "Leg%s%d" % ("L" if side > 0 else "R", i)
        y0, a = -0.75 + i * 0.5, math.radians((-42, -14, 16, 44)[i])
        d = Vector((side * math.cos(a), math.sin(a), 0))
        hip, knee, ankle, foot = Vector((side * 0.85, y0, 2.4)), Vector((side * 0.85, y0, 4.0)) + d * 1.6, Vector((side * 0.85, y0, 1.7)) + d * 3.0, Vector((side * 0.85, y0, 0.0)) + d * 3.5
        m.prism(hip, knee, 0.24, 0.20, 6, ("chitin", "chitin_light"))
        m.prism(knee, ankle, 0.21, 0.15, 6, ("chitin_light", "chitin"))
        m.prism(ankle, foot, 0.15, 0.0, 6, ("ice_deep", "ice"))
        m.crystal(knee - Vector((0, 0, 0.1)), knee + Vector((0, 0, 0.75)), 0.15, ("ice", "ice_glow"))
    m.object("frost_matriarch", rig)

    def scuttle(t, put, swing, lift):
        for side, i in legs:
            phase = 0.5 * ((i + (side > 0)) % 2)
            put("Leg%s%d" % ("L" if side > 0 else "R", i), (0, -side * lift * max(0.0, wave(t, 1, phase + 0.25)), side * swing * wave(t, 1, phase)))

    def idle(t, put):
        put("Body", (0, 0, 0), (0, 0, 0.08 * wave(t)))
        put("Abdomen", (3 * wave(t, 1, 0.3), 0, 0), scale=1 + 0.015 * wave(t, 2))
        put("Head", (0, 0, 7 * wave(t)))

    def walk(t, put):
        put("Body", (0, 0, 2 * wave(t)), (0, 0, 0.10 * wave(t, 2)))
        put("Abdomen", (4 * wave(t, 2), 0, -4 * wave(t)))
        scuttle(t, put, 17, 12)

    def rear(t, put, height):
        up, down = ease(t, 0, 0.42), ease(t, 0.48, 0.6)
        k = up * (1 - down)
        put("Body", (-height * k + 10 * down * (1 - ease(t, 0.75, 1)), 0, 0), (0, 0, 0.5 * k - 0.35 * down * (1 - ease(t, 0.75, 1))))
        put("Abdomen", (16 * k, 0, 0))
        for side in ("L", "R"):
            for i in range(2):
                put("Leg%s%d" % (side, i), ((-34 - 10 * i) * k, 0, 0), (0, 0, (0.9 - 0.5 * i) * k))

    def cast(t, put):
        rear(t, put, 26)
        k = ease(t, 0, 0.4) * (1 - ease(t, 0.7, 1))
        put("Abdomen", (24 * k, 0, 5 * wave(t, 6) * k), scale=1 + 0.10 * k)

    def death(t, put):
        k = ease(t, 0.05, 0.6)
        put("Root", (0, 176 * k, 0), (0, 0, 3.6 * k + 0.8 * math.sin(math.pi * k)))
        for side, i in legs:
            put("Leg%s%d" % ("L" if side > 0 else "R", i), (0, side * 42 * k, 7 * wave(t, 3) * (1 - t)))

    animate(rig, "Idle", 60, idle)
    animate(rig, "Walk", 24, walk, 1)
    animate(rig, "Attack", 36, lambda t, put: rear(t, put, 18))
    animate(rig, "Cast", 44, cast)
    animate(rig, "Death", 48, death)


def forge_tyrant():
    """Day 15: living furnace with a hammer. Calls down molten rock."""
    rig = make_armature("forge_tyrant_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, 3.0), "Root"), "Head": ((0, -0.5, 6.1), "Body"), "ArmL": ((2.0, 0, 5.6), "Body"), "ArmR": ((-2.0, 0, 5.6), "Body"),
        "LegL": ((0.85, 0, 3.0), "Root"), "LegR": ((-0.85, 0, 3.0), "Root")})
    m = Model()
    m.bone = "Body"
    m.box((0, 0, 3.0), (2.3, 1.6, 0.9), "iron_dark")
    m.box((0, 0, 4.75), (2.9, 2.0, 2.7), "iron", taper=1.25)
    m.box((0, -1.12, 4.55), (1.7, 0.35, 1.7), "iron_dark", (-4, 0, 0))
    m.box((0, -1.30, 4.50), (1.35, 0.12, 1.35), "ember", (-4, 0, 0))
    m.box((0, -1.36, 4.35), (0.75, 0.10, 0.75), "ember_hot", (-4, 0, 0))
    for i in range(4):
        m.box((-0.51 + i * 0.34, -1.44, 4.5), (0.10, 0.10, 1.45), "iron_dark", (-4, 0, 0))
    for side in (-1, 1):
        m.box((side * 2.05, 0, 6.05), (1.55, 2.1, 1.0), "rust", (0, side * 14, 0), 0.75, "iron")
        for k in (-0.5, 0.5):
            m.prism((side * 2.15, k, 6.45), (side * 2.55, k, 7.35), 0.20, 0.0, 5, ("steel", "iron"))
        m.prism((side * 0.85, 1.05, 5.4), (side * 1.0, 1.35, 8.0), 0.38, 0.46, 8, ("iron_dark", "rust"))
        m.prism((side * 1.0, 1.35, 7.98), (side * 1.0, 1.36, 8.08), 0.36, 0.36, 8, "ember_hot")
        m.box((side * 0.62, -0.86, 2.45), (0.85, 0.2, 1.2), "rust", (-8, 0, 0), 0.8)
    m.bone = "Head"
    m.box((0, -0.65, 6.55), (1.15, 1.2, 1.15), "iron", taper=0.85)
    m.box((0, -1.27, 6.62), (0.92, 0.10, 0.22), "ember_hot")
    m.box((0, -1.30, 6.18), (0.75, 0.18, 0.42), "steel", taper=0.8)
    m.box((0, -0.65, 7.2), (0.22, 1.35, 0.45), "gold", taper=0.6)
    for side in (-1, 1):
        m.prism((side * 0.55, -0.6, 6.85), (side * 1.15, -0.8, 7.2), 0.22, 0.16, 6, ("bone", "bone_dark"))
        m.prism((side * 1.15, -0.8, 7.18), (side * 1.25, -1.2, 8.0), 0.17, 0.0, 6, ("bone", "bone_dark"))
    for side, bone in ((1, "ArmL"), (-1, "ArmR")):
        m.bone = bone
        m.prism((side * 2.2, 0, 5.7), (side * 2.6, -0.1, 4.2), 0.50, 0.44, 7, "iron_dark")
        m.prism((side * 2.6, -0.1, 4.3), (side * 2.6, -0.65, 2.75), 0.60, 0.48, 7, ("rust", "iron"))
        m.ring((side * 2.6, -0.4, 3.45), 0.60, 0.14, 0.24, 8, "gold_dark", axis="Z")
        m.box((side * 2.6, -0.72, 2.45), (0.78, 0.80, 0.70), "iron_dark")
    m.bone = "ArmR"
    m.prism((-2.6, 0.9, 2.45), (-2.6, -4.3, 2.45), 0.15, 0.15, 6, ("bark_dark", "bark"))
    m.box((-2.6, -4.1, 2.45), (1.45, 1.35, 2.5), "steel", (0, 0, 0), 1.0, "iron")
    m.box((-2.6, -4.1, 2.45), (1.55, 1.45, 0.42), "gold_dark")
    m.box((-2.6, -4.1, 1.18), (1.10, 1.0, 0.12), "ember")
    m.box((-2.6, -4.1, 3.72), (1.10, 1.0, 0.12), "ember")
    for side, bone in ((1, "LegL"), (-1, "LegR")):
        m.bone = bone
        m.prism((side * 0.85, 0, 3.0), (side * 0.95, 0, 1.5), 0.56, 0.50, 7, "iron_dark")
        m.box((side * 0.95, -0.05, 1.05), (1.15, 1.25, 1.5), "iron", taper=0.85)
        m.box((side * 0.95, -0.72, 1.55), (0.62, 0.22, 0.62), "gold_dark", taper=0.6)
        m.box((side * 0.95, -0.28, 0.24), (1.30, 1.95, 0.48), "rust")
    m.object("forge_tyrant", rig)

    def idle(t, put):
        put("Body", (1.5 * wave(t), 0, 0), (0, 0, 0.08 * wave(t)))
        put("Head", (0, 0, 10 * wave(t, 1, 0.1)))
        put("ArmR", (12 + 2 * wave(t), 0, 0))
        put("ArmL", (3 * wave(t), 0, 0))

    def walk(t, put):
        humanoid_walk(put, t, 26, 0.18)
        put("ArmR", (14 + 6 * wave(t), 0, 0))

    def attack(t, put):
        lift, hit = ease(t, 0, 0.45), ease(t, 0.5, 0.6)
        fade = 1 - ease(t, 0.78, 1)
        put("Body", ((-16 * lift + 38 * hit) * fade, 0, (22 * lift - 34 * hit) * fade), (0, 0, -0.35 * hit * fade))
        put("ArmR", (12 + (-125 * lift + 118 * hit) * fade, 0, 0))
        put("ArmL", ((-30 * lift) * fade, 0, 0))
        put("LegL", (-18 * lift * fade, 0, 0))
        put("LegR", (15 * lift * fade, 0, 0))

    def cast(t, put):
        up = ease(t, 0, 0.35) * (1 - ease(t, 0.75, 1))
        put("Body", (-14 * up, 0, 0), (0, 0, 0.15 * up))
        put("Head", (-24 * up, 0, 0))
        put("ArmR", (12 - 170 * up, 0, 0))
        put("ArmL", (-165 * up, 0, 12 * wave(t, 5) * up))

    animate(rig, "Idle", 64, idle)
    animate(rig, "Walk", 40, walk)
    animate(rig, "Attack", 46, attack)
    animate(rig, "Cast", 50, cast)
    die_forward(rig, 60, 0.9)


def void_herald():
    """Day 20: floating eye of the void. Blinks towards the Core and tears rifts."""
    c = 4.6
    rig = make_armature("void_herald_rig", {
        "Root": ((0, 0, 0), None), "Body": ((0, 0, c), "Root"), "Head": ((0, 0, c), "Body"), "ArmL": ((1.6, 0, c + 0.6), "Body"), "ArmR": ((-1.6, 0, c + 0.6), "Body"),
        "RingA": ((0, 0, c), "Body"), "RingB": ((0, 0, c), "Body"), "Tail": ((0, 0, c - 1.5), "Body")})
    m = Model()
    m.bone = "Body"
    m.gem((0, 0.25, c), 1.55, 2.3, ("void", "void_light", "void"), 8)
    for i in range(5):
        a = math.radians(-60 + 30 * i)
        m.crystal((math.sin(a) * 1.0, 0.45, c + math.cos(a) * 1.35), (math.sin(a) * 2.2, 0.75, c + math.cos(a) * 3.3), 0.30, ("void_light", "void_glow", "void"))
    for side in (-1, 1):
        m.box((side * 1.35, 0.1, c + 0.75), (1.2, 1.1, 0.75), "void_light", (0, side * 22, 0), 0.7, "gold_dark")
        m.prism((side * 1.7, 0.1, c + 1.0), (side * 2.35, 0.35, c + 2.2), 0.24, 0, 5, ("gold", "gold_dark"))
    m.bone = "Head"
    m.blob((0, -0.85, c), 0.85, "white", 1, 17, 0.02)
    m.prism((0, -1.52, c), (0, -1.68, c), 0.50, 0.44, 10, "void_eye")
    m.prism((0, -1.68, c), (0, -1.74, c), 0.20, 0.17, 4, "black")
    m.bone = "Body"
    m.ring((0, -0.95, c), 1.02, 0.30, 0.50, 12, ("gold", "gold_dark"))
    m.bone = "RingA"
    m.ring((0, 0, c), 2.75, 0.22, 0.26, 20, ("gold", "gold_dark", "void_glow", "gold_dark"), axis="Z")
    m.bone = "RingB"
    m.ring((0, 0, c), 3.25, 0.16, 0.20, 20, ("void_light", "void_glow"), axis="X")
    m.bone = "Tail"
    for i in range(4):
        z = c - 1.9 - i * 0.62
        m.gem((0, 0.25 + i * 0.10, z), 0.62 - i * 0.12, 0.40, ("void_light", "void"), 6)
    m.crystal((0, 0.6, c - 3.7), (0, 0.75, 0.15), 0.20, ("void_glow", "void_light"))
    for side, bone in ((1, "ArmL"), (-1, "ArmR")):
        m.bone = bone
        m.crystal((side * 1.9, -0.1, c + 0.6), (side * 3.1, -0.5, c - 0.9), 0.34, ("void_light", "void"), 6)
        m.gem((side * 3.1, -0.5, c - 1.0), 0.36, 0.36, ("gold", "gold_dark"))
        for k in (-1, 0, 1):
            m.crystal((side * 3.1 + k * 0.22, -0.6, c - 1.2), (side * 3.25 + k * 0.55, -1.7, c - 3.2 + abs(k) * 0.5), 0.17, ("void_glow", "void_light", "hex_light"))
    m.object("void_herald", rig)

    def hover(t, put, lean):
        put("Body", (lean, 0, 0), (0, 0, 0.28 * wave(t)))
        put("Head", (-lean * 0.7 + 4 * wave(t, 1, 0.3), 0, 10 * wave(t, 1, 0.1)))
        put("Tail", (lean + 7 * wave(t, 1, 0.35), 0, 0))
        put("ArmL", (-lean + 6 * wave(t), 0, 0))
        put("ArmR", (-lean - 6 * wave(t), 0, 0))
        put("RingA", (10, 0, 180 * t))
        put("RingB", (360 * t, 0, 25))

    def attack(t, put):
        lift, hit = ease(t, 0, 0.4), ease(t, 0.45, 0.56)
        fade = 1 - ease(t, 0.75, 1)
        put("Body", ((-14 * lift + 32 * hit) * fade, 0, 0), (0, -0.7 * hit * fade, 0))
        put("ArmL", ((-95 * lift + 120 * hit) * fade, 0, -18 * hit * fade))
        put("ArmR", ((-95 * lift + 120 * hit) * fade, 0, 18 * hit * fade))
        put("RingA", (10, 0, 360 * t))
        put("RingB", (360 * t, 0, 25))

    def cast(t, put):
        up = ease(t, 0, 0.4) * (1 - ease(t, 0.75, 1))
        put("Body", (0, 0, 0), (0, 0, 0.9 * up))
        put("ArmL", (-70 * up, 46 * up, 0))
        put("ArmR", (-70 * up, -46 * up, 0))
        put("Head", (0, 0, 0), scale=1 + 0.22 * up)
        put("RingA", (10 + 80 * up, 0, 720 * t), scale=1 + 0.35 * up)
        put("RingB", (720 * t, 0, 25), scale=1 + 0.35 * up)

    def death(t, put):
        shake, burst = ease(t, 0, 0.55), ease(t, 0.6, 1)
        put("Body", (5 * wave(t, 11) * shake, 5 * wave(t, 9) * shake, 0), (0, 0, 0.7 * shake), max(0.03, 1 + 0.12 * shake - 1.1 * burst))
        put("RingA", (90 * shake, 0, 900 * t), scale=1 + 1.2 * burst)
        put("RingB", (900 * t, 0, 25), scale=1 + 1.6 * burst)

    animate(rig, "Idle", 60, lambda t, put: hover(t, put, 0))
    animate(rig, "Walk", 60, lambda t, put: hover(t, put, 16))
    animate(rig, "Attack", 40, attack)
    animate(rig, "Cast", 48, cast)
    animate(rig, "Death", 54, death)


def clear():
    for collection in (bpy.data.objects, bpy.data.meshes, bpy.data.armatures, bpy.data.actions, bpy.data.cameras, bpy.data.lights):
        for item in list(collection):
            collection.remove(item)


def export(name):
    animated = len(bpy.data.actions) > 0
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH", "ARMATURE", "EMPTY"},
        axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=not animated,
        mesh_smooth_type="FACE", add_leaf_bones=False, use_armature_deform_only=False, path_mode="STRIP",
        bake_anim=animated, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0)


def preview(name, size=384, transparent=False, action=None, when=0.0):
    scene = bpy.context.scene
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.endswith("_col")]
    for o in bpy.data.objects:
        o.hide_render = o.name.endswith("_col")
    for rig in (o for o in bpy.data.objects if o.type == "ARMATURE"):
        if action:
            rig.animation_data.action = bpy.data.actions[action]
            scene.frame_set(int(when * bpy.data.actions[action].frame_range[1]))
    corners = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    low = Vector([min(c[i] for c in corners) for i in range(3)])
    high = Vector([max(c[i] for c in corners) for i in range(3)])
    center, radius = (low + high) / 2, (high - low).length / 2
    direction = Vector((0.55, -1.0, 0.42)).normalized() if not transparent else Vector((0.35, -1.0, 0.18)).normalized()
    camera = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(camera)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = radius * 2.02
    camera.data.clip_end = 5000
    camera.location = center + direction * radius * 4
    camera.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera
    extra = [camera]
    for energy, rotation in ((3.2, (50, 8, 28)), (1.2, (70, 0, -120))):
        light = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        light.data.energy = energy
        light.rotation_euler = [math.radians(a) for a in rotation]
        scene.collection.objects.link(light)
        extra.append(light)
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.film_transparent = transparent
    scene.view_settings.view_transform = "Standard"
    scene.world.use_nodes = True
    background = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    background.inputs[0].default_value = (0.32, 0.38, 0.52, 1)
    background.inputs[1].default_value = 0.7
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.filepath = name
    bpy.ops.render.render(write_still=True)
    for o in extra:
        bpy.data.objects.remove(o)


ASSETS = {
    "ember_mite": ember_mite, "siege_beetle": siege_beetle, "moss_shaman": moss_shaman, "hex_wraith": hex_wraith, "gloop": gloop,
    "grove_titan": grove_titan, "frost_matriarch": frost_matriarch, "forge_tyrant": forge_tyrant, "void_herald": void_herald,
}


def main():
    os.makedirs(OUT, exist_ok=True)
    clear()
    scene = bpy.context.scene
    scene.render.fps = FPS
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    make_palette()
    for index, (name, build) in enumerate(ASSETS.items()):
        if index % PARTS != PART:
            continue
        clear()
        build()
        triangles = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
        export(name)
        print("MODEL %s: %d triangles, clips %s" % (name, triangles, ",".join(a.name for a in bpy.data.actions)))
        if PREVIEW:
            os.makedirs(PREVIEW, exist_ok=True)
            preview(os.path.join(PREVIEW, name + ".png"))
            for action, when in (("Walk", 0.25), ("Attack", 0.6), ("Cast", 0.45)):
                if action in bpy.data.actions:
                    preview(os.path.join(PREVIEW, "%s_%s.png" % (name, action.lower())), 384, False, action, when)


main()
