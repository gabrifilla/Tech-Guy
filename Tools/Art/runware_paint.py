"""
Etapa 5N (14/11/2026): paints the Nexus room references with Runware (image-to-image).

The API key is read from the RUNWARE_API_KEY environment variable and is never printed or written anywhere.
For each room in nexus_rooms.json it uploads Assets/_Project/Art/Nexus/References/<id>.png, asks Runware to paint
over it keeping the layout and perspective, and saves the result to Assets/_Project/Art/Nexus/Painted/<id>-<n>.png.

Usage (PowerShell):
    $env:RUNWARE_API_KEY = "..."      # set it yourself; do not paste it into chats
    python Tools/Art/runware_paint.py                     # all rooms, 2 variations each
    python Tools/Art/runware_paint.py --room oficina-ico --variations 3 --strength 0.7
    python Tools/Art/runware_paint.py --dry-run           # shows what would be sent, sends nothing

Docs: https://runware.ai/docs/image-inference/image-to-image
"""
import argparse
import base64
import json
import os
import sys
import urllib.error
import urllib.request
import uuid

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
REFERENCES = os.path.join(ROOT, "Assets", "_Project", "Art", "Nexus", "References")
PAINTED = os.path.join(ROOT, "Assets", "_Project", "Art", "Nexus", "Painted")
CONFIG = os.path.join(os.path.dirname(os.path.abspath(__file__)), "nexus_rooms.json")
ENDPOINT = "https://api.runware.ai/v1"


def call(tasks, key):
    request = urllib.request.Request(ENDPOINT, data=json.dumps(tasks).encode("utf-8"), method="POST",
                                     headers={"Authorization": "Bearer " + key, "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=180) as response:
            body = json.loads(response.read().decode("utf-8"))
    except urllib.error.HTTPError as error:
        raise RuntimeError("Runware HTTP %d: %s" % (error.code, error.read().decode("utf-8", "replace")[:800]))
    if body.get("errors"):
        raise RuntimeError("Runware error: " + json.dumps(body["errors"])[:500])
    return body.get("data", [])


def upload(path, key):
    with open(path, "rb") as handle:
        data_uri = "data:image/png;base64," + base64.b64encode(handle.read()).decode("ascii")
    data = call([{"taskType": "imageUpload", "taskUUID": str(uuid.uuid4()), "image": data_uri}], key)
    return data[0]["imageUUID"]


def paint(seed_uuid, prompt, negative, config, args, key):
    task = {
        "taskType": "imageInference", "taskUUID": str(uuid.uuid4()), "model": args.model,
        "positivePrompt": prompt, "negativePrompt": negative, "seedImage": seed_uuid,
        "strength": args.strength if args.strength is not None else config["strength"],
        "width": config["width"], "height": config["height"], "numberResults": 1, "outputFormat": "PNG",
    }
    if args.steps:
        task["steps"] = args.steps
    data = call([task], key)
    return data[0]["imageURL"]


def main():
    parser = argparse.ArgumentParser(description="Paint the Nexus room references with Runware.")
    parser.add_argument("--room", help="only this room id (default: all)")
    parser.add_argument("--variations", type=int, default=2)
    parser.add_argument("--strength", type=float, default=None, help="override the config strength (0-1)")
    parser.add_argument("--model", default="runware:101@1", help="Runware model AIR id")
    parser.add_argument("--steps", type=int, default=None)
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()

    with open(CONFIG, encoding="utf-8") as handle:
        config = json.load(handle)
    rooms = [r for r in config["rooms"] if not args.room or r["id"] == args.room]
    if not rooms:
        sys.exit("Sala desconhecida: " + str(args.room))

    key = os.environ.get("RUNWARE_API_KEY", "")
    if not key and sys.platform == "win32":
        # A user-level variable set after this app started is only in the registry; read it there (never printed).
        try:
            import winreg
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment") as env:
                key = winreg.QueryValueEx(env, "RUNWARE_API_KEY")[0]
        except OSError:
            key = ""
    if not key and not args.dry_run:
        sys.exit("Defina a variável de ambiente RUNWARE_API_KEY antes (não cole a chave em chats).")
    os.makedirs(PAINTED, exist_ok=True)

    for room in rooms:
        reference = os.path.join(REFERENCES, room["id"] + ".png")
        if not os.path.exists(reference):
            print("sem referência:", reference); continue
        prompt = room["prompt"] + ", " + config["style"]
        if args.dry_run:
            print("[dry-run]", room["id"], "<-", os.path.relpath(reference, ROOT)); print("  prompt:", prompt[:160], "..."); continue
        seed = upload(reference, key)
        for n in range(1, args.variations + 1):
            url = paint(seed, prompt, config["negative"], config, args, key)
            out = os.path.join(PAINTED, "%s-%d.png" % (room["id"], n))
            urllib.request.urlretrieve(url, out)
            print("ok", os.path.relpath(out, ROOT))


if __name__ == "__main__":
    main()
