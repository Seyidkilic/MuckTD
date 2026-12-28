"""The bosses: Hollowhorn, Rime Mother (and her Rimelings), Old Caldera, The Eclipse."""
import math
import random

from mathutils import Matrix, Vector

from tdkit import *


# ================================================================ Hollowhorn (day 5)

def hollowhorn():
    """Giant stag grown from roots; its ribs are a cage around a burning green heart, lanterns hang in its antlers."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0.4, 4.3), "Root"), "Heart": ((0, -0.75, 4.05), "Body")}
    neck_line = curve([(0, -1.75, 4.9), (0, -2.45, 5.5), (0, -2.75, 6.3), (0, -3.05, 6.9)], 7)
    neck = chain(bones, "Neck", [neck_line[0], neck_line[3]], "Body")
    bones["Head"] = ((0, -3.05, 6.95), neck[-1])
    bones["Jaw"] = ((0, -3.35, 6.62), "Head")
    tail = chain(bones, "Tail", [(0, 2.35, 4.8), (0, 2.85, 4.5), (0, 3.05, 3.9)], "Body")
    legs = {}
    for s, n in ((1, "L"), (-1, "R")):
        legs["F" + n] = chain(bones, "LegF" + n, [(s * 0.78, -1.35, 4.35), (s * 0.95, -1.15, 2.45), (s * 0.95, -1.40, 0.70)], "Root")
        legs["B" + n] = chain(bones, "LegB" + n, [(s * 0.80, 1.75, 4.45), (s * 0.98, 2.25, 2.55), (s * 0.95, 1.85, 0.70)], "Root")
        bones["Lamp%s0" % n] = ((s * 2.10, -2.75, 9.15), "Head")
        bones["Lamp%s1" % n] = ((s * 3.45, -2.95, 9.75), "Head")
    rig = make_armature("hollowhorn_rig", bones)
    m = Model()
    m.bone = "Body"
    spine = curve([(0, -1.85, 5.05), (0, -1.2, 5.45), (0, 0.1, 5.35), (0, 1.4, 5.25), (0, 2.35, 4.85)], 10)
    m.tube(spine, [0.34, 0.42, 0.40, 0.42, 0.26], 8, ("bark", "bark_dark", "bark"), lumps=0.10, seed=3)
    for i in range(7):      # vertebrae
        p = spine[1 + i]
        m.tube([p + Vector((0, 0, 0.25)), p + Vector((0, 0.18, 0.85 - 0.05 * i))], [0.17, 0], 5, "bone", tones=(-0.4, 0.5))
    # ribs of twisted roots, open at the front
    for i, y in enumerate((-1.55, -1.05, -0.50, 0.05, 0.60)):
        w = (1.05, 1.28, 1.34, 1.24, 1.02)[i]

        def rib(s, n, y=y, w=w):
            m.tube(curve([(0.12, y + 0.05, 5.38), (w * 0.85, y, 5.05), (w, y - 0.05, 4.2), (w * 0.72, y - 0.18, 3.35), (0.16, y - 0.28, 3.05)], 10), [0.20, 0.19, 0.17, 0.14, 0.09], 6, ("bark", "bark_dark", "bark", "bone_dark"), lumps=0.10, seed=i, tones=(0.2, -0.2))
        m.mirrored(rib)
    m.tube(curve([(0, -1.95, 3.45), (0, -1.2, 2.98), (0, 0.4, 3.02), (0, 1.4, 3.6)], 8), [0.15, 0.24, 0.22, 0.30], 7, "bark_dark", lumps=0.1, seed=8)
    m.ball((0, 1.75, 4.45), (0.92, 0.98, 1.00), "bark", 2, 0.22, 5)
    m.ball((0, -1.72, 4.65), (0.85, 0.62, 0.95), "bark", 2, 0.22, 6)
    # a piece of forest on its back: turf, mushrooms, standing stones, a crooked sapling
    turf = curve([(0, -1.55, 5.70), (0, -0.6, 5.98), (0, 0.6, 5.86), (0, 1.8, 5.55), (0, 2.45, 5.0)], 9)
    m.tube(turf, [0.45, 1.05, 1.18, 1.10, 0.35], 11, "moss", flat=0.42, lumps=0.13, seed=11, tones=(0.2, 0.2))
    rng = random.Random(4)
    for i in range(16):
        y, x = rng.uniform(-1.1, 2.0), rng.choice((-1, 1)) * rng.uniform(0.35, 1.05)
        z = 5.75 - abs(x) * 0.25 - max(0, y) * 0.14
        m.blade([(x, y, z), (x * 1.32, y, z - 0.35), (x * 1.42, y + 0.05, z - 0.95 - rng.uniform(0, 0.5))], [0.30, 0.26, 0.03], 0.06, ("moss", "leaf"), side=(0, 1, 0), tones=(0.3, -0.6))
    for x, y, h in ((0.45, 0.55, 0.95), (-0.35, 0.95, 1.25), (0.12, 1.45, 0.8)):
        m.chunk((x, y, 6.05 + h * 0.4), (0.42, 0.30, h), "stone", (6 * x, 10 * x, 30 * y), 0.75, 0.22, int(h * 10))
        m.chunk((x, y - 0.16, 6.10 + h * 0.45), (0.13, 0.05, 0.13), "heart", (0, 45, 0))
    for x, y, r in ((-0.72, -0.35, 0.26), (-0.95, -0.02, 0.18), (0.80, -0.25, 0.22), (0.62, 1.25, 0.20)):
        m.tube([(x, y, 5.80), (x * 1.05, y, 6.05 + r)], [r * 0.32, r * 0.26], 6, "bone")
        m.lathe([(r * 0.9, 0), (r, r * 0.12), (r * 0.72, r * 0.55), (0, r * 0.80)], 9, ["bone", "bloom", "bloom"], (x * 1.05, y, 6.02 + r))
    # heart
    m.bone = "Heart"
    m.ball((0, -0.75, 4.10), (0.50, 0.46, 0.60), "heart", 2, 0.16, 2)
    for a in range(6):
        b = 2 * math.pi * a / 6 + 0.3
        d = Vector((math.cos(b), 0.2 * math.sin(b * 2), math.sin(b)))
        m.tube(curve([Vector((0, -0.75, 4.10)) + d * 0.42, Vector((0, -0.70, 4.15)) + d * 0.80 + Vector((0.08, 0.1, 0)), Vector((0, -0.6, 4.2)) + d * 1.15], 5), [0.10, 0.06, 0.03], 5, ("heart", "bark_dark", "bark_dark"))
    # neck: three roots twisted round each other
    m.bone = "Body"
    for k in range(3):
        line = []
        for i, p in enumerate(neck_line):
            a = 2 * math.pi * k / 3 + i * 0.75
            line.append(p + Vector((math.cos(a), math.sin(a) * 0.6, math.sin(a) * 0.5)) * (0.30 - i * 0.022))
        m.tube(line, [0.42, 0.33, 0.26], 7, ("bark", "bark_dark", "bark") if k else ("bark_dark", "bark", "bark_dark"), bones=neck, lumps=0.08, seed=k)
    for i in range(8):      # beard of moss down the throat
        p = neck_line[1 + i * 5 // 8] + Vector((0.17 * (i % 3 - 1), -0.35, -0.10))
        m.bone = neck[0] if i < 4 else neck[1]
        m.blade([p, p + Vector((0, -0.16, -0.5)), p + Vector((0, 0.0, -1.10 - 0.3 * (i % 2)))], [0.26, 0.30, 0.03], 0.06, ("moss", "leaf"), tones=(0, -0.5))
    # long deer skull
    m.bone = "Head"
    m.tube([(0, -2.75, 7.22), (0, -3.10, 7.25), (0, -3.55, 7.05), (0, -4.15, 6.66), (0, -4.72, 6.30), (0, -4.88, 6.18)], [0.34, 0.56, 0.52, 0.31, 0.25, 0.12], 9, "bone", flat=0.82, tones=(0.2, 0.1), spin=20)
    m.blade([(0, -3.3, 7.62), (0, -3.8, 7.30), (0, -4.55, 6.72)], [0.10, 0.20, 0.08], 0.16, "bone", tones=(0.5, 0.5))

    def skull(s, n):
        m.ball((0.37, -3.42, 7.16), (0.21, 0.25, 0.22), "black", 1)
        m.ball((0.43, -3.52, 7.16), 0.115, "heart", 1)
        m.blade([(0.20, -3.72, 7.33), (0.48, -3.45, 7.45), (0.56, -3.05, 7.33)], [0.08, 0.17, 0.10], 0.14, "bone", side=(0, 0, 1))
        m.ball((0.11, -4.70, 6.42), (0.07, 0.13, 0.06), "black", 1)
        m.blade([(0.42, -2.85, 7.28), (0.95, -2.62, 7.30), (1.45, -2.65, 7.02)], [0.12, 0.42, 0.03], 0.08, ("bark", "moss"), side=(0, 0.3, 1))
        # antlers: a main beam and tines, leaves at the tips
        beam = curve([(0.30, -2.95, 7.50), (0.85, -2.45, 8.25), (1.95, -2.40, 8.85), (3.00, -2.75, 9.55), (3.35, -3.10, 10.75)], 13)
        m.tube(beam, [0.25, 0.22, 0.17, 0.13, 0.03], 7, ("bark_dark", "bark", "bone_dark", "bone"), lumps=0.07, seed=21, tones=(-0.2, 0.5))
        for at, d, l in ((2, (0.05, -0.85, 0.75), 1.35), (4, (-0.15, 0.25, 1), 1.55), (6, (0.0, 0.35, 1), 1.75), (8, (0.75, 0.15, 0.55), 1.35), (9, (-0.25, -0.75, 0.8), 1.15)):
            d = Vector(d).normalized()
            b = beam[at]
            tip = b + d * l + Vector((0, 0, 0.22 * l))
            m.tube(curve([b, b + d * l * 0.5, tip], 5), [0.135, 0.10, 0.02], 6, ("bark", "bone"), tones=(-0.1, 0.6))
            for k in range(3):
                a = 2 * math.pi * k / 3 + at
                e = Vector((math.cos(a), math.sin(a), 0.35))
                m.blade([tip - d * 0.25, tip - d * 0.15 + e * 0.32, tip - d * 0.1 + e * 0.70], [0.04, 0.27, 0.02], 0.05, ("leaf", "leaf", "bloom")[k], side=e.cross(d), tones=(-0.2, 0.4))
        for i, (at, cord) in enumerate(((6, 0.55), (9, 0.75))):
            m.bone = "Lamp%s%d" % (n, i)
            top = Vector((2.10, -2.75, 9.15)) if i == 0 else Vector((3.45, -2.95, 9.75))
            start = beam[at]
            keep, m.bone = m.bone, "Head"
            m.tube([start, top], [0.05, 0.04], 4, "bark_dark")
            m.bone = keep
            low = top - Vector((0, 0, cord))
            m.tube([top, low], 0.025, 4, "bark_dark")
            m.lathe([(0, 0.02), (0.25, -0.06), (0.27, -0.13), (0.10, -0.12)], 6, "bark_dark", low)
            m.ball(low - Vector((0, 0, 0.34)), (0.17, 0.17, 0.22), "lantern", 1)
            for k in range(6):
                a = 2 * math.pi * k / 6
                m.tube([low + Vector((math.cos(a) * 0.24, math.sin(a) * 0.24, -0.10)), low + Vector((math.cos(a) * 0.20, math.sin(a) * 0.20, -0.60))], 0.026, 3, "bark")
            m.lathe([(0, -0.72), (0.20, -0.66), (0.24, -0.58), (0, -0.56)], 6, "bark_dark", low)
        m.bone = "Head"
    m.mirrored(skull)
    m.bone = "Jaw"
    m.tube([(0, -3.25, 6.72), (0, -3.80, 6.45), (0, -4.55, 6.08)], [0.27, 0.20, 0.10], 7, "bone", flat=0.6, tones=(-0.5, -0.2))
    for i in range(4):
        m.blade([(0.05 * (i % 2 * 2 - 1), -3.6 - i * 0.22, 6.42 - i * 0.09), (0, -3.6 - i * 0.22, 6.0 - i * 0.09), (0, -3.5 - i * 0.2, 5.45 + (i % 2) * 0.25)], [0.16, 0.20, 0.02], 0.05, "moss", tones=(0, -0.5))

    def leg(s, n):
        for part, joints, r in (("F", [(0.78, -1.40, 4.65), (0.95, -1.15, 2.45), (0.95, -1.40, 0.70)], 0.42), ("B", [(0.80, 1.75, 4.75), (0.98, 2.25, 2.55), (0.95, 1.85, 0.70)], 0.50)):
            names = legs[part + n]
            a, b, c = (Vector(j) for j in joints)
            for k in range(3):      # each segment is a twist of roots
                for seg, (p, q, r0, r1) in enumerate(((a, b, r, 0.24), (b, c, 0.24, 0.20))):
                    line = []
                    for i in range(6):
                        w = 2 * math.pi * k / 3 + i * 0.7 + seg * 3.5
                        rr = r0 + (r1 - r0) * i / 5
                        line.append(p.lerp(q, i / 5) + Vector((math.cos(w), math.sin(w), 0)) * rr * 0.55)
                    m.bone = names[seg]
                    m.tube(line, [r0 * 0.72, r1 * 0.72], 6, "bark" if k else "bark_dark", lumps=0.08, seed=k + seg, tones=(0.2, -0.2))
            m.bone = names[1]
            m.ball(b, (0.30, 0.34, 0.32), "moss", 1, 0.15, 3)
            m.bone = names[2]
            m.lathe([(0, 0.0), (0.46, 0.0), (0.44, 0.22), (0.30, 0.60), (0.20, 0.82), (0, 0.85)], 8, ["stone", "stone", "stone", "bark_dark", "bark_dark"], c + Vector((0, -0.10, -0.70)), lumps=0.06, seed=2, tones=(-0.5, 0.3))
            m.blade([c + Vector((0, -0.62, -0.68)), c + Vector((0, -0.46, -0.25)), c + Vector((0, -0.30, 0.05))], [0.03, 0.05, 0.02], 0.06, "black")
            for k in range(5):
                w = 2 * math.pi * k / 5
                d = Vector((math.cos(w), math.sin(w), 0))
                m.blade([c + d * 0.16 + Vector((0, 0, 0.18)), c + d * 0.40 + Vector((0, 0, -0.02)), c + d * 0.50 + Vector((0, 0, -0.38))], [0.12, 0.24, 0.02], 0.05, "leaf", side=d.cross(Vector((0, 0, 1))))
    m.mirrored(leg)
    m.tube(curve([(0, 2.25, 4.85), (0, 2.85, 4.5), (0, 3.05, 3.9), (0, 3.30, 3.2)], 7), [0.20, 0.15, 0.10, 0.02], 6, "bark", bones=tail)
    m.bone = tail[-1]
    for k in range(6):
        w = 2 * math.pi * k / 6
        d = Vector((math.cos(w), math.sin(w), -0.7))
        m.blade([(0, 3.10, 3.75), Vector((0, 3.12, 3.7)) + d * 0.4, Vector((0, 3.15, 3.5)) + d * 0.85], [0.05, 0.32, 0.02], 0.05, "leaf", side=d.cross(Vector((0, 0, 1))))
    m.object("hollowhorn", rig)
    lamps = ["LampL0", "LampL1", "LampR0", "LampR1"]

    def alive(put, t, turns=1, k=1.0):
        beat = max(0, wave(t, 2 * turns)) ** 3
        put("Heart", scale=1 + 0.16 * beat)
        for i, l in enumerate(lamps):
            put(l, (12 * k * wave(t, turns, i * 0.21), 9 * k * wave(t, turns, i * 0.33 + 0.2), 0))
        sway(put, tail, t, 9 * k, turns, 0.12, 2)

    def idle(t, put):
        alive(put, t)
        put("Body", (0.8 * wave(t), 0, 0), (0, 0, 0.07 * wave(t)))
        put(neck[0], (3 * wave(t, 1, 0.15), 0, 4 * wave(t, 1, 0.3)))
        put("Head", (3 * wave(t, 1, 0.3), 5 * wave(t, 1, 0.1), 7 * wave(t, 1, 0.35)))
        put("Jaw", (4 + 4 * wave(t, 1, 0.5), 0, 0))
        put(legs["FR"][0], (-14 * hold(t, 0.55, 0.62, 0.66, 0.74), 0, 0))
        put(legs["FR"][1], (36 * hold(t, 0.55, 0.62, 0.66, 0.74), 0, 0))

    def walk(t, put):
        alive(put, t, 1, 1.6)
        put("Body", (1.5 * wave(t, 2), 2.5 * wave(t), 0), (0, 0, 0.13 * wave(t, 2, 0.1)))
        put(neck[0], (7 + 4 * wave(t, 2, 0.15), 0, 0))
        put("Head", (-5 - 3 * wave(t, 2, 0.2), 0, 3 * wave(t)))
        for n, phase in (("FL", 0), ("BR", 0.10), ("FR", 0.5), ("BL", 0.60)):
            step_leg(put, legs[n], t, 23, 44, phase)

    def attack(t, put):
        """Lowers its antlers and tosses them up from below."""
        low, toss = ease(t, 0, 0.42), snap(t, 0.46, 0.60)
        fade = 1 - ease(t, 0.76, 1)
        alive(put, t, 1, 2)
        put("Root", loc=(0, (0.6 * low - 1.9 * toss) * fade, 0))
        put("Body", ((9 * low - 15 * toss) * fade, 0, 0))
        put(neck[0], ((40 * low - 62 * toss) * fade, 0, 0))
        put(neck[1], ((26 * low - 40 * toss) * fade, 0, 0))
        put("Head", ((22 * low - 38 * toss) * fade, 0, 0))
        put("Jaw", (24 * toss * fade, 0, 0))
        for n in ("FL", "FR"):
            put(legs[n][0], ((14 * low - 26 * toss) * fade, 0, 0))
            put(legs[n][1], ((18 * low - 10 * toss) * fade, 0, 0))
        for n in ("BL", "BR"):
            put(legs[n][0], ((-10 * low + 24 * toss) * fade, 0, 0))

    def attack2(t, put):
        """Turns side on and sweeps the antlers across."""
        wind, sweep = ease(t, 0, 0.40), snap(t, 0.44, 0.62)
        fade = 1 - ease(t, 0.78, 1)
        alive(put, t, 1, 2)
        put("Body", (0, (6 * wind - 12 * sweep) * fade, (22 * wind - 44 * sweep) * fade))
        put(neck[0], (30 * wind * fade, 0, (30 * wind - 62 * sweep) * fade))
        put(neck[1], (18 * wind * fade, 0, (18 * wind - 40 * sweep) * fade))
        put("Head", (10 * wind * fade, (-26 * wind + 52 * sweep) * fade, 0))
        put(legs["FL"][0], (-16 * sweep * fade, 0, 0))
        put(legs["FR"][0], (14 * wind * fade, 0, 0))

    def cast(t, put):
        """Rears up and brings both front hooves down."""
        up, down = ease(t, 0, 0.42), ease(t, 0.48, 0.56)
        k, fade = up * (1 - down), 1 - ease(t, 0.76, 1)
        alive(put, t, 1, 2.4)
        put("Heart", scale=1 + 0.7 * up * fade)
        put("Body", (-44 * k + 9 * down * fade, 0, 0), (0, 0.25 * k, 1.35 * k - 0.35 * down * fade))
        put(neck[0], (28 * k + 16 * down * fade, 0, 0))
        put("Head", (14 * k, 0, 0))
        put("Jaw", (26 * k, 0, 0))
        for n, late in (("FL", 0), ("FR", 0.1)):
            put(legs[n][0], (-66 * k + 8 * down * fade, 0, 0), (0, -0.9 * k, 2.45 * k))
            put(legs[n][1], ((88 - 90 * late) * k, 0, 0))
        for n in ("BL", "BR"):
            put(legs[n][0], (-12 * k, 0, 0))
            put(legs[n][1], (16 * k, 0, 0))

    def spawn(t, put):
        """Climbs out of the earth, shakes its antlers."""
        up = ease(t, 0, 0.62)
        put("Root", (-24 * (1 - up), 0, 0), (0, 0, -9.5 * (1 - up)))
        shake = hold(t, 0.62, 0.70, 0.86, 1)
        put("Head", (0, 14 * wave(t, 9) * shake, 0))
        put(neck[0], (-26 * hold(t, 0.55, 0.72, 0.84, 1), 0, 0))
        put("Jaw", (30 * shake, 0, 0))
        for n, p in (("FL", 0), ("FR", 0.5)):
            step_leg(put, legs[n], t, 40 * (1 - up), 60 * (1 - up), p, 2)
        alive(put, t, 2, 2)

    def death(t, put):
        """The heart goes out, the front knees give way, then it rolls onto its side."""
        kneel, roll = ease(t, 0.08, 0.42), ease(t, 0.48, 0.80)
        put("Heart", scale=max(0.05, 1 + 0.6 * hold(t, 0, 0.08, 0.1, 0.2) - 0.95 * ease(t, 0.1, 0.45)))
        put("Root", (0, 78 * roll, 0), (0.6 * roll, 0, 1.0 * roll))
        put("Body", (20 * kneel * (1 - roll), 0, 0), (0, 0, -1.7 * kneel * (1 - roll)))
        put(neck[0], (28 * kneel, 0, 30 * roll))
        put(neck[1], (18 * kneel, 0, 20 * roll))
        put("Head", (18 * kneel, 22 * wave(t, 3) * hold(t, 0.1, 0.2, 0.4, 0.6), 0))
        for n in ("FL", "FR"):
            put(legs[n][0], (-52 * kneel, 0, 0), (0, 0, -0.9 * kneel * (1 - roll)))
            put(legs[n][1], (104 * kneel, 0, 0))
        for n in ("BL", "BR"):
            put(legs[n][0], (-24 * roll, 0, 0))
            put(legs[n][1], (30 * roll, 0, 0))
        for l in lamps:
            put(l, (0, -70 * roll, 0), scale=1 - 0.4 * roll)

    animate(rig, "Idle", 80, idle)
    animate(rig, "Walk", 40, walk)
    animate(rig, "Attack", 44, attack)
    animate(rig, "Attack2", 46, attack2)
    animate(rig, "Cast", 50, cast)
    animate(rig, "Spawn", 70, spawn)
    animate(rig, "Death", 74, death)


# ================================================================ Rime Mother (day 10)

def spiral_shell(m, center, size, turns, sides, spikes, detail, crest="ice_glow"):
    """Snail shell in the YZ plane with its mouth facing forward and down. Returns the mouth position."""
    growth = 0.205
    steps = int(turns * detail)
    line, radii = [], []
    for i in range(steps + 1):
        a = 2 * math.pi * turns * i / steps
        r = size * math.exp(growth * (a - 2 * math.pi * turns))
        angle = math.radians(-62) - (2 * math.pi * turns - a)      # ends at the front, low
        line.append(Vector(center) + Vector((0, -math.cos(angle) * r, math.sin(angle) * r)))
        radii.append(r * 0.56)
    n = len(line)
    colors = [("ice_deep", "ice", "ice", "pearl", "ice", "ice")[i % 6] for i in range(n - 1)]
    m.tube(line, [max(r, 0.02) for r in radii], sides, colors, flat=1.0, tones=(-0.4, 0.2), caps=False, spin=90 / sides)
    for i in range(int(n * (1 - 0.95 / turns)), n - 1, spikes):    # crest of ice along the outer whorl
        out = (line[i] - Vector(center)).normalized()
        if out.z < -0.45:       # nothing to stand on
            continue
        along = (line[min(i + 1, n - 1)] - line[i - 1]).normalized()
        b = line[i] + out * radii[i] * 0.88
        for s, k in ((0, 1.0), (1, 0.68), (-1, 0.68)):
            tip = b + (out * 1.15 - along * 0.55 + Vector((s * 0.75, 0, 0))) * radii[i] * 1.45 * k
            m.crystal(b + Vector((s * radii[i] * 0.5, 0, 0)) - out * radii[i] * 0.12 * abs(s), tip, radii[i] * 0.27 * k, ("ice", crest, "pearl"), seed=i)
    return line[-1], radii[-1], (line[-1] - line[-2]).normalized()


def rime_mother():
    """Ancient ice nautilus dragging its shell on a tangle of arms: freezes towers, hatches Rimelings."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, -0.4, 2.2), "Root"), "Shell": ((0, 0.6, 3.0), "Body"), "Head": ((0, -1.1, 2.2), "Body"), "Beak": ((0, -2.45, 1.55), "Head")}
    arms = {}
    lines = {}
    for s, n in ((1, "L"), (-1, "R")):
        for i, (a, l) in enumerate(((22, 3.1), (62, 3.5), (104, 3.4), (146, 3.0))):
            r = math.radians(a)
            d = Vector((s * math.sin(r), -math.cos(r), 0))
            b = Vector((s * 0.45 * math.sin(r), -1.15 - 0.55 * math.cos(r), 1.45))
            line = curve([b, b + d * l * 0.32 + Vector((0, 0, 0.42)), b + d * l * 0.68 + Vector((0, 0, -0.75)), b + d * l + Vector((0, 0, -1.28)), b + d * l * 1.22 + Vector((0, 0, -0.95))], 9)
            lines["%s%d" % (n, i)] = line
            arms["%s%d" % (n, i)] = chain(bones, "Arm%s%d_" % (n, i), [line[0], line[2], line[4], line[6]], "Body")
        whip = curve([(s * 0.62, -2.0, 2.35), (s * 1.35, -2.55, 3.2), (s * 1.75, -3.25, 4.3), (s * 1.50, -4.05, 4.75), (s * 1.25, -4.75, 4.2)], 11)
        lines["W" + n] = whip
        arms["W" + n] = chain(bones, "Whip%s" % n, [whip[0], whip[2], whip[4], whip[6], whip[8]], "Head")
    rig = make_armature("rime_mother_rig", bones)
    m = Model()
    m.bone = "Shell"
    mouth, radius, along = spiral_shell(m, (0, 1.15, 3.95), 2.75, 2.6, 12, 2, 18)
    side = Vector((1, 0, 0))
    up = side.cross(along).normalized()
    # lip of the shell and the glow inside
    turn = Vector((0, 0, 1)).rotation_difference(along).to_matrix()
    m.lathe([(radius * 0.98, -0.12), (radius * 1.10, 0.02), (radius * 1.02, 0.18), (radius * 0.86, 0.06), (radius * 0.80, -0.5), (0, -0.7)], 16, ["pearl", "pearl", "ice", "ice_deep", "ice_glow"], mouth, along)
    for i in range(6):      # icicles under the lip
        a = math.radians(200 + 28 * i)
        p = mouth + turn @ Vector((math.cos(a) * radius * 1.02, math.sin(a) * radius * 1.02, 0.05))
        m.crystal(p, p + Vector((0, -0.05, -0.55 - 0.3 * (i % 2))), 0.10, ("pearl", "ice"), seed=i)
    # egg clutch frozen onto the back of the shell
    for x, y, z, r in ((0.5, 3.35, 2.1, 0.36), (-0.35, 3.55, 2.5, 0.42), (0.15, 3.75, 1.85, 0.34), (-0.75, 3.15, 1.9, 0.32), (0.85, 3.2, 2.75, 0.28)):
        m.ball((x, y, z), (r, r, r * 1.25), "ice_glow", 1)
        m.ring((x, y, z), r * 0.98, 0.05, 8, 4, "ice_deep", axis=(x, 1, 0.4))
    # soft body
    m.bone = "Body"
    m.ball((0, -0.75, 2.05), (1.28, 1.35, 1.10), "kelp", 2, 0.12, 4)
    m.bone = "Head"
    m.ball((0, -1.55, 2.35), (1.12, 1.05, 0.98), "kelp_light", 2, 0.10, 7, paint=lambda n: "kelp" if n.z < -0.1 else "kelp_light")
    m.blade([(0, -0.6, 3.55), (0, -1.5, 3.62), (0, -2.35, 3.18), (0, -2.75, 2.70)], [1.5, 1.95, 1.45, 0.30], 0.35, "ice_deep", tones=(0.2, 0.4), edge="pearl")
    for i in range(5):
        x = -0.60 + i * 0.30
        m.crystal((x, -1.55 - 0.15 * (2 - abs(i - 2)), 3.55), (x * 1.9, -1.35, 4.55 - abs(i - 2) * 0.38), 0.16, ("ice", "ice_glow", "pearl"), seed=i)

    def eyes(s, n):
        for x, y, z, r in ((0.55, -2.35, 2.60, 0.24), (0.88, -1.95, 2.35, 0.17), (0.38, -2.52, 2.22, 0.13)):
            m.eye((x, y, z), r, (x, y + 1.3, 0.05), "ice_glow", "ink", 0.62, tall=0.22)
            m.ring((x, y, z), r * 1.02, 0.05, 9, 4, "kelp", axis=(x, y + 1.3, 0.05))
    m.mirrored(eyes)
    m.bone = "Beak"
    m.tube(curve([(0, -2.15, 1.75), (0, -2.65, 1.70), (0, -2.95, 1.25)], 5), [0.36, 0.26, 0], 7, "pearl", tones=(-0.5, 0.5))
    m.bone = "Head"
    m.tube(curve([(0, -2.15, 1.45), (0, -2.55, 1.30), (0, -2.72, 1.45)], 4), [0.30, 0.20, 0], 7, "bone_dark")
    m.bone = "Body"
    for name, line in lines.items():
        whip = name[0] == "W"
        m.tube(line, [0.20, 0.17, 0.13, 0.10] if whip else [0.36, 0.32, 0.24, 0.13, 0.02], 7, ("kelp_light", "kelp", "kelp_light", "ice_deep") if whip else ("kelp", "kelp_light", "kelp", "kelp_light", "ice"), bones=arms[name], tones=(0.1, 0.1))
        if whip:
            m.bone = arms[name][-1]
            d = (line[-1] - line[-2]).normalized()
            m.blade([line[-1] - d * 0.25, line[-1] + d * 0.55, line[-1] + d * 1.75], [0.10, 0.62, 0.02], 0.20, ("ice", "ice_glow"), tones=(0, 0.6))
        else:
            for i in range(1, 7):       # ice studs along the back of every arm
                p, d = line[i], (line[i + 1] - line[i - 1]).normalized()
                m.bone = arms[name][min(3, i // 2)]
                m.crystal(p + Vector((0, 0, 0.18 - 0.015 * i)), p + Vector((0, 0, 0.62 - 0.05 * i)) + d * 0.2, 0.09 - 0.007 * i, ("ice", "ice_glow"), 4, seed=i)
    m.object("rime_mother", rig)
    crawl = [k for k in arms if k[0] != "W"]

    def squirm(put, t, amount, turns=1):
        for i, k in enumerate(crawl):
            s = 1 if k[0] == "L" else -1
            sway(put, arms[k], t, amount, turns, 0.14, 2, i * 0.29, 1.15)
            sway(put, arms[k], t, amount * 0.5 * s, turns, 0.14, 1, i * 0.29 + 0.25)
        for k, s in (("WL", 1), ("WR", -1)):
            sway(put, arms[k], t, amount * 0.8, turns, 0.12, 0, 0.5 * (s > 0))
            sway(put, arms[k], t, amount * 0.6, turns, 0.12, 2, 0.2)

    def idle(t, put):
        squirm(put, t, 8)
        put("Shell", (2.5 * wave(t), 2 * wave(t, 1, 0.25), 0))
        put("Head", (3 * wave(t, 1, 0.2), 0, 8 * wave(t)), scale=1 + 0.02 * wave(t, 2))
        put("Beak", (14 * max(0, wave(t, 3)), 0, 0))

    def walk(t, put):
        """Pulls itself forward: arms reach out in two groups, the shell drags behind."""
        put("Body", (3 * wave(t, 2), 0, 3 * wave(t)), (0, 0.18 * wave(t, 2), 0.12 * wave(t, 2, 0.2)))
        put("Shell", (-4 * wave(t, 2, 0.15), 4 * wave(t), 0))
        put("Head", (-3 * wave(t, 2), 0, -3 * wave(t)))
        for i, k in enumerate(crawl):
            s = 1 if k[0] == "L" else -1
            phase = 0.5 * ((i + (s > 0)) % 2)
            reach = max(0, wave(t, 1, phase + 0.25))
            put(arms[k][0], (0, -s * 13 * reach, s * 21 * wave(t, 1, phase)))
            for j in (1, 2, 3):
                put(arms[k][j], (0, -s * 9 * reach, s * 9 * wave(t, 1, phase - 0.12 * j)))
        for k in ("WL", "WR"):
            sway(put, arms[k], t, 9, 2, 0.12, 0)

    def lash(t, put):
        """Both long arms whip down, the ice blades first."""
        back, hit = ease(t, 0, 0.42), snap(t, 0.46, 0.58)
        fade = 1 - ease(t, 0.76, 1)
        put("Body", ((-11 * back + 22 * hit) * fade, 0, 0), (0, -0.35 * hit * fade, 0.2 * back * fade))
        put("Shell", ((7 * back - 10 * hit) * fade, 0, 0))
        for k, s in (("WL", 1), ("WR", -1)):
            for j, name in enumerate(arms[k]):
                late = snap(t, 0.44 + j * 0.02, 0.56 + j * 0.02)
                put(name, ((-26 * back + 45 * late) * fade, 0, (-7 * s * back + 10 * s * late) * fade))
        put("Beak", (34 * hit * fade, 0, 0))
        for i, k in enumerate(crawl[:2] + crawl[4:6]):
            put(arms[k][0], (0, 0, 0), (0, 0, 0.30 * back * fade))

    def sweep(t, put):
        """Turns the whole shell round and batters everything beside it."""
        wind, turn_ = ease(t, 0, 0.36), ease(t, 0.38, 0.70)
        fade = 1 - ease(t, 0.84, 1)
        put("Body", (0, 0, 26 * wind * fade - 386 * turn_ + (386 - 360) * turn_ * 0), (0, 0, 0.35 * hold(t, 0.3, 0.45, 0.6, 0.75)))
        put("Shell", (0, 14 * hold(t, 0.35, 0.5, 0.6, 0.8), 0))
        for k in arms:
            s = 1 if k[-1 if k[0] == "W" else 0] == "L" else -1
            for name in arms[k][1:]:
                put(name, (0, 0, 16 * hold(t, 0.38, 0.48, 0.62, 0.8)))

    def cast(t, put):
        """Draws everything into the shell, then bursts open."""
        shut, burst = ease(t, 0, 0.38), snap(t, 0.50, 0.62)
        k, fade = shut * (1 - ease(t, 0.5, 0.58)), 1 - ease(t, 0.78, 1)
        put("Head", loc=(0, 1.3 * k, 0.5 * k), scale=1 - 0.35 * k + 0.12 * burst * fade)
        put("Body", (0, 0, 0), (0, 0, (-0.5 * k + 0.35 * burst * fade)))
        put("Shell", (0, 5 * wave(t, 12) * k, 0), scale=1 + 0.07 * burst * fade - 0.04 * k)
        for name in crawl:
            s = 1 if name[0] == "L" else -1
            for j, b in enumerate(arms[name]):
                put(b, (0, s * (28 * k - 13 * burst * fade), s * 24 * k), scale=1 - (0.14 * k if j == 0 else 0.05 * k))
        for name, s in (("WL", 1), ("WR", -1)):
            for b in arms[name]:
                put(b, (32 * k - 22 * burst * fade, 0, -12 * s * burst * fade))
        put("Beak", (40 * burst * fade, 0, 0))

    def spawn(t, put):
        """The shell rises out of the ground first, then the arms unfold."""
        up, out = ease(t, 0, 0.5), ease(t, 0.42, 0.9)
        put("Root", (0, 0, 180 * (1 - up)), (0, 0, -7.6 * (1 - up)))
        put("Head", loc=(0, 1.3 * (1 - out), 0.4 * (1 - out)), scale=0.65 + 0.35 * out)
        for name in arms:
            s = 1 if (name[1] if name[0] == "W" else name[0]) == "L" else -1
            for b in arms[name]:
                put(b, (0, s * 24 * (1 - out), s * 26 * (1 - out)))
        put("Beak", (36 * hold(t, 0.8, 0.86, 0.94, 1), 0, 0))

    def death(t, put):
        """Arms curl up, the shell keels over."""
        curl, tip = ease(t, 0.02, 0.45), ease(t, 0.38, 0.75)
        for i, name in enumerate(arms):
            s = 1 if (name[1] if name[0] == "W" else name[0]) == "L" else -1
            for j, b in enumerate(arms[name]):
                put(b, (0, s * (20 + 4 * j) * curl + 6 * wave(t, 4, i * 0.2) * (1 - t), s * (16 + 6 * j) * curl))
        put("Head", (24 * curl, 0, 0), (0, 0.5 * curl, -0.3 * curl), 1 - 0.2 * curl)
        put("Root", (0, -58 * tip - 5 * wave(t, 4) * hold(t, 0.72, 0.75, 0.8, 1), 0), (-1.0 * tip, 0, -0.1 * tip))

    animate(rig, "Idle", 80, idle)
    animate(rig, "Walk", 44, walk)
    animate(rig, "Attack", 42, lash)
    animate(rig, "Attack2", 48, sweep, 1)
    animate(rig, "Cast", 50, cast)
    animate(rig, "Spawn", 64, spawn)
    animate(rig, "Death", 64, death)


def rimeling():
    """Fresh hatchling: a big eye in a small shell, runs on four arms."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0, 0.62), "Root"), "Shell": ((0, 0.1, 0.8), "Body"), "Eye": ((0, -0.35, 0.68), "Body")}
    arms, lines = {}, {}
    for s, n in ((1, "L"), (-1, "R")):
        for i, a in enumerate((48, 128)):
            r = math.radians(a)
            d = Vector((s * math.sin(r), -math.cos(r), 0))
            b = Vector((0, -0.12, 0.45)) + d * 0.16
            line = curve([b, b + d * 0.34 + Vector((0, 0, 0.12)), b + d * 0.62 + Vector((0, 0, -0.32)), b + d * 0.86 + Vector((0, 0, -0.42))], 6)
            lines["%s%d" % (n, i)] = line
            arms["%s%d" % (n, i)] = chain(bones, "Arm%s%d_" % (n, i), [line[0], line[3]], "Body")
    rig = make_armature("rimeling_rig", bones)
    m = Model()
    m.bone = "Shell"
    spiral_shell(m, (0, 0.30, 1.02), 0.66, 2.1, 8, 2, 11)
    m.bone = "Body"
    m.ball((0, -0.18, 0.62), (0.34, 0.36, 0.32), "kelp_light", 2, 0.08, 2)
    m.bone = "Eye"
    m.eye((0, -0.46, 0.68), 0.215, (0, -1, 0.05), "ice_glow", "ink", 0.62, lid="kelp", tall=0.26, hood=0.62)
    m.bone = "Body"
    for name, line in lines.items():
        m.tube(line, [0.12, 0.09, 0.055, 0], 6, ("kelp_light", "kelp", "ice"), bones=arms[name])
    m.object("rimeling", rig)

    def legs(put, t, swing, turns=1):
        for i, k in enumerate(arms):
            s = 1 if k[0] == "L" else -1
            phase = 0.5 * ((i + (s > 0)) % 2)
            put(arms[k][0], (0, -s * swing * 0.7 * max(0, wave(t, turns, phase + 0.25)), s * swing * wave(t, turns, phase)))
            put(arms[k][1], (0, -s * swing * 0.4 * max(0, wave(t, turns, phase + 0.2)), 0))

    def idle(t, put):
        put("Body", loc=(0, 0, 0.03 * wave(t, 2)))
        put("Shell", (4 * wave(t), 4 * wave(t, 1, 0.3), 0))
        put("Eye", (0, 0, 22 * wave(t)))
        legs(put, t, 6)

    def walk(t, put):
        put("Body", (6 * wave(t, 2), 0, 6 * wave(t)), (0, 0, 0.05 * abs(wave(t, 2))))
        put("Shell", (8 * wave(t, 2, 0.2), 8 * wave(t), 0))
        legs(put, t, 32)

    def attack(t, put):
        """Throws itself forward, shell first."""
        back, hit = ease(t, 0, 0.35), snap(t, 0.38, 0.52)
        fade = 1 - ease(t, 0.7, 1)
        put("Root", loc=(0, (0.2 * back - 0.75 * hit) * fade, 0.45 * hold(t, 0.34, 0.45, 0.47, 0.6)))
        put("Body", ((-22 * back + 58 * hit) * fade, 0, 0))
        for k in arms:
            put(arms[k][0], (30 * hit * fade, 0, 0))

    def spawn(t, put):
        k = snap(t, 0.1, 0.8)
        put("Root", (0, 0, 420 * (1 - ease(t, 0, 0.9))), (0, 0, 1.3 * math.sin(math.pi * ease(t, 0, 0.9))), max(0.05, k))

    def death(t, put):
        k = ease(t, 0, 0.6)
        put("Root", (0, 165 * k, 0), (0, 0, 1.15 * k + 0.4 * math.sin(math.pi * k)))
        for i, name in enumerate(arms):
            put(arms[name][0], (0, 0, 24 * wave(t, 3, i * 0.25) * (1 - t)))
            put(arms[name][1], (0, (1 if name[0] == "L" else -1) * 60 * k, 0))

    animate(rig, "Idle", 40, idle)
    animate(rig, "Walk", 14, walk, 1)
    animate(rig, "Attack", 24, attack, 1)
    animate(rig, "Spawn", 20, spawn, 1)
    animate(rig, "Death", 24, death)


# ================================================================ Old Caldera (day 15)

def old_caldera():
    """Mountain-sized toad with a volcano on its back: the falling rock comes out of its own crater."""
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0.6, 2.4), "Root"), "Cone": ((0, 1.25, 4.0), "Body"), "Lava": ((0, 1.25, 6.15), "Cone"), "Head": ((0, -1.45, 2.9), "Body"),
             "Jaw": ((0, -1.30, 2.45), "Head"), "Throat": ((0, -2.0, 1.75), "Jaw")}
    tongue = chain(bones, "Tongue", [(0, -2.2, 2.42), (0, -2.75, 2.40), (0, -3.25, 2.38), (0, -3.70, 2.36)], "Jaw")
    legs = {}
    for s, n in ((1, "L"), (-1, "R")):
        bones["Eye" + n] = ((s * 1.15, -1.95, 3.95), "Head")
        legs["F" + n] = chain(bones, "LegF" + n, [(s * 1.75, -1.05, 2.35), (s * 2.55, -1.10, 1.35), (s * 2.35, -1.55, 0.25)], "Root")
        legs["B" + n] = chain(bones, "LegB" + n, [(s * 1.75, 1.85, 2.10), (s * 3.05, 0.95, 2.05), (s * 2.65, 2.20, 0.35)], "Root")
    rig = make_armature("old_caldera_rig", bones)
    m = Model()

    def stone(n):
        return "belly" if n.z < -0.35 else ("basalt_light" if n.z > 0.75 else "basalt")
    m.bone = "Body"
    m.ball((0, 0.75, 2.30), (2.35, 2.70, 1.75), "basalt", 3, 0.10, 3, paint=stone, frequency=1.9)
    # volcano: rough cone with a glowing crater and streams of lava
    m.bone = "Cone"
    cone = [(2.05, 3.15), (1.75, 3.70), (1.42, 4.35), (1.18, 5.00), (0.98, 5.60), (0.86, 6.05), (0.92, 6.25)]
    m.lathe([(r, z - 3.15) for r, z in cone], 15, ["basalt", "basalt", "basalt", "basalt_light", "basalt_light", "basalt"], (0, 1.25, 3.15), (0, 0.10, 1), lumps=0.10, seed=6, tones=(-0.5, 0.3))
    top = Vector((0, 1.56, 6.2))
    m.lathe([(0.92, 0.05), (0.70, -0.05), (0.62, -0.32), (0, -0.30)], 15, ["basalt_light", "lava", "lava_hot"], top, (0, 0.10, 1))
    for a, bend, l in ((-1.35, 0.25, 0.95), (-0.35, -0.3, 0.75), (0.65, 0.35, 0.9), (2.0, -0.25, 1.0), (3.4, 0.3, 0.8), (4.35, -0.2, 0.6)):
        path = []
        for k in range(6):
            q = k / 5 * l
            z = 6.22 - 2.85 * q
            r = 0.93 + (2.05 - 0.93) * ((6.22 - z) / 3.07) ** 1.25
            w = a + bend * math.sin(q * 4)
            path.append(Vector((math.cos(w) * r, 1.25 + 0.31 * (z - 3.15) / 3.05 + math.sin(w) * r, z)))
        m.tube(path, [0.17, 0.13, 0.16, 0.10, 0.13, 0.02], 6, ("lava_hot", "lava", "lava"), flat=0.8)
    m.bone = "Lava"
    m.lathe([(0.52, -1.35), (0.58, -0.55), (0.60, -0.24), (0.42, -0.10), (0, -0.04)], 12, ["lava", "lava", "lava_hot", "lava_hot"], top, (0, 0.10, 1), lumps=0.10, seed=3)
    # obsidian plates and glowing warts over the back
    m.bone = "Body"
    rng = random.Random(9)
    for i in range(30):
        a, h = rng.uniform(0, 2 * math.pi), rng.uniform(-0.05, 0.72)
        d = Vector((math.cos(a) * math.cos(h), math.sin(a) * math.cos(h), math.sin(h)))
        p = Vector((d.x * 2.28, 0.75 + d.y * 2.62, 2.30 + d.z * 1.70))
        if p.y < -1.2 and abs(p.x) < 1.6:
            continue
        r = rng.uniform(0.16, 0.36)
        if i % 3:
            m.ball(p, (r, r, r * 0.8), "basalt_light", 1, 0.12, i)
            m.ball(p + d * r * 0.68, r * 0.45, "lava" if i % 2 else "lava_hot", 1)
        else:
            m.crystal(p - d * 0.1, p + d * r * 2.8 + Vector((0, 0.3, 0.2)), r * 0.62, ("basalt", "soot"), seed=i)
    # head: one huge mouth
    m.bone = "Head"
    m.ball((0, -1.85, 3.02), (1.92, 1.42, 0.86), "basalt", 3, 0.07, 8, paint=lambda n: "mouth" if n.z < -0.55 else ("basalt_light" if n.z > 0.72 else "basalt"), frequency=1.8)
    m.tube(curve([(-1.85, -1.75, 2.62), (-1.35, -2.75, 2.66), (0, -3.24, 2.72), (1.35, -2.75, 2.66), (1.85, -1.75, 2.62)], 13), [0.16, 0.19, 0.20, 0.19, 0.16], 6, "belly", tones=(0.3, 0.3))
    for i in range(9):
        a = math.radians(-160 + 17.5 * i)
        p = Vector((math.cos(a) * 1.62, -1.75 + math.sin(a) * 1.36, 2.62))
        m.tube([p, p + Vector((0, 0, -0.42 - 0.12 * (i % 2)))], [0.12, 0], 5, "soot", tones=(0.5, 0.9))
    for k in (-1, 1):
        m.ball((k * 0.28, -3.12, 3.12), (0.10, 0.07, 0.06), "black", 1)

    def face(s, n):
        m.bone = "Eye" + n
        m.eye((1.15, -2.02, 3.95), 0.52, (0.38, -1, 0.02), "eye", "black", 0.74, lid="basalt", tall=0.24, hood=0.58)
        m.bone = "Head"
        m.ball((1.10, -1.85, 3.62), (0.66, 0.66, 0.42), "basalt_light", 2, 0.12, 5)
        m.tube(curve([(1.15, -1.45, 4.10), (1.45, -1.05, 4.55), (1.75, -0.95, 5.15)], 5), [0.24, 0.18, 0], 6, ("basalt", "soot"), tones=(0, 0.6))
    m.mirrored(face)
    m.bone = "Jaw"
    m.ball((0, -1.80, 2.24), (1.78, 1.34, 0.46), "belly", 3, 0.06, 2, paint=lambda n: "lava" if n.z > 0.72 else ("belly" if n.z < 0.35 else "basalt"), frequency=1.8)
    for i in range(8):
        a = math.radians(-152 + 17.7 * i)
        p = Vector((math.cos(a) * 1.58, -1.75 + math.sin(a) * 1.26, 2.42))
        m.tube([p, p + Vector((0, 0, 0.36 + 0.10 * (i % 2)))], [0.11, 0], 5, "soot", tones=(0.5, 0.9))
    m.bone = "Throat"
    m.ball((0, -1.95, 1.75), (1.25, 0.98, 0.62), "belly", 2, 0.05, 4, paint=lambda n: "lava" if n.y < -0.72 and n.z < 0.3 else "belly")
    m.bone = "Jaw"
    m.tube([(0, -1.6, 2.50), (0, -2.2, 2.50), (0, -2.75, 2.48), (0, -3.10, 2.46)], [0.40, 0.42, 0.40, 0.34], 8, "tongue", bones=tongue, flat=0.38, tones=(0, 0.4))
    m.bone = tongue[-1]
    m.ball((0, -3.08, 2.46), (0.40, 0.30, 0.18), "lava", 2, 0.1, 1)

    def leg(s, n):
        a = legs["F" + n]
        m.bone = a[0]
        m.tube(curve([(1.55, -0.95, 2.45), (2.25, -0.95, 1.95), (2.55, -1.10, 1.35)], 4), [0.72, 0.58, 0.46], 9, "basalt", lumps=0.08, seed=1)
        m.bone = a[1]
        m.tube(curve([(2.55, -1.10, 1.45), (2.55, -1.35, 0.85), (2.35, -1.55, 0.22)], 4), [0.46, 0.38, 0.42], 9, ("basalt", "basalt_light"), lumps=0.08, seed=2)
        m.ring((2.52, -1.28, 0.95), 0.44, 0.07, 10, 4, "lava", axis=(0.1, 0.3, 1))
        m.bone = a[2]
        for w in (-55, -18, 18, 52):
            d = Vector((math.sin(math.radians(w)), -math.cos(math.radians(w)), 0))
            b = Vector((2.35, -1.55, 0.20))
            m.tube([b, b + d * 0.62 + Vector((0, 0, -0.02)), b + d * 1.05 + Vector((0, 0, -0.05))], [0.24, 0.15, 0.11], 6, "basalt", flat=0.7)
            m.ball(b + d * 1.10 + Vector((0, 0, -0.05)), (0.20, 0.20, 0.14), "lava", 1)
        a = legs["B" + n]
        m.bone = a[0]
        m.tube(curve([(1.45, 2.05, 2.05), (2.45, 1.55, 2.35), (3.05, 0.95, 2.05)], 5), [0.85, 0.80, 0.55], 9, "basalt", lumps=0.08, seed=3)
        m.bone = a[1]
        m.tube(curve([(3.05, 0.95, 2.05), (3.10, 1.65, 1.25), (2.65, 2.20, 0.35)], 5), [0.55, 0.46, 0.34], 9, ("basalt", "basalt_light"), lumps=0.08, seed=4)
        for y, z, x in ((1.05, 2.45, 2.75), (1.55, 2.95, 2.25)):
            m.ball((x, y, z), 0.24, "basalt_light", 1, 0.1, 2)
            m.ball((x * 1.03, y, z + 0.15), 0.12, "lava_hot", 1)
        m.bone = a[2]
        m.tube([(2.65, 2.20, 0.32), (2.85, 1.55, 0.18), (3.0, 0.95, 0.14)], [0.32, 0.30, 0.24], 7, "basalt", flat=0.6)
        for w in (-32, 0, 32):
            d = Vector((math.sin(math.radians(w)) + 0.25, -math.cos(math.radians(w)), 0)).normalized()
            b = Vector((2.98, 1.05, 0.14))
            m.tube([b, b + d * 0.85], [0.17, 0.10], 6, "basalt", flat=0.7)
            m.ball(b + d * 0.92, (0.18, 0.18, 0.12), "lava", 1)
    m.mirrored(leg)
    m.object("old_caldera", rig)

    def alive(put, t, turns=1):
        put("Throat", scale=1 + 0.10 * max(0, wave(t, 2 * turns)))
        put("Lava", loc=(0, 0, 0.06 * wave(t, 3 * turns)), scale=(1 + 0.05 * wave(t, 2 * turns), 1 + 0.05 * wave(t, 2 * turns), 1))

    def idle(t, put):
        alive(put, t)
        put("Body", loc=(0, 0, 0.09 * wave(t)), scale=(1 + 0.012 * wave(t), 1, 1 + 0.02 * wave(t)))
        put("Head", (1.5 * wave(t, 1, 0.2), 0, 4 * wave(t, 1, 0.1)))
        lick = hold(t, 0.55, 0.60, 0.64, 0.70)
        put("Jaw", (3 + 9 * lick, 0, 0))
        for name in tongue:
            put(name, (-26 * lick, 0, 0), (0, -0.28 * lick, 0))
        for n in "LR":
            put("Eye" + n, scale=(1, 1, 1 - 0.8 * hold(t, 0.25, 0.28, 0.30, 0.35)))

    def walk(t, put):
        """Short heavy hops."""
        crouch = hold(t, 0.0, 0.14, 0.18, 0.30) + hold(t, 0.62, 0.70, 0.74, 0.96)
        air = math.sin(math.pi * min(1, max(0, (t - 0.22) / 0.46)))
        alive(put, t)
        put("Root", (-7 * hold(t, 0.2, 0.32, 0.36, 0.5) + 6 * hold(t, 0.45, 0.6, 0.64, 0.75), 0, 0), (0, 0, 1.05 * air))
        put("Body", loc=(0, 0, -0.42 * crouch), scale=(1 + 0.05 * crouch, 1, 1 - 0.07 * crouch + 0.04 * air))
        put("Cone", (-3 * air + 4 * crouch, 0, 0))
        put("Head", (7 * crouch - 6 * air, 0, 0))
        put("Jaw", (9 * hold(t, 0.62, 0.7, 0.76, 0.9), 0, 0))
        for n, s in (("L", 1), ("R", -1)):
            put(legs["B" + n][0], (30 * air, 0, 14 * s * air), (0, 0, 0))
            put(legs["B" + n][1], (46 * air, 0, 0))
            put(legs["F" + n][0], (-34 * air, 0, 0))
            put(legs["F" + n][1], (22 * air, 0, 0))

    def tongue_lash(t, put):
        """Molten tongue shoots out and snaps back."""
        open_, out = ease(t, 0, 0.36), ease(t, 0.42, 0.52) * (1 - ease(t, 0.62, 0.76))
        fade = 1 - ease(t, 0.8, 1)
        put("Body", ((-7 * open_ + 9 * ease(t, 0.42, 0.52)) * fade, 0, 0), (0, (0.35 * open_ - 0.6 * ease(t, 0.42, 0.52)) * fade, 0))
        put("Head", (-19 * open_ * fade, 0, 0))
        put("Jaw", (34 * open_ * fade, 0, 0))
        put("Throat", scale=1 + 0.35 * open_ * (1 - out) * fade)
        for i, name in enumerate(tongue):
            put(name, (-6 * out + (12 if i > 1 else -12) * open_ * (1 - out) * fade * 0.6, 0, 0), (0, -1.05 * out, 0), (1 - 0.06 * out, 1, 1))
        for n in "LR":
            put("Eye" + n, scale=1 + 0.14 * out)

    def slam(t, put):
        """Stands up on its hind legs and drops its belly."""
        up, down = ease(t, 0, 0.44), ease(t, 0.49, 0.57)
        k, fade = up * (1 - down), 1 - ease(t, 0.78, 1)
        put("Root", (-33 * k, 0, 0), (0, 0.6 * k - 0.7 * down * fade, 1.5 * k))
        put("Body", loc=(0, 0, -0.55 * down * fade), scale=(1 + 0.10 * down * fade, 1, 1 - 0.12 * down * fade))
        put("Jaw", (20 * k + 14 * down * fade, 0, 0))
        put("Cone", (8 * down * fade, 0, 0))
        put("Lava", loc=(0, 0, 0.55 * hold(t, 0.55, 0.62, 0.66, 0.85)))
        for n, s in (("L", 1), ("R", -1)):
            put(legs["F" + n][0], (-52 * k, 0, 16 * s * k))
            put(legs["F" + n][1], (30 * k, 0, 0))
            put(legs["B" + n][0], (22 * k, 0, 0))

    def cast(t, put):
        """Presses itself to the ground and erupts."""
        press = ease(t, 0, 0.30) * (1 - ease(t, 0.82, 1))
        blow = hold(t, 0.32, 0.38, 0.78, 0.9)
        kick = blow * abs(wave(t, 4))
        put("Body", (9 * press, 0, 0), (0, 0, -0.55 * press - 0.10 * kick), (1 + 0.08 * press, 1, 1 - 0.09 * press))
        put("Cone", (-7 * press, 0, 1.6 * wave(t, 15) * blow), scale=(1 - 0.05 * kick, 1 - 0.05 * kick, 1 + 0.12 * press + 0.09 * kick))
        put("Lava", loc=(0, 0, 0.40 * blow + 0.3 * kick), scale=1 + 0.25 * blow)
        put("Head", (-9 * press, 0, 0))
        put("Jaw", (6 * press + 7 * kick, 0, 0))
        put("Throat", scale=1 + 0.45 * ease(t, 0, 0.3) * (1 - ease(t, 0.32, 0.42)))
        for n in "LR":
            put("Eye" + n, scale=(1, 1, 1 - 0.6 * press))

    def spawn(t, put):
        """Falls out of the sky onto its belly."""
        fall = ease(t, 0, 0.32)
        squash = hold(t, 0.30, 0.36, 0.38, 0.62)
        put("Root", (-20 * (1 - fall), 0, 0), (0, 0, 16 * (1 - fall ** 2)))
        put("Body", loc=(0, 0, -0.85 * squash), scale=(1 + 0.18 * squash, 1 + 0.08 * squash, 1 - 0.24 * squash))
        put("Lava", loc=(0, 0, 0.9 * hold(t, 0.34, 0.42, 0.46, 0.62)))
        roar = hold(t, 0.62, 0.72, 0.88, 1)
        put("Head", (-15 * roar, 0, 0))
        put("Jaw", (32 * roar + 2 * wave(t, 14) * roar, 0, 0))
        for n, s in (("L", 1), ("R", -1)):
            put(legs["F" + n][0], (-40 * (1 - fall), 0, 22 * s * squash))
            put(legs["B" + n][1], (40 * (1 - fall), 0, 0))

    def death(t, put):
        """The mountain goes cold and sinks into itself."""
        cough, sink = hold(t, 0.02, 0.10, 0.14, 0.26) + hold(t, 0.24, 0.30, 0.34, 0.46), ease(t, 0.42, 0.86)
        put("Body", (6 * cough, 0, 0), (0, 0, -1.05 * sink), (1 + 0.14 * sink, 1 + 0.06 * sink, 1 - 0.30 * sink))
        put("Cone", (4 * wave(t, 6) * (1 - t), 0, 0), (0, 0, -0.5 * sink), (1 + 0.12 * sink, 1 + 0.12 * sink, 1 - 0.45 * sink))
        put("Lava", loc=(0, 0, 0.6 * cough - 0.4 * sink), scale=max(0.05, 1 - sink))
        put("Head", (-8 * cough + 16 * sink, 0, 12 * sink), (0, 0, -0.35 * sink))
        put("Jaw", (26 * cough + 10 * sink, 0, 0))
        for i, name in enumerate(tongue):
            put(name, (20 * sink if i == 1 else 0, 0, 10 * sink), (0, -0.35 * sink, 0))
        for n, s in (("L", 1), ("R", -1)):
            put("Eye" + n, scale=(1, 1, 1 - 0.75 * sink))
            put(legs["F" + n][0], (0, 12 * s * sink, 26 * s * sink))

    animate(rig, "Idle", 80, idle)
    animate(rig, "Walk", 38, walk, 1)
    animate(rig, "Attack", 40, tongue_lash, 1)
    animate(rig, "Attack2", 48, slam)
    animate(rig, "Cast", 60, cast, 1)
    animate(rig, "Spawn", 60, spawn)
    animate(rig, "Death", 70, death)


# ================================================================ The Eclipse (day 20)

def eclipse():
    """A dead sun wearing a robe of night, with six hands of its own: blinks towards the Core and opens rifts."""
    head = Vector((0, -0.10, 7.55))
    bones = {"Root": ((0, 0, 0), None), "Body": ((0, 0, 4.6), "Root"), "Chest": ((0, 0, 5.7), "Body"), "Head": (tuple(head), "Chest"), "Corona": (tuple(head), "Head"), "Halo": (tuple(head + Vector((0, 0.35, 0))), "Chest")}
    robes = []
    for i in range(9):
        a = 2 * math.pi * i / 9 + 0.2
        d = Vector((math.cos(a), math.sin(a), 0))
        robes.append((d, chain(bones, "Robe%d_" % i, [d * 0.75 + Vector((0, 0, 4.7)), d * 1.15 + Vector((0, 0, 3.2)), d * 1.55 + Vector((0, 0, 1.8))], "Body")))
    # hands: a working pair in front, then smaller pairs above and behind
    places = {"L0": (2.75, -1.35, 4.9, 1.45), "L1": (3.75, 0.25, 6.7, 1.15), "L2": (2.95, 0.95, 9.1, 0.90)}
    hands = {}
    for s, n in ((1, "L"), (-1, "R")):
        for i in range(3):
            x, y, z, k = places["L%d" % i]
            wrist = Vector((s * x, y, z))
            names = ["Hand%s%d" % (n, i), "Fingers%s%d" % (n, i), "Tips%s%d" % (n, i), "Thumb%s%d" % (n, i)]
            bones[names[0]] = (tuple(wrist), "Chest")
            bones[names[1]] = (tuple(wrist + Vector((0, -0.72, 0.02)) * k), names[0])
            bones[names[2]] = (tuple(wrist + Vector((0, -1.28, 0.0)) * k), names[1])
            bones[names[3]] = (tuple(wrist + Vector((-s * 0.30, -0.30, -0.05)) * k), names[0])
            hands["%s%d" % (n, i)] = names
    rig = make_armature("eclipse_rig", bones)
    m = Model()
    # robe: slim torn panels full of stars
    m.bone = "Body"
    m.lathe([(0.30, 3.9), (0.72, 4.35), (0.80, 4.85), (0.62, 5.35), (0.72, 5.9), (0.98, 6.30), (0.55, 6.62), (0.20, 6.95), (0.17, 7.2)], 12, ["night", "night", "night_light", "night", "night_light", "gold", "night", "night"], stretch=(1, 0.72), tones=(-0.6, 0.5),
            bones=[(("Body", 1.0),)] * 4 + [(("Chest", 1.0),)] * 5)
    rng = random.Random(12)
    for i, (d, names) in enumerate(robes):
        side = d.cross(Vector((0, 0, 1)))
        low = 0.35 + 0.65 * ((i * 4) % 5) / 4
        line = curve([d * 0.62 + Vector((0, 0, 4.95)), d * 1.02 + Vector((0, 0, 3.7)), d * 1.40 + Vector((0, 0, 2.4)), d * 1.78 + Vector((0, 0, 1.3)), d * 1.95 + Vector((0, 0, low))], 10)
        m.blade(line, [0.62, 0.86, 1.06, 0.92, 0.55, 0.05], 0.08, ("night_light", "night", "night", "night_light", "void_glow") if i % 2 else ("night", "night_light", "night", "night", "void_glow"), side=side, bones=names, tones=(0.4, -0.4))
        for k in range(5):
            at = rng.randint(1, 7)
            p = line[at] + d * 0.075 + side * rng.uniform(-0.28, 0.28)
            m.bone = names[min(2, at // 3)]
            r = rng.uniform(0.028, 0.06)
            m.tube([p - Vector((0, 0, r * 2)), p, p + Vector((0, 0, r * 2))], [0, r, 0], 4, "star")
    m.bone = "Chest"
    # crescent collar and hanging moon pendant
    for i in range(11):
        a = math.radians(-90 + (i - 5) * 27)
        d = Vector((math.cos(a), math.sin(a) * 0.75, 0))
        l = (1.35 if i % 2 else 0.95) * (0.55 + 0.09 * abs(i - 5))
        b = Vector((0, 0, 6.18)) + d * 0.80
        m.blade([b, b + d * 0.34 * l + Vector((0, 0, 0.45 * l)), b + d * 0.40 * l + Vector((0, 0, 1.25 * l))], [0.42, 0.30, 0.02], 0.09, ("night_light", "gold"), side=d.cross(Vector((0, 0, 1))), tones=(0, 0.6), edge="gold")
    m.ring((0, -0.72, 5.75), 0.27, 0.09, 12, 5, "gold", axis=(0, 1, 0.1), arc=250, start=-35, taper=True)
    m.ball((0, -0.72, 5.75), 0.10, "void_glow", 1)

    def shoulder(s, n):
        for k in range(4):
            b = Vector((0.75 - 0.03 * k, 0.05 + 0.05 * k, 6.42 - 0.12 * k))
            m.blade([b, b + Vector((0.55, 0.05, 0.22 - 0.16 * k)), b + Vector((1.10 - 0.08 * k, 0.12, 0.55 - 0.34 * k))], [0.12, 0.30, 0.02], 0.08, ("night_light", "gold"), side=(0, 1, 0), tones=(0, 0.6))
    m.mirrored(shoulder)
    # the dead sun: black disc, burning rim, uneven rays
    m.bone = "Head"
    m.ball(head, (1.16, 0.26, 1.16), "black", 3)
    m.ring(head, 1.19, 0.06, 36, 6, "corona", axis=(0, 1, 0))
    spark = head + Vector((math.cos(0.9), -0.12, math.sin(0.9))) * 1.19      # last bead of sunlight on the rim
    m.ball(spark, (0.20, 0.14, 0.20), "star", 1)
    for a in (0.9, 0.9 + math.pi / 2):
        d = Vector((math.cos(a), 0, math.sin(a)))
        m.tube([spark - d * 0.62, spark, spark + d * 0.62], [0, 0.055, 0], 4, "star")
    for path in (((0.62, 0.80), (0.30, 0.42), (0.38, 0.12), (-0.05, -0.18), (0.06, -0.55)), ((0.38, 0.12), (0.72, -0.10), (0.66, -0.38)), ((-0.05, -0.18), (-0.42, -0.10), (-0.70, 0.22))):
        points = [head + Vector((x, -0.262 * math.sqrt(max(0, 1 - (x * x + z * z) / 1.35)) - 0.02, z)) for x, z in path]
        m.blade(points, [0.05, 0.085, 0.03], 0.04, "corona", side=(0.7, 0, -0.7))
    m.bone = "Corona"
    for i in range(16):
        a = 2 * math.pi * i / 16
        l = (1.55, 0.45, 0.95, 0.38, 1.20, 0.52, 0.80, 0.34)[i % 8]
        d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        b = head + d * 1.28
        m.blade(curve([b, b + d * l * 0.35 + s * 0.20 * l, b + d * l * 0.7 + s * 0.12 * l, b + d * l + s * 0.38 * l], 6), [0.20, 0.17, 0.12, 0.01], 0.07, ("corona", "corona", "lava", "lava"), side=s)
    m.bone = "Halo"
    h = head + Vector((0, 0.35, 0))
    m.ring(h, 2.55, 0.055, 40, 4, ("gold", "gold", "gold", "night_light"), axis=(0, 1, 0))
    for i in range(12):     # phases of the moon round the halo
        a = 2 * math.pi * i / 12
        p = h + Vector((math.cos(a), 0, math.sin(a))) * 2.55
        full = abs(6 - i) / 6
        m.lathe([(0, -0.05), (0.17, -0.05), (0.17, 0.05), (0, 0.05)], 9, "star" if full > 0.6 else ("gold" if full > 0.25 else "night_light"), p, (0, 1, 0))

    def hand(s, n):
        for i in range(3):
            x, y, z, k = places["L%d" % i]
            names = hands["%s%d" % (n, i)]
            w = Vector((x, y, z))
            m.bone = names[0]
            m.lathe([(0.34, 0.62), (0.40, 0.55), (0.30, 0.38), (0.24, 0.20), (0.25, 0.0)], 9, ["gold", "gold", "night", "night_light"], w, (0, 1, 0.05), stretch=(1, 0.7), tones=(0, 0.2)) if i == 0 else m.lathe([(0.34 * k, 0.55 * k), (0.38 * k, 0.45 * k), (0.24 * k, 0.05)], 8, ["gold", "gold"], w, (0, 1, 0.05), stretch=(1, 0.7))
            m.tube([w + Vector((0, 0.10, 0)) * k, w + Vector((0, -0.30, 0.03)) * k, w + Vector((0, -0.78, 0.02)) * k], [0.23 * k, 0.40 * k, 0.40 * k], 8, "night_light", flat=0.42, tones=(-0.2, 0.3))
            m.ball(w + Vector((0, -0.42, -0.14)) * k, (0.15 * k, 0.15 * k, 0.06 * k), "void_glow", 1)
            for f, (fx, fl) in enumerate(((0.30, 0.86), (0.10, 1.0), (-0.10, 0.96), (-0.29, 0.78))):
                a = w + Vector((fx, -0.72, 0.03)) * k
                b = w + Vector((fx * 1.22, -0.72 - 0.56 * fl, 0.02)) * k
                c = w + Vector((fx * 1.32, -0.72 - 1.02 * fl, -0.06)) * k
                e = w + Vector((fx * 1.36, -0.72 - 1.50 * fl, -0.20)) * k
                m.bone = names[1]
                m.tube([a, b], [0.105 * k, 0.085 * k], 6, "night_light")
                m.bone = names[2]
                m.ball(b, 0.095 * k, "gold", 1)
                m.tube([b, c, e], [0.08 * k, 0.07 * k, 0], 6, ("night_light", "gold"), tones=(0, 0.6))
            m.bone = names[3]
            m.tube([w + Vector((-0.26, -0.28, -0.03)) * k, w + Vector((-0.58, -0.62, -0.08)) * k, w + Vector((-0.66, -1.10, -0.16)) * k], [0.12 * k, 0.09 * k, 0], 6, ("night_light", "gold"))
    m.mirrored(hand)
    m.object("eclipse", rig)

    def float_(put, t, k=1.0, lean=0, turns=1):
        put("Body", (lean, 0, 0), (0, 0, 0.24 * k * wave(t, turns)))
        put("Head", (-lean * 0.6, 4 * k * wave(t, turns, 0.2), 0))
        put("Corona", (0, 22.5 * 4 * t, 0), scale=1 + 0.05 * wave(t, 3 * turns))
        put("Halo", (0, -30 * t, 0))
        for i, (d, names) in enumerate(robes):
            sway(put, names, t, 5 * k, turns, 0.15, 0, i / 9, 1.35)
            sway(put, names, t, 4 * k, turns, 0.15, 1, i / 9 + 0.25, 1.35)
            for name in names[1:]:
                put(name, (lean * 0.55, 0, 0))
        for i, (n, names) in enumerate(hands.items()):
            put(names[0], (5 * k * wave(t, turns, i * 0.17), 6 * k * wave(t, turns, i * 0.29), 0), (0.10 * wave(t, turns, i * 0.4), 0, 0.20 * k * wave(t, turns, i * 0.17 + 0.3)))
            put(names[1], (10 + 8 * wave(t, turns, i * 0.21), 0, 0))
            put(names[2], (14 + 10 * wave(t, turns, i * 0.21 - 0.1), 0, 0))

    def idle(t, put):
        float_(put, t)

    def walk(t, put):
        float_(put, t, 1.0, 14)

    def slap(t, put):
        """The two big hands come down one after the other."""
        fade = 1 - ease(t, 0.82, 1)
        float_(put, t, 0.5)
        put("Body", (13 * hold(t, 0.3, 0.45, 0.7, 0.95), 0, 0))
        for n, s, a in (("L0", 1, 0.0), ("R0", -1, 0.14)):
            up, down = ease(t, a, a + 0.36), ease(t, a + 0.40, a + 0.48)
            put(hands[n][0], ((-62 * up + 78 * down) * fade, 0, -8 * s * down * fade), ((-0.6 * s * down) * fade, (0.9 * up - 2.7 * down) * fade, (2.9 * up - 6.0 * down) * fade), 1 + 0.35 * up * fade)
            put(hands[n][1], ((-26 * up + 12 * down) * fade, 0, 0))

    def clap(t, put):
        """All six hands spread and close together in front of it."""
        open_, shut = ease(t, 0, 0.42), ease(t, 0.46, 0.55)
        fade = 1 - ease(t, 0.78, 1)
        float_(put, t, 0.4)
        put("Body", ((-9 * open_ + 18 * shut) * fade, 0, 0))
        put("Corona", scale=1 + 0.5 * open_ * fade)
        for n, names in hands.items():
            s, i = (1 if n[0] == "L" else -1), int(n[1])
            x, y, z, k = places["L%d" % i]
            goal = Vector((s * (0.42 + 0.1 * i), -3.1 - 0.25 * i, 4.1 + 1.15 * i)) - Vector((s * x, y, z))
            put(names[0], (0, (-70 * s * open_ + 10 * s * shut) * fade, (18 * s * open_ + 10 * s * shut) * fade),
                ((0.9 * s * open_ * (1 - shut) + goal.x * shut) * fade, (0.4 * open_ * (1 - shut) + goal.y * shut) * fade, goal.z * shut * fade), 1 + 0.35 * open_ * fade)

    def cast(t, put):
        """The hands form a circle round the sun and tear the sky open."""
        up = hold(t, 0, 0.35, 0.74, 1)
        float_(put, t, 0.5)
        put("Body", (-7 * up, 0, 0), (0, 0, 0.9 * up))
        put("Corona", (0, 360 * ease(t, 0, 1), 0), scale=1 + 0.75 * up)
        put("Head", scale=1 + 0.15 * up)
        put("Halo", scale=1 + 0.35 * up)
        for i, (n, names) in enumerate(hands.items()):
            s, j = (1 if n[0] == "L" else -1), int(n[1])
            x, y, z, k = places["L%d" % j]
            a = math.radians((-38, 12, 58)[j]) + 0.5 * ease(t, 0.2, 0.75)
            goal = head + Vector((s * math.cos(a) * 3.7, -0.4, math.sin(a) * 3.7)) - Vector((s * x, y, z))
            put(names[0], (-70 * up, -s * math.degrees(a) * 0.6 * up, 0), tuple(goal * up))
            put(names[1], (-24 * up, 0, 0))

    def spawn(t, put):
        """First the ring of light, then the robe, the hands last."""
        light, body = snap(t, 0, 0.45), ease(t, 0.25, 0.7)
        float_(put, t, 0.6)
        put("Head", scale=max(0.02, light))
        put("Corona", (0, 500 * (1 - ease(t, 0, 0.8)), 0), scale=1 + 1.4 * hold(t, 0.1, 0.35, 0.4, 0.75))
        put("Halo", scale=max(0.02, ease(t, 0.2, 0.65)))
        for i, (d, names) in enumerate(robes):
            put(names[0], scale=(max(0.02, body), max(0.02, body), max(0.02, body)))
        for i, (n, names) in enumerate(hands.items()):
            k = snap(t, 0.42 + i * 0.05, 0.68 + i * 0.05)
            put(names[0], (0, 0, 0), scale=max(0.02, k))

    def death(t, put):
        """The rim flares, the hands fall, the sun collapses into a point."""
        flare, fall, shrink = ease(t, 0, 0.35), ease(t, 0.18, 0.60), ease(t, 0.55, 0.85)
        float_(put, t, 0.5)
        put("Body", (6 * wave(t, 9) * flare * (1 - shrink), 5 * wave(t, 7) * flare * (1 - shrink), 0), (0, 0, 0.8 * flare))
        put("Corona", (0, 1200 * ease(t, 0, 0.85), 0), scale=max(0.02, 1 + 1.5 * flare - 2.5 * shrink))
        put("Head", scale=max(0.02, 1 + 0.35 * flare - 1.34 * shrink))
        put("Halo", (90 * fall, 0, 0), (0, 0, -5.8 * fall), 1 + 0.4 * fall)
        put("Chest", scale=max(0.05, 1 - 0.9 * ease(t, 0.72, 0.95)))
        for i, (n, names) in enumerate(hands.items()):
            z = places["L%d" % int(n[1])][2]
            put(names[0], (50 * fall, 30 * fall * (1 if n[0] == "L" else -1), 0), (0, 0, -(z + 0.6) * fall ** 2))
        for d, names in robes:
            for name in names:
                put(name, scale=(1 - 0.45 * shrink, 1 - 0.45 * shrink, 1 - 0.35 * shrink))

    animate(rig, "Idle", 90, idle)
    animate(rig, "Walk", 60, walk)
    animate(rig, "Attack", 48, slap, 1)
    animate(rig, "Attack2", 46, clap, 1)
    animate(rig, "Cast", 52, cast)
    animate(rig, "Spawn", 70, spawn)
    animate(rig, "Death", 70, death)
