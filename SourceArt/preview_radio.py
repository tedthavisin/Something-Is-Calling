"""Renders a preview of the radio parts: microphone on its clip (left) and lifted off (right).
Run inside Blender after build_radio.py:  main(out_png)"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Matrix, Vector
import bgeo, build_radio as R

TEX = os.path.join(R.ROOT, "Assets", "LookoutTower", "Textures")


def main(out_png, fbx_out=R.OUT):
    stats, (base, hand) = R.main(reset=False, out=fbx_out)
    sc = bpy.context.scene
    bgeo.setup_preview_materials(TEX)
    rot = Matrix.Rotation(math.radians(R.BASE_ROT), 4, "Z")
    base.location = (0, 0.27, 0)
    hand.matrix_world = Matrix.Translation(Vector((0, 0.27, 0)) + Vector(R.CRADLE)) @ rot

    def add(ob, loc=None):
        sc.collection.objects.link(ob)
        if loc:
            ob.location = loc
        return ob

    base2 = add(base.copy(), (0, -0.27, 0))
    hand2 = add(hand.copy())
    hand2.matrix_world = (Matrix.Translation((-0.2, -0.47, 0.28)) @ Matrix.Rotation(math.radians(-14), 4, "X")
                          @ Matrix.Rotation(math.radians(-30), 4, "Z"))
    floor = bpy.data.meshes.new("PreviewDesk")
    floor.from_pydata([(-2, -2, -0.001), (2, -2, -0.001), (2, 2, -0.001), (-2, 2, -0.001)], [], [(0, 1, 2, 3)])
    desk = add(bpy.data.objects.new("PreviewDesk", floor))
    dm = bpy.data.materials.new("PreviewDeskMat")
    dm.diffuse_color = (0.22, 0.17, 0.13, 1)
    dm.use_nodes = True
    dm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.22, 0.17, 0.13, 1)
    floor.materials.append(dm)

    cam = add(bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam")), (-1.2, -0.8, 0.68))
    cam.data.lens = 60
    cam.rotation_euler = (Vector((0, -0.04, 0.12)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    for name, loc, power in (("Key", (-0.9, -0.9, 1.3), 28), ("Fill", (-0.6, 1.1, 0.7), 10), ("Rim", (0.8, 0.1, 0.9), 16)):
        light = bpy.data.lights.new("Preview" + name, "AREA")
        light.energy, light.size = power, 0.7
        ob = add(bpy.data.objects.new(light.name, light), loc)
        ob.rotation_euler = (Vector((0, 0, 0.2)) - ob.location).to_track_quat("-Z", "Y").to_euler()
    sc.world = bpy.data.worlds.new("PreviewWorld")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.19, 0.21, 0.24, 1)
    sc.render.resolution_x, sc.render.resolution_y = 1400, 900
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    return stats
