"""
Rendu headless Blender 5.2 des personnages (Héros Veilleur, Ennemis Slime/Chomp/Boss)
et props d'expédition (Forêt Pourpre) en VRAIE PERSPECTIVE TOP-DOWN 2.5D (52° plongeant)
identique au Village (CAM_ROT_X_DEG = 38.0, SUN_DIR = (0.68, -0.52, -1.0), SHADOW_ORTHO_MULT = 1.65).

Exécution :
    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python Tools/blender/rendre_personnages_52.py -- --lot tout
"""
import argparse
import math
import os
import sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT_DIR = os.path.join(ROOT, "Tools", "comfyui", "gabarits_persos_52")

CAM_ROT_X_DEG = 38.0
SUN_DIR = (0.68, -0.52, -1.0)
SHADOW_ORTHO_MULT = 1.65


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 20
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 0
    scene.cycles.transparent_max_bounces = 4
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 1024
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("MondePersos52")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.58, 0.56, 0.72, 1.0)
        bg.inputs[1].default_value = 0.55

    sun_data = bpy.data.lights.new("Soleil", type="SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 0.94, 0.82)
    sun_data.angle = math.radians(4.0)
    sun_obj = bpy.data.objects.new("Soleil", sun_data)
    scene.collection.objects.link(sun_obj)
    sun_obj.rotation_euler = Vector(SUN_DIR).normalized().to_track_quat("-Z", "Y").to_euler()

    cam_data = bpy.data.cameras.new("Cam52")
    cam_data.type = "ORTHO"
    cam_obj = bpy.data.objects.new("Cam52", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return scene, cam_obj


def mat(nom, rgba, roughness=0.82, emission=0.0):
    m = bpy.data.materials.get(nom)
    if m is None:
        m = bpy.data.materials.new(nom)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (rgba[0], rgba[1], rgba[2], 1.0)
            bsdf.inputs["Roughness"].default_value = roughness
            if "Specular IOR Level" in bsdf.inputs:
                bsdf.inputs["Specular IOR Level"].default_value = 0.12
            if emission > 0.0 and "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (rgba[0], rgba[1], rgba[2], 1.0)
                bsdf.inputs["Emission Strength"].default_value = emission
    return m


def pal():
    return {
        "skin":         mat("skin",         (0.95, 0.78, 0.64)),
        "hair_white":   mat("hair_white",   (0.95, 0.94, 0.90)),
        "tunic_teal":   mat("tunic_teal",   (0.18, 0.44, 0.52)),
        "cloak_navy":   mat("cloak_navy",   (0.14, 0.24, 0.38)),
        "scarf_gold":   mat("scarf_gold",   (0.88, 0.64, 0.22)),
        "leather":      mat("leather",      (0.42, 0.25, 0.14)),
        "boot_dark":    mat("boot_dark",    (0.24, 0.15, 0.10)),
        "steel":        mat("steel",        (0.76, 0.80, 0.86), roughness=0.35),
        "slash_glow":   mat("slash_glow",   (1.00, 0.92, 0.65), emission=2.4),
        "slime_body":   mat("slime_body",   (0.54, 0.22, 0.78), roughness=0.35),
        "slime_core":   mat("slime_core",   (0.84, 0.38, 1.00), emission=1.6),
        "slime_dark":   mat("slime_dark",   (0.28, 0.10, 0.44)),
        "eye_amber":    mat("eye_amber",    (1.00, 0.82, 0.20), emission=2.2),
        "chomp_fur":    mat("chomp_fur",    (0.24, 0.16, 0.30)),
        "chomp_belly":  mat("chomp_belly",  (0.46, 0.34, 0.48)),
        "chomp_fang":   mat("chomp_fang",   (0.96, 0.93, 0.86)),
        "crystal_v":    mat("crystal_v",    (0.76, 0.28, 0.98), roughness=0.25, emission=2.2),
        "crystal_deep": mat("crystal_deep", (0.42, 0.12, 0.66), roughness=0.30, emission=0.8),
        "obsidian":     mat("obsidian",     (0.15, 0.12, 0.20), roughness=0.55),
        "stone":        mat("stone",        (0.56, 0.54, 0.52)),
        "stone_warm":   mat("stone_warm",   (0.68, 0.62, 0.52)),
        "moss":         mat("moss",         (0.32, 0.52, 0.24)),
        "rune_gold":    mat("rune_gold",    (0.98, 0.80, 0.30), emission=2.6),
        "rune_cyan":    mat("rune_cyan",    (0.32, 0.88, 0.86), emission=2.4),
    }


def add_box(name, loc, scale, material, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=tuple(math.radians(r) for r in rot))
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.data.materials.append(material)
    return o


def add_cyl(name, loc, radius, depth, material, verts=14, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc,
                                        rotation=tuple(math.radians(r) for r in rot))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def add_cone(name, loc, r1, r2, depth, material, verts=12, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc,
                                    rotation=tuple(math.radians(r) for r in rot))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def add_sphere(name, loc, scale, material, segs=14, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=10, radius=1.0, location=loc,
                                         rotation=tuple(math.radians(r) for r in rot))
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.data.materials.append(material)
    return o


def _build_hero_pose(p, yaw_deg=0.0, stride=0.0, attack=False, dodge=False, dead=False):
    """Héros Veilleur style Moonlighter (cheveux blancs, manteau bleu-sarcelle, écharpe or, sacoche, épée courte)."""
    root_objs = []

    def track(o):
        root_objs.append(o)
        return o

    if dead:
        # Allongé au sol sur le côté, épée lâchée à côté
        track(add_cone("Body", (-0.15, 0.0, 0.24), 0.34, 0.26, 0.72, p["tunic_teal"], rot=(0, 88, 12)))
        track(add_sphere("Head", (-0.65, 0.08, 0.30), (0.36, 0.34, 0.30), p["skin"]))
        track(add_sphere("Hair", (-0.72, 0.14, 0.36), (0.40, 0.38, 0.28), p["hair_white"]))
        track(add_cyl("BootL", (0.42, -0.14, 0.14), 0.12, 0.30, p["boot_dark"], rot=(0, 88, 8)))
        track(add_cyl("BootR", (0.44,  0.14, 0.14), 0.12, 0.30, p["boot_dark"], rot=(0, 88, -14)))
        track(add_box("Pack", (-0.05, 0.28, 0.34), (0.42, 0.26, 0.36), p["leather"], rot=(0, 0, 15)))
        track(add_box("Blade", (0.20, -0.58, 0.08), (0.82, 0.12, 0.05), p["steel"], rot=(0, 0, -28)))
        track(add_box("Hilt",  (-0.18, -0.40, 0.08), (0.14, 0.28, 0.08), p["scarf_gold"], rot=(0, 0, -28)))
        return 2.8

    if dodge:
        # Roulade compacte vers la droite, cape qui vole
        track(add_sphere("RollTorso", (0.0, 0.0, 0.56), (0.48, 0.40, 0.42), p["cloak_navy"]))
        track(add_sphere("RollTunic", (0.12, -0.06, 0.48), (0.38, 0.34, 0.32), p["tunic_teal"]))
        track(add_sphere("RollHead",  (0.36, -0.04, 0.72), (0.36, 0.34, 0.34), p["skin"]))
        track(add_sphere("RollHair",  (0.30,  0.04, 0.80), (0.40, 0.38, 0.32), p["hair_white"]))
        track(add_sphere("ScarfTrail", (-0.42, 0.06, 0.62), (0.36, 0.22, 0.16), p["scarf_gold"]))
        track(add_cyl("BootL", (-0.28, -0.10, 0.20), 0.12, 0.26, p["boot_dark"], rot=(0, 48, 0)))
        track(add_cyl("BootR", ( 0.08,  0.12, 0.18), 0.12, 0.26, p["boot_dark"], rot=(0, -35, 0)))
        return 2.8

    # Pose debout / marche / attaque (orientée selon yaw_deg : 0=Sud, 180=Nord, 90=Est)
    ly = stride * 0.16
    ry = -stride * 0.16
    track(add_cyl("BootL", (-0.16, ly, 0.15), 0.12, 0.30, p["boot_dark"], verts=10))
    track(add_cyl("BootR", ( 0.16, ry, 0.15), 0.12, 0.30, p["boot_dark"], verts=10))
    track(add_cone("Body", (0.0, 0.0, 0.62), 0.37, 0.29, 0.68, p["tunic_teal"], verts=12))
    track(add_cone("Cloak", (0.0, 0.12, 0.68), 0.40, 0.28, 0.56, p["cloak_navy"], verts=12))
    track(add_cyl("Belt", (0.0, 0.0, 0.48), 0.34, 0.10, p["leather"], verts=14))
    track(add_cyl("Scarf", (0.0, -0.02, 0.94), 0.32, 0.14, p["scarf_gold"], verts=14))
    track(add_box("Backpack", (0.0, 0.34, 0.72), (0.46, 0.26, 0.44), p["leather"]))

    # Bras + épée
    if attack:
        track(add_sphere("ArmL", (-0.38, 0.08, 0.72), (0.14, 0.14, 0.24), p["cloak_navy"]))
        track(add_sphere("ArmR", ( 0.44, -0.22, 0.74), (0.15, 0.22, 0.16), p["cloak_navy"]))
        track(add_box("SwordBlade", (0.82, -0.42, 0.76), (0.92, 0.13, 0.06), p["steel"], rot=(0, 0, -24)))
        track(add_box("SwordHilt",  (0.46, -0.24, 0.76), (0.12, 0.30, 0.08), p["scarf_gold"], rot=(0, 0, -24)))
        # Arc lumineux de taille pour guider FLUX 3 Klein
        track(add_box("SlashArc1", (0.95, -0.78, 0.76), (0.62, 0.18, 0.06), p["slash_glow"], rot=(0, 0, -52)))
        track(add_box("SlashArc2", (0.58, -1.04, 0.74), (0.54, 0.15, 0.06), p["slash_glow"], rot=(0, 0, -82)))
    else:
        track(add_sphere("ArmL", (-0.37, -ly * 0.5, 0.68), (0.14, 0.14, 0.25), p["cloak_navy"]))
        track(add_sphere("ArmR", ( 0.37, -ry * 0.5, 0.68), (0.14, 0.14, 0.25), p["cloak_navy"]))
        track(add_box("SwordSide", (0.44, -0.10, 0.56), (0.10, 0.64, 0.08), p["steel"], rot=(25, 0, 0)))
        track(add_box("SwordHilt", (0.44,  0.14, 0.68), (0.22, 0.10, 0.08), p["scarf_gold"]))

    # Tête + coupe de cheveux blanche touffue façon Will (Moonlighter)
    track(add_sphere("Head", (0.0, -0.02, 1.24), (0.40, 0.38, 0.38), p["skin"]))
    track(add_sphere("HairCrown", (0.0, 0.06, 1.36), (0.45, 0.43, 0.36), p["hair_white"]))
    track(add_sphere("HairTuftL", (-0.28, -0.10, 1.34), (0.20, 0.22, 0.20), p["hair_white"]))
    track(add_sphere("HairTuftR", ( 0.28, -0.10, 1.34), (0.20, 0.22, 0.20), p["hair_white"]))
    track(add_sphere("HairBang",  ( 0.00, -0.28, 1.36), (0.28, 0.16, 0.16), p["hair_white"]))

    # Pivoter le personnage autour de Z pour la direction (0=Sud, 90=Est, 180=Nord)
    if abs(yaw_deg) > 0.01:
        rad = math.radians(yaw_deg)
        cos_a, sin_a = math.cos(rad), math.sin(rad)
        for o in root_objs:
            lx, ly_o, lz = o.location
            o.location = (lx * cos_a - ly_o * sin_a, lx * sin_a + ly_o * cos_a, lz)
            o.rotation_euler = (o.rotation_euler.x, o.rotation_euler.y, o.rotation_euler.z + rad)

    return 3.0 if attack else 2.8


def build_hero_bas_1(p):    return _build_hero_pose(p, yaw_deg=0.0,   stride= 1.0)
def build_hero_bas_2(p):    return _build_hero_pose(p, yaw_deg=0.0,   stride=-1.0)
def build_hero_haut_1(p):   return _build_hero_pose(p, yaw_deg=180.0, stride= 1.0)
def build_hero_haut_2(p):   return _build_hero_pose(p, yaw_deg=180.0, stride=-1.0)
def build_hero_droite_1(p): return _build_hero_pose(p, yaw_deg=90.0,  stride= 1.0)
def build_hero_droite_2(p): return _build_hero_pose(p, yaw_deg=90.0,  stride=-1.0)
def build_hero_attaque(p):  return _build_hero_pose(p, yaw_deg=25.0,  attack=True)
def build_hero_esquive(p):  return _build_hero_pose(p, dodge=True)
def build_hero_mort(p):     return _build_hero_pose(p, dead=True)


# --- ENNEMIS CORROMPUS (SLIME, CHOMP, BOSS) ---
def build_slime_1(p):
    add_sphere("SlimeBase", (0.0, 0.0, 0.42), (0.62, 0.56, 0.44), p["slime_body"])
    add_sphere("SlimeCore", (0.0, 0.0, 0.46), (0.34, 0.30, 0.26), p["slime_core"])
    add_cone("Shard1", (0.06, 0.08, 0.88), 0.16, 0.02, 0.46, p["crystal_v"], verts=6, rot=(10, 12, 0))
    add_cone("Shard2", (-0.18, 0.14, 0.78), 0.10, 0.02, 0.32, p["crystal_deep"], verts=6, rot=(-8, -18, 0))
    add_sphere("EyeL", (-0.20, -0.48, 0.46), (0.09, 0.07, 0.10), p["eye_amber"], segs=8)
    add_sphere("EyeR", ( 0.20, -0.48, 0.46), (0.09, 0.07, 0.10), p["eye_amber"], segs=8)
    return 2.4


def build_slime_2(p):
    # Bond dynamique étiré vers le haut
    add_sphere("SlimeHop", (0.0, 0.0, 0.64), (0.48, 0.44, 0.58), p["slime_body"])
    add_sphere("SlimeCore", (0.0, 0.0, 0.66), (0.28, 0.26, 0.34), p["slime_core"])
    add_cone("Shard1", (0.04, 0.05, 1.18), 0.15, 0.02, 0.48, p["crystal_v"], verts=6, rot=(8, 10, 0))
    add_sphere("Drop1", (-0.42, -0.10, 0.22), (0.12, 0.12, 0.10), p["slime_body"], segs=8)
    add_sphere("Drop2", ( 0.40,  0.12, 0.26), (0.10, 0.10, 0.09), p["slime_body"], segs=8)
    add_sphere("EyeL", (-0.16, -0.40, 0.72), (0.09, 0.07, 0.11), p["eye_amber"], segs=8)
    add_sphere("EyeR", ( 0.16, -0.40, 0.72), (0.09, 0.07, 0.11), p["eye_amber"], segs=8)
    return 2.4


def build_boss_slime(p):
    # Roi Slime Anomalie couronné de cristaux violets et noyaux d'obsidienne
    add_sphere("BossBody", (0.0, 0.0, 0.74), (1.12, 0.98, 0.76), p["slime_body"])
    add_sphere("BossShell", (0.0, 0.12, 0.52), (1.18, 0.94, 0.42), p["slime_dark"])
    add_sphere("BossCore", (0.0, -0.12, 0.80), (0.56, 0.48, 0.44), p["slime_core"])
    # Couronne de 5 cristaux rayonnants
    for i, ang in enumerate((-55, -26, 0, 26, 55)):
        r = math.radians(ang)
        h = 0.85 if i == 2 else 0.62
        add_cone(f"Crown{i}", (math.sin(r) * 0.58, 0.12 + math.cos(r) * 0.16, 1.48), 0.18, 0.02, h,
                 p["crystal_v"] if i % 2 == 0 else p["crystal_deep"], verts=6, rot=(-12, ang * 0.45, 0))
    add_sphere("EyeL", (-0.36, -0.88, 0.78), (0.16, 0.10, 0.14), p["eye_amber"], segs=10)
    add_sphere("EyeR", ( 0.36, -0.88, 0.78), (0.16, 0.10, 0.14), p["eye_amber"], segs=10)
    add_sphere("EyeC", ( 0.00, -0.92, 1.02), (0.12, 0.08, 0.12), p["eye_amber"], segs=10)
    return 3.6


def build_chomp_1(p):
    # Molosse corrompu (Chomp) trapu, épines cristallines sur l'échine, crocs blancs
    add_sphere("Torso", (0.0, 0.14, 0.48), (0.44, 0.56, 0.36), p["chomp_fur"])
    add_sphere("Head",  (0.0, -0.44, 0.62), (0.42, 0.38, 0.34), p["chomp_fur"])
    add_box("Snout",    (0.0, -0.74, 0.52), (0.46, 0.34, 0.24), p["chomp_belly"])
    add_cone("FangL", (-0.16, -0.86, 0.44), 0.06, 0.01, 0.18, p["chomp_fang"], verts=6, rot=(170, 0, 0))
    add_cone("FangR", ( 0.16, -0.86, 0.44), 0.06, 0.01, 0.18, p["chomp_fang"], verts=6, rot=(170, 0, 0))
    for lx, ly in ((-0.32, -0.24), (0.32, -0.24), (-0.30, 0.46), (0.30, 0.46)):
        add_cyl("Leg", (lx, ly, 0.20), 0.12, 0.40, p["obsidian"], verts=10)
    for i, sy in enumerate((-0.10, 0.18, 0.44)):
        add_cone(f"Spine{i}", (0.0, sy, 0.88 - i * 0.05), 0.11, 0.02, 0.34, p["crystal_v"], verts=6, rot=(-20, 0, 0))
    add_sphere("EyeL", (-0.18, -0.68, 0.72), (0.08, 0.07, 0.08), p["eye_amber"], segs=8)
    add_sphere("EyeR", ( 0.18, -0.68, 0.72), (0.08, 0.07, 0.08), p["eye_amber"], segs=8)
    return 2.8


def build_chomp_2(p):
    # Bond d'attaque gueule grande ouverte !
    add_sphere("Torso", (0.0, 0.22, 0.56), (0.42, 0.60, 0.34), p["chomp_fur"], rot=(-12, 0, 0))
    add_sphere("Head",  (0.0, -0.46, 0.72), (0.46, 0.40, 0.36), p["chomp_fur"])
    add_box("JawTop",   (0.0, -0.78, 0.74), (0.48, 0.34, 0.16), p["chomp_fur"], rot=(18, 0, 0))
    add_box("JawBot",   (0.0, -0.76, 0.46), (0.44, 0.34, 0.12), p["chomp_belly"], rot=(-22, 0, 0))
    add_sphere("MawGlow", (0.0, -0.74, 0.60), (0.24, 0.22, 0.16), p["crystal_v"], segs=8)
    for fx in (-0.18, 0.18):
        add_cone("FangT", (fx, -0.90, 0.66), 0.06, 0.01, 0.18, p["chomp_fang"], verts=6, rot=(168, 0, 0))
        add_cone("FangB", (fx, -0.88, 0.52), 0.05, 0.01, 0.14, p["chomp_fang"], verts=6, rot=(10, 0, 0))
    for lx, ly, rx in ((-0.36, -0.34, -35), (0.36, -0.34, -35), (-0.32, 0.58, 32), (0.32, 0.58, 32)):
        add_cyl("Leg", (lx, ly, 0.24), 0.12, 0.44, p["obsidian"], verts=10, rot=(rx, 0, 0))
    for i, sy in enumerate((-0.06, 0.22, 0.50)):
        add_cone(f"Spine{i}", (0.0, sy, 0.96 - i * 0.06), 0.12, 0.02, 0.38, p["crystal_v"], verts=6, rot=(-28, 0, 0))
    add_sphere("EyeL", (-0.20, -0.68, 0.84), (0.09, 0.07, 0.09), p["eye_amber"], segs=8)
    add_sphere("EyeR", ( 0.20, -0.68, 0.84), (0.09, 0.07, 0.09), p["eye_amber"], segs=8)
    return 2.8


def build_boss_chomp(p):
    # Alpha Chomp cuirassé d'obsidienne et de grands bois cristallins violets
    add_sphere("Torso", (0.0, 0.18, 0.72), (0.72, 0.86, 0.56), p["obsidian"])
    add_sphere("Armor", (0.0, 0.05, 0.96), (0.64, 0.54, 0.34), p["chomp_fur"])
    add_sphere("Head",  (0.0, -0.68, 0.88), (0.62, 0.56, 0.48), p["obsidian"])
    add_box("JawTop",   (0.0, -1.12, 0.84), (0.68, 0.46, 0.22), p["chomp_fur"], rot=(12, 0, 0))
    add_box("JawBot",   (0.0, -1.06, 0.52), (0.60, 0.42, 0.16), p["chomp_belly"], rot=(-16, 0, 0))
    add_sphere("MawGlow", (0.0, -1.04, 0.68), (0.34, 0.28, 0.22), p["crystal_v"], segs=10)
    for fx in (-0.26, 0.26):
        add_cone("FangT", (fx, -1.28, 0.72), 0.08, 0.01, 0.26, p["chomp_fang"], verts=6, rot=(170, 0, 0))
    # Cornes cristallines d'Alpha
    add_cone("HornL", (-0.52, -0.58, 1.38), 0.16, 0.02, 0.76, p["crystal_v"], verts=6, rot=(-16, -28, 0))
    add_cone("HornR", ( 0.52, -0.58, 1.38), 0.16, 0.02, 0.76, p["crystal_v"], verts=6, rot=(-16,  28, 0))
    for i, sy in enumerate((-0.12, 0.28, 0.68)):
        add_cone(f"Spine{i}", (0.0, sy, 1.32 - i * 0.08), 0.16, 0.02, 0.52, p["crystal_v"], verts=6, rot=(-22, 0, 0))
    for lx, ly in ((-0.54, -0.36), (0.54, -0.36), (-0.52, 0.66), (0.52, 0.66)):
        add_cyl("Leg", (lx, ly, 0.30), 0.18, 0.60, p["obsidian"], verts=10)
    add_sphere("EyeL", (-0.28, -0.96, 1.02), (0.12, 0.09, 0.12), p["eye_amber"], segs=8)
    add_sphere("EyeR", ( 0.28, -0.96, 1.02), (0.12, 0.09, 0.12), p["eye_amber"], segs=8)
    return 3.8


# --- PROPS FORÊT POURPRE 52° ---
def build_anomalie_cristal_52(p):
    # Grand cluster de cristaux violets pulsants jaillissant d'un socle de pierre fissurée
    add_cyl("BaseRock", (0.0, 0.0, 0.22), 1.35, 0.44, p["obsidian"], verts=10)
    add_sphere("RockRim1", (-0.85, -0.35, 0.32), (0.55, 0.45, 0.32), p["stone"], segs=8)
    add_sphere("RockRim2", ( 0.80, -0.20, 0.28), (0.50, 0.42, 0.28), p["stone"], segs=8)
    add_cone("MainSpire", (0.0, 0.0, 1.38), 0.46, 0.04, 2.35, p["crystal_v"], verts=6, rot=(4, -6, 15))
    add_cone("SpireL", (-0.58, -0.18, 0.96), 0.30, 0.03, 1.55, p["crystal_deep"], verts=6, rot=(10, -24, 5))
    add_cone("SpireR", ( 0.56,  0.14, 1.04), 0.32, 0.03, 1.65, p["crystal_v"], verts=6, rot=(-8, 22, 20))
    add_cone("SpireF", (-0.12, -0.58, 0.68), 0.24, 0.03, 1.05, p["crystal_deep"], verts=6, rot=(22, -8, 0))
    add_cone("SpireB", ( 0.22,  0.54, 0.88), 0.26, 0.03, 1.25, p["crystal_deep"], verts=6, rot=(-20, 12, 0))
    return 4.6


def build_borne_rappel_52(p):
    # Borne runique lumineuse de retour vers le Village (stèle sculptée + lanterne dorée/turquoise)
    add_cyl("Plinth", (0.0, 0.0, 0.16), 1.15, 0.32, p["stone_warm"], verts=8)
    add_box("Pedestal", (0.0, 0.0, 0.44), (1.30, 0.96, 0.36), p["stone"])
    add_box("PillarL", (-0.52, 0.0, 1.28), (0.36, 0.42, 1.48), p["stone_warm"])
    add_box("PillarR", ( 0.52, 0.0, 1.28), (0.36, 0.42, 1.48), p["stone_warm"])
    add_box("Lintel",  ( 0.00, 0.0, 2.08), (1.62, 0.54, 0.34), p["stone"])
    add_sphere("PortalOrb", (0.0, 0.0, 1.28), (0.34, 0.22, 0.52), p["rune_cyan"], segs=12)
    add_box("RuneTop", (0.0, -0.28, 2.08), (0.34, 0.08, 0.20), p["rune_gold"])
    add_sphere("Moss1", (-0.64, 0.14, 2.26), (0.32, 0.26, 0.14), p["moss"], segs=8)
    return 4.2


def build_ruine_pilier_52(p):
    # Pilier de ruine ancienne moussu à moitié brisé + débris au sol
    add_box("Base", (0.0, 0.0, 0.18), (1.15, 1.15, 0.36), p["stone"])
    add_cyl("Shaft", (0.0, 0.0, 1.05), 0.42, 1.48, p["stone_warm"], verts=10)
    add_box("BreakCap", (0.08, 0.04, 1.78), (0.68, 0.62, 0.24), p["stone"], rot=(12, -16, 18))
    add_sphere("MossCap", (-0.18, 0.12, 1.84), (0.38, 0.34, 0.16), p["moss"], segs=8)
    add_cyl("FallenDrum", (0.86, -0.34, 0.26), 0.32, 0.62, p["stone_warm"], verts=10, rot=(78, 0, 32))
    add_cone("VeinShard", (-0.54, -0.26, 0.36), 0.14, 0.02, 0.52, p["crystal_deep"], verts=6, rot=(14, -20, 0))
    return 4.0


BUILDERS = {
    # Héros Veilleur (9 sprites 52°)
    "hero_bas_1":          ("hero",    "magenta", build_hero_bas_1),
    "hero_bas_2":          ("hero",    "magenta", build_hero_bas_2),
    "hero_haut_1":         ("hero",    "magenta", build_hero_haut_1),
    "hero_haut_2":         ("hero",    "magenta", build_hero_haut_2),
    "hero_droite_1":       ("hero",    "magenta", build_hero_droite_1),
    "hero_droite_2":       ("hero",    "magenta", build_hero_droite_2),
    "hero_attaque":        ("hero",    "magenta", build_hero_attaque),
    "hero_esquive":        ("hero",    "magenta", build_hero_esquive),
    "hero_mort":           ("hero",    "magenta", build_hero_mort),
    # Ennemis (6 sprites 52° — chroma cyan pour les ennemis violets !)
    "slime_1":             ("ennemis", "cyan",    build_slime_1),
    "slime_2":             ("ennemis", "cyan",    build_slime_2),
    "boss_slime":          ("ennemis", "cyan",    build_boss_slime),
    "chomp_1":             ("ennemis", "cyan",    build_chomp_1),
    "chomp_2":             ("ennemis", "cyan",    build_chomp_2),
    "boss_chomp":          ("ennemis", "cyan",    build_boss_chomp),
    # Props Forêt Pourpre (3 sprites 52°)
    "anomalie_cristal_52": ("foret",   "cyan",    build_anomalie_cristal_52),
    "borne_rappel_52":     ("foret",   "magenta", build_borne_rappel_52),
    "ruine_pilier_52":     ("foret",   "cyan",    build_ruine_pilier_52),
}


def rendre_asset(nom, chroma, builder):
    scene, cam = reset_scene()
    p = pal()
    ortho_scale = builder(p)

    objs = [o for o in scene.objects if o.type == "MESH"]
    xs, ys, zs = [], [], []
    for o in objs:
        for v in o.bound_box:
            w = o.matrix_world @ Vector(v)
            xs.append(w.x); ys.append(w.y); zs.append(w.z)
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    cz = 0.45 * (min(zs) + max(zs))

    cam.data.ortho_scale = ortho_scale
    rx = math.radians(CAM_ROT_X_DEG)
    cam.rotation_euler = (rx, 0.0, 0.0)
    dist = 20.0
    cam.location = (cx, cy - dist * math.sin(rx), cz + dist * math.cos(rx))

    scene.render.film_transparent = True
    color_path = os.path.join(OUT_DIR, f"{nom}_color.png")
    scene.render.filepath = color_path
    bpy.ops.render.render(write_still=True)

    bpy.ops.mesh.primitive_plane_add(size=44.0, location=(cx, cy, 0.0))
    ground = bpy.context.active_object
    ground.name = "ShadowCatcher"
    ground.is_shadow_catcher = True
    for o in objs:
        o.visible_camera = False
    cam.data.ortho_scale = ortho_scale * SHADOW_ORTHO_MULT
    shadow_path = os.path.join(OUT_DIR, f"{nom}_shadow.png")
    scene.render.filepath = shadow_path
    bpy.ops.render.render(write_still=True)
    print(f"[blender-persos52] {nom} -> color + shadow OK (ortho={ortho_scale})", flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--lot", choices=["hero", "ennemis", "foret", "tout"], default="tout")
    ap.add_argument("--seul")
    args = ap.parse_args(argv)
    os.makedirs(OUT_DIR, exist_ok=True)

    for nom, (lot, chroma, fn) in BUILDERS.items():
        if args.seul:
            if nom != args.seul:
                continue
        elif args.lot != "tout" and lot != args.lot:
            continue
        rendre_asset(nom, chroma, fn)


if __name__ == "__main__":
    main()
