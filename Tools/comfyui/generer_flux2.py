#!/usr/bin/env python3
"""
Generation d'images avec FLUX.2 Klein 9B, via l'API ComfyUI.

POURQUOI CE FICHIER, quand `generer.py` existe deja.

Parce que FLUX.2 n'est PAS une variante de Z-Image : c'est une autre architecture, avec
d'autres nodes, d'autres reglages et une autre maniere de charger les poids. Reutiliser le
graphe de Z-Image ne fonctionnerait pas, et tenter de le faire decouvrirait les differences
une par une, a chaque erreur.

CE QUI CHANGE, et c'est tout ce qu'il faut savoir :

  - le modele est en **GGUF** (quantifie Q4_K_S, 5,43 Go) et se charge par `UnetLoaderGGUF`,
    pas par `UNETLoader` ;
  - l'encodeur de texte est **Qwen3-8B** en GGUF, charge par `CLIPLoaderGGUF` ;
  - le latent se cree par **`EmptyFlux2LatentImage`**, pas `EmptySD3LatentImage` ;
  - le **guidance passe par un node dedie**, `FluxGuidance`, et non par le champ `cfg` du
    `KSampler` ;
  - le modele est **distille a 4 pas** : c'est 4, pas 8 ni 20. Lui en donner plus ne l'ameliore
    pas, ca le degrade.

D'oÃ¹ vient le choix du modele. Le premier essai, avec Z-Image-Turbo, n'a pas produit du
pixel art : 439 couleurs dans un sprite de 32x32, 684 couleurs dans 40x40 px d'aplat, et un
bruit de canal `(1,0,0)` / `(0,0,1)`. Ce n'etait pas un probleme de prompt : Z-Image est un
modele generaliste, et un modele generaliste dessine BIEN, donc pas en pixels. D'ou l'essai
d'un autre modele, deja installe sur cette machine.

    Usage :
        python generer_flux2.py --prompt "..." --sortie out.png
        python generer_flux2.py --prompt "..." --taille 512 --sortie out.png
"""

import argparse
import json
import os
import time
import urllib.error
import urllib.parse
import urllib.request

HOTE = os.environ.get("COMFYUI_HOTE", "127.0.0.1:8188")

# Les noms exacts tels qu'installes. Un nom approche ne resout pas, et l'erreur parle d'un
# noeud invalide plutot que d'un fichier manquant.
UNET = "flux-2-klein-9b-Q4_K_S.gguf"
VAE = "flux2-vae.safetensors"

# Le modele est distille a 4 pas (README officiel : "step-distilled to 4 inference steps")
# et le cfg de reference est 4.0.
ETAPES = 4
GUIDANCE = 4.0


def appeler(chemin, donnees=None, methode=None):
    url = f"http://{HOTE}{chemin}"
    corps = json.dumps(donnees).encode("utf-8") if donnees is not None else None

    requete = urllib.request.Request(url, data=corps, method=methode)
    if corps is not None:
        requete.add_header("Content-Type", "application/json")

    try:
        with urllib.request.urlopen(requete, timeout=120) as reponse:
            brut = reponse.read()
            return json.loads(brut) if brut else {}
    except urllib.error.HTTPError as e:
        detail = e.read().decode("utf-8", "replace")
        raise SystemExit(f"ComfyUI a refuse la requete ({e.code}) :\n{detail}")
    except urllib.error.URLError as e:
        raise SystemExit(f"ComfyUI injoignable sur {HOTE} ({e.reason}).")


def construire(prompt, largeur, hauteur, graine, etapes, guidance, lora="", force_lora=1.0):
    """Le graphe au format API. Les entrees qui referencent un autre noeud s'ecrivent [id, sortie]."""
    graphe = {
        "1": {
            "class_type": "UnetLoaderGGUF",
            "inputs": {"unet_name": UNET},
        },
        "2": {
            # `flux2` est un type de CLIPLoader accepte par ComfyUI, et le SEUL qui
            # corresponde a cette architecture. Les autres (flux, sd3, chroma...) existent
            # aussi et produiraient un encodage faux, silencieusement.
            "class_type": "CLIPLoaderGGUF",
            "inputs": {"clip_name": _encodeur(), "type": "flux2"},
        },
        "3": {"class_type": "VAELoader", "inputs": {"vae_name": VAE}},
        "4": {
            "class_type": "EmptyFlux2LatentImage",
            "inputs": {"width": largeur, "height": hauteur, "batch_size": 1},
        },
        "9": {
            "class_type": "SaveImage",
            "inputs": {"images": ["8", 0], "filename_prefix": "flux2_caution"},
        },
    }

    # Le modele et le clip, eventuellement passes par un LoRA.
    #
    # L'INDICE DU CLIP EST 1, et c'est le piege du fichier : `LoraLoader` sort DEUX choses
    # â€” le modele en 0 et le clip en 1. Les deux branches ont la meme forme `[id, index]`,
    # donc rien ne distingue l'erreur a la lecture ; elle n'apparait qu'a l'execution, sous
    # la forme d'un message de Â« type recu / type attendu Â» qui ne dit pas la ligne.
    source_modele = ["1", 0]
    source_clip = ["2", 0]

    if lora:
        graphe["10"] = {
            "class_type": "LoraLoader",
            "inputs": {
                "model": source_modele,
                "clip": source_clip,
                "lora_name": lora,
                "strength_model": force_lora,
                "strength_clip": force_lora,
            },
        }
        source_modele = ["10", 0]
        source_clip = ["10", 1]

    graphe["5"] = {
        "class_type": "CLIPTextEncode",
        "inputs": {"text": prompt, "clip": source_clip},
    }
    graphe["6"] = {
        "class_type": "FluxGuidance",
        # Le FLUX.2 petit ne prend PAS de prompt negatif : c'est un modele a guidance
        # positive seule, comme tous les modeles Â« turbo Â» recents. On met donc le
        # conditionnement lui-meme, ce qui revient a n'annuler rien.
        "inputs": {"conditioning": ["5", 0], "guidance": guidance},
    }
    graphe["7"] = {
        "class_type": "KSampler",
        "inputs": {
            "model": source_modele,
            "positive": ["6", 0],
            "negative": ["6", 0],
            "latent_image": ["4", 0],
            "seed": graine,
            "steps": etapes,
            "cfg": 1.0,
            "sampler_name": "euler",
            "scheduler": "simple",
            "denoise": 1,
        },
    }
    graphe["8"] = {
        "class_type": "VAEDecode",
        "inputs": {"samples": ["7", 0], "vae": ["3", 0]},
    }
    return graphe

def _encodeur():
    """Le nom du fichier d'encodeur, cherche dans les dossiers usuels."""
    for nom in ("Qwen3-8B-Q4_K_M.gguf",):
        if nom in _encodeurs_disponibles():
            return nom
    raise SystemExit(
        "Encodeur de texte introuvable. Attendu : Qwen3-8B-Q4_K_M.gguf\n"
        "Verifier qu'il est dans ComfyUI/models/clip/ ou text_encoders/."
    )


_cache_encodeurs = None


def _encodeurs_disponibles():
    global _cache_encodeurs
    if _cache_encodeurs is None:
        try:
            infos = appeler("/object_info/CLIPLoaderGGUF")
            _cache_encodeurs = list(infos["CLIPLoaderGGUF"]["input"]["required"]["clip_name"][0])
        except Exception:
            _cache_encodeurs = []
    return _cache_encodeurs


def attendre(identifiant, limite=900):
    debut = time.time()

    while time.time() - debut < limite:
        historique = appeler(f"/history/{identifiant}")

        if identifiant in historique:
            entree = historique[identifiant]
            statut = entree.get("status", {})

            if statut.get("status_str") == "error":
                raise SystemExit("Le rendu a echoue :\n" + json.dumps(statut, indent=2))
            if statut.get("completed") or entree.get("outputs"):
                return entree.get("outputs", {})

        time.sleep(1.5)

    raise SystemExit(f"Delai depasse ({limite} s).")


def recuperer_image(nom, destination):
    url = f"http://{HOTE}/view?filename={urllib.parse.quote(nom)}&type=output"
    with urllib.request.urlopen(url, timeout=120) as reponse:
        donnees = reponse.read()

    with open(destination, "wb") as f:
        f.write(donnees)
    return len(donnees)


def main():
    p = argparse.ArgumentParser(description="Genere une image avec FLUX.2 Klein 9B.")
    p.add_argument("--prompt", required=False, default="")
    p.add_argument("--taille", type=int, default=1024)
    p.add_argument("--graine", type=int, default=None)
    p.add_argument("--etapes", type=int, default=ETAPES)
    p.add_argument("--guidance", type=float, default=GUIDANCE)
    p.add_argument("--sortie", default="out.png")
    p.add_argument("--lora", default="",
                   help="nom exact du fichier .safetensors dans models/loras")
    p.add_argument("--force-lora", type=float, default=1.0,
                   help="force du LoRA : 0 = ignore, 1 = complet")
    p.add_argument("--liste-modeles", action="store_true")

    a = p.parse_args()

    if a.liste_modeles:
        for noeud, champ in (("UnetLoaderGGUF", "unet_name"), ("CLIPLoaderGGUF", "clip_name")):
            infos = appeler(f"/object_info/{noeud}")
            print(f"\n=== {noeud} ===")
            for nom in infos[noeud]["input"]["required"][champ][0]:
                print("  " + nom)
        return

    if not a.prompt:
        raise SystemExit("--prompt est requis (ou --liste-modeles).")

    graine = a.graine if a.graine is not None else int(time.time()) % 2**31

    print(f"FLUX.2 Klein 9B - {a.taille}x{a.taille}, {a.etapes} pas, guidance {a.guidance}, graine {graine}")
    if a.lora:
        print(f"  LoRA : {a.lora}  (force {a.force_lora})")
        print(f"  LoRA : {a.lora}  (force {a.force_lora})")

    graphe = construire(a.prompt, a.taille, a.taille, graine, a.etapes, a.guidance,
                        a.lora, a.force_lora)

    reponse = appeler("/prompt", {"prompt": graphe})
    identifiant = reponse["prompt_id"]
    print(f"  identifiant : {identifiant}")

    print("rendu en cours (chargement de ~11 Go de modeles au premier appel)...")
    sorties = attendre(identifiant)

    images = []
    for noeud in sorties.values():
        images.extend(noeud.get("images", []))

    if not images:
        raise SystemExit("Le rendu s'est termine sans image.")

    for i, image in enumerate(images):
        destination = a.sortie if len(images) == 1 else f"{os.path.splitext(a.sortie)[0]}_{i}.png"
        taille = recuperer_image(image["filename"], destination)
        print(f"  ecrit : {destination}  ({taille // 1024} Ko)")


if __name__ == "__main__":
    main()
