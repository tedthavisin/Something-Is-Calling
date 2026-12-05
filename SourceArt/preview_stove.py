"""Renders a preview of the stove parts: door shut (left) and open with a log ready to go in (right).
Run inside Blender:  main(out_png)"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Matrix, Vector
import bgeo, build_stove as S

TEX = os.path.join(S.ROOT, "Assets", "LookoutTower", "Textures")


def main(out_png, fbx_out=S.OUT):
    stats, (body, door, embers, log) = S.main(reset=False, out=fbx_out)
    sc = bpy.context.scene
    bgeo.setup_preview_materials(TEX)

    def add(ob):
        sc.collection.objects.link(ob)
        return ob

    def place(ob, x):
        ob.location = Vector(ob.location) + Vector((x, 0, 0))

    # left: shut; right: door swung open, a log held at the opening
    parts2 = [add(o.copy()) for o in (body, door, embers)]
    for o in (body, door, embers):
        place(o, -0.45)
    for o in parts2:
        place(o, 0.45)
    parts2[1].rotation_euler = (0, 0, math.radians(-105))
    log.location = (0.45 + 0.02, S.FRONT - 0.22, 0.42)
    log.rotation_euler = (0, math.radians(-12), math.radians(80))

    floor = bpy.data.meshes.new("PreviewFloor")
    floor.from_pydata([(-3, -3, -0.001), (3, -3, -0.001), (3, 3, -0.001), (-3, 3, -0.001)], [], [(0, 1, 2, 3)])
    fl = add(bpy.data.objects.new("PreviewFloor", floor))
    fm = bpy.data.materials.new("PreviewFloorMat")
    fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.2, 0.14, 0.1, 1)
    floor.materials.append(fm)

    cam = add(bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam")))
    cam.location = (-0.75, -2.35, 1.05)
    cam.data.lens = 40
    cam.rotation_euler = (Vector((0.05, -0.2, 0.42)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    for name, loc, power in (("Key", (-1.4, -1.6, 1.8), 45), ("Rim", (1.2, 0.6, 1.4), 20)):
        light = bpy.data.lights.new("Preview" + name, "AREA")
        light.energy, light.size = power, 1.0
        ob = add(bpy.data.objects.new(light.name, light))
        ob.location = loc
        ob.rotation_euler = (Vector((0, 0, 0.4)) - ob.location).to_track_quat("-Z", "Y").to_euler()
    for x in (-0.45, 0.45):
        glow = bpy.data.lights.new("PreviewFire", "POINT")
        glow.energy, glow.color, glow.shadow_soft_size = 12, (1.0, 0.5, 0.2), 0.1
        ob = add(bpy.data.objects.new(glow.name, glow))
        ob.location = (x, -0.15, 0.32)
    sc.world = bpy.data.worlds.new("PreviewWorld")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.055, 0.07, 1)
    sc.render.resolution_x, sc.render.resolution_y = 1400, 900
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    return stats
