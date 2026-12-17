# Village Moonlighter HD 128×128 — Direction artistique et pipeline

> Mis à jour le **17 décembre 2026** à la demande de l'auteur : **rendu visuel façon Moonlighter** en **pixel art haute définition 128×128 px par tuile (PPU 128)**.

## 1. Standard technique (100 % homogène)

- **Résolution de référence** : **1 tuile de sol = 128 × 128 px** (`Pixels Per Unit = 128` sur tous les sprites et tuiles du village).
- **Import Unity** (`VillageMoonlighter128.Importer`) : `FilterMode.Point`, `mipmapEnabled = false`, `TextureImporterCompression.Uncompressed`, `maxTextureSize = 2048`, `npotScale = None`, pivots personnalisés au pied de chaque élément vertical pour le tri Y-sorting 2.5D.
- **Pipeline de génération locale** : **ComfyUI** (`127.0.0.1:8188`) + **FLUX 3 Image Klein** (`flux3_image_klein_sd_Q4_K_M.gguf`, `qwen3vl_4b_int8_convrot.safetensors` `type: "flux3"`, `flux2-vae.safetensors`, 15 pas, `cfg 1.0`, `er_sde / simple`).
- **Scripts du pipeline** :
  - `Tools/comfyui/comfy_client.py`
  - `Tools/comfyui/workflows/flux3_klein_t2i.json`
  - `Tools/comfyui/generer_village_128.py` (génération + seamless 2×2 + auto-tiles 16 pièces + détourage chroma & décontamination + quantification pixel-art HD)
- **Construction & édition Unity** :
  - `Assets/Scripts/TuilePrairieVillage.cs` (`TileBase` 2×2 seamless sans damier)
  - `Assets/Scripts/TuileAutoVillage.cs` (`TileBase` auto-tiling 16 pièces + 4 quarts centraux)
  - `Assets/Scripts/AmbianceVillage.cs` (pulsation douce des halos de lanternes et respiration subtile des PNJ)
  - `Assets/Editor/VillageMoonlighter128.cs` (import 128 PPU, création de `Palette_Village128.prefab`, construction complète de `Village.unity`, validation physique d'accessibilité et captures `CaptureVues`).

## 2. Catalogue d'assets (`Assets/Art/Village128/`)

- **Sols (`Sol/`)** :
  - Prairie calme et lumineuse (`sol_herbe_0..3`, 2×2 seamless)
  - Chemin de terre chaude (`sol_terre_0..3` + 16 bordures organiques `bord_terre_00..15`)
  - Place pavée en pierre chaude (`sol_pave_0..3` + 16 bordures taillées `bord_pave_00..15`)
- **Bâtiments uniques (`Batiments/`, 6 archétypes)** :
  - `echoppe_marchand` (896×640, toit bleu-sarcelle, auvent bordeaux, étal de potions)
  - `maison_sage` (896×704, maison du Sage / auberge au nord de la place)
  - `herboristerie` (768×640, toit prune, auvent vert mousse)
  - `forge_atelier` (768×640, toit brun-cuivre, foyer rougeoyant, enclume)
  - `cottage_terracotta` (640×576, toit tuiles terre cuite)
  - `cottage_ocre` (640×576, toit ocre/miel et soubassement pierre)
- **Nature (`Nature/`)** : `arbre_erable` (384×448), `arbre_chene` (384×448), `arbre_fruitier` (320×384), `buisson_fleuri` (160×128), `massif_fleurs` (192×128).
- **Props de place & mobilier (`Props/`)** : `puits_central`, `panneau_quetes`, `etal_marche`, `charrette_bois`, `lanterne_rue`, `banc_bois`, `tonneaux_caisses`, `tas_buches`, `cloture_bois`, `arche_entree`.
- **Habitants / PNJ (`PNJ/`)** : `pnj_marchande`, `pnj_forgeron`, `pnj_herboriste`, `pnj_sage`, `pnj_enfant`, `pnj_chien`.
