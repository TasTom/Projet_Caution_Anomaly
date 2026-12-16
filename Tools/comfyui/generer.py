#!/usr/bin/env python3
"""
Generation d'images pour Projet Caution Anomaly, via l'API de ComfyUI.

POURQUOI CE FICHIER EXISTE, ET POURQUOI EN PYTHON.

ComfyUI tourne en local sur le port 8188. Son API attend un graphe au format
« API » : un dictionnaire de noeuds numerotes, chacun avec un `class_type` et des
`inputs`. Ce format est different de celui des workflows de l'interface (qui
portent des positions, des liens, des groupes) et il ne se convertit pas a la
main sans erreur.

Python plutot que PowerShell parce que tout l'interet est de construire et
d'envoyer du JSON : en PowerShell, chaque accolade et chaque guillemet se bat
avec la syntaxe du shell, et une erreur d'echappement produit un JSON invalide
qu'on met dix minutes a diagnostiquer.

CE QUE CE FICHIER N'EST PAS : il ne remplace pas ComfyUI, il ne fait que
l'appeler. Les modeles, les LoRA et les choix de sampler restent dans ComfyUI.

    Usage :
        python generer.py --prompt "un vieux sage" --sortie portrait.png
        python generer.py --prompt "..." --lora pixel_art_style_z_image_turbo.safetensors --force-lora 1.2
        python generer.py --liste-modeles

REGLAGES : ils viennent du workflow OFFICIEL Comfy-Org, pas d'un tâtonnement.
`steps = 8`, `cfg = 1`, `res_multistep`, `simple`, `shift = 3` — un modele
« turbo » est distille pour peu de pas, et lui en donner plus ne l'ameliore pas :
il degrade. De meme, un `cfg` a 1 n'est pas une erreur, c'est le reglage du
modele : `ConditioningZeroOut` remplace le prompt negatif, qui n'existe pas ici.
"""

import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

HOTE = os.environ.get("COMFYUI_HOTE", "127.0.0.1:8188")

# Les noms exacts des fichiers, tels qu'installes. Ce sont les cles que ComfyUI
# attend — un nom approchant ne resout pas et l'erreur parle de noeud invalide,
# pas de fichier manquant.
UNET = "z_image_turbo_int8_convrot.safetensors"
TEXT_ENCODER = "qwen_3_4b_fp8_mixed.safetensors"
VAE = "z_image_ae.safetensors"
# Z-Image est bati sur l'architecture Lumina 2. C'est ce type qu'il faut donner au
# CLIPLoader, et non « z_image » — qui n'existe pas dans la liste acceptee.
TYPE_CLIP = "lumina2"


def appeler(chemin, donnees=None, methode=None):
    """Un appel HTTP vers ComfyUI, avec une erreur lisible en cas d'echec."""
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
        raise SystemExit(
            f"ComfyUI injoignable sur {HOTE} ({e.reason}).\n"
            "Verifier qu'il tourne : le port 8188 doit repondre."
        )


def construire(prompt, negatif, largeur, hauteur, graine, etapes, lora, force_lora):
    """
    Le graphe, au format API. Chaque cle est l'identifiant d'un noeud, et une
    entree qui reference un autre noeud s'ecrit [id, index_de_sortie].

    L'ordre des noeuds n'a aucune importance : c'est le graphe qui decide, pas
    l'ordre du dictionnaire. On les numerote dans l'ordre de lecture pour que le
    fichier reste relisible.
    """
    graphe = {
        "1": {
            "class_type": "UNETLoader",
            "inputs": {"unet_name": UNET, "weight_dtype": "default"},
        },
        "2": {
            "class_type": "CLIPLoader",
            "inputs": {"clip_name": TEXT_ENCODER, "type": TYPE_CLIP, "device": "default"},
        },
        "3": {"class_type": "VAELoader", "inputs": {"vae_name": VAE}},
        "6": {
            "class_type": "EmptySD3LatentImage",
            "inputs": {"width": largeur, "height": hauteur, "batch_size": 1},
        },
        "9": {"class_type": "VAEDecode", "inputs": {"samples": ["8", 0], "vae": ["3", 0]}},
        "10": {
            "class_type": "SaveImage",
            "inputs": {"images": ["9", 0], "filename_prefix": "caution_anomaly"},
        },
    }

    # Le LoRA est optionnel, et il se place ENTRE le chargement et le sampling :
    # il modifie les poids du modele, donc tout ce qui lit le modele doit le lire
    # apres lui. Le brancher apres `ModelSamplingAuraFlow` marcherait aussi, mais
    # on garde l'ordre de lecture naturel : charger, adapter, echantillonner.
    source_modele = ["1", 0]
    source_clip = ["2", 0]

    if lora:
        graphe["11"] = {
            "class_type": "LoraLoader",
            "inputs": {
                "model": source_modele,
                "clip": source_clip,
                "lora_name": lora,
                "strength_model": force_lora,
                "strength_clip": force_lora,
            },
        }
        source_modele = ["11", 0]
        # INDEX 1, et non 0 : `LoraLoader` sort DEUX choses — le modele en 0 et le
        # clip en 1. Les deux branches ont la meme forme `[id, index]`, donc rien ne
        # distingue une erreur d'indice a la lecture ; ComfyUI la rattrape en
        # revanche a l'execution, avec un message parlant de type recu (MODEL) et
        # de type attendu (CLIP). C'est ce message qui a tranche ici.
        source_clip = ["11", 1]

    graphe["4"] = {
        "class_type": "CLIPTextEncode",
        "inputs": {"text": prompt, "clip": source_clip},
    }

    # Z-Image Turbo n'utilise pas de prompt negatif : le workflow officiel met un
    # `ConditioningZeroOut` a la place. Un vrai prompt negatif serait ignore, au
    # mieux — et donnerait l'illusion d'un reglage qui marche.
    if negatif:
        graphe["5"] = {
            "class_type": "CLIPTextEncode",
            "inputs": {"text": negatif, "clip": source_clip},
        }
    else:
        graphe["5"] = {
            "class_type": "ConditioningZeroOut",
            "inputs": {"conditioning": ["4", 0]},
        }

    graphe["7"] = {
        "class_type": "ModelSamplingAuraFlow",
        "inputs": {"model": source_modele, "shift": 3},
    }

    graphe["8"] = {
        "class_type": "KSampler",
        "inputs": {
            "model": ["7", 0],
            "positive": ["4", 0],
            "negative": ["5", 0],
            "latent_image": ["6", 0],
            "seed": graine,
            "steps": etapes,
            "cfg": 1,
            "sampler_name": "res_multistep",
            "scheduler": "simple",
            "denoise": 1,
        },
    }

    return graphe


def attendre(identifiant, limite=600):
    """Attend la fin du rendu en interrogeant l'historique."""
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

    raise SystemExit(f"Delai depasse ({limite} s). Le rendu tourne peut-etre encore.")


def recuperer_image(nom, destination):
    """Telecharge une image produite, depuis /view."""
    url = f"http://{HOTE}/view?filename={urllib.parse.quote(nom)}&type=output"
    with urllib.request.urlopen(url, timeout=120) as reponse:
        donnees = reponse.read()

    with open(destination, "wb") as f:
        f.write(donnees)

    return len(donnees)


def main():
    p = argparse.ArgumentParser(description="Genere une image via ComfyUI.")
    p.add_argument("--prompt", required=False, default="")
    p.add_argument("--negatif", default="")
    p.add_argument("--largeur", type=int, default=1024)
    p.add_argument("--hauteur", type=int, default=1024)
    p.add_argument("--graine", type=int, default=None)
    p.add_argument("--etapes", type=int, default=8)
    p.add_argument("--lora", default="")
    p.add_argument("--force-lora", type=float, default=1.0)
    p.add_argument("--sortie", default="out.png")
    p.add_argument("--liste-modeles", action="store_true")

    a = p.parse_args()

    if a.liste_modeles:
        for cle, noeud in (("diffusion_models", "UNETLoader"),
                           ("text_encoders", "CLIPLoader"),
                           ("loras", "LoraLoader")):
            infos = appeler(f"/object_info/{noeud}")
            entrees = infos[noeud]["input"]["required"]
            champ = "unet_name" if noeud == "UNETLoader" else (
                "clip_name" if noeud == "CLIPLoader" else "lora_name")
            print(f"\n=== {cle} ===")
            for nom in entrees[champ][0]:
                print("  " + nom)
        return

    if not a.prompt:
        raise SystemExit("--prompt est requis (ou --liste-modeles).")

    graine = a.graine if a.graine is not None else int(time.time()) % 2**31

    graphe = construire(a.prompt, a.negatif, a.largeur, a.hauteur,
                        graine, a.etapes, a.lora, a.force_lora)

    print(f"envoi du graphe ({a.largeur}x{a.hauteur}, {a.etapes} pas, graine {graine})...")
    reponse = appeler("/prompt", {"prompt": graphe})
    identifiant = reponse["prompt_id"]
    print(f"  identifiant : {identifiant}")

    print("rendu en cours (le premier appel charge ~11 Go de modeles)...")
    sorties = attendre(identifiant)

    images = []
    for noeud in sorties.values():
        images.extend(noeud.get("images", []))

    if not images:
        raise SystemExit("Le rendu s'est termine sans image.")

    total = 0
    for i, image in enumerate(images):
        destination = a.sortie if len(images) == 1 else f"{os.path.splitext(a.sortie)[0]}_{i}.png"
        taille = recuperer_image(image["filename"], destination)
        total += taille
        print(f"  ecrit : {destination}  ({taille // 1024} Ko)")


if __name__ == "__main__":
    main()
