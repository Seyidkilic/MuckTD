"""The wave creatures: Fusepot, Totterstack (and Totterling), Tollback, Spindle Mender, Inkheron, Rimeling."""
import math

from mathutils import Matrix, Vector

from tdkit import *


def on_lathe(profile, angle, z):
    """Point on the outside of a turned shape, a little above the surface."""
    for (r0, z0), (r1, z1) in zip(profile, profile[1:]):
        if min(z0, z1) <= z <= max(z0, z1) and z0 != z1:
            r = r0 + (r1 - r0) * (z - z0) / (z1 - z0)
            return Vector((math.cos(angle) * (r + 0.012), math.sin(angle) * (r + 0.012), z))
    raise ValueError(z)


# ================================================================ Fusepot

def fusepot():
    """Cracked clay pot on stork legs with a fire inside: runs to buildings and bursts."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0, 1.0), "Root"), "Lid": ((0, 0.34, 1.92), "Body"), "Flame": ((0, 0, 1.75), "Body"),
             "EyeL": ((0.17, -0.40, 1.80), "Body"), "EyeR": ((-0.17, -0.40, 1.80), "Body")}
    fuse_line = curve([(0, 0.62, 1.05), (0, 0.98, 1.12), (0.06, 1.12, 1.55), (-0.05, 1.42, 1.80), (0, 1.55, 2.20)], 4)
    fuse = chain(bones, "Fuse", fuse_line[:3], "Body")
    legs = {}
    for s, n in ((1, "L"), (-1, "R")):
        legs[n] = chain(bones, "Leg" + n, [(s * 0.30, 0.02, 0.92), (s * 0.44, 0.30, 0.56), (s * 0.42, -0.02, 0.10)], "Root")
    rig = make_armature("fusepot_rig", bones)
    m = Model()
    m.bone = "Body"
    pot = [(0, 0.66), (0.30, 0.68), (0.58, 0.86), (0.76, 1.14), (0.75, 1.36), (0.60, 1.58), (0.45, 1.70), (0.47, 1.76), (0.56, 1.84), (0.52, 1.90)]
    m.lathe(pot, 14, ["clay_dark", "clay_dark", "clay", "clay", "clay", "clay", "clay_dark", "cream", "cream"], tones=(-0.9, -0.2, 0.3, 0.2), lumps=0.012, seed=3)
    m.lathe([(0.52, 1.90), (0.43, 1.84), (0.38, 1.70), (0, 1.62)], 14, ["cream", "soot", "ember_hot"])
    # painted zigzag band
    for k in range(14):
        a0, a1 = 2 * math.pi * k / 14, 2 * math.pi * (k + 1) / 14
        m.blade([on_lathe(pot, a0, 1.28 + 0.07 * (-1) ** k), on_lathe(pot, a1, 1.28 - 0.07 * (-1) ** k)], 0.075, 0.03, "cream", side=(0, 0, 1))
    # glowing cracks and a jagged grin
    for path in (((-2.2, 1.02), (-2.0, 1.12), (-2.08, 1.19)), ((-0.6, 1.44), (-0.35, 1.36), (-0.25, 1.15), (0.0, 1.02), (-0.05, 0.92)), ((1.2, 1.55), (1.35, 1.42), (1.2, 1.20), (1.45, 1.05)),
                 ((2.6, 1.42), (2.9, 1.15), (2.75, 0.95)), ((1.38, 1.22), (1.75, 1.13), (1.9, 0.98)), ((-0.33, 1.34), (-0.1, 1.42), (0.12, 1.36))):
        m.blade([on_lathe(pot, a, z) * 1.004 for a, z in path], [0.03, 0.075, 0.02], 0.05, "ember", side=(0, 0, 1))
    grin = [(-2.12, 1.13), (-1.98, 1.02), (-1.86, 1.11), (-1.72, 0.99), (-1.57, 1.10), (-1.42, 0.99), (-1.28, 1.11), (-1.16, 1.02), (-1.02, 1.13)]
    m.blade([on_lathe(pot, a, z) * 1.006 for a, z in grin], [0.04, 0.12, 0.13, 0.12, 0.04], 0.05, "ember_hot", side=(0, 0, 1))
    m.mirrored(lambda s, n: m.ring((0.70, 0.02, 1.38), 0.20, 0.065, 9, 5, "clay_dark", axis=(0, 1, 0), arc=215, start=-108))
    m.ring((0, 0, 1.665), 0.485, 0.05, 14, 5, ("rope", "rope", "wood"))
    m.tube(curve([(0.32, -0.38, 1.66), (0.42, -0.50, 1.50), (0.40, -0.58, 1.34)], 4), [0.05, 0.04, 0.06], 5, "rope")
    for s, n in ((1, "EyeL"), (-1, "EyeR")):
        m.bone = n
        m.eye((s * 0.17, -0.40, 1.80), 0.115, (s * 0.12, -1, 0.05), "ember_hot", "soot", 0.34)
    m.bone = "Lid"
    m.lathe([(0, 1.99), (0.44, 1.99), (0.61, 1.96), (0.63, 2.02), (0.48, 2.17), (0.20, 2.28), (0.10, 2.33), (0.17, 2.42), (0.15, 2.50), (0, 2.54)], 14,
            ["soot", "clay_dark", "cream", "clay", "clay", "clay_dark", "cream", "cream", "cream"], tones=(-0.4, 0.1, 0.3), lumps=0.012, seed=5)
    m.add([(0.45, -0.46, 2.02), (0.66, -0.40, 1.94), (0.40, -0.66, 1.94), (0.42, -0.42, 2.12)], [(0, 1, 2), (0, 3, 1), (0, 2, 3), (1, 3, 2)], "soot")
    m.bone = "Body"
    m.tube(fuse_line, [0.075, 0.065, 0.06, 0.05], 6, ("rope", "rope", "wood"), bones=fuse)
    m.bone = fuse[-1]
    m.ball(fuse_line[-1], 0.10, "ember_hot", 1)

    def leg(s, n):
        names = legs[n]
        m.bone = names[0]
        m.ball((0.30, 0.02, 0.86), (0.17, 0.18, 0.17), "soot", 1)
        m.tube([(0.30, 0.02, 0.92), (0.38, 0.17, 0.74), (0.44, 0.30, 0.56)], [0.10, 0.065, 0.06], 6, "clay_dark")
        m.bone = names[1]
        m.ball((0.44, 0.30, 0.56), 0.085, "soot", 1)
        m.tube([(0.44, 0.30, 0.56), (0.42, -0.02, 0.10)], [0.055, 0.045], 6, "soot", tones=(0.6, 0))
        m.bone = names[2]
        for a in (-38, 0, 38, 180):
            d = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0)) * (0.20 if a == 180 else 0.34)
            m.tube([Vector((0.42, -0.02, 0.12)), Vector((0.42, -0.02, 0.09)) + d * 0.55, Vector((0.42, -0.02, 0.01)) + d], [0.055, 0.045, 0], 5, "clay_dark")
    m.mirrored(leg)
    m.object("fusepot", rig)

    def lively(put, t, k=1.0):
        put("Lid", (9 * k * max(0, wave(t, 3)) + 5 * k * max(0, wave(t, 5, 0.3)), 0, 0))
        put("Flame", scale=1 + 0.2 * wave(t, 4))
        sway(put, fuse, t, 8 * k, 1, 0.16, 0)
        sway(put, fuse, t, 9 * k, 2, 0.16, 2)

    def idle(t, put):
        lively(put, t, 0.5)
        put("Body", (3 * wave(t), 4 * wave(t, 1, 0.2), 0), (0, 0, 0.03 * wave(t, 2)))
        blink = 1 - 0.9 * hold(t, 0.62, 0.65, 0.67, 0.71)
        for e in ("EyeL", "EyeR"):
            put(e, (0, 0, 14 * wave(t)), scale=(1, 1, blink))

    def walk(t, put):
        lively(put, t)
        put("Root", loc=(0, 0, 0.09 * abs(wave(t, 1, 0.12))))
        put("Body", (10, 8 * wave(t, 1, 0.25), 7 * wave(t)))
        step_leg(put, legs["L"], t, 40, 62)
        step_leg(put, legs["R"], t, 40, 62, 0.5)

    def attack(t, put):
        swell = ease(t, 0, 0.9)
        put("Body", (-8 * swell, 6 * wave(t, 8) * swell, 5 * wave(t, 11) * swell), (0, 0, -0.18 * swell + 0.05 * swell * wave(t, 9)), (1 + 0.28 * swell, 1 + 0.28 * swell, 1 + 0.16 * swell))
        put("Lid", (-6 - 46 * ease(t, 0.35, 0.8) - 14 * wave(t, 9) * swell, 0, 0), (0, 0, 0.16 * swell))
        put("Flame", scale=1 + 1.6 * swell)
        for n, s in (("L", 1), ("R", -1)):
            put(legs[n][0], (-24 * swell, 0, 0))
            put(legs[n][1], (40 * swell, 0, 0))
        for e in ("EyeL", "EyeR"):
            put(e, scale=1 + 0.5 * swell)
        for f in fuse:
            put(f, (-26 * swell, 0, 12 * wave(t, 7) * swell))

    def spawn(t, put):
        fall, land = ease(t, 0, 0.45), hold(t, 0.42, 0.5, 0.52, 0.72)
        put("Root", (360 * (1 - fall), 0, 0), (0, 0, 3.4 * (1 - fall ** 2) - 0.22 * land))
        put("Body", (18 * land, 0, 0), scale=(1 + 0.16 * land, 1 + 0.16 * land, 1 - 0.22 * land))
        put("Lid", (-52 * hold(t, 0.44, 0.52, 0.6, 0.85), 0, 0), (0, 0, 0.35 * hold(t, 0.44, 0.52, 0.55, 0.8)))
        for n in "LR":
            put(legs[n][0], (-52 * (1 - fall) - 30 * land, 0, 0))
            put(legs[n][1], (88 * (1 - fall) + 52 * land, 0, 0))

    def death(t, put):
        tip, roll = ease(t, 0.05, 0.42), ease(t, 0.4, 0.9)
        put("Root", (0, 0, 0), (0, 0, -0.52 * tip + 0.12 * math.sin(math.pi * min(1, max(0, (t - 0.42) / 0.2)))))
        put("Body", (0, 96 * tip + 26 * roll, 0), (0.30 * tip + 0.35 * roll, 0, 0))
        put("Lid", (0, 40 * roll, 0), (0.1 * roll, -0.3 * roll, 0.55 * tip + 0.35 * roll))
        put("Flame", scale=max(0.02, 1 - tip))
        for n, s in (("L", 1), ("R", -1)):
            put(legs[n][0], (-60 * tip + 9 * wave(t, 5) * (1 - t), 30 * s * tip, 0), (0, 0, 0.3 * tip))
            put(legs[n][1], (70 * tip, 0, 0))
        for e in ("EyeL", "EyeR"):
            put(e, scale=max(0.05, 1 - roll))

    animate(rig, "Idle", 50, idle)
    animate(rig, "Walk", 14, walk, 1)
    animate(rig, "Attack", 24, attack, 1)
    animate(rig, "Spawn", 26, spawn, 1)
    animate(rig, "Death", 34, death)


# ================================================================ Totterstack

GOURDS = {
    # colour, light, radius, height
    "teal": ("teal", "teal_light", 0.84, 1.12), "coral": ("coral", "coral_light", 0.70, 0.98), "sun": ("sun", "sun_light", 0.56, 0.88),
}


def gourd(m, kind, z, face, body, eyes, jaw=None):
    """Ribbed gourd imp sitting on height z."""
    color, light, r, h = GOURDS[kind]
    m.bone = body
    shape = [(0, 0.02), (0.52, 0.0), (0.86, 0.16), (1.0, 0.42), (0.94, 0.68), (0.70, 0.90), (0.36, 0.99), (0.0, 0.93)]
    profile = [(a * r, z + b * h) for a, b in shape]
    groove = color + "_dark"
    skin = (color, color, groove, groove)       # two faces of a rib, two of the groove next to it
    m.lathe(profile, 28, [groove, skin, skin, skin, (light, color, groove, color), (light, color, groove, color), "sprout"], ribs=7, rib_depth=0.13, tones=(-0.8, -0.3, 0, 0.3, 0.5, -0.2))
    for k in range(5):      # collar of dry leaves
        a = 2 * math.pi * (k + 0.35) / 5
        d = Vector((math.cos(a), math.sin(a), 0))
        b = Vector((0, 0, z + h * 0.96)) + d * r * 0.22
        m.blade([b, b + d * r * 0.38 + Vector((0, 0, 0.02)), b + d * r * 0.78 + Vector((0, 0, -0.24 * h))], [0.10, 0.30 * r, 0.02], 0.05, ("sprout", "leaf"), side=d.cross(Vector((0, 0, 1))), tones=(-0.4, 0.5))
    m.mirrored(lambda s, n: m.ball((r * 0.80, -r * 0.42, z + 0.34 * h), (0.05, 0.10, 0.08), light, 1))      # cheeks
    front = -r * 0.93
    if face == "grumpy":
        m.blade([(-0.42, front + 0.20, z + 0.40), (-0.2, front - 0.02, z + 0.47), (0.2, front - 0.02, z + 0.47), (0.42, front + 0.20, z + 0.40)], [0.05, 0.17, 0.17, 0.05], 0.12, "mouth", side=(0, 0, 1))
        for x, k in ((-0.26, 1.0), (-0.09, 0.7), (0.10, 0.75), (0.27, 1.1)):
            m.tube([(x, front - 0.03 + abs(x) * 0.25, z + 0.38), (x, front - 0.10 + abs(x) * 0.25, z + 0.40 + 0.20 * k)], [0.062, 0], 5, "white")
        for s, e in zip((1, -1), eyes):
            m.bone = e
            m.eye((s * 0.27, front + 0.09, z + 0.70), 0.155, (s * 0.15, -1, 0), "white", "black", 0.5, lid="teal")
        m.bone = body
        m.mirrored(lambda s, n: m.tube([(0.10, front - 0.01, z + 0.80), (0.27, front - 0.06, z + 0.88), (0.45, front + 0.12, z + 0.98)], [0.05, 0.06, 0.02], 5, "wood_dark"))
    elif face == "grin":
        m.blade([(-0.46, front + 0.28, z + 0.46), (-0.26, front + 0.03, z + 0.30), (0, front - 0.03, z + 0.25), (0.26, front + 0.03, z + 0.30), (0.46, front + 0.28, z + 0.46)], [0.04, 0.24, 0.30, 0.24, 0.04], 0.14, "mouth", side=(0, 0, 1))
        for k in range(7):
            x = -0.33 + k * 0.11
            y = front - 0.07 + x * x * 1.3
            m.tube([(x, y, z + 0.42 - 0.02 * (3 - abs(k - 3)) + x * x * 0.5), (x, y - 0.03, z + 0.29 + x * x * 0.9)], [0.055, 0], 4, "white")
        for s, e in zip((1, -1), eyes):
            m.bone = e
            m.eye((s * 0.20, front + 0.10, z + 0.64), 0.12 + 0.03 * (s > 0), (s * 0.2, -1, 0.1), "white", "black", 0.45)
    else:
        m.bone = eyes[0]
        m.eye((0, front + 0.06, z + 0.52), 0.24, (0, -1, 0.05), "white", "black", 0.42, lid="sun")
        m.bone = body
        m.blade([(-0.14, front + 0.08, z + 0.20), (0, front + 0.02, z + 0.17), (0.14, front + 0.08, z + 0.20)], [0.03, 0.10, 0.03], 0.1, "mouth", side=(0, 0, 1))
        m.tube([(0.05, front + 0.0, z + 0.19), (0.06, front - 0.03, z + 0.27)], [0.035, 0], 4, "white")


def sprout(m, base, names, scale=1.0, leaves=3):
    base = Vector(base)
    m.bone = names[0]
    line = curve([base, base + Vector((0.03, 0.02, 0.18)) * scale, base + Vector((-0.03, 0.10, 0.34)) * scale], 4)
    m.tube(line, [0.075 * scale, 0.05 * scale, 0.04 * scale], 5, "wood", bones=names)
    m.bone = names[-1]
    for i in range(leaves):
        a = 2 * math.pi * i / leaves + 0.5
        d = Vector((math.cos(a), math.sin(a), 0))
        m.blade([line[-1], line[-1] + (d * 0.22 + Vector((0, 0, 0.20))) * scale, line[-1] + (d * 0.55 + Vector((0, 0, 0.16))) * scale], [0.05, 0.26 * scale, 0.02], 0.05, "sprout", side=d.cross(Vector((0, 0, 1))), tones=(-0.3, 0.5))


def stub_leg(m, bone, x, z, color, length, r=0.13):
    m.bone = bone
    m.tube([(x, 0, z), (x, -0.02, z - length * 0.8)], [r, r * 0.8], 6, color, tones=(0, -0.4))
    m.ball((x, -0.08, z - length + r * 0.65), (r * 1.25, r * 1.8, r * 0.75), "wood_dark", 1)


def imp_arm(m, names, points, color, r=0.075):
    m.bone = names[0]
    m.tube(curve(points, 6), [r * 1.2, r, r], 6, color, bones=names)
    m.bone = names[-1]
    m.ball(points[-1], r * 1.7, color, 1)
    for k in (-1, 0, 1):
        end = Vector(points[-1])
        d = (end - Vector(points[-2])).normalized()
        m.tube([end, end + d * r * 2.6 + Vector((k * r * 1.1, 0, 0))], [r * 0.65, 0], 4, "white")


def totterstack():
    """Three gourd imps on each other's shoulders: falls apart into three when it is beaten."""
    bones = {"Root": ((0, 0, 0), None), "A": ((0, 0, 0.42), "Root"), "B": ((0, 0, 1.46), "A"), "C": ((0, 0, 2.36), "B"),
             "EyeA0": ((0.27, -0.65, 1.12), "A"), "EyeA1": ((-0.27, -0.65, 1.12), "A"), "EyeB0": ((0.2, -0.51, 2.10), "B"), "EyeB1": ((-0.2, -0.51, 2.10), "B"), "EyeC0": ((0, -0.42, 2.88), "C"),
             "LegL": ((0.34, 0, 0.55), "Root"), "LegR": ((-0.34, 0, 0.55), "Root")}
    leaf = chain(bones, "Leaf", [(0, 0, 3.20), (0, 0.05, 3.40)], "C")
    arms = {}
    for s, n in ((1, "L"), (-1, "R")):
        arms["A" + n] = chain(bones, "ArmA" + n, [(s * 0.72, 0, 1.05), (s * 1.10, -0.12, 0.85)], "A")
        arms["B" + n] = chain(bones, "ArmB" + n, [(s * 0.58, 0, 1.95), (s * 0.90, -0.05, 2.15)], "B")
        arms["C" + n] = chain(bones, "ArmC" + n, [(s * 0.45, 0, 2.75), (s * 0.75, -0.25, 2.80)], "C")
    rig = make_armature("totterstack_rig", bones)
    m = Model()
    gourd(m, "teal", 0.40, "grumpy", "A", ("EyeA0", "EyeA1"))
    gourd(m, "coral", 1.46, "grin", "B", ("EyeB0", "EyeB1"))
    gourd(m, "sun", 2.36, "cyclops", "C", ("EyeC0",))
    sprout(m, (0, 0, 3.18), leaf)
    stub_leg(m, "LegL", 0.34, 0.55, "teal", 0.55, 0.16)
    stub_leg(m, "LegR", -0.34, 0.55, "teal", 0.55, 0.16)

    def limbs(s, n):
        imp_arm(m, arms["A" + n], [(0.70, 0, 1.05), (1.05, -0.10, 0.88), (1.12, -0.52, 0.80)], "teal", 0.10)
        imp_arm(m, arms["B" + n], [(0.56, 0, 1.95), (0.88, -0.05, 2.12), (0.78, -0.12, 2.52)], "coral", 0.075)
    m.mirrored(limbs)
    imp_arm(m, arms["CL"], [(0.44, 0, 2.75), (0.74, -0.22, 2.78), (0.80, -0.55, 2.95)], "sun", 0.06)
    imp_arm(m, arms["CR"], [(-0.44, 0, 2.75), (-0.74, -0.22, 2.78), (-0.80, -0.55, 2.95)], "sun", 0.06)
    # the one on top swings a bone club
    m.bone = arms["CR"][1]
    m.tube(curve([(-0.80, -0.50, 2.70), (-0.80, -0.62, 3.2), (-0.78, -0.72, 3.75)], 5), [0.05, 0.055, 0.10], 6, "tusk")
    m.ball((-0.88, -0.74, 3.80), 0.14, "tusk", 1)
    m.ball((-0.69, -0.76, 3.80), 0.14, "tusk", 1)
    m.ring((-0.80, -0.60, 3.10), 0.075, 0.035, 7, 4, "patch_red", axis=(0, -0.2, 1))
    m.object("totterstack", rig)

    def teeter(put, t, amount, turns=1):
        for i, b in enumerate("ABC"):
            k = amount * (0.5, 1.0, 1.5)[i]
            put(b, (k * 0.5 * wave(t, turns, 0.3 - i * 0.16), k * wave(t, turns, -i * 0.16), 0))
        sway(put, leaf, t, amount * 2, turns * 2, 0.15, 1)

    def idle(t, put):
        teeter(put, t, 5)
        put("A", scale=(1 + 0.02 * wave(t, 2), 1 + 0.02 * wave(t, 2), 1 - 0.03 * wave(t, 2)))
        put("EyeC0", (0, 0, 20 * wave(t, 1, 0.1)))
        for e in ("EyeB0", "EyeB1"):
            put(e, scale=(1, 1, 1 - 0.9 * hold(t, 0.3, 0.33, 0.35, 0.39)))
        put(arms["CR"][0], (6 * wave(t), 0, 0))

    def walk(t, put):
        teeter(put, t, 8)
        put("Root", (0, 5 * wave(t), 0), (0, 0, 0.10 * abs(wave(t))))
        put("A", (6, 0, 0))
        put("LegL", (-38 * wave(t), 0, 0), (0, 0, 0.12 * max(0, wave(t, 1, 0.25))))
        put("LegR", (38 * wave(t), 0, 0), (0, 0, 0.12 * max(0, wave(t, 1, 0.75))))
        put(arms["AL"][0], (28 * wave(t), 0, 0))
        put(arms["AR"][0], (-28 * wave(t), 0, 0))
        put(arms["CR"][0], (-14 + 10 * wave(t, 2), 0, 0))

    def attack(t, put):
        """The whole tower leans back and whips forward."""
        back, hit = ease(t, 0, 0.42), snap(t, 0.46, 0.60)
        fade = 1 - ease(t, 0.72, 1)
        for i, b in enumerate("ABC"):
            late = ease(t, 0.46 + i * 0.03, 0.58 + i * 0.03)
            put(b, ((-13 * back + (13 + 17 + i * 5) * late) * fade, 0, 0))
        put(arms["CR"][0], ((-70 * back + 130 * hit) * fade, 0, 0))
        put(arms["CR"][1], ((-30 * back + 40 * hit) * fade, 0, 0))
        for n, s in (("AL", 1), ("AR", -1)):
            put(arms[n][0], ((-50 * back + 40 * hit) * fade, 0, 0))
        put("LegR", (22 * back * fade, 0, 0))
        put("EyeC0", scale=1 + 0.25 * back * fade)

    def spawn(t, put):
        for i, b in enumerate("ABC"):
            k = snap(t, 0.05 + i * 0.20, 0.38 + i * 0.20)
            drop = ease(t, i * 0.20, 0.26 + i * 0.20)
            put(b, (0, 200 * (1 - drop) * (1 if i % 2 else -1), 0), (0, 0, (1 - drop) * (1.2 + i)), max(0.02, k))
        for l in ("LegL", "LegR"):
            put(l, scale=max(0.02, ease(t, 0, 0.2)))

    def death(t, put):
        """Topples; the three that come out of it are spawned by the host."""
        k = ease(t, 0, 0.7)
        put("A", (0, 0, 0), (0, 0, -0.25 * k), (1 + 0.5 * k, 1 + 0.5 * k, max(0.05, 1 - 0.95 * k)))
        put("B", (70 * k, 0, 0), (0, -0.5 * k, 0.2 * k), max(0.05, 1 - k))
        put("C", (0, 90 * k, 0), (0.5 * k, 0, 0.3 * k), max(0.05, 1 - k))

    animate(rig, "Idle", 56, idle)
    animate(rig, "Walk", 22, walk, 1)
    animate(rig, "Attack", 34, attack, 1)
    animate(rig, "Spawn", 30, spawn, 1)
    animate(rig, "Death", 16, death, 1)


def totterling():
    """One loose imp of the stack."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0, 0.35), "Root"), "Eye0": ((0.2, -0.51, 0.99), "Body"), "Eye1": ((-0.2, -0.51, 0.99), "Body"),
             "LegL": ((0.26, 0, 0.45), "Root"), "LegR": ((-0.26, 0, 0.45), "Root")}
    leaf = chain(bones, "Leaf", [(0, 0, 1.28), (0, 0.05, 1.48)], "Body")
    arms = {n: chain(bones, "Arm" + n, [(s * 0.58, 0, 0.85), (s * 0.90, -0.05, 1.05)], "Body") for s, n in ((1, "L"), (-1, "R"))}
    rig = make_armature("totterling_rig", bones)
    m = Model()
    gourd(m, "coral", 0.35, "grin", "Body", ("Eye0", "Eye1"))
    sprout(m, (0, 0, 1.28), leaf, 1.1)
    stub_leg(m, "LegL", 0.26, 0.45, "coral", 0.45)
    stub_leg(m, "LegR", -0.26, 0.45, "coral", 0.45)
    m.mirrored(lambda s, n: imp_arm(m, arms[n], [(0.56, 0, 0.85), (0.88, -0.10, 0.98), (0.92, -0.45, 1.15)], "coral", 0.08))
    m.object("totterling", rig)

    def idle(t, put):
        put("Body", (4 * wave(t), 5 * wave(t, 1, 0.2), 0), scale=(1 + 0.03 * wave(t, 2), 1 + 0.03 * wave(t, 2), 1 - 0.04 * wave(t, 2)))
        sway(put, leaf, t, 10, 2, 0.15, 1)

    def walk(t, put):
        """Scampers with its arms in the air."""
        air = max(0, wave(t, 2))
        put("Root", (0, 8 * wave(t), 0), (0, 0, 0.22 * air))
        put("Body", (12, 0, 0), scale=(1 - 0.06 * air, 1 - 0.06 * air, 1 + 0.10 * air))
        put("LegL", (-52 * wave(t), 0, 0))
        put("LegR", (52 * wave(t), 0, 0))
        for n, s in (("L", 1), ("R", -1)):
            put(arms[n][0], (-70 + 25 * wave(t, 2, 0.2 * s), 0, 0))
        sway(put, leaf, t, 18, 2, 0.15, 0)

    def attack(t, put):
        """Headlong bite."""
        back, hit = ease(t, 0, 0.35), snap(t, 0.38, 0.52)
        fade = 1 - ease(t, 0.7, 1)
        put("Root", loc=(0, (0.25 * back * (1 - hit) - 0.7 * hit) * fade, 0.5 * hold(t, 0.36, 0.46, 0.48, 0.62)))
        put("Body", ((-26 * back + 62 * hit) * fade, 0, 0))
        for n in "LR":
            put(arms[n][0], ((-90 * back + 60 * hit) * fade, 0, 0))

    def spawn(t, put):
        fly = ease(t, 0, 0.75)
        put("Root", (-360 * fly, 0, 0), (0, 0, 1.8 * math.sin(math.pi * fly) + 0.2 * math.sin(math.pi * ease(t, 0.75, 1))), max(0.1, snap(t, 0, 0.4)))

    def death(t, put):
        k = ease(t, 0, 0.8)
        put("Root", (-90 * ease(t, 0, 0.45), 0, 0), (0, 0.4 * k, 0.45 * ease(t, 0, 0.45)))
        put("Body", scale=(1 + 0.25 * k, 1 - 0.55 * k, 1))
        for i, n in enumerate("LR"):
            put("Leg" + n, (28 * wave(t, 3, i * 0.5) * (1 - t), 0, 0))
            put(arms[n][0], (0, 0, 30 * wave(t, 2, i * 0.5) * (1 - t)))

    animate(rig, "Idle", 40, idle)
    animate(rig, "Walk", 14, walk, 1)
    animate(rig, "Attack", 24, attack, 1)
    animate(rig, "Spawn", 18, spawn, 1)
    animate(rig, "Death", 24, death)


# ================================================================ Tollback

def tollback():
    """Hermit living in a toppled temple bell: ignores players and rings its bell against buildings."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0.35, 1.25), "Root"), "Bell": ((0, 0.75, 1.0), "Body"), "Head": ((0, -0.95, 1.25), "Body"), "Jaw": ((0, -1.35, 1.0), "Head")}
    links = chain(bones, "Chain", [(0, 1.45, 3.30), (0, 1.85, 2.95), (0, 2.05, 2.40), (0, 2.15, 1.80)], "Bell")
    legs = {}
    for s, n in ((1, "L"), (-1, "R")):
        legs["F" + n] = chain(bones, "LegF" + n, [(s * 0.85, -0.55, 1.15), (s * 1.15, -0.72, 0.60)], "Root")
        legs["B" + n] = chain(bones, "LegB" + n, [(s * 0.85, 0.85, 1.15), (s * 1.15, 1.02, 0.60)], "Root")
    rig = make_armature("tollback_rig", bones)
    m = Model()
    m.bone = "Body"
    m.ball((0, 0.25, 1.30), (1.12, 1.45, 0.72), "hide", 2, 0.10, 4)
    axis = Vector((0, -0.46, -0.89)).normalized()
    crown = Vector((0, 1.28, 3.42))
    m.bone = "Bell"
    outer = [(0, -0.05), (0.42, 0.0), (0.66, 0.14), (0.80, 0.42), (0.90, 0.80), (0.96, 0.84), (0.96, 0.96), (0.93, 1.0), (1.04, 1.50), (1.18, 1.88), (1.26, 1.92), (1.27, 2.06), (1.24, 2.10), (1.45, 2.42), (1.58, 2.60), (1.60, 2.74), (1.50, 2.78)]
    look = ["bronze_dark", "bronze", "bronze", "bronze", "gold", "gold", "gold", ("bronze", "bronze", "patina", "bronze", "bronze", "patina", "patina"), ("bronze", "patina", "bronze", "patina", "patina"),
            "gold", "gold", "gold", ("patina", "patina", "bronze", "patina"), "patina", "gold", "gold"]
    m.lathe(outer, 18, look, crown, axis, tones=(0.6, 0.4, 0.2, 0, -0.2, -0.3), lumps=0.008, seed=2)
    m.lathe([(1.50, 2.78), (1.36, 2.55), (1.12, 2.05), (0.7, 1.5), (0, 1.4)], 18, ["bronze_dark", "bronze_dark", "soot", "black"], crown, axis)
    turn = Vector((0, 0, 1)).rotation_difference(axis).to_matrix()

    def on_bell(angle, z, lift=0.02):
        p = on_lathe(outer[7:], angle, z) if z > 1.0 else on_lathe(outer[:5], angle, z)
        return crown + turn @ (p + Vector((math.cos(angle), math.sin(angle), 0)) * lift)
    # glowing runes in the middle band, a crack held by iron staples
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        w = 0.10
        for path in {0: (((-w, 1.25), (0, 1.62), (w, 1.25)), ((-w * 0.6, 1.40), (w * 0.6, 1.40))), 1: (((0, 1.22), (0, 1.66)), ((-w, 1.36), (0, 1.50), (w, 1.36))),
                     2: (((-w, 1.62), (w, 1.44), (-w, 1.24)),)}[k % 3]:
            m.blade([on_bell(a + da, z) for da, z in path], 0.055, 0.05, "rune", side=turn @ Vector((-math.sin(a), math.cos(a), 0)) if len(path) == 2 and path[0][0] == path[1][0] else axis)
    crack = [on_bell(4.35 + d, z) for d, z in ((0, 2.72), (0.07, 2.5), (-0.03, 2.3), (0.06, 2.12), (0.0, 1.88), (0.08, 1.66))]
    m.blade(crack, [0.16, 0.10, 0.09, 0.06, 0.02], 0.05, "black", side=(1, 0, 0))
    m.ring(crown - axis * 0.10, 0.27, 0.085, 10, 6, "bronze_dark", axis=(1, 0, 0))
    # moss and barnacle stones on the shoulders
    for x, z, r in ((0.45, 0.55, 0.20), (1.3, 0.30, 0.16), (2.4, 0.75, 0.22), (5.4, 0.62, 0.15)):
        m.ball(on_bell(x, z, 0.0), (r * 1.3, r * 1.3, r * 0.7), "moss", 1, 0.15, int(x * 7))
    # broken chain dragging behind
    line = curve([(0, 1.40, 3.62), (0, 1.80, 3.10), (0, 2.02, 2.50), (0, 2.15, 1.80), (0, 2.25, 1.20)], 9)
    for i, p in enumerate(line):
        m.bone = links[min(3, i * 4 // 9)]
        d = (line[min(i + 1, 8)] - line[max(i - 1, 0)]).normalized()
        side = Vector((1, 0, 0)) if i % 2 else Vector((1, 0, 0)).cross(d)
        m.ring(p, 0.135, 0.042, 8, 4, "iron", axis=side)
    m.bone = "Head"
    m.tube(curve([(0, -0.55, 1.35), (0, -1.0, 1.28), (0, -1.35, 1.22)], 4), [0.62, 0.55, 0.52], 10, "hide", tones=(-0.8, 0))
    m.ball((0, -1.55, 1.25), (0.60, 0.66, 0.54), "hide", 2, 0.10, 9)
    # brow plate forged from a piece of the bell
    m.blade([(0, -1.05, 1.86), (0, -1.55, 1.92), (0, -2.02, 1.62), (0, -2.22, 1.30)], [0.75, 1.15, 0.85, 0.30], 0.22, "bronze", tones=(0.3, 0), edge="gold")
    m.tube([(0, -1.95, 1.70), (0, -2.35, 1.95), (0, -2.50, 2.35)], [0.17, 0.12, 0], 6, ("bronze", "gold"))

    def face(s, n):
        m.eye((0.37, -1.93, 1.40), 0.125, (0.35, -1, 0), "rune", "black", 0.3, lid="hide_dark")
        m.tube(curve([(0.30, -1.90, 0.98), (0.62, -2.25, 0.88), (0.72, -2.62, 1.10), (0.60, -2.85, 1.48)], 7), [0.17, 0.16, 0.12, 0], 7, "tusk", tones=(-0.6, 0.6))
        m.ring((0.60, -2.22, 0.90), 0.165, 0.045, 8, 4, "gold", axis=(0.55, -0.8, 0.0))
        m.blade([(0.50, -1.45, 1.50), (0.95, -1.30, 1.62), (1.15, -1.10, 1.42)], [0.12, 0.36, 0.05], 0.07, "hide", side=(0, 0.3, 1))
    m.mirrored(face)
    m.bone = "Jaw"
    m.ball((0, -1.70, 0.92), (0.40, 0.46, 0.20), "hide_dark", 2, 0.08, 3)

    def leg(s, n):
        for part, y in (("F", -0.55), ("B", 0.85)):
            names = legs[part + n]
            m.bone = names[0]
            m.tube([(0.80, y, 1.35), (1.08, y - 0.10, 0.95), (1.18, y - 0.17, 0.55)], [0.52, 0.46, 0.36], 9, "hide", tones=(0.2, -0.2), lumps=0.05, seed=int(y * 10))
            m.bone = names[1]
            m.tube([(1.18, y - 0.17, 0.66), (1.20, y - 0.20, 0.28), (1.20, y - 0.22, 0.02)], [0.34, 0.36, 0.44], 9, "hide_dark", tones=(0.3, -0.4))
            for a in (-40, 0, 40):
                d = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0))
                m.ball(Vector((1.20, y - 0.22, 0.13)) + d * 0.40, (0.13, 0.13, 0.13), "tusk", 1)
            m.ring((1.19, y - 0.19, 0.42), 0.37, 0.05, 9, 4, "bronze", axis=(0, 0, 1))
    m.mirrored(leg)
    m.object("tollback", rig)

    def swing(put, t, amount, turns=1):
        put("Bell", (amount * wave(t, turns), amount * 0.7 * wave(t, turns, 0.2), 0))
        sway(put, links, t, amount * 3, turns, 0.12, 0, 0.1)
        sway(put, links, t, amount * 2, turns, 0.12, 1, 0.3)

    def idle(t, put):
        swing(put, t, 2)
        put("Body", loc=(0, 0, 0.05 * wave(t)))
        put("Head", (4 * wave(t, 1, 0.2), 0, 11 * wave(t)))
        put("Jaw", (6 + 5 * wave(t, 2), 0, 0))

    def walk(t, put):
        swing(put, t, 4, 2)
        put("Body", (2 * wave(t, 2), 3 * wave(t), 2.5 * wave(t)), (0, 0, 0.07 * wave(t, 2, 0.1)))
        put("Head", (5 * wave(t, 2, 0.2), 0, -5 * wave(t)))
        for n, phase in (("FL", 0), ("BR", 0.08), ("FR", 0.5), ("BL", 0.58)):
            step_leg(put, legs[n], t, 24, 34, phase)
            put(legs[n][0], loc=(0, 0, 0.14 * max(0, wave(t, 1, phase + 0.25))))

    def attack(t, put):
        """Rears up and slams the rim of its bell down."""
        up, hit = ease(t, 0, 0.44), ease(t, 0.47, 0.56)
        fade = 1 - ease(t, 0.76, 1)
        rear = up * (1 - hit)
        put("Root", loc=(0, (0.5 * up - 1.2 * hit) * fade, 0))
        put("Body", (-34 * rear + 13 * hit * fade, 0, 0), (0, 0, 0.75 * rear - 0.12 * hit * fade))
        put("Bell", (-9 * rear + (16 * wave((t - 0.56) * 4) * math.exp(-(t - 0.56) * 5) if t > 0.56 else 0), 0, 0))
        put("Head", ((22 * up - 42 * hit) * fade, 0, 0), (0, 0.5 * hit * fade, 0))
        for n in ("FL", "FR"):
            put(legs[n][0], (-62 * rear, 0, 0), (0, 0, 0.95 * rear))
            put(legs[n][1], (55 * rear, 0, 0))
        for i, l in enumerate(links):
            put(l, (24 * rear - 20 * hit * fade, 0, 0))

    def spawn(t, put):
        """The bell drops from above, then the hermit pushes itself out."""
        fall, out = ease(t, 0, 0.30), ease(t, 0.50, 0.85)
        ring = wave((t - 0.3) * 5) * math.exp(-(t - 0.3) * 6) if t > 0.3 else 0
        put("Root", loc=(0, 0, 7 * (1 - fall ** 2) - 0.85 * (1 - out) * fall))
        put("Bell", (9 * ring, 12 * ring, 0))
        put("Head", loc=(0, 0.95 * (1 - out), 0.15 * (1 - out)), scale=0.75 + 0.25 * out)
        for n in legs:
            put(legs[n][0], loc=(0, 0, 0.85 * (1 - out)), scale=0.55 + 0.45 * out)

    def death(t, put):
        """Pulls itself into the bell, which rolls over and rings out."""
        k, roll = ease(t, 0, 0.3), ease(t, 0.3, 0.7)
        put("Head", loc=(0, 1.2 * k, 0.2 * k), scale=1 - 0.45 * k)
        put("Body", (0, 0, 0), (0, 0, -0.62 * k))
        for n in legs:
            put(legs[n][0], loc=(0, 0, 0.35 * k), scale=max(0.05, 1 - 0.9 * k))
        put("Root", (0, 74 * roll + 5 * wave(t, 4) * (1 - ease(t, 0.7, 1)) * roll, 0), (0.6 * roll, 0, 0.75 * roll))
        for l in links:
            put(l, (0, -20 * roll, 0))

    animate(rig, "Idle", 60, idle)
    animate(rig, "Walk", 32, walk, 1)
    animate(rig, "Attack", 42, attack, 1)
    animate(rig, "Spawn", 40, spawn, 1)
    animate(rig, "Death", 44, death)


# ================================================================ Spindle Mender

def spindle_mender():
    """Haunted bobbin with needle arms: stitches the wounds of the wave."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0, 1.9), "Root"), "Spool": ((0, 0, 1.9), "Body"), "Neck": ((0, 0, 2.62), "Body"), "Head": ((0, -0.12, 3.05), "Neck")}
    arms = {}
    for s, n in ((1, "L"), (-1, "R")):
        arms["U" + n] = chain(bones, "ArmU" + n, [(s * 0.30, -0.05, 2.62), (s * 1.15, -0.25, 3.05)], "Body")
        arms["D" + n] = chain(bones, "ArmD" + n, [(s * 0.34, 0.0, 2.52), (s * 1.10, -0.30, 1.95)], "Body")
    skirt = [chain(bones, "Skirt%d_" % i, [(math.cos(a) * 0.55, math.sin(a) * 0.55, 1.32), (math.cos(a) * 0.72, math.sin(a) * 0.72, 0.72)], "Body") for i, a in enumerate(2 * math.pi * k / 7 for k in range(7))]
    rig = make_armature("spindle_mender_rig", bones)
    m = Model()
    m.bone = "Spool"
    for z, up in ((1.28, 1), (2.42, -1)):
        m.lathe([(0, z - 0.07), (0.84, z - 0.07), (0.92, z), (0.84, z + 0.07), (0, z + 0.07)], 14, ["wood_dark", "wood", "wood", ("wood", "wood_dark")])
        for k in range(7):
            a = 2 * math.pi * k / 7
            m.ball((math.cos(a) * 0.74, math.sin(a) * 0.74, z + 0.08), 0.05, "gold", 1)
    wound = [(0.52, 1.35)]
    for k in range(9):
        z = 1.40 + k * 0.112
        bulge = 0.66 + 0.10 * math.sin(math.pi * (k + 0.5) / 9)
        wound += [(bulge, z), (bulge, z + 0.056), (bulge - 0.05, z + 0.084)]
    m.lathe(wound, 14, [c for k in range(9) for c in ("thread", "thread_light" if k % 3 == 1 else "thread", "thread")], lumps=0.02, seed=5)
    m.bone = "Body"
    m.tube([(0, 0, 1.0), (0, 0, 2.75)], [0.12, 0.12], 7, "wood_dark")
    # patchwork skirt
    cloth = ("patch_red", "patch_cream", "patch_blue", "patch_cream", "patch_red", "patch_blue", "patch_cream")
    for i, names in enumerate(skirt):
        a = 2 * math.pi * i / 7
        d, side = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        low = 0.18 + 0.14 * (i * 3 % 4) / 3
        line = [d * 0.50 + Vector((0, 0, 1.30)), d * 0.64 + Vector((0, 0, 1.0)), d * 0.72 + Vector((0, 0, 0.62)), d * 0.86 + Vector((0, 0, low))]
        m.blade(curve(line, 6), [0.50, 0.60, 0.62, 0.40, 0.12], 0.06, (cloth[i], cloth[i], cloth[(i + 2) % 7]), side=side, bones=names, tones=(0.1, -0.7))
        for z in (0.92, 0.78):
            p = d * 0.71 + Vector((0, 0, z))
            m.blade([p - side * 0.10, p + side * 0.10], 0.035, 0.04, "thread_light", side=(0, 0, 1))
    m.bone = "Neck"
    for k in range(4):
        m.ball((0, -0.03 * k, 2.60 + k * 0.12), (0.13, 0.13, 0.075), "tusk" if k % 2 else "wood", 1)
    # the face is one big button with stitched mouth
    m.bone = "Head"
    f = (0, -0.98, 0.18)
    c = Vector((0, -0.12, 3.38))
    m.lathe([(0, -0.16), (0.50, -0.16), (0.62, -0.06), (0.62, 0.05), (0.54, 0.12), (0.44, 0.07), (0, 0.05)], 16, ["wood_dark", "button", "button", "button", "button", "button"], c, f, tones=(-0.6, 0.2))
    turn = Vector((0, 0, 1)).rotation_difference(Vector(f).normalized()).to_matrix()
    front = Vector(f).normalized()
    for x, up in ((0.17, 0.12), (-0.17, 0.12)):
        p = c + Vector((x, 0, up)) + front * 0.05
        m.lathe([(0.125, 0), (0.125, 0.03), (0.09, 0.05), (0, 0.045)], 9, ["wood_dark", "wood_dark", "thread_light"], p, f)
    for k in range(5):
        x = -0.24 + k * 0.12
        z = -0.16 - 0.05 * math.cos(x * 6)
        p = c + Vector((x, 0, z)) + front * 0.075
        m.blade([p + Vector((0, 0, 0.07)), p - Vector((0, 0, 0.07))], 0.035, 0.03, "patch_red")
    m.blade([c + Vector((x, 0, -0.16 - 0.05 * math.cos(x * 6))) + front * 0.07 for x in (-0.32, -0.16, 0, 0.16, 0.32)], 0.03, 0.03, "wood_dark", side=(0, 0, 1))
    # pincushion hat
    m.ball(c + Vector((0, 0.16, 0.52)), (0.52, 0.46, 0.34), "patch_red", 2, 0.05, 2)
    m.ring(c + Vector((0, 0.12, 0.36)), 0.47, 0.055, 14, 5, "gold", axis=(0, 0.1, 1))
    for i, (a, tilt, h, tint) in enumerate(((0.3, 0.5, 0.62, "thread_light"), (1.7, 0.6, 0.52, "gold"), (2.9, 0.45, 0.70, "patch_blue"), (4.1, 0.6, 0.55, "patch_cream"), (5.2, 0.35, 0.80, "thread_light"))):
        d = Vector((math.cos(a) * tilt, math.sin(a) * tilt, 1)).normalized()
        b = c + Vector((0, 0.16, 0.60))
        m.tube([b + d * 0.1, b + d * h], [0.022, 0.018], 4, "steel")
        m.ball(b + d * h, 0.07, tint, 1)
    for s in (1, -1):
        m.tube(curve([c + Vector((s * 0.46, 0.05, 0.25)), c + Vector((s * 0.72, 0.05, -0.05)), c + Vector((s * 0.66, 0, -0.55))], 5), [0.07, 0.06, 0.02], 5, "thread")

    def arm(s, n):
        for part, shoulder, elbow, tip in (("U", (0.30, -0.05, 2.62), (1.15, -0.25, 3.05), (1.35, -1.75, 2.55)), ("D", (0.34, 0, 2.52), (1.10, -0.30, 1.95), (0.85, -1.60, 1.40))):
            names = arms[part + n]
            shoulder, elbow, tip = Vector(shoulder), Vector(elbow), Vector(tip)
            m.bone = names[0]
            m.ball(shoulder, 0.13, "wood_dark", 1)
            m.tube(curve([shoulder, shoulder.lerp(elbow, 0.5) + Vector((0, 0.10, 0.05)), elbow], 4), [0.085, 0.065, 0.075], 6, "wood")
            m.bone = names[1]
            m.ball(elbow, 0.12, "gold", 1)
            d = (tip - elbow).normalized()
            m.ring(elbow - d * 0.20, 0.085, 0.03, 8, 4, "steel", axis=(1, 0, 0))
            m.tube([elbow - d * 0.12, elbow + d * 0.5, tip], [0.05, 0.055, 0], 6, "steel", tones=(0, 0.5))
            m.tube(curve([elbow - d * 0.20, elbow + Vector((0.10, 0.10, -0.35)), elbow * 0.45 + Vector((0, -0.25, 1.05))], 5), [0.022, 0.022, 0.022], 4, "thread_light")
    m.mirrored(arm)
    m.object("spindle_mender", rig)

    def drift(put, t, k=1.0, lean=0):
        put("Body", (lean, 3 * k * wave(t, 1, 0.2), 0), (0, 0, 0.10 * k * wave(t)))
        for i, names in enumerate(skirt):
            sway(put, names, t, 9 * k, 1, 0.16, 0, i / 7, 1.5)
            sway(put, names, t, 5 * k, 2, 0.16, 1, i / 5, 1.5)
        for i, (n, names) in enumerate(arms.items()):
            put(names[0], (6 * k * wave(t, 1, i * 0.23), 0, 5 * k * wave(t, 1, i * 0.31)))
            put(names[1], (8 * k * wave(t, 2, i * 0.27), 0, 0))

    def idle(t, put):
        drift(put, t)
        put("Spool", (0, 0, 360 / 7 * t))
        put("Head", (3 * wave(t, 1, 0.3), 9 * wave(t), 0))

    def walk(t, put):
        drift(put, t, 1.3, 12)
        put("Spool", (0, 0, 360 / 7 * 2 * t))
        put("Head", (-10, 6 * wave(t), 0))
        for names in skirt:
            put(names[0], (12, 0, 0))

    def attack(t, put):
        """Four needles stab one after another."""
        drift(put, t, 0.5)
        fade = 1 - ease(t, 0.82, 1)
        put("Body", (14 * hold(t, 0.1, 0.4, 0.75, 1), 0, 0))
        for i, n in enumerate(("UL", "DR", "UR", "DL")):
            a = 0.10 + i * 0.13
            back, stab = ease(t, a, a + 0.16), ease(t, a + 0.18, a + 0.25)
            s = 1 if n[1] == "L" else -1
            put(arms[n][0], ((-34 * back + 50 * stab) * fade, 0, -18 * s * stab * fade), (0, -0.55 * stab * fade, 0))
            put(arms[n][1], ((30 * back - 36 * stab) * fade, 0, 0))
        put("Spool", (0, 0, 720 * ease(t, 0, 1)))

    def cast(t, put):
        """Spins up its spool and pulls glowing thread through the air."""
        up = hold(t, 0, 0.3, 0.75, 1)
        drift(put, t, 0.6)
        put("Body", (-8 * up, 0, 0), (0, 0, 0.45 * up))
        put("Spool", (0, 0, 1080 * ease(t, 0, 1)), scale=(1 + 0.10 * up, 1 + 0.10 * up, 1))
        put("Head", (-16 * up, 8 * wave(t, 3) * up, 0))
        for n, names in arms.items():
            s = 1 if n[1] == "L" else -1
            put(names[0], ((-58 if n[0] == "U" else -22) * up, 0, (26 + 12 * wave(t, 3, 0.2 if n[0] == "U" else 0.7)) * s * up))
            put(names[1], (-24 * up + 14 * wave(t, 4, 0.1 if n[0] == "U" else 0.6) * up, 0, 0))
        for names in skirt:
            put(names[0], scale=1 + 0.12 * up)
            put(names[1], (0, 0, 0), scale=1 + 0.10 * up)

    def spawn(t, put):
        k = snap(t, 0, 0.7)
        put("Root", (0, 0, 900 * (1 - ease(t, 0, 0.9))), (0, 0, -1.2 * (1 - ease(t, 0, 0.8))))
        put("Body", scale=(max(0.05, k), max(0.05, k), max(0.05, ease(t, 0, 0.6))))
        for names in arms.values():
            put(names[0], (100 * (1 - ease(t, 0.4, 1)), 0, 0))

    def death(t, put):
        """Unravels: the spool runs empty and everything drops."""
        k, drop = ease(t, 0, 0.55), ease(t, 0.45, 0.75)
        put("Spool", (0, 0, 1800 * ease(t, 0, 0.7)), scale=(1 - 0.35 * k, 1 - 0.35 * k, 1))
        put("Body", (28 * drop, 14 * drop, 0), (0, 0, 0.35 * math.sin(math.pi * min(1, t / 0.5)) - 1.25 * drop))
        put("Head", (50 * drop, 30 * drop, 0), (0, -0.3 * drop, -0.35 * drop))
        for i, (n, names) in enumerate(arms.items()):
            s = 1 if n[1] == "L" else -1
            put(names[0], (-50 * k + 90 * drop, 50 * s * drop, 0))
            put(names[1], (40 * drop, 0, 0))
        for names in skirt:
            put(names[0], (0, 0, 0), scale=(1, 1, 1 - 0.6 * drop))

    animate(rig, "Idle", 60, idle)
    animate(rig, "Walk", 40, walk)
    animate(rig, "Attack", 40, attack, 1)
    animate(rig, "Cast", 40, cast)
    animate(rig, "Spawn", 28, spawn)
    animate(rig, "Death", 40, death)


# ================================================================ Inkheron

def inkheron():
    """Wading bird of living ink with a fountain pen for a beak: blots out towers."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0.25, 2.25), "Root")}
    neck_line = curve([(0, -0.45, 2.45), (0, -0.98, 2.72), (0, -0.92, 3.30), (0, -0.62, 3.75), (0, -0.82, 4.22)], 9)
    neck = chain(bones, "Neck", [neck_line[0], neck_line[2], neck_line[4], neck_line[6]], "Body")
    bones["Head"] = (tuple(neck_line[-1]), neck[-1])
    bones["Beak"] = ((0, -1.15, 4.18), "Head")
    tail = chain(bones, "Tail", [(0, 0.95, 2.25), (0, 1.45, 2.15)], "Body")
    legs, wings = {}, {}
    for s, n in ((1, "L"), (-1, "R")):
        legs[n] = chain(bones, "Leg" + n, [(s * 0.24, 0.25, 1.95), (s * 0.27, 0.62, 1.10), (s * 0.27, 0.22, 0.10)], "Root")
        wings[n] = chain(bones, "Wing" + n, [(s * 0.42, -0.12, 2.55), (s * 0.62, 0.55, 2.45)], "Body")
    rig = make_armature("inkheron_rig", bones)
    m = Model()
    m.bone = "Body"
    m.tube(curve([(0, -0.62, 2.45), (0, -0.30, 2.38), (0, 0.25, 2.28), (0, 0.75, 2.25), (0, 1.10, 2.28)], 8), [0.24, 0.44, 0.52, 0.46, 0.30, 0.10], 9, ("ink_light", "ink", "ink"), flat=1.0, tones=(0.2, 0), lumps=0.03)
    m.tube(neck_line, [0.27, 0.20, 0.16, 0.14, 0.15], 8, ("ink", "ink", "ink_light", "ink"), bones=neck, tones=(0, 0.3))
    # ruff of quills where the neck meets the body
    for i in range(9):
        a = 2 * math.pi * i / 9
        d = Vector((math.cos(a), 0.15, math.sin(a)))
        b = Vector((0, -0.52, 2.46))
        m.blade([b + d * 0.18, b + d * 0.42 + Vector((0, 0.18, 0)), b + d * 0.55 + Vector((0, 0.50, -0.05))], [0.10, 0.17, 0.02], 0.05, ("quill_dark", "quill"), side=d.cross(Vector((0, 1, 0))))
    m.bone = "Head"
    m.ball((0, -0.92, 4.26), (0.23, 0.33, 0.22), "ink", 2)
    for i, (a, l) in enumerate(((-24, 0.75), (0, 1.05), (24, 0.75))):
        r = math.radians(a)
        d = Vector((math.sin(r) * 0.7, 0.75, 0.55 - abs(a) * 0.006)).normalized()
        b = Vector((math.sin(r) * 0.12, -0.75, 4.42))
        m.blade([b, b + d * l * 0.55 + Vector((0, 0, 0.10)), b + d * l + Vector((0, 0, -0.03))], [0.04, 0.17, 0.02], 0.04, ("ink_light", "quill", "ink_glow"), side=d.cross(Vector((0, 0, 1))))
    m.mirrored(lambda s, n: m.eye((0.17, -1.02, 4.31), 0.105, (0.9, -0.45, 0), "ink_glow", "white", 0.28))
    # monocle on one side, with its chain
    m.ring((0.27, -1.07, 4.31), 0.135, 0.022, 12, 4, "gold", axis=(0.9, -0.45, 0))
    m.tube(curve([(0.30, -0.98, 4.20), (0.30, -0.80, 3.90), (0.16, -0.62, 3.80)], 6), 0.013, 3, "gold")
    # the beak is a nib: split tip, breather hole, collar
    m.bone = "Beak"
    m.tube([(0, -1.08, 4.24), (0, -1.28, 4.20)], [0.17, 0.155], 8, "gold")
    m.blade([(0, -1.24, 4.22), (0, -1.46, 4.18), (0, -1.75, 4.08), (0, -2.25, 3.88)], [0.26, 0.36, 0.25, 0.02], 0.17, ("steel", "steel", "gold"), tones=(0.2, 0.5))
    m.blade([(0, -1.56, 4.235), (0, -1.85, 4.125), (0, -2.22, 3.90)], [0.035, 0.03, 0.01], 0.05, "ink")
    m.ball((0, -1.54, 4.235), (0.065, 0.065, 0.03), "ink", 1)
    m.ball((0, -2.24, 3.84), (0.055, 0.055, 0.09), "ink_glow", 1)

    def side(s, n):
        names = wings[n]
        m.bone = names[0]
        m.tube(curve([(0.36, -0.20, 2.55), (0.55, 0.15, 2.62), (0.62, 0.55, 2.45)], 5), [0.17, 0.15, 0.10], 6, "ink_light", bones=names)
        for i in range(7):      # long quill feathers, shafts showing
            k = i / 6
            b = Vector((0.46 + 0.14 * k, -0.12 + 0.62 * k, 2.60 - 0.12 * k))
            e = b + Vector((0.12 + 0.10 * k, 0.75 + 0.55 * k, -0.62 + 0.30 * k))
            m.bone = names[0] if k < 0.5 else names[1]
            c = b.lerp(e, 0.55) + Vector((0.10, 0, 0.06))
            m.blade([b, c, e], [0.12, 0.25, 0.03], 0.05, ("ink_light", "ink", "ink"), side=(0.25, 0.5, 0.85), tones=(0.5, 0))
            m.tube([b + Vector((0.035, 0, 0.02)), c + Vector((0.045, 0, 0.02)), e.lerp(c, 0.2) + Vector((0.03, 0, 0.01))], [0.018, 0.016, 0], 3, "quill")
        names = legs[n]
        m.bone = names[0]
        m.tube([(0.22, 0.25, 2.10), (0.25, 0.42, 1.60), (0.27, 0.62, 1.10)], [0.20, 0.10, 0.055], 7, ("ink", "ink_light"))
        m.bone = names[1]
        m.ball((0.27, 0.62, 1.10), 0.075, "quill_dark", 1)
        m.tube([(0.27, 0.62, 1.10), (0.27, 0.22, 0.10)], [0.045, 0.04], 6, "quill_dark", tones=(0.4, -0.2))
        m.bone = names[2]
        for a in (-34, 0, 34, 180):
            d = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0)) * (0.28 if a == 180 else 0.50)
            m.tube([Vector((0.27, 0.22, 0.10)), Vector((0.27, 0.22, 0.09)) + d * 0.55, Vector((0.27, 0.22, 0.01)) + d], [0.045, 0.035, 0], 5, "quill_dark")
    m.mirrored(side)
    m.bone = tail[0]
    for a, l in ((-22, 0.9), (0, 1.25), (22, 0.9)):
        d = Vector((math.sin(math.radians(a)), math.cos(math.radians(a)), -0.18))
        b = Vector((0, 0.95, 2.28))
        m.blade([b, b + d * l * 0.6, b + d * l], [0.14, 0.26, 0.03], 0.05, ("ink", "ink_light", "ink_glow"), side=d.cross(Vector((0, 0, 1))), bones=tail)
    m.object("inkheron", rig)

    def idle(t, put):
        put("Body", (2 * wave(t), 0, 0), (0, 0, 0.04 * wave(t)))
        sway(put, neck, t, 5, 1, 0.12, 0)
        sway(put, neck, t, 4, 1, 0.12, 2, 0.2)
        put("Head", (0, 14 * hold(t, 0.3, 0.38, 0.6, 0.7), 16 * wave(t, 1, 0.4)))
        sway(put, tail, t, 6, 1, 0.15, 0)
        for n, s in (("L", 1), ("R", -1)):
            put(wings[n][0], (0, -3 * s * wave(t), 0))

    def walk(t, put):
        """High wading steps; the head stays still in the air while the body moves, as herons do."""
        put("Body", (6, 0, 3 * wave(t)), (0, 0, 0.09 * wave(t, 2, 0.1)))
        jerk = wave(t, 2, 0.05)
        put(neck[0], (13 * jerk, 0, 0))
        put(neck[1], (-9 * jerk, 0, 0))
        put(neck[2], (-8 * jerk, 0, 0))
        put("Head", (4 * jerk - 6, 0, 0))
        step_leg(put, legs["L"], t, 32, 66)
        step_leg(put, legs["R"], t, 32, 66, 0.5)
        sway(put, tail, t, 8, 2, 0.15, 0)

    def peck(t, put, bow):
        """Neck coils back, then the nib flicks forward and throws ink."""
        coil, hit = ease(t, 0, 0.42), snap(t, 0.45, 0.55)
        fade = 1 - ease(t, 0.72, 1)
        put("Body", ((-14 * coil + (14 + bow) * hit) * fade, 0, 0))
        put(neck[0], ((-30 * coil + 58 * hit) * fade, 0, 0))
        put(neck[1], ((-16 * coil + 30 * hit) * fade, 0, 0))
        put(neck[2], ((34 * coil - 40 * hit) * fade, 0, 0))
        put("Head", ((22 * coil - 34 * hit) * fade, 0, 0))
        put("Beak", scale=(1, 1 + 0.2 * hit * fade, 1))
        for n, s in (("L", 1), ("R", -1)):
            put(wings[n][0], (0, -(26 * coil + 10 * hit) * s * fade, 0))
            put(wings[n][1], (0, -20 * coil * s * fade, 0))

    def cast(t, put):
        """Opens its wings and signs the air."""
        up = hold(t, 0, 0.3, 0.72, 1)
        put("Body", (-22 * up, 0, 0), (0, 0, 0.18 * up))
        for n, s in (("L", 1), ("R", -1)):
            put(wings[n][0], (0, (-78 - 9 * wave(t, 4)) * s * up, 18 * s * up))
            put(wings[n][1], (0, (-26 - 14 * wave(t, 4, -0.15)) * s * up, 0))
        write = ease(t, 0.2, 0.3) * (1 - ease(t, 0.68, 0.78))
        put(neck[0], (14 * up, 0, 14 * wave(t, 3) * write))
        put(neck[2], (10 * wave(t, 6) * write, 0, 12 * wave(t, 3) * write))
        put("Head", (12 * wave(t, 3, 0.25) * write, 0, 16 * wave(t, 3) * write))
        put(tail[0], (-30 * up, 0, 0))

    def spawn(t, put):
        """Rises out of a puddle of ink."""
        k = ease(t, 0, 0.75)
        put("Root", loc=(0, 0, -4.4 * (1 - k)))
        put(neck[0], (60 * (1 - ease(t, 0.35, 0.9)), 0, 0))
        put(neck[1], (40 * (1 - ease(t, 0.35, 0.9)), 0, 0))
        spread = hold(t, 0.45, 0.7, 0.75, 1)
        for n, s in (("L", 1), ("R", -1)):
            put(wings[n][0], (0, -70 * s * spread, 0))

    def death(t, put):
        """Loses its shape and melts back into ink."""
        up, melt = ease(t, 0, 0.3), ease(t, 0.3, 0.95)
        put(neck[0], (-40 * up + 20 * melt, 0, 0))
        put(neck[1], (-30 * up, 0, 30 * melt))
        put(neck[2], (-20 * up, 0, 40 * melt))
        for n, s in (("L", 1), ("R", -1)):
            put(wings[n][0], (0, -80 * s * up + 60 * s * melt, 0))
            put(legs[n][0], (-30 * melt, 0, 0))
            put(legs[n][1], (60 * melt, 0, 0))
        put("Root", scale=(1 + 0.5 * melt, 1 + 0.5 * melt, max(0.03, 1 - 0.97 * melt)))

    animate(rig, "Idle", 70, idle)
    animate(rig, "Walk", 30, walk, 1)
    animate(rig, "Attack", 30, lambda t, put: peck(t, put, 4), 1)
    animate(rig, "Cast", 40, cast, 1)
    animate(rig, "Spawn", 34, spawn)
    animate(rig, "Death", 36, death)
