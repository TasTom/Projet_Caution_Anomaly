"""Generate images locally with Krea 2 Turbo (GGUF) through the ComfyUI API.

Unlike the pinball helper in the Flipper_IUT project, this one supports
non-square sizes (needed for full-screen 16:9 backgrounds).

The ComfyUI instance that owns the GGUF models lives in C:\\Users\\tomta\\ComfyUI
and listens on port 8189 (Comfy Desktop keeps 8188 and has no models).

Usage:
  python krea2_generate.py --name menu_bg --prompt "..." --width 1920 --height 1088
  python krea2_generate.py --prompt-file prompt.txt --width 1920 --height 1088
"""
import argparse
import json
import os
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.join(HERE, "out")
SERVER = os.environ.get("COMFY_SERVER", "http://127.0.0.1:8189")

GGUF_UNET = "krea2_turbo-Q5_K_M.gguf"
TEXT_ENCODER = "qwen3vl_4b_fp8_scaled.safetensors"
VAE = "qwen_image_vae.safetensors"

# 8 steps / cfg 1.0 / er_sde / simple : the sampling setup Krea 2 Turbo expects.
STEPS = 8
CFG = 1.0
SAMPLER = "er_sde"
SCHEDULER = "simple"


def build_workflow(prompt, negative, seed, width, height, batch=1):
    return {
        "1": {"class_type": "UnetLoaderGGUF", "inputs": {"unet_name": GGUF_UNET}},
        "2": {
            "class_type": "CLIPLoader",
            "inputs": {"clip_name": TEXT_ENCODER, "type": "krea2", "device": "default"},
        },
        "3": {"class_type": "VAELoader", "inputs": {"vae_name": VAE}},
        "4": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["2", 0]}},
        "5": {"class_type": "CLIPTextEncode", "inputs": {"text": negative, "clip": ["2", 0]}},
        "6": {
            "class_type": "EmptyLatentImage",
            "inputs": {"width": width, "height": height, "batch_size": batch},
        },
        "7": {
            "class_type": "KSampler",
            "inputs": {
                "seed": seed,
                "steps": STEPS,
                "cfg": CFG,
                "sampler_name": SAMPLER,
                "scheduler": SCHEDULER,
                "denoise": 1.0,
                "model": ["1", 0],
                "positive": ["4", 0],
                "negative": ["5", 0],
                "latent_image": ["6", 0],
            },
        },
        "8": {"class_type": "VAEDecode", "inputs": {"samples": ["7", 0], "vae": ["3", 0]}},
        "9": {
            "class_type": "SaveImage",
            "inputs": {"filename_prefix": "krea2/out", "images": ["8", 0]},
        },
    }


def api(path, payload=None, timeout=60):
    data = json.dumps(payload).encode() if payload is not None else None
    req = urllib.request.Request(
        f"{SERVER}{path}", data=data, headers={"Content-Type": "application/json"}
    )
    with urllib.request.urlopen(req, timeout=timeout) as r:
        body = r.read()
    return json.loads(body) if body else None


def wait_for_server(timeout=180):
    deadline = time.time() + timeout
    while time.time() < deadline:
        try:
            api("/system_stats", timeout=3)
            return True
        except Exception:
            time.sleep(2)
    return False


def generate(name, prompt, negative, seed, width, height, batch=1):
    wf = build_workflow(prompt, negative, seed, width, height, batch)

    print(f"[{name}] {width}x{height} seed={seed} batch={batch}")
    resp = api("/prompt", {"prompt": wf}, timeout=120)
    prompt_id = resp.get("prompt_id")
    if not prompt_id:
        raise RuntimeError(f"no prompt_id in response: {resp}")
    print(f"[{name}] queued as {prompt_id}")

    started = time.time()
    last_note = 0.0
    while True:
        time.sleep(2)
        try:
            history = api(f"/history/{prompt_id}", timeout=20)
        except urllib.error.URLError as exc:
            print(f"[{name}] history poll failed: {exc}")
            continue

        entry = history.get(prompt_id)
        if entry is None:
            if time.time() - last_note > 20:
                print(f"[{name}] running... {time.time() - started:.0f}s")
                last_note = time.time()
            continue

        status = entry.get("status", {})
        if status.get("status_str") == "error" or not status.get("completed", True):
            print(f"[{name}] FAILED: {json.dumps(status)[:1500]}")
            return []

        images = []
        for node in entry.get("outputs", {}).values():
            images.extend(node.get("images", []))
        if not images:
            print(f"[{name}] completed without images")
            return []

        os.makedirs(OUT_DIR, exist_ok=True)
        saved = []
        for i, img in enumerate(images):
            qs = urllib.parse.urlencode(
                {
                    "filename": img["filename"],
                    "subfolder": img.get("subfolder", ""),
                    "type": img.get("type", "output"),
                }
            )
            with urllib.request.urlopen(f"{SERVER}/view?{qs}", timeout=120) as r:
                blob = r.read()
            dest = os.path.join(OUT_DIR, f"{name}.png" if i == 0 else f"{name}_{i}.png")
            with open(dest, "wb") as f:
                f.write(blob)
            saved.append(dest)

        print(f"[{name}] done in {time.time() - started:.0f}s")
        for p in saved:
            print(f"    -> {p} ({os.path.getsize(p) / 1024:.0f} KB)")
        return saved


def main():
    global SERVER

    ap = argparse.ArgumentParser()
    ap.add_argument("--name", default="out")
    ap.add_argument("--prompt")
    ap.add_argument("--prompt-file")
    ap.add_argument("--negative", default="")
    ap.add_argument("--seed", type=int, default=0)
    ap.add_argument("--width", type=int, default=1920)
    ap.add_argument("--height", type=int, default=1088)
    ap.add_argument("--batch", type=int, default=1)
    ap.add_argument("--server", default=SERVER)
    args = ap.parse_args()

    SERVER = args.server

    prompt = args.prompt
    if args.prompt_file:
        with open(args.prompt_file, encoding="utf-8") as f:
            prompt = f.read().strip()
    if not prompt:
        sys.exit("provide --prompt or --prompt-file")

    if not wait_for_server():
        sys.exit(f"ComfyUI API unreachable on {SERVER}")

    generate(args.name, prompt, args.negative, args.seed, args.width, args.height, args.batch)


if __name__ == "__main__":
    main()
