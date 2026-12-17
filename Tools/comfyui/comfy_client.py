"""
Client minimal de l'API ComfyUI locale (bibliothèque standard seulement).
Adapté pour Projet Caution Anomaly — FLUX 3 Image Klein (128x128 HD pixel art).
"""
import argparse
import base64
import json
import os
import socket
import struct
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid


class ComfyClient:
    """Pilote un serveur ComfyUI via son API HTTP (/prompt, /history, /view, /upload/image)."""

    def __init__(self, server="127.0.0.1:8188"):
        self.server = server
        self.client_id = uuid.uuid4().hex

    def _get(self, path, raw=False, timeout=30):
        with urllib.request.urlopen(f"http://{self.server}{path}", timeout=timeout) as r:
            data = r.read()
        return data if raw else json.loads(data)

    def _post_json(self, path, payload):
        req = urllib.request.Request(
            f"http://{self.server}{path}",
            data=json.dumps(payload).encode("utf-8"),
            headers={"Content-Type": "application/json"},
        )
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                return json.loads(r.read())
        except urllib.error.HTTPError as e:
            raise RuntimeError(f"ComfyUI a refusé le workflow ({e.code}) : {e.read().decode(errors='replace')}")

    def system_stats(self):
        return self._get("/system_stats")

    def upload_image(self, path):
        boundary = uuid.uuid4().hex
        name = os.path.basename(path)
        with open(path, "rb") as f:
            content = f.read()
        body = (
            f"--{boundary}\r\n"
            f'Content-Disposition: form-data; name="image"; filename="{name}"\r\n'
            f"Content-Type: application/octet-stream\r\n\r\n"
        ).encode() + content + (
            f"\r\n--{boundary}\r\n"
            f'Content-Disposition: form-data; name="overwrite"\r\n\r\ntrue\r\n'
            f"--{boundary}--\r\n"
        ).encode()
        req = urllib.request.Request(
            f"http://{self.server}/upload/image",
            data=body,
            headers={"Content-Type": f"multipart/form-data; boundary={boundary}"},
        )
        with urllib.request.urlopen(req, timeout=60) as r:
            info = json.loads(r.read())
        return f"{info['subfolder']}/{info['name']}" if info.get("subfolder") else info["name"]

    def queue(self, workflow):
        return self._post_json("/prompt", {"prompt": workflow, "client_id": self.client_id})["prompt_id"]

    def wait(self, prompt_id, timeout=600):
        try:
            self._wait_ws(prompt_id, timeout)
        except (OSError, ValueError):
            pass
        t0 = time.time()
        while time.time() - t0 < timeout:
            hist = self._get(f"/history/{prompt_id}")
            if prompt_id in hist:
                entry = hist[prompt_id]
                status = entry.get("status", {})
                if status.get("status_str") == "error":
                    msgs = [m for m in status.get("messages", []) if m[0] == "execution_error"]
                    raise RuntimeError(f"Échec ComfyUI : {json.dumps(msgs, ensure_ascii=False)[:2000]}")
                msgs_types = [m[0] for m in status.get("messages", []) if isinstance(m, list) and m]
                if "execution_interrupted" in msgs_types or status.get("completed") is False:
                    raise RuntimeError(f"Workflow ComfyUI interrompu ({prompt_id})")
                if status.get("completed", True):
                    return entry
            time.sleep(0.75)
        raise TimeoutError(f"Workflow {prompt_id} non terminé après {timeout} s")

    def _wait_ws(self, prompt_id, timeout):
        host, port = self.server.split(":")
        sock = socket.create_connection((host, int(port)), timeout=timeout)
        key = base64.b64encode(os.urandom(16)).decode()
        sock.sendall(
            (
                f"GET /ws?clientId={self.client_id} HTTP/1.1\r\n"
                f"Host: {self.server}\r\n"
                f"Upgrade: websocket\r\n"
                f"Connection: Upgrade\r\n"
                f"Sec-WebSocket-Key: {key}\r\n"
                f"Sec-WebSocket-Version: 13\r\n\r\n"
            ).encode()
        )
        head = b""
        while b"\r\n\r\n" not in head:
            chunk = sock.recv(1)
            if not chunk:
                raise ValueError("connexion fermée")
            head += chunk
        if b" 101 " not in head.split(b"\r\n")[0]:
            raise ValueError("pas de bascule WebSocket")
        try:
            while True:
                opcode, payload = _ws_frame(sock)
                if opcode == 8:
                    return
                if opcode != 1:
                    continue
                msg = json.loads(payload)
                data = msg.get("data", {})
                if data.get("prompt_id") not in (None, prompt_id):
                    continue
                if msg["type"] == "executing" and data.get("node") is None:
                    return
                if msg["type"] == "execution_error":
                    return
        finally:
            sock.close()

    def download_outputs(self, entry, out_dir):
        os.makedirs(out_dir, exist_ok=True)
        saved = []
        for node_out in entry.get("outputs", {}).values():
            for _, items in node_out.items():
                if not isinstance(items, list):
                    continue
                for it in items:
                    if not isinstance(it, dict) or "filename" not in it:
                        continue
                    q = urllib.parse.urlencode(
                        {
                            "filename": it["filename"],
                            "subfolder": it.get("subfolder", ""),
                            "type": it.get("type", "output"),
                        }
                    )
                    data = self._get(f"/view?{q}", raw=True, timeout=300)
                    dst = os.path.join(out_dir, os.path.basename(it["filename"]))
                    with open(dst, "wb") as f:
                        f.write(data)
                    saved.append(dst)
        return saved


def _ws_frame(sock):
    def recv(n):
        buf = b""
        while len(buf) < n:
            chunk = sock.recv(n - len(buf))
            if not chunk:
                raise ValueError("connexion fermée")
            buf += chunk
        return buf

    b0, b1 = recv(2)
    n = b1 & 0x7F
    if n == 126:
        n = struct.unpack(">H", recv(2))[0]
    elif n == 127:
        n = struct.unpack(">Q", recv(8))[0]
    mask = recv(4) if b1 & 0x80 else None
    payload = recv(n)
    if mask:
        payload = bytes(c ^ mask[i % 4] for i, c in enumerate(payload))
    return b0 & 0x0F, payload


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("command", choices=["ping"])
    ap.add_argument("--server", default=os.environ.get("COMFY_SERVER", "127.0.0.1:8188"))
    a = ap.parse_args()
    client = ComfyClient(a.server)
    st = client.system_stats()
    dev = st["devices"][0] if st.get("devices") else {}
    print(
        f"ComfyUI {st['system'].get('comfyui_version', '?')} — {dev.get('name', '?')} — "
        f"VRAM libre {dev.get('vram_free', 0) / 2**30:.1f} / {dev.get('vram_total', 0) / 2**30:.1f} Gio"
    )


if __name__ == "__main__":
    main()
