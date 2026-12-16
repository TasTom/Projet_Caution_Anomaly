"""Mesure le cadrage des portraits : contenu et largeur de tete. Diagnostic jetable."""
from PIL import Image
from collections import deque
import glob
import os


def detourer(im, tol=84):
    im = im.convert('RGBA')
    px = im.load()
    L, H = im.size
    ref = [px[0, 0], px[L - 1, 0], px[0, H - 1], px[L - 1, H - 1]]

    def proche(c, r):
        return abs(c[0] - r[0]) + abs(c[1] - r[1]) + abs(c[2] - r[2]) <= tol

    vus = bytearray(L * H)
    q = deque([(0, 0), (L - 1, 0), (0, H - 1), (L - 1, H - 1)])
    for x, y in list(q):
        vus[y * L + x] = 1

    while q:
        x, y = q.popleft()
        c = px[x, y]
        if not any(proche(c, r) for r in ref):
            continue
        px[x, y] = (0, 0, 0, 0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < L and 0 <= ny < H and not vus[ny * L + nx]:
                vus[ny * L + nx] = 1
                q.append((nx, ny))

    return im


print("fichier          contenu         tete (bande haute)   tete/contenu")
for f in sorted(glob.glob('Tools/comfyui/essais/[a-z]*_01.png')):
    im = detourer(Image.open(f))
    b = im.getbbox()
    px = im.load()
    cw, ch = b[2] - b[0], b[3] - b[1]

    y0 = b[1]
    y1 = b[1] + int(ch * 0.45)
    largeurs = []
    for y in range(y0, y1, 4):
        xs = [x for x in range(b[0], b[2]) if px[x, y][3] > 40]
        if xs:
            largeurs.append(max(xs) - min(xs) + 1)

    tete = max(largeurs) if largeurs else 0
    print("%-16s %5dx%-8d %8d %18.0f%%" % (os.path.basename(f), cw, ch, tete, 100.0 * tete / cw))
