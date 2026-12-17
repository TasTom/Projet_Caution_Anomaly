# Village 2.5D plongeant 52° (128×128 px) — Direction artistique et pipeline

> Mis à jour le **17 décembre 2026** : refonte complète du Village en **vue top-down 2.5D plongeante à 52° sur grille carrée (128 PPU)** mêlant la chaleur colorée de *Moonlighter* et la densité forestière, les chemins organiques et les ombres portées directionnelles de *Heroes of Hammerwatch II*.

## 1. Standard technique et verrouillage de la perspective 52°

- **Résolution & grille** : **grille carrée 128 × 128 px par tuile** (`Pixels Per Unit = 128`), `FilterMode.Point` sur les sprites, `mipmapEnabled = false`, `TextureImporterCompression.Uncompressed`, zéro losange isométrique.
- **Verrouillage 3D dans Blender 5.2** (`Tools/blender/rendre_gabarits_60deg.py`) :
  - Chaque bâtiment, arbre, rocher, prop et PNJ (28 assets) est d'abord modélisé en volume 3D et rendu sous une **caméra orthographique unique inclinée à 52° plongeant** (`rot_x = 38°`), garantissant ~72 % de toiture/dessus visibles et ~28 % de façade raccourcie sur **100 % des objets**.
  - Un second rendu Cycles `is_shadow_catcher` génère la **vraie ombre portée 3D directionnelle** (`*_shadow.png`) autour du même centre caméra (`ortho_scale × 1.35`).
- **Stylisation Pixel Art HD locale** (`Tools/comfyui/styliser_60deg.py`) :
  - **ComfyUI** (`127.0.0.1:8188`) + **FLUX 3 Image Klein** (`flux3_image_klein_sd_Q4_K_M.gguf`, `qwen3vl_4b_int8_convrot.safetensors` `type: "flux3"`, `flux2-vae.safetensors`, 15 pas, `cfg 1.0`, `er_sde / simple`) en `img2img` (`denoise = 0.72–0.82`) depuis le rendu Blender composé sur fond chroma (`#FF00FF` ou `#00FFFF`).
  - Détourage chroma BFS extérieur + poches internes + décontamination + suppression d'îlots parasites, quantification pixel-art HD et calcul automatique des pivots normalisés partagés (`Assets/Art/Village60/pivots_60deg.json`) pour que chaque ombre 3D s'aligne au pixel près dans Unity.
  - Contrôle qualité visuel systématique via `Tools/comfyui/planche_qa_60deg.py` (`Tools/comfyui/planche_village60.png`).

## 2. Terrain organique splatmap & scène Unity

- **Shader terrain 128 PPU** (`Assets/Shader/VillageTerrain25D.shader`) : échantillonnage centré au pixel exact `(floor(worldXY * 128) + 0.5) / 128` sur les planches 2×2 seamless (`Assets/Art/Village128/Sol/sol_*_sheet256.png`) pilotées par `Assets/Art/Village60/SplatMap_Village60.png` (4 canaux bruts non-sRGB : `R` chemins courbes de terre bordés de brins d'herbe, `G` place pavée et parvis du Sage se dissolvant en dalles éparses, `B` sous-bois moussu forestier, `A` touffes de prairie/blé doré).
- **Constructeur Unity** (`Assets/Editor/Village25DBuilder.cs`, délégué depuis `Assets/Editor/PoserLeVillage.cs`) :
  - Import automatique des 28 sprites (`FilterMode.Point`) + 28 ombres 3D (`FilterMode.Bilinear`) aux pivots exacts Blender.
  - Construction de `Assets/Scenes/Village.unity` : terrain organique splatmap, promontoire nord du Sage (falaise moussue + escalier central symétrique de 4 tuiles), 8 bâtiments 52°, place centrale (puits, étal, panneau de quêtes, bancs, charrette, tonneaux/caisses, bûches, clôtures, arche d'entrée sud ouverte), 8 lanternes symétriques + halos chauds, forêt dense chevauchante (~340 arbres mêlant sapins, chênes, érables et fruitiers), rochers moussus, souches/bûches, fleurs et 6 PNJ animés.
  - Calques de tri : `Sol` → `Mur` → `Ombre_Sol` (ombres 3D) → `Props` (`CustomAxis = Vector3.up`, Y-sorting par pivot).
  - Validation physique BFS d'accessibilité des 8 seuils (0 script manquant, 0 `.meta` orphelin) et 5 captures `CaptureVues` dans `Tools/vues/village60_*.png`.

## 3. Catalogue des 28 assets 52° (`Assets/Art/Village60/`)

- **Bâtiments (`Batiments/`, 6 archétypes)** : `echoppe_marchand`, `maison_sage`, `herboristerie`, `forge_atelier`, `cottage_terracotta`, `cottage_ocre`.
- **Nature (`Nature/`, 6 archétypes)** : `arbre_sapin`, `arbre_erable`, `arbre_chene`, `arbre_fruitier`, `rochers_moussus`, `souche_buches` (+ `buisson_fleuri` et `massif_fleurs` de `Village128/Nature/`).
- **Props (`Props/`, 10 archétypes)** : `puits_central`, `tonneaux_caisses`, `etal_marche`, `charrette_bois`, `banc_bois`, `panneau_quetes`, `tas_buches`, `lanterne_rue`, `cloture_bois`, `arche_entree`.
- **Habitants / PNJ (`PNJ/`, 6 archétypes)** : `pnj_marchande`, `pnj_forgeron`, `pnj_herboriste`, `pnj_sage`, `pnj_enfant`, `pnj_chien`.
- **Ombres 3D (`Ombres/`, 28 ombres)** : `<nom>_shadow.png` alignées par `pivots_60deg.json`.
