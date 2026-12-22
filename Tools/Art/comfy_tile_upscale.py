"""
Etapa 5N · N3 (15/11/2026): doubles an approved room painting (~2016x1152 -> ~4032x2304) with a tiled, light img2img pass.

The painting is enlarged 2x (lanczos), cut into overlapping 1344x768 tiles, each tile is repainted lightly by the local
ComfyUI (denoise ~0.3, so the content stays and only gets sharper), and the tiles are blended back with feathered edges.
Needs Pillow: run it with ComfyUI's own Python.

Usage (ComfyUI is started if needed):
    C:\\Tools\\ComfyUI_windows_portable\\python_embeded\\python.exe Tools/Art/comfy_tile_upscale.py --room oficina-ico
    ... --all --source-suffix=-hd --out-suffix=-uhd --denoise 0.3
    ... --all --esrgan          # preferred (15/11): Real-ESRGAN x4plus, 4x then halved; sharper and invents nothing
"""
import argparse
import io
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import comfy_paint as cp  # noqa: E402
from PIL import Image  # noqa: E402

TILE_W, TILE_H, OVERLAP_X, OVERLAP_Y = 1344, 768, 192, 128
DETAIL_PROMPT = ("highly detailed hand-painted stylized game environment, crisp ink outlines, clean sharp painterly detail, "
                 "dark navy metal, glowing cyan circuit seams, warm amber accents, no text, no letters, no people")


def positions(total, tile, overlap):
    if total <= tile:
        return [0]
    stride = tile - overlap
    out = list(range(0, total - tile, stride))
    out.append(total - tile)
    return sorted(set(out))


def feather(width, height, left, top, right, bottom):
    """Alpha mask that ramps in over the overlap on each side that touches another tile."""
    from PIL import ImageChops
    row = [255] * width
    for x in range(width):
        a = 1.0
        if left:
            a = min(a, x / OVERLAP_X)
        if right:
            a = min(a, (width - 1 - x) / OVERLAP_X)
        row[x] = int(255 * max(0.0, min(1.0, a)))
    col = [255] * height
    for y in range(height):
        a = 1.0
        if top:
            a = min(a, y / OVERLAP_Y)
        if bottom:
            a = min(a, (height - 1 - y) / OVERLAP_Y)
        col[y] = int(255 * max(0.0, min(1.0, a)))
    horizontal = Image.new("L", (width, 1)); horizontal.putdata(row)
    vertical = Image.new("L", (1, height)); vertical.putdata(col)
    return ImageChops.darker(horizontal.resize((width, height)), vertical.resize((width, height)))


ESRGAN = "RealESRGAN_x4plus.pth"


def esrgan(room, args):
    """Real-ESRGAN 4x, then back down to 2x: clean edges without the diffusion model inventing anything."""
    source = os.path.join(cp.PAINTED, room["id"] + args.source_suffix + ".png")
    name = cp.upload(source)
    graph = {
        "1": {"class_type": "LoadImage", "inputs": {"image": name}},
        "2": {"class_type": "UpscaleModelLoader", "inputs": {"model_name": ESRGAN}},
        "3": {"class_type": "ImageUpscaleWithModel", "inputs": {"upscale_model": ["2", 0], "image": ["1", 0]}},
        "4": {"class_type": "ImageScaleBy", "inputs": {"image": ["3", 0], "upscale_method": "lanczos", "scale_by": .5}},
        "5": {"class_type": "SaveImage", "inputs": {"images": ["4", 0], "filename_prefix": "nexus_esrgan_" + room["id"]}},
    }
    out = Image.open(io.BytesIO(cp.run(graph))).convert("RGB")
    target = os.path.join(cp.PAINTED, room["id"] + args.out_suffix + ".png")
    out.save(target)
    print("ok", os.path.relpath(target, cp.ROOT), out.size, flush=True)


def upscale(room, args, config):
    source = os.path.join(cp.PAINTED, room["id"] + args.source_suffix + ".png")
    big = Image.open(source).convert("RGB")
    big = big.resize((big.width * 2, big.height * 2), Image.LANCZOS)
    out = big.copy()
    xs, ys = positions(big.width, TILE_W, OVERLAP_X), positions(big.height, TILE_H, OVERLAP_Y)
    negative = config["negative"] + (", " + room["negative"] if room.get("negative") else "")
    tmp = os.path.join(cp.PAINTED, "_tile.png")
    n = 0
    for yi, y in enumerate(ys):
        for xi, x in enumerate(xs):
            tile = big.crop((x, y, x + TILE_W, y + TILE_H))
            tile.save(tmp)
            name = cp.upload(tmp)
            graph = cp.workflow(name, DETAIL_PROMPT, negative, args.denoise, args.seed, 8, "nexus_tile_" + room["id"], None,
                                args.model, 2.0, "dpmpp_sde", "karras")
            painted = Image.open(io.BytesIO(cp.run(graph))).convert("RGB")
            if painted.size != tile.size:
                painted = painted.resize(tile.size, Image.LANCZOS)
            mask = feather(TILE_W, TILE_H, xi > 0, yi > 0, xi < len(xs) - 1, yi < len(ys) - 1)
            out.paste(painted, (x, y), mask)
            n += 1
            print("  tile %d/%d" % (n, len(xs) * len(ys)), flush=True)
    os.remove(tmp)
    target = os.path.join(cp.PAINTED, room["id"] + args.out_suffix + ".png")
    out.save(target)
    print("ok", os.path.relpath(target, cp.ROOT), out.size, flush=True)


def main():
    parser = argparse.ArgumentParser(description="Tiled 2x upscale of approved Nexus paintings with the local ComfyUI.")
    parser.add_argument("--room")
    parser.add_argument("--all", action="store_true")
    parser.add_argument("--source-suffix", default="-hd")
    parser.add_argument("--out-suffix", default="-uhd")
    parser.add_argument("--denoise", type=float, default=.3)
    parser.add_argument("--seed", type=int, default=1234567)
    parser.add_argument("--model", default="DreamShaperXL_Turbo_v2_1.safetensors")
    parser.add_argument("--esrgan", action="store_true", help="Real-ESRGAN 4x -> 2x instead of the tiled repaint (models/upscale_models)")
    args = parser.parse_args()
    with open(cp.CONFIG, encoding="utf-8") as handle:
        config = json.load(handle)
    rooms = [r for r in config["rooms"] if args.all or r["id"] == args.room]
    if not rooms:
        sys.exit("Use --room <id> ou --all.")
    cp.start_server()
    for room in rooms:
        print(room["id"], flush=True)
        esrgan(room, args) if args.esrgan else upscale(room, args, config)


if __name__ == "__main__":
    main()
