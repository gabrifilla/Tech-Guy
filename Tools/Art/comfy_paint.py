"""
Etapa 5N (14/11/2026): paints the Nexus room references with a LOCAL ComfyUI + SDXL (free, runs on this PC's GPU).

Start ComfyUI first (C:\\Tools\\ComfyUI_windows_portable\\run_nvidia_gpu.bat, or let this script start it with --start).
For each room in nexus_rooms.json it uploads Assets/_Project/Art/Nexus/References/<id>.png to ComfyUI, paints over it
(image-to-image: SDXL with denoise = strength, so the layout and perspective stay) and saves
Assets/_Project/Art/Nexus/Painted/<id>-<n>.png. Nothing leaves this computer.

Usage:
    python Tools/Art/comfy_paint.py --start                 # start ComfyUI headless, then paint all rooms (2 each)
    python Tools/Art/comfy_paint.py --room oficina-ico --variations 3 --strength 0.65
"""
import argparse
import json
import os
import random
import subprocess
import sys
import time
import urllib.parse
import urllib.request
import uuid

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
REFERENCES = os.path.join(ROOT, "Assets", "_Project", "Art", "Nexus", "References")
PAINTED = os.path.join(ROOT, "Assets", "_Project", "Art", "Nexus", "Painted")
CONFIG = os.path.join(os.path.dirname(os.path.abspath(__file__)), "nexus_rooms.json")
COMFY_DIR = r"C:\Tools\ComfyUI_windows_portable"
SERVER = "http://127.0.0.1:8188"
CHECKPOINT = "sd_xl_base_1.0.safetensors"
CONTROLNET = "controlnet-union-sdxl-promax.safetensors"


def http(path, data=None, headers=None, timeout=60):
    request = urllib.request.Request(SERVER + path, data=data, headers=headers or {}, method="POST" if data is not None else "GET")
    with urllib.request.urlopen(request, timeout=timeout) as response:
        return response.read()


def alive():
    try:
        http("/system_stats", timeout=3); return True
    except Exception:
        return False


def start_server():
    if alive():
        return
    python = os.path.join(COMFY_DIR, "python_embeded", "python.exe")
    main = os.path.join(COMFY_DIR, "ComfyUI", "main.py")
    log = open(os.path.join(COMFY_DIR, "comfy_server.log"), "w")
    subprocess.Popen([python, "-s", main, "--windows-standalone-build", "--listen", "127.0.0.1", "--port", "8188"],
                     cwd=COMFY_DIR, stdout=log, stderr=subprocess.STDOUT, creationflags=0x08000000)
    for _ in range(240):
        if alive():
            return
        time.sleep(1)
    sys.exit("ComfyUI não respondeu em 4 minutos (veja comfy_server.log).")


def upload(path):
    boundary = uuid.uuid4().hex
    with open(path, "rb") as handle:
        content = handle.read()
    name = os.path.basename(path)
    body = (("--%s\r\nContent-Disposition: form-data; name=\"image\"; filename=\"%s\"\r\nContent-Type: image/png\r\n\r\n" % (boundary, name)).encode()
            + content + ("\r\n--%s\r\nContent-Disposition: form-data; name=\"overwrite\"\r\n\r\ntrue\r\n--%s--\r\n" % (boundary, boundary)).encode())
    reply = json.loads(http("/upload/image", body, {"Content-Type": "multipart/form-data; boundary=" + boundary}))
    return reply["name"]


def workflow(image, prompt, negative, strength, seed, steps, prefix, control=None, checkpoint=CHECKPOINT, cfg=6.5,
             sampler="dpmpp_2m", scheduler="karras", size=None, hires=None):
    """size=(w, h) rescales the input first; hires={"scale": s, "denoise": d} adds a second, upscaled img2img pass."""
    graph = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": checkpoint}},
        "2": {"class_type": "LoadImage", "inputs": {"image": image}},
        "3": {"class_type": "VAEEncode", "inputs": {"pixels": ["2", 0], "vae": ["1", 2]}},
        "4": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["1", 1]}},
        "5": {"class_type": "CLIPTextEncode", "inputs": {"text": negative, "clip": ["1", 1]}},
        "6": {"class_type": "KSampler", "inputs": {"model": ["1", 0], "positive": ["4", 0], "negative": ["5", 0], "latent_image": ["3", 0],
                                                   "seed": seed, "steps": steps, "cfg": cfg, "sampler_name": sampler, "scheduler": scheduler,
                                                   "denoise": strength}},
        "7": {"class_type": "VAEDecode", "inputs": {"samples": ["6", 0], "vae": ["1", 2]}},
        "8": {"class_type": "SaveImage", "inputs": {"images": ["7", 0], "filename_prefix": prefix}},
    }
    if control:
        # The reference's edges (Canny) lock walls, doorways and props in place while the painting changes everything else.
        graph["9"] = {"class_type": "Canny", "inputs": {"image": ["2", 0], "low_threshold": .08, "high_threshold": .25}}
        graph["10"] = {"class_type": "ControlNetLoader", "inputs": {"control_net_name": CONTROLNET}}
        graph["11"] = {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["10", 0], "type": "canny/lineart/anime_lineart/mlsd"}}
        graph["12"] = {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["4", 0], "negative": ["5", 0], "control_net": ["11", 0],
                                                                          "image": ["9", 0], "strength": control["strength"], "start_percent": 0.0,
                                                                          "end_percent": control["end"], "vae": ["1", 2]}}
        graph["6"]["inputs"]["positive"] = ["12", 0]
        graph["6"]["inputs"]["negative"] = ["12", 1]
    if size:
        graph["17"] = {"class_type": "ImageScale", "inputs": {"image": ["2", 0], "upscale_method": "lanczos", "width": size[0],
                                                             "height": size[1], "crop": "disabled"}}
        graph["3"]["inputs"]["pixels"] = ["17", 0]
        if control:
            graph["9"]["inputs"]["image"] = ["17", 0]
    if hires:
        # Hires fix: enlarge the first painting and repaint it lightly, so the detail is real and not just stretched pixels.
        graph["13"] = {"class_type": "ImageScaleBy", "inputs": {"image": ["7", 0], "upscale_method": "lanczos", "scale_by": hires["scale"]}}
        graph["14"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["13", 0], "vae": ["1", 2]}}
        graph["15"] = {"class_type": "KSampler", "inputs": {"model": ["1", 0], "positive": ["4", 0], "negative": ["5", 0], "latent_image": ["14", 0],
                                                            "seed": seed + 1, "steps": steps, "cfg": cfg, "sampler_name": sampler,
                                                            "scheduler": scheduler, "denoise": hires["denoise"]}}
        graph["16"] = {"class_type": "VAEDecode", "inputs": {"samples": ["15", 0], "vae": ["1", 2]}}
        graph["8"]["inputs"]["images"] = ["16", 0]
    return graph


def run(graph):
    reply = json.loads(http("/prompt", json.dumps({"prompt": graph, "client_id": uuid.uuid4().hex}).encode(), {"Content-Type": "application/json"}))
    prompt_id = reply["prompt_id"]
    for _ in range(900):
        history = json.loads(http("/history/" + prompt_id))
        if prompt_id in history:
            entry = history[prompt_id]
            if entry.get("status", {}).get("status_str") == "error":
                raise RuntimeError("ComfyUI: " + json.dumps(entry.get("status"))[:600])
            for output in entry.get("outputs", {}).values():
                for image in output.get("images", []):
                    query = urllib.parse.urlencode({"filename": image["filename"], "subfolder": image["subfolder"], "type": image["type"]})
                    return http("/view?" + query, timeout=120)
        time.sleep(1)
    raise RuntimeError("ComfyUI não terminou a imagem a tempo.")


def main():
    parser = argparse.ArgumentParser(description="Paint the Nexus room references with a local ComfyUI + SDXL.")
    parser.add_argument("--room")
    parser.add_argument("--variations", type=int, default=2)
    parser.add_argument("--strength", type=float, default=None, help="denoise 0-1 (lower keeps more of the reference)")
    parser.add_argument("--steps", type=int, default=None)
    parser.add_argument("--start", action="store_true", help="start ComfyUI headless if it is not running")
    parser.add_argument("--no-controlnet", action="store_true", help="plain image-to-image (layout drifts more)")
    parser.add_argument("--model", default=CHECKPOINT, help="checkpoint file in ComfyUI/models/checkpoints")
    parser.add_argument("--turbo", action="store_true", help="settings for a Turbo checkpoint: 8 steps, cfg 2, dpmpp_sde")
    parser.add_argument("--out-suffix", default="", help="added to the output names, to keep test batches apart")
    parser.add_argument("--cn-strength", type=float, default=.85, help="how strictly the painting follows the reference edges")
    parser.add_argument("--cn-end", type=float, default=.8, help="fraction of the steps the edges are enforced")
    parser.add_argument("--hires", action="store_true", help="paint at 1344x768, then enlarge 1.5x with a light second pass (~2016x1152)")
    parser.add_argument("--hires-denoise", type=float, default=.35)
    parser.add_argument("--upscale-from", help="instead of painting, enlarge Painted/<id><SUFFIX>.png to 2016x1152 with a light pass "
                                               "(write it as --upscale-from=-ds-2)")
    args = parser.parse_args()
    with open(CONFIG, encoding="utf-8") as handle:
        config = json.load(handle)
    rooms = [r for r in config["rooms"] if not args.room or r["id"] == args.room]
    if args.start:
        start_server()
    if not alive():
        sys.exit("ComfyUI não está rodando em %s (use --start)." % SERVER)
    os.makedirs(PAINTED, exist_ok=True)
    control = None if args.no_controlnet else {"strength": args.cn_strength, "end": args.cn_end}
    strength = args.strength if args.strength is not None else (config["strength"] if args.no_controlnet else .85)
    for room in rooms:
        source = os.path.join(PAINTED, room["id"] + args.upscale_from + ".png") if args.upscale_from else os.path.join(REFERENCES, room["id"] + ".png")
        name = upload(source)
        prompt = room["prompt"] + ", " + config["style"]
        negative = config["negative"] + (", " + room["negative"] if room.get("negative") else "")
        for n in range(1, args.variations + 1):
            steps = args.steps or (8 if args.turbo else 28)
            sampling = (args.model, 2.0 if args.turbo else 6.5, "dpmpp_sde" if args.turbo else "dpmpp_2m", "karras")
            seed = random.randint(1, 2**31 - 2)
            if args.upscale_from:
                graph = workflow(name, prompt, negative, args.strength if args.strength is not None else .3, seed, steps,
                                 "nexus_" + room["id"], None, *sampling, size=(2016, 1152))
            else:
                graph = workflow(name, prompt, negative, strength, seed, steps, "nexus_" + room["id"], control, *sampling,
                                 size=(1344, 768) if args.hires else None,
                                 hires={"scale": 1.5, "denoise": args.hires_denoise} if args.hires else None)
            png = run(graph)
            out = os.path.join(PAINTED, "%s%s-%d.png" % (room["id"], args.out_suffix, n))
            with open(out, "wb") as handle:
                handle.write(png)
            print("ok", os.path.relpath(out, ROOT), flush=True)


if __name__ == "__main__":
    main()
