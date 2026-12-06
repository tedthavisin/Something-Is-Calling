"""Renders previews of the night's props.
  which="props":     the trapdoor bolt locked and drawn, the reply console with its keys and timer, a logbook key, the
                     photo print and the two plank stubs
  which="anomalies": campfire, flare, smoke and the figure, side by side (unlit look: emissive, on a dark ground)
  which="echo":      the Echo's signs (eyes, carcass, effigy, Walt's things, the false fire), with the hiker for scale
Background:  blender --background --python-expr "import sys; sys.path.insert(0, 'SourceArt'); import preview_night as P; P.main('out.png', 'props')"
"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Vector
import bgeo, build_night as N

TEX = os.path.join(N.ROOT, "Assets", "LookoutTower", "Textures")


def main(out_png, which="props", reset=True, photo_png=None):
    stats, objs = N.main(reset=reset, out=os.path.join(bpy.app.tempdir or HERE, "night_preview.fbx"))
    by = {o.name: o for o in objs}
    sc = bpy.context.scene
    for o in objs:
        o.hide_render = True

    def add(ob):
        sc.collection.objects.link(ob)
        return ob

    def show(name, loc, rot=(0, 0, 0), scale=1.0, copy=False):
        ob = by[name]
        if copy:
            ob = add(ob.copy())
        ob.hide_render = False
        ob.location = loc
        ob.rotation_euler = [math.radians(a) for a in rot]
        ob.scale = (scale, scale, scale)
        return ob

    if which == "props":
        # the bolt, shot (locked) and drawn
        for y, travel, cp in ((0.12, 0.0, False), (-0.12, 0.04, True)):
            base = Vector((-0.55, y, 0.012))
            show("TrapdoorBoltBase", base, copy=cp)
            show("TrapdoorBoltPin", base + Vector(N.PIN_CENTRE) + Vector((travel, 0, 0)), copy=cp)
            show("TrapdoorBoltLamp", base + Vector(N.LAMP_POS), copy=cp)
        # the reply console standing on a box the height of the radio
        origin = Vector((0.0, 0.1, 0.45))
        show("ReplyConsole", origin)
        for i in range(3):
            show("ReplyKey", origin + Vector((0, 0.004, 0.12 - i * 0.058)), copy=i > 0)
        show("ReplyTimerBar", origin + Vector((0, 0, 0.165)))
        radio = bgeo.MB("PreviewRadio")
        radio.box((-0.18, origin.y + N.RADIO_BACK - 0.12, 0), (0.18, origin.y + N.RADIO_BACK + 0.12, origin.z + N.RADIO_LID),
                  "M_PaintedMetal")
        radio.build()
        show("PhotoPrint", (0.5, 0.2, 0.3), rot=(0, 0, -20), scale=0.45)
        show("PlankStub_A", (-0.6, -0.45, 0.02))
        show("PlankStub_B", (-0.25, -0.45, 0.02), rot=(0, 0, 180))
        cam_loc, target, lens = (0.05, -1.45, 0.75), (0.0, 0.0, 0.22), 30
        ground = (0.28, 0.24, 0.2, 1)
        world = (0.06, 0.065, 0.08, 1)
        lights = (("Key", (-1.2, -1.8, 1.9), 70), ("Fill", (1.8, -1.4, 1.2), 30), ("Rim", (0.4, 1.4, 1.6), 35))
    elif which == "anomalies":
        show("Campfire", (-3.6, 0, 0), rot=(0, 0, 180))   # facing the camera, as each faces the tower
        show("Flare", (-0.9, 0, 0), rot=(0, 0, 180))
        show("Smoke", (1.0, 0, 0), rot=(0, 0, 180))
        show("Figure", (3.6, 0, 0), rot=(0, 0, 180))
        cam_loc, target, lens = (0.2, -14.0, 2.6), (0.2, 0.0, 2.4), 32
        ground = (0.05, 0.06, 0.05, 1)
        world = (0.02, 0.025, 0.04, 1)
        lights = (("Moon", (-3, -6, 9), 600),)
    else:
        # the Echo's signs, with the hiker for scale
        show("Echo_Eyes", (-6.0, 0, 0), rot=(0, 0, 180))
        show("Echo_EyesGlint", (-6.0, 0, 0), rot=(0, 0, 180))
        show("Echo_Carcass", (-3.6, 0, 0), rot=(0, 0, 180))
        show("Echo_Effigy", (-1.2, 0, 0), rot=(0, 0, 180))
        show("Echo_WaltsCamp", (1.1, 0, 0), rot=(0, 0, 180))
        show("Echo_FalseFire", (3.6, 0, 0), rot=(0, 0, 180))
        head = show("Echo_FalseFireHead", (0, 0, 0))
        nx, ny, nz = N.FALSE_FIRE_NECK
        head.location = (3.6 - nx, -ny, nz)                 # the neck, with the body turned 180 degrees
        head.rotation_euler = (0, 0, math.radians(180))
        show("Figure", (6.2, 0, 0), rot=(0, 0, 180))
        cam_loc, target, lens = (0.0, -14.5, 2.4), (0.0, 0.0, 1.0), 30
        ground = (0.05, 0.06, 0.05, 1)
        world = (0.02, 0.025, 0.04, 1)
        lights = (("Moon", (-3, -6, 9), 600),)
        ground = (0.05, 0.06, 0.05, 1)
        world = (0.02, 0.025, 0.04, 1)
        lights = (("Moon", (-3, -6, 9), 600),)

    bgeo.setup_preview_materials(TEX)
    photo = bpy.data.materials.get(N.PHOTO)
    img_path = photo_png or os.path.join(N.ROOT, "Assets", "Game", "Generated", "ValleyPhoto.png")
    if photo and photo.node_tree and os.path.exists(img_path):
        nt = photo.node_tree
        bs = nt.nodes.get("Principled BSDF")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(img_path, check_existing=True)
        nt.links.new(tex.outputs["Color"], bs.inputs["Base Color"])

    floor = bpy.data.meshes.new("PreviewFloor")
    floor.from_pydata([(-20, -20, -0.001), (20, -20, -0.001), (20, 20, -0.001), (-20, 20, -0.001)], [], [(0, 1, 2, 3)])
    add(bpy.data.objects.new("PreviewFloor", floor))
    fm = bpy.data.materials.new("PreviewFloorMat")
    fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = ground
    floor.materials.append(fm)

    cam = add(bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam")))
    cam.location = cam_loc
    cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    for name, loc, power in lights:
        light = bpy.data.lights.new("Preview" + name, "AREA")
        light.energy, light.size = power, 1.2
        ob = add(bpy.data.objects.new(light.name, light))
        ob.location = loc
        ob.rotation_euler = (Vector(target) - ob.location).to_track_quat("-Z", "Y").to_euler()
    sc.world = bpy.data.worlds.new("PreviewWorld")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = world
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    return stats
