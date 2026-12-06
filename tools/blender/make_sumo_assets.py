#!/usr/bin/env python3
"""Build the stylized low-poly SumoPush 3D assets in headless Blender and export FBX.

Usage (never opens the Blender GUI):

    /Applications/Blender.app/Contents/MacOS/Blender --background \
        --python tools/blender/make_sumo_assets.py

Assets (all built from bpy primitives + modifiers, no external assets):

    SumoWrestler  ~1.6 BU tall, feet on z=0, centred on x=0/y=0, facing -Y
                  materials: SumoBody, SumoBelt, SumoHair
    Torii         ~6 BU wide, ~5 BU tall, feet on z=0
                  materials: ToriiWood, ToriiRoof
    Lantern       ~1.2 BU tall, feet on z=0
                  materials: LanternStone, LanternGlow

Exports (FBX, materials only, no embedded textures):
    SumoPush/Assets/Sumo/Models/SumoWrestler.fbx
    SumoPush/Assets/Sumo/Models/Torii.fbx
    SumoPush/Assets/Sumo/Models/Lantern.fbx

Orientation / scale conventions
-------------------------------
* Blender is Z-up. Every asset is built feet-on-ground (min z = 0), centred on
  the world origin in X/Y, at real-world scale: 1 Blender unit = 1 metre.
* The wrestler faces -Y (Blender front view), i.e. the belt knot and the brow
  point towards -Y.
* FBX export uses the exporter's default axis settings (forward -Z, up Y).
  That converts Blender Z-up to FBX/Unity Y-up, so in Unity the assets stand on
  y=0 and the wrestler's -Y front becomes +Z (Unity's forward axis).
"""

import math
import os

import bpy
from mathutils import Vector

PROJECT_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(PROJECT_ROOT, "SumoPush", "Assets", "Sumo", "Models")


# ---------------------------------------------------------------------------
# Generic helpers
# ---------------------------------------------------------------------------

def reset_scene():
    """Start each asset from a completely empty file (no default cube/camera)."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, color, roughness=0.6, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None:
        for key in ("Emission Color", "Emission"):
            if key in bsdf.inputs:
                bsdf.inputs[key].default_value = (*emission, 1.0)
                break
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    mat.diffuse_color = (*color, 1.0)
    return mat


def _finish(obj, name, mat, smooth):
    """Name, material, shading and scale-apply for a freshly created primitive."""
    obj.name = name
    obj.data.name = name + "Mesh"
    obj.data.materials.append(mat)

    if smooth == "all":
        for poly in obj.data.polygons:
            poly.use_smooth = True
    elif smooth == "sides":
        # Cylinder/cone caps are ngons, sides are quads/tris: keep caps flat.
        for poly in obj.data.polygons:
            poly.use_smooth = len(poly.vertices) <= 4

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return obj


def apply_modifiers(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    for mod in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)


def add_sphere(name, mat, location, scale=(1, 1, 1), segments=16, rings=10,
               smooth="all", rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=segments, ring_count=rings, radius=1.0,
        location=location, rotation=rotation,
    )
    obj = bpy.context.active_object
    obj.scale = scale
    return _finish(obj, name, mat, smooth)


def add_box(name, mat, location, dims, rotation=(0, 0, 0), bevel=0.0,
            smooth="none"):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location, rotation=rotation)
    obj = bpy.context.active_object
    obj.scale = dims
    _finish(obj, name, mat, smooth)
    if bevel > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
        apply_modifiers(obj)
    return obj


def add_cylinder(name, mat, location, radius, depth, vertices=24,
                 scale=(1, 1, 1), rotation=(0, 0, 0), cap=True, smooth="sides"):
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=vertices, radius=radius, depth=depth, location=location,
        rotation=rotation, end_fill_type="NGON" if cap else "NOTHING",
    )
    obj = bpy.context.active_object
    obj.scale = scale
    return _finish(obj, name, mat, smooth)


def add_cone(name, mat, location, r1, r2, depth, vertices=12,
             rotation=(0, 0, 0), smooth="sides"):
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices, radius1=r1, radius2=r2, depth=depth,
        location=location, rotation=rotation,
    )
    obj = bpy.context.active_object
    return _finish(obj, name, mat, smooth)


def add_limb(name, mat, p1, p2, r1, r2, vertices=12):
    """Tapered cone from p1 (radius r1) to p2 (radius r2)."""
    p1, p2 = Vector(p1), Vector(p2)
    delta = p2 - p1
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices, radius1=r1, radius2=r2, depth=delta.length,
        location=(p1 + p2) * 0.5,
    )
    obj = bpy.context.active_object
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = delta.to_track_quat("Z", "Y")
    return _finish(obj, name, mat, "sides")


def dedupe_material_slots(obj):
    """Collapse duplicate material slots after joining, remapping faces."""
    mesh = obj.data
    seen = {}
    unique = []
    remap = []
    for mat in mesh.materials:
        key = mat.name if mat else ""
        if key not in seen:
            seen[key] = len(unique)
            unique.append(mat)
        remap.append(seen[key])
    if len(unique) == len(mesh.materials):
        return
    for poly in mesh.polygons:
        poly.material_index = remap[poly.material_index]
    mesh.materials.clear()
    for mat in unique:
        mesh.materials.append(mat)


def join_objects(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    joined = bpy.context.active_object
    joined.name = name
    joined.data.name = name + "Mesh"
    # Bake everything so the pivot ends up at the world origin (feet centre).
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    dedupe_material_slots(joined)
    return joined


def triangle_count(obj):
    return sum(len(poly.vertices) - 2 for poly in obj.data.polygons)


def export_fbx(obj, filename):
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, filename)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH"},
        embed_textures=False,
    )
    if not os.path.isfile(path) or os.path.getsize(path) == 0:
        raise RuntimeError(f"FBX export failed or produced an empty file: {path}")
    return path


# ---------------------------------------------------------------------------
# 1a. Sumo wrestler - ~1.6 BU tall, feet on z=0, facing -Y
# ---------------------------------------------------------------------------

def build_sumo():
    reset_scene()
    body = make_material("SumoBody", (0.94, 0.72, 0.55), 0.6)
    belt = make_material("SumoBelt", (0.09, 0.11, 0.24), 0.5)
    hair = make_material("SumoHair", (0.04, 0.035, 0.035), 0.45)

    parts = []

    # Feet (toes point towards -Y) and thick legs.
    for side in (-1, 1):
        parts.append(add_sphere(
            "Foot", body, (0.20 * side, -0.05, 0.08),
            scale=(0.16, 0.21, 0.08), segments=12, rings=6,
        ))
        parts.append(add_limb(
            "Leg", body,
            (0.20 * side, 0.0, 0.06), (0.21 * side, 0.0, 0.44),
            0.15, 0.175, vertices=14,
        ))

    # Big rounded torso plus a belly bulge.
    parts.append(add_sphere(
        "Torso", body, (0.0, 0.0, 0.82),
        scale=(0.46, 0.38, 0.47), segments=20, rings=12,
    ))
    parts.append(add_sphere(
        "Belly", body, (0.0, -0.03, 0.72),
        scale=(0.40, 0.35, 0.33), segments=16, rings=10,
    ))

    # Mawashi belt: open cylinder shell + knot + two hanging strips.
    band = add_cylinder(
        "Belt", belt, (0.0, 0.0, 0.56), radius=0.42, depth=0.24,
        vertices=28, scale=(1.0, 0.86, 1.0), cap=False,
    )
    mod = band.modifiers.new("Solidify", "SOLIDIFY")
    mod.thickness = 0.035
    mod.offset = 1.0
    apply_modifiers(band)
    parts.append(band)

    parts.append(add_sphere(
        "BeltKnot", belt, (0.0, -0.415, 0.57),
        scale=(0.075, 0.05, 0.06), segments=12, rings=8,
    ))
    for side in (-1, 1):
        parts.append(add_box(
            "BeltStrip", belt, (0.05 * side, -0.40, 0.455),
            dims=(0.04, 0.018, 0.17),
            rotation=(math.radians(6), math.radians(10 * side), 0),
            bevel=0.006,
        ))

    # Thick arms with round hands.
    for side in (-1, 1):
        shoulder = (0.38 * side, 0.0, 0.98)
        hand = (0.58 * side, -0.10, 0.62)
        parts.append(add_limb("Arm", body, shoulder, hand, 0.11, 0.09, vertices=12))
        parts.append(add_sphere(
            "Hand", body, hand, scale=(0.105, 0.105, 0.105),
            segments=10, rings=6,
        ))

    # Head, nose and hair (topknot + brow).
    parts.append(add_sphere(
        "Head", body, (0.0, 0.0, 1.34),
        scale=(0.17, 0.165, 0.155), segments=16, rings=10,
    ))
    parts.append(add_sphere(
        "Nose", body, (0.0, -0.17, 1.33),
        scale=(0.035, 0.03, 0.025), segments=8, rings=6,
    ))

    parts.append(add_sphere(
        "HairCap", hair, (0.0, 0.02, 1.47),
        scale=(0.10, 0.10, 0.055), segments=12, rings=6,
    ))
    parts.append(add_cylinder(
        "TopknotTie", hair, (0.0, 0.03, 1.51), radius=0.035, depth=0.035,
        vertices=10,
    ))
    parts.append(add_sphere(
        "Topknot", hair, (0.0, 0.06, 1.55),
        scale=(0.05, 0.095, 0.045), segments=12, rings=6,
        rotation=(math.radians(-20), 0, 0),
    ))
    parts.append(add_box(
        "Brow", hair, (0.0, -0.152, 1.40),
        dims=(0.11, 0.03, 0.022),
        rotation=(math.radians(-8), 0, 0), bevel=0.006,
    ))

    return join_objects(parts, "SumoWrestler")


# ---------------------------------------------------------------------------
# 1b. Torii gate - ~6 BU wide, ~5 BU tall, feet on z=0
# ---------------------------------------------------------------------------

def build_torii():
    reset_scene()
    wood = make_material("ToriiWood", (0.72, 0.15, 0.06), 0.55)
    roof = make_material("ToriiRoof", (0.06, 0.05, 0.045), 0.6)

    parts = []

    # Two slightly tapered pillars.
    for side in (-1, 1):
        parts.append(add_cone(
            "Post", wood, (2.15 * side, 0.0, 2.275),
            r1=0.28, r2=0.21, depth=4.55, vertices=12,
        ))

    # Nuki (lower tie beam), centre plaque and shimaki (upper beam).
    parts.append(add_box(
        "Nuki", wood, (0.0, 0.0, 3.45), dims=(4.9, 0.32, 0.30), bevel=0.03,
    ))
    parts.append(add_box(
        "Plaque", wood, (0.0, 0.0, 3.95), dims=(0.55, 0.16, 0.70), bevel=0.02,
    ))
    parts.append(add_box(
        "Shimaki", wood, (0.0, 0.0, 4.42), dims=(5.7, 0.38, 0.24), bevel=0.03,
    ))

    # Kasagi (dark top lintel) with gently up-swept ends.
    parts.append(add_box(
        "Kasagi", roof, (0.0, 0.0, 4.80), dims=(4.4, 0.48, 0.30), bevel=0.04,
    ))
    for side in (-1, 1):
        parts.append(add_box(
            "KasagiTip", roof,
            (2.52 * side, 0.0, 4.845),
            dims=(0.95, 0.48, 0.30),
            rotation=(0.0, math.radians(-6 * side), 0.0),
            bevel=0.04,
        ))

    return join_objects(parts, "Torii")


# ---------------------------------------------------------------------------
# 1c. Stone lantern - ~1.2 BU tall, feet on z=0
# ---------------------------------------------------------------------------

def build_lantern():
    reset_scene()
    stone = make_material("LanternStone", (0.42, 0.42, 0.40), 0.85)
    glow = make_material(
        "LanternGlow", (1.0, 0.75, 0.30), 0.4,
        emission=(1.0, 0.62, 0.18), emission_strength=3.0,
    )

    parts = []

    # Stepped hexagonal base.
    parts.append(add_cylinder(
        "Base", stone, (0.0, 0.0, 0.035), radius=0.30, depth=0.07,
        vertices=6, smooth="none",
    ))
    parts.append(add_cylinder(
        "BaseStep", stone, (0.0, 0.0, 0.115), radius=0.25, depth=0.09,
        vertices=6, smooth="none",
    ))

    # Shaft and middle platform.
    parts.append(add_cylinder(
        "Shaft", stone, (0.0, 0.0, 0.39), radius=0.095, depth=0.46,
        vertices=6, smooth="none",
    ))
    parts.append(add_cylinder(
        "Platform", stone, (0.0, 0.0, 0.655), radius=0.21, depth=0.07,
        vertices=6, smooth="none",
    ))

    # Light chamber: stone bands top and bottom, warm glowing window between.
    parts.append(add_cylinder(
        "ChamberBase", stone, (0.0, 0.0, 0.7125), radius=0.185, depth=0.045,
        vertices=6, smooth="none",
    ))
    parts.append(add_cylinder(
        "ChamberGlow", glow, (0.0, 0.0, 0.8075), radius=0.165, depth=0.145,
        vertices=6, smooth="all",
    ))
    parts.append(add_cylinder(
        "ChamberTop", stone, (0.0, 0.0, 0.9025), radius=0.185, depth=0.045,
        vertices=6, smooth="none",
    ))

    # Roof, cap and finial.
    parts.append(add_cone(
        "Roof", stone, (0.0, 0.0, 1.01), r1=0.34, r2=0.04, depth=0.17,
        vertices=6, smooth="none",
    ))
    parts.append(add_cylinder(
        "RoofCap", stone, (0.0, 0.0, 1.11), radius=0.05, depth=0.03,
        vertices=6, smooth="none",
    ))
    parts.append(add_sphere(
        "Finial", stone, (0.0, 0.0, 1.16),
        scale=(0.045, 0.045, 0.045), segments=12, rings=8,
    ))

    return join_objects(parts, "Lantern")


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------

def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    jobs = (
        ("SumoWrestler", build_sumo, "SumoWrestler.fbx"),
        ("Torii", build_torii, "Torii.fbx"),
        ("Lantern", build_lantern, "Lantern.fbx"),
    )

    summary = []
    for name, builder, filename in jobs:
        obj = builder()
        tris = triangle_count(obj)
        mats = [m.name for m in obj.data.materials if m]
        path = export_fbx(obj, filename)
        size = os.path.getsize(path)
        summary.append((name, tris, mats, path, size))
        print(f"[{name}] triangles={tris} materials={','.join(mats)} "
              f"file={path} bytes={size}")

    print("\n=== SUMMARY ===")
    for name, tris, mats, path, size in summary:
        print(f"{name}: triangles={tris} materials=[{', '.join(mats)}] "
              f"file={path} size={size} bytes")


if __name__ == "__main__":
    main()
