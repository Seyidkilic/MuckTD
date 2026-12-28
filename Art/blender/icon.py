"""Renders the Thunderstore icon: blender -b --factory-startup -P icon.py -- <fbx folder> <output png>"""
import math
import os
import sys

import bpy
from mathutils import Vector

FBX, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def material(name, color, glow=0.0, texture=None, glow_texture=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    tree = m.node_tree
    b = next(n for n in tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Roughness"].default_value = 0.8
    if texture:
        t = tree.nodes.new("ShaderNodeTexImage")
        t.image, t.interpolation = bpy.data.images.load(texture), "Closest"
        tree.links.new(t.outputs[0], b.inputs["Base Color"])
        if glow_texture:
            g = tree.nodes.new("ShaderNodeTexImage")
            g.image, g.interpolation = bpy.data.images.load(glow_texture), "Closest"
            tree.links.new(g.outputs[0], b.inputs["Emission Color"])
            b.inputs["Emission Strength"].default_value = 1.6
    else:
        b.inputs["Base Color"].default_value = (*color, 1)
        b.inputs["Emission Color"].default_value = (*color, 1)
        b.inputs["Emission Strength"].default_value = glow
    return m


def part(kind, location, scale, mat, rotation=(0, 0, 0), sides=8):
    if kind == "cyl":
        bpy.ops.mesh.primitive_cylinder_add(vertices=sides, location=location, rotation=rotation)
    elif kind == "cone":
        bpy.ops.mesh.primitive_cone_add(vertices=sides, location=location, rotation=rotation)
    else:
        bpy.ops.mesh.primitive_cube_add(location=location, rotation=rotation)
    o = bpy.context.object
    o.scale = scale
    o.data.materials.append(mat)
    return o


files = {f.lower(): os.path.join(FBX, f) for f in os.listdir(FBX)}
palette = next(p for f, p in files.items() if "palette" in f and f.endswith(".png"))
glow = next((p for f, p in files.items() if "glow" in f and f.endswith(".png")), None)
skin = material("skin", (1, 1, 1), 0, palette, glow)


def monster(name, location, turn, size, clip, when):
    before = set(bpy.data.objects)
    actions = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=os.path.join(FBX, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(skin)
    holder = bpy.data.objects.new(name, None)
    scene.collection.objects.link(holder)
    for o in new:
        if o.parent is None:
            o.parent = holder
    holder.location, holder.rotation_euler, holder.scale = location, (0, 0, math.radians(turn)), (size,) * 3
    pose = next((a for a in bpy.data.actions if a not in actions and clip in a.name), None)
    rig = next((o for o in new if o.type == "ARMATURE"), None)
    if rig and pose:
        rig.animation_data_create()
        rig.animation_data.action = pose
        if hasattr(rig.animation_data, "action_slot") and rig.animation_data.action_slot is None and pose.slots:
            rig.animation_data.action_slot = pose.slots[0]
        scene.frame_set(int(pose.frame_range[0] + (pose.frame_range[1] - pose.frame_range[0]) * when))
        bpy.context.view_layer.update()
        for bone in rig.pose.bones:  # keep the pose when the next monster changes the frame
            bone.matrix_basis = bone.matrix_basis.copy()
        rig.animation_data.action = None


grass = material("grass", (0.10, 0.30, 0.09))
stone = material("stone", (0.30, 0.33, 0.40))
dark = material("dark", (0.05, 0.05, 0.09))
wood = material("wood", (0.33, 0.17, 0.08))
gold = material("gold", (0.9, 0.5, 0.08), 0.4)
cyan = material("cyan", (0.12, 0.75, 1.0), 2.2)

part("cyl", (0, 4, -0.5), (60, 60, 0.5), grass, sides=48)
# the Ancient Core
part("cyl", (0, 0, 0.35), (2.5, 2.5, 0.35), stone)
part("cyl", (0, 0, 0.9), (1.8, 1.8, 0.25), dark)
part("cone", (0, 0, 3.6), (1.15, 1.15, 1.7), cyan, sides=6)
part("cone", (0, 0, 1.55), (1.15, 1.15, 0.5), cyan, (math.pi, 0, 0), 6)
for i in range(4):
    a = math.radians(45 + i * 90)
    part("cube", (math.cos(a) * 2.1, math.sin(a) * 2.1, 1.6), (0.22, 0.22, 1.2), gold, (0, 0, a))
# two towers
for x, y in ((-4.4, 0.6), (4.4, 0.6)):
    part("cyl", (x, y, 1.5), (0.85, 0.85, 1.5), wood)
    part("cyl", (x, y, 3.1), (1.2, 1.2, 0.25), stone)
    part("cube", (x, y - 0.3, 3.8), (0.5, 0.9, 0.42), dark)
    part("cyl", (x, y - 1.5, 3.85), (0.24, 0.24, 0.8), gold, (math.pi / 2, 0, 0))

monster("forge_tyrant", (0, 7.5, 0), 0, 1.25, "Cast", 0.45)
monster("siege_beetle", (-3.4, -4.2, 0), 28, 0.85, "Idle", 0)
monster("ember_mite", (3.3, -4.6, 0), -30, 1.25, "Idle", 0)

world = bpy.data.worlds.new("w")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.10, 0.07, 0.24, 1)
bg.inputs[1].default_value = 1.0
for energy, rotation, color in ((3.4, (48, 6, 32), (1, 0.93, 0.82)), (2.0, (-60, 0, 170), (1, 0.4, 0.2)), (0.8, (70, 0, -110), (0.5, 0.7, 1))):
    light = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    light.data.energy, light.data.color = energy, color
    light.rotation_euler = [math.radians(a) for a in rotation]
    scene.collection.objects.link(light)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
scene.collection.objects.link(cam)
cam.location = (0, -21, 7.0)
cam.rotation_euler = (Vector((0, 0, 4.4)) - cam.location).to_track_quat("-Z", "Y").to_euler()
cam.data.lens = 48
scene.camera = cam
scene.render.resolution_x = scene.render.resolution_y = 1024
scene.view_settings.view_transform = "Standard"
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("ICON", OUT)
