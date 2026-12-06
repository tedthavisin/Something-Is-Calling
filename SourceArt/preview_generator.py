"""Renders a preview of the generator parts: the generator clear, half iced and frozen solid (left to right), with the
mallet on its hook, the pull handle yanked out on the frozen one, and the three electric lights.
Run inside Blender:  main(out_png)"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Vector
import bgeo, build_generator as G

TEX = os.path.join(G.ROOT, "Assets", "LookoutTower", "Textures")


def main(out_png, fbx_out=G.OUT, cam_loc=(0.1, -3.1, 1.35), target=(0.1, 0.0, 0.42), lens=34):
    stats, objs = G.main(reset=False, out=fbx_out)
    by = {o.name: o for o in objs}
    sc = bpy.context.scene

    def add(ob):
        sc.collection.objects.link(ob)
        return ob

    def copy(name):
        return add(by[name].copy())

    def shift(ob, d):
        ob.location = Vector(ob.location) + Vector(d)

    # three generators; ice chunk objects keep their offset from the body pivot
    body, handle = by["GeneratorBody"], by["PullHandle"]
    chunks = [by[f"IceChunk_{i}"] for i in range(G.ICE_CHUNKS)]
    cable = by["PowerCable"]
    cable.hide_render = True
    sets = []
    originals = [body, handle] + chunks
    groups = [originals] + [[copy(o.name) for o in originals] for _ in range(2)]
    for k, (x, parts) in enumerate(zip((-0.62, 0.0, 0.62), groups)):
        for o in parts:
            shift(o, (x, 0, 0))
        b, h, cs = parts[0], parts[1], parts[2:]
        h.location = Vector(G.PULL_REST) + Vector((x, 0, 0))
        shown = (0, 4, 8)[k]
        for i, c in enumerate(cs):
            c.hide_render = i >= shown
        sets.append((b, h, cs))
    # the frozen one has its cord yanked out, the cord drawn as a thin tube
    b, h, _ = sets[2]
    h.location = Vector(G.PULL_REST) + Vector((0.62 + 0.05, -0.32, 0.1))
    cm = bgeo.MB("PreviewCord")
    cm.tube_path([Vector(G.RECOIL) + Vector((0.62, 0, 0)), h.location + Vector((0, 0.025, 0))], 0.005, segs=5,
                 mat=G.BLACK)
    cm.build()

    # mallet on its hook on a scrap of wall, to the left
    wall = bgeo.MB("PreviewWall")
    wall.box((-1.25, 0.0, 0), (-0.9, 0.04, 0.95), "M_PreviewWall")
    bgeo.register_material("M_PreviewWall", "Paneling", 1.0, color=(1, 1, 1, 1), rough=0.7)
    hook, mal = by["MalletHook"], by["Mallet"]
    hook.location = (-1.075, 0.0, 0.62)
    mal.location = (-1.075, -0.04, 0.62 - 0.3 + 0.042 - 0.012)
    # work lamp and floodlight (on a stub of railing) to the right, ceiling light hanging over them
    lamp, flood, ceil = by["WorkLamp"], by["Floodlight"], by["CeilingLight"]
    lamp.location = (1.05, -0.05, 0)
    rail = bgeo.MB("PreviewRail")
    rail.box((1.3, -0.065, 0), (1.39, 0.065, G.RAIL_TOP - 0.05), "M_Timber")
    rail.box((1.2, -0.065, G.RAIL_TOP - 0.05), (1.6, 0.065, G.RAIL_TOP), "M_Timber")
    bgeo.register_material("M_Timber", "Timber", 1.0, color=(1, 1, 1, 1), rough=0.7)
    flood.location = (1.45, 0, G.RAIL_TOP)
    flood.rotation_euler = (math.radians(-20), 0, math.radians(15))
    ceil.location = (1.05, 0.15, 1.3)
    for extra in (wall, rail):
        extra.build()
    bgeo.setup_preview_materials(TEX)
    ice = bpy.data.materials.get(G.ICE)
    if ice and ice.node_tree:
        bs = ice.node_tree.nodes.get("Principled BSDF")
        if bs and "Transmission Weight" in bs.inputs:
            bs.inputs["Transmission Weight"].default_value = 0.5

    floor = bpy.data.meshes.new("PreviewFloor")
    floor.from_pydata([(-4, -4, -0.001), (4, -4, -0.001), (4, 4, -0.001), (-4, 4, -0.001)], [], [(0, 1, 2, 3)])
    add(bpy.data.objects.new("PreviewFloor", floor))
    fm = bpy.data.materials.new("PreviewFloorMat")
    fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.28, 0.24, 0.2, 1)
    floor.materials.append(fm)

    cam = add(bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam")))
    cam.location = cam_loc
    cam.data.lens = lens
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    for name, loc, power in (("Key", (-1.2, -1.8, 1.9), 70), ("Fill", (1.8, -1.4, 1.2), 30), ("Rim", (0.4, 1.4, 1.6), 35)):
        light = bpy.data.lights.new("Preview" + name, "AREA")
        light.energy, light.size = power, 1.2
        ob = add(bpy.data.objects.new(light.name, light))
        ob.location = loc
        ob.rotation_euler = (Vector((0, 0, 0.3)) - ob.location).to_track_quat("-Z", "Y").to_euler()
    sc.world = bpy.data.worlds.new("PreviewWorld")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.06, 0.065, 0.08, 1)
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    return stats
