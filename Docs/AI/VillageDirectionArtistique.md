# Village 2.5D plongeant 52° (128×128 px) — Direction artistique et pipeline

> Mis à jour le **17 décembre 2026** (passe Polish AAA) : Village en **vue top-down 2.5D plongeante à 52° sur grille carrée (128 PPU)** mêlant la chaleur vivante de *Moonlighter* et la densité forestière, les chemins organiques et les ombres portées directionnelles de *Heroes of Hammerwatch II*.

## 1. Standard technique et verrouillage de la perspective 52°

- **Résolution & grille** : **grille carrée 128 × 128 px par tuile** (`Pixels Per Unit = 128`), `FilterMode.Point` sur les sprites et sols, `mipmapEnabled = false`, `TextureImporterCompression.Uncompressed`, zéro losange isométrique.
- **Verrouillage 3D dans Blender 5.2** (`Tools/blender/rendre_gabarits_60deg.py`) :
  - Chaque bâtiment, muret, escalier, arbre, prop, blé 2.5D, décal et PNJ (**37 assets**) est rendu sous une **caméra orthographique unique inclinée à 52° plongeant** (`rot_x = 38°`).
  - Un **soleil unique haut-gauche → bas-droite** (`SUN_DIR = (0.68, -0.52, -1.0)`) + `is_shadow_catcher` (`ortho_scale × 1.65`) génère les **vraies ombres portées 3D bas-droite** (`*_shadow.png`) parfaitement cohérentes avec l'éclairage des sprites FLUX.
- **Stylisation Pixel Art HD locale** (`Tools/comfyui/styliser_60deg.py`) :
  - **ComfyUI** (`--lowvram`, `127.0.0.1:8188`) + **FLUX 3 Image Klein** (`flux3_image_klein_sd_Q4_K_M.gguf`, `qwen3vl_4b_int8_convrot.safetensors` `type: "flux3"`, `flux2-vae.safetensors`, 15 pas, `cfg 1.0`, `er_sde / simple`).
  - **3 grandes planches sol seamless 512×512 (4×4 tuiles 128 px)** dans `Assets/Art/Village60/Sol/` synthétisées par découpe de chemin minimal (**Efros-Freeman**, zéro fantôme ni bande floue) : `sol_herbe_512.png`, `sol_terre_512.png`, `sol_dalles_512.png` (grandes dalles irrégulières en grès avec mousse dans les joints).
  - Détourage chroma BFS + décontamination + filtrage d'îlots parasites, calcul automatique des pivots partagés (`Assets/Art/Village60/pivots_60deg.json`) et contrôle visuel complet sur [planche_village60.png](file:///C:/Users/tomta/Desktop/projet_git/Projet_Caution_Anomaly/Tools/comfyui/planche_village60.png) (37 sprites).

## 2. Shaders, lumière additive et scène Unity

- **Shader terrain organique** (`Assets/Shader/VillageTerrain25D.shader`) : échantillonnage centré au pixel exact `(floor(worldXY * 128) + 0.5) / 128` sur les 3 planches 512×512 (`wp * 0.25`) pilotées par `SplatMap_Village60.png` (`R` chemins courbes avec bordures en grosses touffes d'herbe surplombantes + ombre nord 2.5D + usure claire au centre, `G` place et parvis en grandes dalles se cassant en pierres éparses, `B` sous-bois moussu forestier avec humus, `A` base dorée sous les massifs de blé 2.5D).
- **Shader lumière additive chaude** (`Assets/Shader/HaloAdditifVillage.shader`, `Blend SrcAlpha One`) : halos dorés des 8 lanternes symétriques et de l'arche sud, halo rougeoyant du foyer de la forge, lueurs chaudes aux fenêtres et scintillement turquoise sur l'eau du puits.
- **Constructeur Unity** (`Assets/Editor/Village25DBuilder.cs`, appelé depuis `Assets/Editor/PoserLeVillage.cs`) :
  - Génère aussi `Ombre_Contact_AO.png` (occlusion de contact douce au pied de chaque bâtiment, arbre, prop et PNJ sur `Ombre_Sol` ordre 2).
  - Assemble `Assets/Scenes/Village.unity` : terrasse nord en pierre moussue 52° (`muret_terrasse_52` + grand escalier `escalier_terrasse_52`), 8 bâtiments 52° avec fumées de cheminées préchauffées, place centrale, micro-narration (panneaux indicateurs, cordes à linge, jardinières aux façades), massifs de blé doré 2.5D (`ble_dore_touffe`), tapis de feuilles mortes sous les érables (`tapis_feuilles_automne`), cailloux de sentier (`tapis_cailloux_mousse`), fougères (`fougere_herbes`), ~340 arbres à teintes subtilement variées et 6 PNJ animés.
  - Validation physique BFS des 8 seuils (0 script manquant, 0 `.meta` orphelin) et 5 captures `CaptureVues` dans `Tools/vues/village60_*.png`.

## 3. Catalogue des 37 assets 52° (`Assets/Art/Village60/`)

- **Sols 512×512 (`Sol/`, 3 planches 4×4 tuiles)** : `sol_herbe_512`, `sol_terre_512`, `sol_dalles_512`.
- **Bâtiments (`Batiments/`, 6)** : `echoppe_marchand`, `maison_sage`, `herboristerie`, `forge_atelier`, `cottage_terracotta`, `cottage_ocre`.
- **Nature & décals (`Nature/`, 10)** : `arbre_sapin`, `arbre_erable`, `arbre_chene`, `arbre_fruitier`, `rochers_moussus`, `souche_buches`, `ble_dore_touffe`, `fougere_herbes`, `tapis_feuilles_automne`, `tapis_cailloux_mousse`.
- **Props & terrasse (`Props/`, 15)** : `muret_terrasse_52`, `escalier_terrasse_52`, `puits_central`, `tonneaux_caisses`, `etal_marche`, `charrette_bois`, `banc_bois`, `panneau_quetes`, `tas_buches`, `lanterne_rue`, `cloture_bois`, `arche_entree`, `panneau_direction`, `corde_linge`, `jardiniere_pots`.
- **Habitants / PNJ (`PNJ/`, 6)** : `pnj_marchande`, `pnj_forgeron`, `pnj_herboriste`, `pnj_sage`, `pnj_enfant`, `pnj_chien`.
- **Ombres 3D bas-droite (`Ombres/`, 37)** + `Ombre_Contact_AO.png`.
