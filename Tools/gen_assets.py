"""Genere des elements uniques via ComfyUI : SDXL + LoRA pixel-art de l'utilisateur.

Sert a produire ce qui manque dans les packs d'assets : la source de l'anomalie,
et des props corrompus. Le fond gris est retire automatiquement (fond transparent).

Usage : python gen_assets.py
"""
import json
import os
import time
import urllib.parse
import urllib.request

SERVER = "http://127.0.0.1:8189"
OUT = r"C:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\gen"

CKPT = "waiIllustriousSDXL_v170.safetensors"
LORA = "pixelart_sdxl_v1.safetensors"

# (nom, prompt, largeur, hauteur, graine)
JOBS = [
    ("anomaly_core",
     "pixel art game asset, a floating jagged crystal shard, glowing magenta and cyan "
     "core, dark violet rock fragments orbiting it, cracked energy, centered, "
     "single object, plain grey background, 16-bit snes style, limited palette, sharp pixels",
     768, 768, 4201),
    ("anomaly_monolith",
     "pixel art game asset, a tall broken black stone monolith with a glowing violet "
     "crack running down its middle, moss at the base, centered, single object, "
     "plain grey background, 16-bit snes style, limited palette, sharp pixels",
     768, 768, 4202),
]

NEGATIVE = ("blurry, antialiased, smooth gradient, photorealistic, 3d render, text, watermark, "
            "multiple objects, scene, landscape, character, person, ui, frame, border")


def api(path, payload=None, timeout=60):
    data = json.dumps(payload).encode() if payload is not None else None
    req = urllib.request.Request(SERVER + path, data=data, headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        body = r.read()
    return json.loads(body) if body else None


def workflow(prompt, neg, w, h, seed):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT}},
        "2": {"class_type": "LoraLoader", "inputs": {
            "model": ["1", 0], "clip": ["1", 1], "lora_name": LORA,
            "strength_model": 0.95, "strength_clip": 0.95}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["2", 1]}},
        "4": {"class_type": "CLIPTextEncode", "inputs": {"text": neg, "clip": ["2", 1]}},
        "5": {"class_type": "EmptyLatentImage", "inputs": {"width": w, "height": h, "batch_size": 1}},
        "6": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 28, "cfg": 7.0, "sampler_name": "dpmpp_2m",
            "scheduler": "karras", "denoise": 1.0,
            "model": ["2", 0], "positive": ["3", 0], "negative": ["4", 0], "latent_image": ["5", 0]}},
        "7": {"class_type": "VAEDecode", "inputs": {"samples": ["6", 0], "vae": ["1", 2]}},
        "8": {"class_type": "SaveImage", "inputs": {"filename_prefix": "gen/anomaly", "images": ["7", 0]}},
    }


def run(name, prompt, w, h, seed):
    print("[%s] envoi..." % name, flush=True)
    resp = api("/prompt", {"prompt": workflow(prompt, NEGATIVE, w, h, seed)}, timeout=120)
    pid = resp.get("prompt_id")
    if not pid:
        print("[%s] ECHEC : %s" % (name, resp))
        return None

    debut = time.time()
    while True:
        time.sleep(3)
        try:
            h_ = api("/history/" + pid, timeout=20)
        except Exception:
            continue
        e = h_.get(pid)
        if e is None:
            if time.time() - debut > 60:
                print("   ... %.0fs" % (time.time() - debut), flush=True)
            continue
        st = e.get("status", {})
        if st.get("status_str") == "error":
            print("[%s] ERREUR : %s" % (name, json.dumps(st)[:400]))
            return None
        imgs = []
        for n in e.get("outputs", {}).values():
            imgs.extend(n.get("images", []))
        if not imgs:
            print("[%s] aucune image" % name)
            return None
        os.makedirs(OUT, exist_ok=True)
        for i, im in enumerate(imgs):
            qs = urllib.parse.urlencode({
                "filename": im["filename"], "subfolder": im.get("subfolder", ""),
                "type": im.get("type", "output")})
            with urllib.request.urlopen(SERVER + "/view?" + qs, timeout=120) as r:
                blob = r.read()
            p = os.path.join(OUT, "%s_%d.png" % (name, i) if i else "%s.png" % name)
            with open(p, "wb") as f:
                f.write(blob)
            print("[%s] -> %s (%.0f Ko, %.0fs)" % (name, p, len(blob) / 1024, time.time() - debut), flush=True)
        return True


if __name__ == "__main__":
    try:
        api("/system_stats", timeout=5)
    except Exception as e:
        raise SystemExit("ComfyUI injoignable : %s" % e)

    for nom, prompt, w, h, seed in JOBS:
        run(nom, prompt, w, h, seed)
    print("termine")
