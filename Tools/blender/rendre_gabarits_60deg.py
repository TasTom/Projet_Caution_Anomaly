"""
Rendu headless Blender 5.2 des gabarits 3D en VRAIE PERSPECTIVE TOP-DOWN 2.5D (~58° plongeant)
pour Projet Caution Anomaly (style hybride Moonlighter + Heroes of Hammerwatch II).

Pourquoi passer par Blender avant FLUX 3 Image Klein :
- En texte seul, les modèles de diffusion dessinent les maisons, caisses, puits et bancs
  presque à hauteur d'yeux (plats, 10-20°).
- Ici, UNE SEULE caméra orthographique inclinée à 56° vers le bas (rotation X = 34°)
  et UN SEUL soleil directionnel haut-gauche rendent chaque bâtiment, arbre, prop et PNJ :
    1) <nom>_color.png  : rendu 3D coloré (couleurs Moonlighter exactes) sur fond chroma plat
                          prêt pour img2img FLUX 3 Klein (verrouille la perspective 60° !)
    2) <nom>_shadow.png : ombre portée 3D réelle (shadow catcher Cycles) dans le même cadrage
                          exact, prête à poser sur Ombre_Sol dans Unity !

Exécution :
    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python Tools/blender/rendre_gabarits_60deg.py -- --lot pilote
    "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --python Tools/blender/rendre_gabarits_60deg.py -- --lot tout
"""
import argparse
import math
import os
import sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT_DIR = os.path.join(ROOT, "Tools", "comfyui", "gabarits_blender_60")

# Angle caméra unique pour TOUT le jeu : 38° par rapport à la verticale => 52° plongeant !
# Angle d'or Moonlighter + Heroes of Hammerwatch II : ~79% dessus (toits, couvercles de caisses,
# eau ronde du puits, lits de charrette) + ~62% façade avant lisible (portes, fenêtres, visages).
CAM_ROT_X_DEG = 38.0
# Vecteur exact de propagation des rayons du soleil : du HAUT-GAUCHE (-X, +Y, +Z) vers BAS-DROITE (+X, -Y, -Z) !
# Garantit que TOUTES les ombres portées 3D tombent vers le bas-droite (cohérent avec FLUX, Moonlighter et HoH2).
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

    # Monde lumineux doux (ambient chaud-neutre pour ombres lisibles sans noir boucher)
    world = bpy.data.worlds.new("Monde60")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.58, 0.56, 0.72, 1.0)
        bg.inputs[1].default_value = 0.55

    # Soleil directionnel constant
    sun_data = bpy.data.lights.new("Soleil", type="SUN")
    sun_data.energy = 3.2
    sun_data.color = (1.0, 0.94, 0.82)
    sun_data.angle = math.radians(4.0)
    sun_obj = bpy.data.objects.new("Soleil", sun_data)
    scene.collection.objects.link(sun_obj)
    sun_obj.rotation_euler = Vector(SUN_DIR).normalized().to_track_quat("-Z", "Y").to_euler()

    # Caméra orthographique plongeante
    cam_data = bpy.data.cameras.new("Cam60")
    cam_data.type = "ORTHO"
    cam_obj = bpy.data.objects.new("Cam60", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return scene, cam_obj


def mat(nom, rgba, roughness=0.85, emission=0.0):
    m = bpy.data.materials.get(nom)
    if m is None:
        m = bpy.data.materials.new(nom)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (rgba[0], rgba[1], rgba[2], 1.0)
            bsdf.inputs["Roughness"].default_value = roughness
            if "Specular IOR Level" in bsdf.inputs:
                bsdf.inputs["Specular IOR Level"].default_value = 0.08
            if emission > 0.0 and "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (rgba[0], rgba[1], rgba[2], 1.0)
                bsdf.inputs["Emission Strength"].default_value = emission
    return m


def add_box(name, loc, scale, material, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=tuple(math.radians(r) for r in rot))
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.data.materials.append(material)
    return o


def add_cyl(name, loc, radius, depth, material, verts=16, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc,
                                        rotation=tuple(math.radians(r) for r in rot))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def add_cone(name, loc, r1, r2, depth, material, verts=12):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def add_sphere(name, loc, scale, material, segs=14):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=10, radius=1.0, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    o.data.materials.append(material)
    return o


def add_pitched_roof(name, center_x, center_y, base_z, width, depth, ridge_h, material, overhang=0.35, dark_mat=None):
    """Toit à deux pans avec rangées de bardeaux/tuiles 3D réelles pour guider FLUX 3 Klein."""
    w = width + overhang * 2.0
    d = depth + overhang * 2.0
    hw, hd = w * 0.5, d * 0.5
    verts = [
        (center_x - hw, center_y - hd, base_z),
        (center_x + hw, center_y - hd, base_z),
        (center_x + hw, center_y + hd, base_z),
        (center_x - hw, center_y + hd, base_z),
        (center_x - hw, center_y, base_z + ridge_h),
        (center_x + hw, center_y, base_z + ridge_h),
    ]
    faces = [
        (0, 1, 5, 4),
        (2, 3, 4, 5),
        (0, 4, 3),
        (1, 2, 5),
        (0, 3, 2, 1),
    ]
    mesh = bpy.data.meshes.new(name + "_mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(material)

    # Ajoute des rangs de tuiles/bardeaux 3D sur le pan sud (face caméra) pour donner du relief réel !
    slope_angle = math.degrees(math.atan2(ridge_h, hd))
    n_rows = 6
    slat_mat = dark_mat if dark_mat is not None else material
    for r in range(n_rows):
        t = (r + 0.5) / n_rows
        ry = center_y - hd * (1.0 - t)
        rz = base_z + ridge_h * t + 0.04
        add_box(f"{name}_Row{r}", (center_x, ry, rz), (w * 0.99, hd / n_rows * 0.82, 0.07),
                material if r % 2 == 0 else slat_mat, rot=(slope_angle, 0, 0))
    return o


def add_striped_awning(name, cx, cy, cz, width, depth, mat_a, mat_b, rot_x=-26.0, stripes=7):
    """Auvent incliné à rayures 3D réelles (bordeaux/crème ou vert/crème)."""
    sw = width / stripes
    for i in range(stripes):
        sx = cx - width * 0.5 + (i + 0.5) * sw
        add_box(f"{name}_{i}", (sx, cy, cz), (sw * 0.98, depth, 0.14),
                mat_a if i % 2 == 0 else mat_b, rot=(rot_x, 0, 0))


def add_window_mullioned(name, cx, cy, cz, w, h, frame_mat, glow_mat):
    add_box(name + "_Frame", (cx, cy, cz), (w + 0.14, 0.14, h + 0.14), frame_mat)
    add_box(name + "_Glass", (cx, cy - 0.03, cz), (w, 0.08, h), glow_mat)
    add_box(name + "_BarV", (cx, cy - 0.06, cz), (0.07, 0.06, h), frame_mat)
    add_box(name + "_BarH", (cx, cy - 0.06, cz), (w, 0.06, 0.07), frame_mat)


def add_gable_roof_ns(name, center_x, center_y, base_z, width, depth, ridge_h, material, overhang=0.25):
    """Toit à deux pans orienté nord-sud (pignon face au joueur — pour lucarnes et maisons à pignon)."""
    w = width + overhang * 2.0
    d = depth + overhang * 2.0
    hw, hd = w * 0.5, d * 0.5
    verts = [
        (center_x - hw, center_y - hd, base_z),
        (center_x + hw, center_y - hd, base_z),
        (center_x + hw, center_y + hd, base_z),
        (center_x - hw, center_y + hd, base_z),
        (center_x, center_y - hd, base_z + ridge_h),
        (center_x, center_y + hd, base_z + ridge_h),
    ]
    faces = [
        (0, 4, 5, 3),
        (1, 2, 5, 4),
        (0, 1, 4),
        (2, 3, 5),
        (0, 3, 2, 1),
    ]
    mesh = bpy.data.meshes.new(name + "_mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(material)
    return o


# Palette de matériaux Moonlighter cohérents
def pal():
    return {
        "plaster":    mat("Plaster",    (0.92, 0.85, 0.72)),
        "stone":      mat("Stone",      (0.58, 0.55, 0.50)),
        "stone_warm": mat("StoneWarm",  (0.76, 0.68, 0.54)),
        "wood_dark":  mat("WoodDark",   (0.32, 0.20, 0.12)),
        "wood_warm":  mat("WoodWarm",   (0.56, 0.36, 0.20)),
        "wood_light": mat("WoodLight",  (0.74, 0.54, 0.32)),
        "roof_teal":  mat("RoofTeal",   (0.14, 0.42, 0.48)),
        "roof_teal2": mat("RoofTeal2",  (0.10, 0.34, 0.40)),
        "roof_sage":  mat("RoofSage",   (0.20, 0.48, 0.34)),
        "roof_sage2": mat("RoofSage2",  (0.15, 0.38, 0.27)),
        "roof_plum":  mat("RoofPlum",   (0.42, 0.20, 0.36)),
        "roof_plum2": mat("RoofPlum2",  (0.32, 0.14, 0.28)),
        "roof_copp":  mat("RoofCopp",   (0.46, 0.26, 0.18)),
        "roof_copp2": mat("RoofCopp2",  (0.36, 0.20, 0.14)),
        "roof_terra": mat("RoofTerra",  (0.78, 0.30, 0.16)),
        "roof_terr2": mat("RoofTerr2",  (0.64, 0.22, 0.12)),
        "roof_ochre": mat("RoofOchre",  (0.78, 0.48, 0.18)),
        "roof_ochr2": mat("RoofOchr2",  (0.62, 0.36, 0.13)),
        "awning_red": mat("AwningRed",  (0.72, 0.18, 0.20)),
        "awning_grn": mat("AwningGrn",  (0.24, 0.48, 0.26)),
        "window":     mat("WindowGlow", (1.00, 0.72, 0.25), emission=0.8),
        "forge_glow": mat("ForgeGlow",  (1.00, 0.42, 0.10), emission=1.5),
        "water":      mat("Water",      (0.18, 0.72, 0.76), roughness=0.25),
        "iron":       mat("Iron",       (0.24, 0.24, 0.28), roughness=0.5),
        "burlap":     mat("Burlap",     (0.76, 0.64, 0.42)),
        "leaf_pine":  mat("LeafPine",   (0.14, 0.34, 0.20)),
        "leaf_pine2": mat("LeafPine2",  (0.20, 0.44, 0.24)),
        "leaf_oak":   mat("LeafOak",    (0.30, 0.58, 0.22)),
        "leaf_oak2":  mat("LeafOak2",   (0.46, 0.72, 0.26)),
        "leaf_maple": mat("LeafMaple",  (0.88, 0.38, 0.10)),
        "leaf_map2":  mat("LeafMaple2", (0.96, 0.62, 0.14)),
        "apple":      mat("Apple",      (0.86, 0.18, 0.16)),
        "flower_yel": mat("FlowerYel",  (0.98, 0.80, 0.18)),
        "flower_blu": mat("FlowerBlu",  (0.36, 0.64, 0.92)),
        "skin":       mat("Skin",       (0.94, 0.74, 0.58)),
        "hair_brn":   mat("HairBrn",    (0.28, 0.16, 0.10)),
        "hair_wht":   mat("HairWht",    (0.90, 0.90, 0.92)),
        "cloth_red":  mat("ClothRed",   (0.68, 0.18, 0.22)),
        "cloth_grn":  mat("ClothGrn",   (0.24, 0.46, 0.26)),
        "cloth_yel":  mat("ClothYel",   (0.86, 0.66, 0.22)),
        "cloth_teal": mat("ClothTeal",  (0.22, 0.46, 0.52)),
        "dog_fur":    mat("DogFur",     (0.72, 0.44, 0.22)),
    }


# ---------------------------------------------------------------------------
# Constructeurs 3D (Bâtiments, Props, Arbres, PNJ)
# ---------------------------------------------------------------------------
def build_echoppe_marchand(p):
    add_box("Base", (0, 0, 0.18), (5.6, 3.8, 0.36), p["stone"])
    add_box("Walls", (0, 0, 1.15), (5.4, 3.6, 1.65), p["plaster"])
    for x in (-2.68, -0.8, 0.8, 2.68):
        add_box("BeamV", (x, -1.80, 1.15), (0.22, 0.14, 1.7), p["wood_dark"])
    add_box("BeamTop", (0, -1.80, 1.92), (5.5, 0.18, 0.18), p["wood_dark"])
    add_pitched_roof("Roof", 0, 0, 1.95, 5.5, 3.7, 2.1, p["roof_teal"], overhang=0.45, dark_mat=p["roof_teal2"])
    add_box("Ridge", (0, 0, 4.10), (6.4, 0.26, 0.20), p["wood_dark"])
    add_box("DormerBody", (0, -1.25, 2.85), (1.1, 1.2, 1.0), p["wood_warm"])
    add_gable_roof_ns("DormerRoof", 0, -1.30, 3.30, 1.25, 1.35, 0.72, p["wood_dark"], overhang=0.12)
    add_window_mullioned("DormerWin", 0, -1.86, 2.85, 0.56, 0.58, p["wood_dark"], p["window"])
    add_box("Chimney", (-1.85, 0.65, 3.85), (0.78, 0.78, 1.65), p["stone_warm"])
    add_box("ChimneyCap", (-1.85, 0.65, 4.70), (0.94, 0.94, 0.18), p["stone"])
    add_box("DoorFrame", (0, -1.82, 0.88), (1.12, 0.16, 1.48), p["wood_dark"])
    add_box("Door", (0, -1.86, 0.85), (0.92, 0.10, 1.36), p["wood_warm"])
    add_box("Steps", (0, -2.12, 0.10), (1.28, 0.58, 0.22), p["stone_warm"])
    add_window_mullioned("WinL", -1.75, -1.82, 1.08, 1.10, 0.72, p["wood_dark"], p["window"])
    add_box("FlowerBox", (-1.75, -1.98, 0.60), (1.25, 0.30, 0.24), p["wood_warm"])
    for dx, c in ((-0.35, "flower_yel"), (0.0, "apple"), (0.35, "flower_blu")):
        add_sphere("Flw", (-1.75 + dx, -1.98, 0.78), (0.16, 0.14, 0.14), p[c], segs=8)
    add_striped_awning("Awning", 1.72, -2.28, 1.48, 1.98, 1.18, p["awning_red"], p["plaster"], rot_x=-26.0, stripes=7)
    add_box("Counter", (1.72, -2.32, 0.42), (1.85, 0.78, 0.82), p["wood_warm"])
    for dx, c in ((-0.52, "apple"), (0.0, "water"), (0.48, "flower_yel")):
        add_cyl("Good", (1.72 + dx, -2.32, 0.94), 0.16, 0.26, p[c], verts=10)
    return 8.4


def build_maison_sage(p):
    add_box("Base", (0, 0, 0.22), (6.0, 4.2, 0.44), p["stone"])
    add_box("Walls", (0, 0, 1.35), (5.8, 4.0, 1.95), p["plaster"])
    for x in (-2.85, -1.1, 1.1, 2.85):
        add_box("Beam", (x, -2.02, 1.35), (0.24, 0.14, 2.0), p["wood_dark"])
    # Toit principal vert-sauge + deux pignons avant face au joueur
    add_pitched_roof("RoofMain", 0, 0.15, 2.25, 5.9, 4.1, 2.2, p["roof_sage"], overhang=0.45, dark_mat=p["roof_sage2"])
    add_gable_roof_ns("GableL", -1.65, -0.75, 2.25, 2.3, 3.0, 1.85, p["roof_sage"], overhang=0.25)
    add_gable_roof_ns("GableR",  1.65, -0.75, 2.25, 2.3, 3.0, 1.85, p["roof_sage"], overhang=0.25)
    # Cheminée noble
    add_box("Chimney", (-2.05, 0.95, 4.10), (0.85, 0.85, 1.75), p["stone_warm"])
    # Porche central + double porte + balcon fleuri
    add_box("Door", (0, -2.03, 0.95), (1.25, 0.14, 1.55), p["wood_dark"])
    add_box("Steps", (0, -2.38, 0.14), (1.65, 0.72, 0.28), p["stone_warm"])
    add_box("Balcony", (0, -2.35, 1.92), (1.85, 0.75, 0.22), p["wood_warm"])
    for x in (-1.65, 1.65):
        add_box("Win", (x, -2.03, 1.15), (0.95, 0.10, 0.82), p["window"])
        add_box("WinTop", (x, -2.03, 2.65), (0.72, 0.10, 0.65), p["window"])
    return 9.0


def build_herboristerie(p):
    add_box("Base", (0, 0, 0.18), (5.0, 3.6, 0.36), p["stone"])
    add_box("Walls", (0, 0, 1.12), (4.8, 3.4, 1.60), p["plaster"])
    add_pitched_roof("Roof", 0.25, 0, 1.88, 4.7, 3.5, 2.0, p["roof_plum"], overhang=0.42, dark_mat=p["roof_plum2"])
    add_gable_roof_ns("GableL", -1.45, -0.35, 1.88, 2.2, 3.6, 1.95, p["roof_plum"], overhang=0.25)
    add_box("Chimney", (-0.65, 0.85, 3.70), (0.68, 0.68, 1.55), p["stone_warm"])
    add_box("Door", (0.10, -1.72, 0.82), (0.90, 0.12, 1.32), p["wood_dark"])
    add_box("Steps", (0.10, -2.02, 0.10), (1.15, 0.50, 0.20), p["stone_warm"])
    add_box("WinL", (-1.45, -1.72, 1.05), (0.92, 0.10, 0.75), p["window"])
    # Appentis vert mousse à droite + pots d'herbes vus de dessus
    add_box("Awning", (1.65, -2.12, 1.40), (1.75, 1.05, 0.14), p["awning_grn"], rot=(-24, 0, 0))
    add_box("Bench", (1.65, -2.18, 0.42), (1.65, 0.72, 0.78), p["wood_warm"])
    for dx in (-0.48, 0.0, 0.48):
        add_cyl("Pot", (1.65 + dx, -2.18, 0.90), 0.18, 0.26, p["roof_terra"], verts=10)
        add_sphere("Herb", (1.65 + dx, -2.18, 1.12), (0.22, 0.22, 0.18), p["leaf_oak"])
    return 8.0


def build_forge_atelier(p):
    add_box("Base", (0, 0, 0.20), (5.2, 3.7, 0.40), p["stone"])
    add_box("Walls", (-0.4, 0, 1.12), (4.2, 3.5, 1.60), p["stone_warm"])
    add_pitched_roof("Roof", -0.35, 0, 1.90, 4.4, 3.6, 2.05, p["roof_copp"], overhang=0.40, dark_mat=p["roof_copp2"])
    # Grande cheminée de forge à droite + foyer rougeoyant sous auvent bois
    add_box("ForgeStack", (1.85, 0.35, 2.65), (1.35, 1.35, 4.50), p["stone"])
    add_box("ForgeHearth", (1.85, -0.55, 0.85), (1.20, 0.95, 1.25), p["stone"])
    add_box("ForgeFire", (1.85, -1.04, 0.65), (0.72, 0.20, 0.62), p["forge_glow"])
    add_box("LeanRoof", (1.75, -1.55, 1.72), (1.95, 1.90, 0.18), p["wood_dark"], rot=(-20, 0, 0))
    # Enclume sous l'appentis
    add_box("AnvilBase", (1.65, -1.85, 0.32), (0.55, 0.45, 0.55), p["wood_dark"])
    add_box("AnvilTop", (1.65, -1.85, 0.68), (0.75, 0.38, 0.26), p["iron"])
    add_box("Door", (-0.95, -1.78, 0.85), (0.95, 0.12, 1.38), p["wood_dark"])
    add_box("Win", (0.35, -1.78, 1.08), (0.85, 0.10, 0.72), p["window"])
    return 8.2


def build_cottage_terracotta(p):
    add_box("Base", (0, 0, 0.18), (4.5, 3.4, 0.36), p["stone"])
    add_box("Walls", (0, 0, 1.05), (4.3, 3.2, 1.50), p["plaster"])
    add_pitched_roof("Roof", 0, 0, 1.78, 4.4, 3.3, 1.85, p["roof_terra"], overhang=0.42, dark_mat=p["roof_terr2"])
    add_box("Chimney", (1.35, 0.65, 3.35), (0.68, 0.68, 1.45), p["stone_warm"])
    add_box("Door", (0, -1.62, 0.78), (0.88, 0.12, 1.28), p["wood_dark"])
    add_box("Steps", (0, -1.92, 0.10), (1.12, 0.48, 0.18), p["stone_warm"])
    for x in (-1.30, 1.30):
        add_box("Win", (x, -1.62, 0.98), (0.78, 0.10, 0.66), p["window"])
        add_box("Box", (x, -1.74, 0.58), (0.88, 0.25, 0.20), p["wood_warm"])
    return 7.2


def build_cottage_ocre(p):
    add_box("Base", (0, 0, 0.22), (4.6, 3.4, 0.44), p["stone_warm"])
    add_box("Walls", (0, 0, 1.08), (4.4, 3.2, 1.50), p["plaster"])
    add_pitched_roof("Roof", 0.30, 0, 1.80, 4.3, 3.3, 1.80, p["roof_ochre"], overhang=0.40, dark_mat=p["roof_ochr2"])
    add_gable_roof_ns("GableL", -1.15, -0.15, 1.80, 2.25, 3.5, 1.85, p["roof_ochre"], overhang=0.25)
    add_box("Chimney", (-1.55, 0.90, 3.35), (0.65, 0.65, 1.40), p["stone"])
    add_box("Door", (0.15, -1.62, 0.78), (0.88, 0.12, 1.28), p["wood_dark"])
    add_box("WinL", (-1.15, -1.62, 0.98), (0.82, 0.10, 0.68), p["window"])
    add_box("WinR", (1.35, -1.62, 0.98), (0.78, 0.10, 0.66), p["window"])
    return 7.2


def build_puits_central(p):
    # Margelle cylindrique épaisse + grande eau turquoise bien visible de dessus !
    add_cyl("RimOuter", (0, 0, 0.48), 1.25, 0.96, p["stone_warm"], verts=16)
    add_cyl("RimInner", (0, 0, 0.92), 0.92, 0.12, p["stone"], verts=16)
    add_cyl("Water", (0, 0, 0.86), 0.88, 0.20, p["water"], verts=16)
    # 2 poteaux hauts + petit toit fin à l'arrière-haut pour laisser voir 100% du cercle d'eau !
    add_box("PostL", (-1.12, 0.25, 1.65), (0.24, 0.24, 2.35), p["wood_dark"])
    add_box("PostR", ( 1.12, 0.25, 1.65), (0.24, 0.24, 2.35), p["wood_dark"])
    add_cyl("Axle", (0, 0.25, 1.95), 0.08, 2.2, p["wood_warm"], verts=10, rot=(0, 90, 0))
    add_cyl("Bucket", (0.25, 0.10, 1.38), 0.24, 0.34, p["wood_light"], verts=12)
    add_pitched_roof("WellRoof", 0, 0.25, 2.62, 2.45, 1.15, 0.78, p["roof_teal"], overhang=0.18, dark_mat=p["roof_teal2"])
    return 5.0


def build_etal_marche(p):
    add_box("Counter", (0, -0.1, 0.45), (2.6, 1.15, 0.90), p["wood_warm"])
    add_box("TableTop", (0, -0.1, 0.93), (2.75, 1.28, 0.12), p["wood_light"])
    for x in (-1.22, 1.22):
        add_box("PostF", (x, -0.60, 1.20), (0.18, 0.18, 2.35), p["wood_dark"])
        add_box("PostB", (x,  0.48, 1.38), (0.18, 0.18, 2.70), p["wood_dark"])
    for dx, c in ((-0.80, "apple"), (-0.25, "burlap"), (0.30, "leaf_oak2"), (0.85, "flower_yel")):
        add_cyl("Basket", (dx, -0.15, 1.10), 0.26, 0.24, p["wood_dark"], verts=10)
        add_sphere("Goods", (dx, -0.15, 1.24), (0.24, 0.24, 0.16), p[c])
    add_striped_awning("Canopy", 0, -0.05, 2.52, 2.95, 1.65, p["awning_red"], p["plaster"], rot_x=-16.0, stripes=7)
    return 4.8


def build_charrette_bois(p):
    # Caisse de charrette vue de dessus (on voit l'intérieur plein de sacs et caisses!)
    add_box("BedFloor", (0, 0, 0.55), (2.2, 1.45, 0.18), p["wood_dark"])
    add_box("SideN", (0,  0.68, 0.95), (2.25, 0.14, 0.72), p["wood_warm"])
    add_box("SideS", (0, -0.68, 0.95), (2.25, 0.14, 0.72), p["wood_warm"])
    add_box("SideW", (-1.06, 0, 0.95), (0.14, 1.45, 0.72), p["wood_warm"])
    add_box("SideE", ( 1.06, 0, 0.95), (0.14, 1.45, 0.72), p["wood_warm"])
    # Roues latérales + brancards vers la droite
    for y in (-0.82, 0.82):
        add_cyl("Wheel", (-0.15, y, 0.55), 0.54, 0.14, p["wood_dark"], verts=14, rot=(90, 0, 0))
        add_box("Handle", (1.65, y * 0.55, 0.62), (1.15, 0.12, 0.12), p["wood_warm"])
    # Chargement bien visible de dessus : sacs + caisse
    add_box("CrateIn", (-0.45, 0.08, 1.05), (0.78, 0.78, 0.75), p["wood_light"])
    add_sphere("Sack1", (0.38, -0.15, 1.02), (0.48, 0.36, 0.36), p["burlap"])
    add_sphere("Sack2", (0.42,  0.28, 1.08), (0.44, 0.34, 0.34), p["burlap"])
    return 4.8


def build_tonneaux_caisses(p):
    # Une vraie caisse 3D (couvercle carré bien visible!) + tonneau rond (dessus circulaire!) + pot
    add_box("Crate", (-0.52, 0.18, 0.52), (1.02, 1.02, 1.02), p["wood_light"])
    add_box("CrateRim", (-0.52, 0.18, 1.04), (1.08, 1.08, 0.08), p["wood_warm"])
    add_cyl("Barrel", (0.58, -0.05, 0.58), 0.48, 1.15, p["wood_warm"], verts=14)
    add_cyl("BarrelTop", (0.58, -0.05, 1.16), 0.42, 0.06, p["wood_light"], verts=14)
    add_cyl("Band1", (0.58, -0.05, 0.86), 0.50, 0.10, p["iron"], verts=14)
    add_cyl("Band2", (0.58, -0.05, 0.32), 0.50, 0.10, p["iron"], verts=14)
    add_sphere("Amphora", (0.05, -0.58, 0.38), (0.34, 0.34, 0.42), p["roof_terra"])
    add_cyl("Neck", (0.05, -0.58, 0.78), 0.14, 0.24, p["roof_terra"], verts=10)
    return 3.4


def build_banc_bois(p):
    add_box("LegL", (-0.88, 0, 0.28), (0.24, 0.72, 0.54), p["stone_warm"])
    add_box("LegR", ( 0.88, 0, 0.28), (0.24, 0.72, 0.54), p["stone_warm"])
    add_box("Seat", (0, -0.05, 0.58), (2.20, 0.72, 0.14), p["wood_light"])
    add_box("Back", (0,  0.30, 1.02), (2.20, 0.14, 0.68), p["wood_warm"], rot=(-12, 0, 0))
    return 3.4


def build_panneau_quetes(p):
    add_box("PostL", (-0.75, 0, 1.05), (0.20, 0.20, 2.10), p["wood_dark"])
    add_box("PostR", ( 0.75, 0, 1.05), (0.20, 0.20, 2.10), p["wood_dark"])
    add_box("Board", (0, 0, 1.32), (1.42, 0.16, 1.15), p["wood_warm"])
    for dx, dz in ((-0.35, 1.48), (0.22, 1.42), (-0.12, 1.08)):
        add_box("Paper", (dx, -0.10, dz), (0.38, 0.04, 0.34), p["plaster"])
    add_pitched_roof("Roof", 0, 0, 2.02, 1.85, 0.85, 0.48, p["roof_copp"], overhang=0.14)
    return 3.8


def build_tas_buches(p):
    for row, count, z in ((0, 4, 0.20), (1, 3, 0.54), (2, 2, 0.86)):
        for i in range(count):
            x = (i - (count - 1) * 0.5) * 0.42
            add_cyl(f"Log_{row}_{i}", (x, 0, z), 0.19, 1.35, p["wood_warm"], verts=10, rot=(90, 0, 0))
    return 3.2


def build_lanterne_rue(p):
    add_box("Base", (0, 0, 0.18), (0.58, 0.58, 0.36), p["stone"])
    add_cyl("Pole", (0, 0, 1.45), 0.11, 2.45, p["iron"], verts=10)
    add_box("Arm", (0.34, 0, 2.55), (0.72, 0.12, 0.12), p["iron"])
    add_box("Lamp", (0.64, 0, 2.22), (0.38, 0.38, 0.52), p["window"])
    add_cone("Cap", (0.64, 0, 2.55), 0.34, 0.05, 0.24, p["iron"], verts=6)
    return 4.2


def build_cloture_bois(p):
    for x in (-1.05, 0.0, 1.05):
        add_cyl("Post", (x, 0, 0.52), 0.14, 1.05, p["wood_warm"], verts=8)
    add_box("Rail1", (0, 0, 0.38), (2.45, 0.12, 0.16), p["wood_light"])
    add_box("Rail2", (0, 0, 0.76), (2.45, 0.12, 0.16), p["wood_light"])
    return 3.4


def build_arche_entree(p):
    for x in (-2.0, 2.0):
        add_box("Base", (x, 0, 0.42), (0.85, 0.85, 0.84), p["stone_warm"])
        add_box("Post", (x, 0, 1.85), (0.42, 0.42, 2.40), p["wood_dark"])
        add_box("Lantern", (x * 0.78, -0.35, 2.25), (0.32, 0.32, 0.42), p["window"])
    add_box("Beam", (0, 0, 2.95), (4.6, 0.55, 0.42), p["wood_dark"])
    add_pitched_roof("ArchRoof", 0, 0, 3.10, 4.9, 1.45, 0.92, p["roof_copp"], overhang=0.22)
    return 7.6


def build_arbre_sapin(p):
    # Grand sapin conifère dense (style Heroes of Hammerwatch II img 9, 10, 12)
    add_cyl("Trunk", (0, 0, 0.65), 0.28, 1.30, p["wood_dark"], verts=10)
    tiers = [
        (1.35, 1.65, 1.35, "leaf_pine"),
        (2.15, 1.40, 1.30, "leaf_pine2"),
        (2.90, 1.12, 1.20, "leaf_pine"),
        (3.55, 0.82, 1.10, "leaf_pine2"),
        (4.10, 0.50, 0.95, "leaf_pine2"),
    ]
    for z, r, h, c in tiers:
        add_cone("Tier", (0, 0, z), r, 0.08, h, p[c], verts=10)
    return 6.4


def build_arbre_erable(p):
    # Érable automnal Moonlighter (dôme bombé vu de haut à 56° + tronc trapu)
    add_cyl("Trunk", (0, 0, 0.72), 0.36, 1.45, p["wood_dark"], verts=10)
    lobes = [
        ((0.0,  0.0, 2.25), (1.65, 1.55, 1.25), "leaf_maple"),
        ((-0.85, -0.35, 2.05), (1.05, 1.00, 0.90), "leaf_map2"),
        (( 0.85, -0.25, 1.95), (1.05, 0.98, 0.88), "leaf_maple"),
        ((-0.45,  0.65, 2.35), (1.05, 1.00, 0.92), "leaf_map2"),
        (( 0.55,  0.60, 2.20), (1.00, 0.95, 0.86), "leaf_maple"),
        (( 0.0,  -0.65, 2.00), (1.05, 0.95, 0.82), "leaf_map2"),
    ]
    for loc, sc, c in lobes:
        add_sphere("Lobe", loc, sc, p[c])
    return 6.2


def build_arbre_chene(p):
    # Grand chêne estival dense (Moonlighter img 6 + HoH2 img 10)
    add_cyl("Trunk", (0, 0, 0.75), 0.40, 1.50, p["wood_dark"], verts=10)
    lobes = [
        ((0.0,   0.0,  2.35), (1.75, 1.65, 1.30), "leaf_oak"),
        ((-0.90, -0.35, 2.15), (1.15, 1.05, 0.95), "leaf_oak2"),
        (( 0.92, -0.25, 2.05), (1.10, 1.02, 0.92), "leaf_oak"),
        ((-0.45,  0.72, 2.42), (1.12, 1.05, 0.95), "leaf_oak2"),
        (( 0.58,  0.62, 2.25), (1.05, 1.00, 0.90), "leaf_oak"),
        (( 0.0,  -0.70, 2.05), (1.10, 0.98, 0.85), "leaf_oak2"),
    ]
    for loc, sc, c in lobes:
        add_sphere("Lobe", loc, sc, p[c])
    return 6.4


def build_arbre_fruitier(p):
    add_cyl("Trunk", (0, 0, 0.55), 0.26, 1.10, p["wood_dark"], verts=10)
    lobes = [
        ((0.0, 0.0, 1.75), (1.28, 1.22, 1.02), "leaf_oak"),
        ((-0.65, -0.20, 1.65), (0.85, 0.82, 0.75), "leaf_oak2"),
        (( 0.65, -0.15, 1.60), (0.82, 0.80, 0.72), "leaf_oak"),
    ]
    for loc, sc, c in lobes:
        add_sphere("Lobe", loc, sc, p[c])
    for ax, ay, az in ((-0.7, -0.5, 2.1), (0.5, -0.6, 2.0), (0.0, -0.8, 2.3), (-0.4, 0.4, 2.5), (0.6, 0.3, 2.3)):
        add_sphere("Apple", (ax, ay, az), (0.14, 0.14, 0.14), p["apple"], segs=8)
    return 5.0


def build_rochers_moussus(p):
    add_sphere("Rock1", (-0.30,  0.10, 0.48), (0.88, 0.75, 0.58), p["stone"], segs=10)
    add_sphere("Rock2", ( 0.55, -0.25, 0.36), (0.62, 0.55, 0.42), p["stone_warm"], segs=10)
    add_sphere("Rock3", (-0.05, -0.55, 0.26), (0.45, 0.38, 0.30), p["stone"], segs=8)
    add_sphere("Moss",  (-0.35,  0.15, 0.88), (0.58, 0.46, 0.18), p["leaf_oak"], segs=10)
    return 3.4


def build_souche_buches(p):
    add_cyl("Stump", (-0.45, 0.10, 0.32), 0.42, 0.65, p["wood_dark"], verts=12)
    add_cyl("StumpTop", (-0.45, 0.10, 0.65), 0.37, 0.04, p["wood_light"], verts=12)
    add_cyl("FallenLog", (0.55, -0.15, 0.24), 0.24, 1.45, p["wood_warm"], verts=10, rot=(82, 0, 28))
    return 3.4


def _build_humanoide_60(p, robe_mat, hair_mat, hat_mat=None, staff=False, scale_h=1.0):
    # Mannequin chibi-héroïque vu de haut à 56° (grosse tête ronde visible par-dessus + épaules + jambes raccourcies)
    s = scale_h
    add_cyl("BootL", (-0.16 * s, 0, 0.15 * s), 0.12 * s, 0.30 * s, p["wood_dark"], verts=10)
    add_cyl("BootR", ( 0.16 * s, 0, 0.15 * s), 0.12 * s, 0.30 * s, p["wood_dark"], verts=10)
    add_cone("Body", (0, 0, 0.62 * s), 0.36 * s, 0.28 * s, 0.68 * s, robe_mat, verts=12)
    add_sphere("ArmL", (-0.36 * s, 0, 0.68 * s), (0.14 * s, 0.14 * s, 0.26 * s), robe_mat)
    add_sphere("ArmR", ( 0.36 * s, 0, 0.68 * s), (0.14 * s, 0.14 * s, 0.26 * s), robe_mat)
    add_sphere("Head", (0, -0.02 * s, 1.24 * s), (0.40 * s, 0.38 * s, 0.38 * s), p["skin"])
    add_sphere("Hair", (0,  0.06 * s, 1.34 * s), (0.44 * s, 0.42 * s, 0.36 * s), hair_mat)
    if hat_mat is not None:
        add_cyl("HatBrim", (0, 0, 1.54 * s), 0.56 * s, 0.08 * s, hat_mat, verts=14)
        add_cyl("HatTop", (0, 0, 1.72 * s), 0.34 * s, 0.32 * s, hat_mat, verts=12)
    if staff:
        add_cyl("Staff", (0.52 * s, -0.10 * s, 0.95 * s), 0.06 * s, 1.85 * s, p["wood_warm"], verts=8)
    return 2.8


def build_pnj_marchande(p):   return _build_humanoide_60(p, p["cloth_red"],  p["hair_brn"])
def build_pnj_forgeron(p):    return _build_humanoide_60(p, p["wood_dark"],  p["hair_brn"], hat_mat=p["wood_warm"])
def build_pnj_herboriste(p):  return _build_humanoide_60(p, p["cloth_grn"],  p["roof_plum"])
def build_pnj_sage(p):        return _build_humanoide_60(p, p["cloth_teal"], p["hair_wht"], staff=True)
def build_pnj_enfant(p):      return _build_humanoide_60(p, p["cloth_yel"],  p["hair_brn"], scale_h=0.82)


def build_pnj_chien(p):
    add_sphere("Body", (0, 0.05, 0.38), (0.34, 0.46, 0.32), p["dog_fur"])
    add_sphere("Head", (0, -0.32, 0.66), (0.28, 0.28, 0.26), p["dog_fur"])
    add_sphere("Bandana", (0, -0.22, 0.48), (0.26, 0.22, 0.14), p["cloth_red"])
    add_sphere("EarL", (-0.24, -0.30, 0.62), (0.10, 0.14, 0.18), p["wood_dark"])
    add_sphere("EarR", ( 0.24, -0.30, 0.62), (0.10, 0.14, 0.18), p["wood_dark"])
    return 2.4


# --- PASSE POLISH AAA : 9 nouveaux assets 52° (terrasse pierre, blé 2.5D, micro-narration, décals) ---
def build_muret_terrasse_52(p):
    # Muret de soutènement en pierre moussue 52° (remplace la bande marron plate du promontoire nord)
    add_box("WallCore", (0, 0, 0.65), (4.2, 1.35, 1.30), p["stone"])
    # Pierres saillantes en façade sud
    for i, bx in enumerate((-1.6, -0.8, 0.0, 0.8, 1.6)):
        add_box(f"BlockLow{i}", (bx, -0.68, 0.32), (0.76, 0.14, 0.56), p["stone_warm"] if i % 2 == 0 else p["stone"])
        add_box(f"BlockHi{i}",  (bx + (0.22 if i % 2 == 0 else -0.18), -0.66, 0.88), (0.72, 0.14, 0.48), p["stone"] if i % 2 == 0 else p["stone_warm"])
    # Couronnement en dalles + tapis d'herbe/mousse surplombant le bord supérieur (vrai relief 2.5D)
    add_box("TopCap", (0, 0.05, 1.35), (4.25, 1.45, 0.16), p["leaf_oak"])
    for mx in (-1.5, -0.5, 0.5, 1.5):
        add_sphere("MossLip", (mx, -0.55, 1.32), (0.65, 0.34, 0.22), p["leaf_oak2"], segs=10)
    return 5.4


def build_escalier_terrasse_52(p):
    # Grand escalier en pierre taillée 52° flanqué de deux murets bas assortis à muret_terrasse_52
    # 5 larges marches en pierre chaude
    for s in range(5):
        z = 0.14 + s * 0.26
        y = -0.80 + s * 0.38
        add_box(f"Step{s}", (0, y, z * 0.5), (3.4, 0.42, z), p["stone_warm"] if s % 2 == 0 else p["stone"])
    # Deux murets latéraux (joues d'escalier)
    for sx in (-2.0, 2.0):
        add_box("CheekWall", (sx, 0.0, 0.72), (0.68, 2.0, 1.44), p["stone"])
        add_box("CheekCap",  (sx, 0.0, 1.48), (0.76, 2.08, 0.14), p["stone_warm"])
        add_box("PostFront", (sx, -0.95, 0.55), (0.78, 0.58, 1.10), p["stone_warm"])
        add_sphere("MossCap", (sx, 0.55, 1.56), (0.34, 0.34, 0.12), p["leaf_oak"], segs=8)
    return 5.8


def build_ble_dore_touffe(p):
    # Massif de blé/herbes dorées 2.5D en volume (style Moonlighter img 2 & 6)
    add_box("BaseShadow", (0, 0, 0.12), (1.9, 1.35, 0.24), p["wood_warm"])
    locs = [
        (-0.65, -0.35, 0.48, 0.52, 0.44, 0.42),
        ( 0.00, -0.40, 0.52, 0.58, 0.48, 0.46),
        ( 0.65, -0.30, 0.46, 0.50, 0.44, 0.40),
        (-0.45,  0.22, 0.58, 0.58, 0.50, 0.52),
        ( 0.35,  0.25, 0.56, 0.56, 0.48, 0.50),
        ( 0.00,  0.00, 0.66, 0.62, 0.52, 0.54),
    ]
    for i, (x, y, z, sx, sy, sz) in enumerate(locs):
        add_sphere(f"Wheat{i}", (x, y, z), (sx, sy, sz), p["flower_yel"] if i % 2 == 0 else p["cloth_yel"], segs=10)
    return 3.2


def build_fougere_herbes(p):
    # Touffe dense de fougères & herbes hautes forestières 2.5D (lisière HoH2)
    for i in range(9):
        ang = i * 40.0
        rad = math.radians(ang)
        x = math.cos(rad) * 0.42
        y = math.sin(rad) * 0.32
        add_box(f"Frond{i}", (x, y, 0.30), (0.75, 0.22, 0.10), p["leaf_oak"] if i % 2 == 0 else p["leaf_oak2"],
                rot=(24, 0, ang))
    add_sphere("Core", (0, 0, 0.32), (0.48, 0.42, 0.36), p["leaf_pine2"], segs=10)
    return 2.6


def build_panneau_direction(p):
    # Poteau indicateur médiéval à deux flèches en bois vu de 52°
    add_cyl("StoneBase", (0, 0, 0.14), 0.30, 0.28, p["stone"], verts=10)
    add_cyl("Post", (0, 0, 1.05), 0.11, 2.05, p["wood_dark"], verts=10)
    add_box("ArrowR", ( 0.38, -0.04, 1.68), (1.05, 0.12, 0.30), p["wood_light"], rot=(0, 0, -10))
    add_box("ArrowL", (-0.34,  0.04, 1.32), (0.98, 0.12, 0.28), p["wood_warm"],  rot=(0, 0,  14))
    return 3.2


def build_corde_linge(p):
    # Corde à linge chaleureuse façon Moonlighter (img 2) entre deux poteaux rustiques
    for sx in (-1.35, 1.35):
        add_cyl("Post", (sx, 0, 0.90), 0.10, 1.80, p["wood_dark"], verts=10)
        add_box("CrossTop", (sx, 0, 1.65), (0.14, 0.46, 0.10), p["wood_warm"])
    add_cyl("Rope", (0, 0, 1.56), 0.03, 2.70, p["burlap"], verts=8, rot=(0, 90, 0))
    add_box("Shirt", (-0.70, -0.02, 1.18), (0.58, 0.14, 0.72), p["cloth_teal"], rot=(8, 0, 4))
    add_box("Towel", ( 0.00,  0.02, 1.24), (0.48, 0.12, 0.62), p["plaster"],    rot=(-6, 0, -3))
    add_box("Tunic", ( 0.68, -0.03, 1.16), (0.56, 0.14, 0.74), p["cloth_red"],  rot=(10, 0, -5))
    return 4.2


def build_jardiniere_pots(p):
    # Groupe de pots en terre cuite fleuris, caisse d'herbes et arrosoir près des façades
    add_box("HerbBox", (-0.42, 0.10, 0.24), (0.78, 0.56, 0.48), p["wood_warm"])
    add_sphere("Herbs", (-0.42, 0.10, 0.56), (0.36, 0.28, 0.24), p["leaf_oak2"], segs=10)
    add_cyl("Pot1", (0.35, -0.15, 0.22), 0.26, 0.44, p["roof_terra"], verts=12)
    add_sphere("Flw1", (0.35, -0.15, 0.52), (0.28, 0.26, 0.22), p["flower_yel"], segs=10)
    add_cyl("Pot2", (0.68,  0.22, 0.18), 0.20, 0.36, p["roof_terra"], verts=12)
    add_sphere("Flw2", (0.68,  0.22, 0.42), (0.22, 0.22, 0.18), p["flower_blu"], segs=10)
    return 2.8


def build_tapis_feuilles_automne(p):
    # Décal au sol : tapis épars de feuilles d'érable mortes sous les arbres d'automne
    pts = [
        (-0.8,  0.3, 0.32, "leaf_maple"), (-0.3, -0.4, 0.28, "leaf_map2"),
        ( 0.2,  0.5, 0.34, "leaf_maple"), ( 0.7,  0.1, 0.30, "leaf_map2"),
        ( 0.0,  0.0, 0.42, "leaf_maple"), (-0.5, -0.1, 0.26, "roof_terra"),
        ( 0.5, -0.4, 0.28, "leaf_map2"),  (-0.1,  0.3, 0.25, "flower_yel"),
    ]
    for i, (x, y, r, m) in enumerate(pts):
        add_cyl(f"Leaf{i}", (x, y, 0.03), r, 0.04, p[m], verts=8)
    return 2.8


def build_tapis_cailloux_mousse(p):
    # Décal au sol : pierres usées, petits galets et touffes de mousse au bord des chemins
    stones = [
        (-0.65,  0.25, (0.58, 0.44, 0.10), "stone_warm"),
        ( 0.10, -0.10, (0.68, 0.52, 0.12), "stone"),
        ( 0.72,  0.18, (0.46, 0.36, 0.09), "stone_warm"),
        (-0.20, -0.52, (0.42, 0.32, 0.08), "stone"),
        ( 0.48, -0.45, (0.36, 0.28, 0.08), "stone_warm"),
        (-0.32,  0.10, (0.30, 0.24, 0.08), "leaf_oak"),
    ]
    for i, (x, y, sc, m) in enumerate(stones):
        add_box(f"Slab{i}", (x, y, 0.05), sc, p[m], rot=(0, 0, i * 19))
    return 2.8


BUILDERS = {
    # Pilote : 1 bâtiment, 1 prop 3D caisses/tonneaux, 1 puits, 1 sapin, 1 PNJ
    "echoppe_marchand":   ("pilote",    "magenta", build_echoppe_marchand),
    "tonneaux_caisses":   ("pilote",    "magenta", build_tonneaux_caisses),
    "puits_central":      ("pilote",    "magenta", build_puits_central),
    "arbre_sapin":        ("pilote",    "magenta", build_arbre_sapin),
    "pnj_marchande":      ("pilote",    "magenta", build_pnj_marchande),
    # Reste des bâtiments
    "maison_sage":        ("batiments", "magenta", build_maison_sage),
    "herboristerie":      ("batiments", "cyan",    build_herboristerie),
    "forge_atelier":      ("batiments", "magenta", build_forge_atelier),
    "cottage_terracotta": ("batiments", "magenta", build_cottage_terracotta),
    "cottage_ocre":       ("batiments", "magenta", build_cottage_ocre),
    # Reste des arbres & nature
    "arbre_erable":       ("nature",    "cyan",    build_arbre_erable),
    "arbre_chene":        ("nature",    "magenta", build_arbre_chene),
    "arbre_fruitier":     ("nature",    "magenta", build_arbre_fruitier),
    "rochers_moussus":    ("nature",    "magenta", build_rochers_moussus),
    "souche_buches":      ("nature",    "magenta", build_souche_buches),
    # Reste des props
    "etal_marche":        ("props",     "magenta", build_etal_marche),
    "charrette_bois":     ("props",     "magenta", build_charrette_bois),
    "banc_bois":          ("props",     "magenta", build_banc_bois),
    "panneau_quetes":     ("props",     "magenta", build_panneau_quetes),
    "tas_buches":         ("props",     "magenta", build_tas_buches),
    "lanterne_rue":       ("props",     "magenta", build_lanterne_rue),
    "cloture_bois":       ("props",     "magenta", build_cloture_bois),
    "arche_entree":       ("props",     "magenta", build_arche_entree),
    # Reste des PNJ
    "pnj_forgeron":       ("pnj",       "magenta", build_pnj_forgeron),
    "pnj_herboriste":     ("pnj",       "cyan",    build_pnj_herboriste),
    "pnj_sage":           ("pnj",       "magenta", build_pnj_sage),
    "pnj_enfant":         ("pnj",       "magenta", build_pnj_enfant),
    "pnj_chien":          ("pnj",       "magenta", build_pnj_chien),
    # Passe Polish AAA (9 nouveaux assets 52°)
    "muret_terrasse_52":      ("polish", "magenta", build_muret_terrasse_52),
    "escalier_terrasse_52":   ("polish", "magenta", build_escalier_terrasse_52),
    "ble_dore_touffe":        ("polish", "magenta", build_ble_dore_touffe),
    "fougere_herbes":         ("polish", "magenta", build_fougere_herbes),
    "panneau_direction":      ("polish", "magenta", build_panneau_direction),
    "corde_linge":            ("polish", "magenta", build_corde_linge),
    "jardiniere_pots":        ("polish", "magenta", build_jardiniere_pots),
    "tapis_feuilles_automne": ("polish", "cyan",    build_tapis_feuilles_automne),
    "tapis_cailloux_mousse":  ("polish", "magenta", build_tapis_cailloux_mousse),
}


def rendre_asset(nom, chroma, builder, ombres_seules=False):
    scene, cam = reset_scene()
    p = pal()
    ortho_scale = builder(p)

    # Centre optique de l'objet (légèrement relevé pour cadrer le volume + l'ombre)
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
    # Caméra au sud-haut regardant vers (cx, cy, cz)
    cam.location = (cx, cy - dist * math.sin(rx), cz + dist * math.cos(rx))

    # --- PASSE 1 : Rendu COULEUR 3D sur fond transparent (puis composé sur chroma en Python) ---
    scene.render.film_transparent = True
    if not ombres_seules:
        color_path = os.path.join(OUT_DIR, f"{nom}_color.png")
        scene.render.filepath = color_path
        bpy.ops.render.render(write_still=True)

    # --- PASSE 2 : Rendu OMBRE PORTÉE 3D RÉELLE (shadow catcher au sol z=0, vers BAS-DROITE !) ---
    # On élargit la caméra de x1.65 pour capturer toute la longueur de l'ombre diagonale sans jamais couper !
    bpy.ops.mesh.primitive_plane_add(size=44.0, location=(cx, cy, 0.0))
    ground = bpy.context.active_object
    ground.name = "ShadowCatcher"
    ground.is_shadow_catcher = True
    for o in objs:
        o.visible_camera = False  # invisible à la caméra mais projette son ombre 3D complète !
    cam.data.ortho_scale = ortho_scale * SHADOW_ORTHO_MULT
    shadow_path = os.path.join(OUT_DIR, f"{nom}_shadow.png")
    scene.render.filepath = shadow_path
    bpy.ops.render.render(write_still=True)
    tag = "shadow-only" if ombres_seules else "color + shadow"
    print(f"[blender60] {nom} -> {tag} OK (ortho={ortho_scale})", flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--lot", choices=["pilote", "batiments", "nature", "props", "pnj", "polish", "tout"], default="pilote")
    ap.add_argument("--seul")
    ap.add_argument("--ombres-seules", action="store_true")
    args = ap.parse_args(argv)
    os.makedirs(OUT_DIR, exist_ok=True)

    for nom, (lot, chroma, fn) in BUILDERS.items():
        if args.seul:
            if nom != args.seul:
                continue
        elif args.lot != "tout" and lot != args.lot:
            continue
        rendre_asset(nom, chroma, fn, ombres_seules=args.ombres_seules)


if __name__ == "__main__":
    main()
