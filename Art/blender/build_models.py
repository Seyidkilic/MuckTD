"""Builds the MuckTD creatures and bosses as FBX files.

    blender -b --factory-startup -P build_models.py -- <output folder> [preview folder or -] [part/parts] [name,name]

tdkit.py has the modelling helpers, monsters.py the wave creatures, bosses.py the bosses.
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True

import bosses
import monsters
import tdkit

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = ARGS[0]
PREVIEW = ARGS[1] if len(ARGS) > 1 and ARGS[1] != "-" else None
PART, PARTS = (int(n) for n in ARGS[2].split("/")) if len(ARGS) > 2 else (0, 1)
ONLY = ARGS[3].split(",") if len(ARGS) > 3 else None

# ordered so that three processes get about the same work
MODELS = {
    "hollowhorn": bosses.hollowhorn, "rime_mother": bosses.rime_mother, "old_caldera": bosses.old_caldera,
    "eclipse": bosses.eclipse, "tollback": monsters.tollback, "spindle_mender": monsters.spindle_mender,
    "fusepot": monsters.fusepot, "totterstack": monsters.totterstack, "inkheron": monsters.inkheron,
    "rimeling": bosses.rimeling, "totterling": monsters.totterling,
}
SHOTS = (("Walk", 0.25), ("Attack", 0.38), ("Attack", 0.58), ("Attack2", 0.40), ("Attack2", 0.6), ("Cast", 0.45), ("Spawn", 0.4), ("Death", 0.55))


def main():
    os.makedirs(OUT, exist_ok=True)
    tdkit.clear()
    scene = bpy.context.scene
    scene.render.fps = tdkit.FPS
    if scene.world is None:
        scene.world = bpy.data.worlds.new("World")
    tdkit.make_palette(OUT)
    names = [n for n in MODELS if ONLY is None or n in ONLY]
    for index, name in enumerate(names):
        if index % PARTS != PART:
            continue
        tdkit.clear()
        MODELS[name]()
        triangles = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
        joints = sum(len(o.data.bones) for o in bpy.data.objects if o.type == "ARMATURE")
        tdkit.export(OUT, name)
        print("MODEL %s: %d triangles, %d bones, clips %s" % (name, triangles, joints, ",".join(a.name for a in bpy.data.actions)))
        if PREVIEW:
            os.makedirs(PREVIEW, exist_ok=True)
            path = os.path.join(PREVIEW, name)
            frame = tdkit.preview(path + "_0.png")
            tdkit.preview(path + "_1.png", frame=frame, direction=(-0.9, 0.75, 0.35))
            wide = (frame[0], frame[1] * 1.15)
            for i, (action, when) in enumerate(SHOTS):
                if action in bpy.data.actions:
                    tdkit.preview(path + "_%d.png" % (i + 2), 420, action, when, wide)


main()
