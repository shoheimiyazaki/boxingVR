"""Prepare the stage assets (CC0) for the game: ambientCG colour textures -> 512 px PNG, Kenney OBJ models -> flat-coloured OBJ/MTL.

Usage (repository root, after unzipping the downloads into assets-src/stage/x/<zip name>/):
    py -3 tools/stage-assets/prepare.py

Why the models are rebaked: Kenney's newer kits colour every face by UV-mapping one palette image (Textures/colormap.png).
The engine's OBJ loader (Aigis.Render.ObjModel) maps no UVs and reads one diffuse colour per material, so the faces would
all come out white. The palette is flat colour cells, so sampling the palette at each face's UV centroid gives the face its
exact colour; faces are then grouped by colour into one material each (usemtl c_rrggbb, Kd from the palette).
The geometry (positions, normals, faces) is written back unchanged; texture coordinates are dropped.
"""

from __future__ import annotations

import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "assets-src" / "stage" / "x"
TEXTURES = ROOT / "games" / "MiniRing" / "Assets" / "Textures"
MODELS = ROOT / "games" / "MiniRing" / "Assets" / "Stage"
TEXTURE_SIZE = 512  # every layer of the engine's SurfaceTextureSet has the same size (the room's textures are 512 px)

# ambientCG id -> what it dresses (docs/plans/STAGES_PLAN.md §2, the building under construction)
TEXTURE_IDS = ["Concrete034", "Metal063", "Planks037A", "Asphalt031", "Facade021A", "Facade024A", "Facade025A", "Gravel023"]

# (kit, model) -> the name the game embeds. Kept to what the building stage uses (scenery only, no collision).
MODEL_IDS = {
    ("modular-buildings", "building-sample-tower-a"): "tower-a",
    ("modular-buildings", "building-sample-tower-b"): "tower-b",
    ("modular-buildings", "building-sample-tower-c"): "tower-c",
    ("modular-buildings", "building-sample-tower-d"): "tower-d",
    ("city-kit-industrial", "chimney-large"): "chimney-large",
    ("city-kit-industrial", "water-tower"): "water-tower",
    ("city-kit-industrial", "detail-tank-large"): "tank-large",
    ("city-kit-industrial", "building-c"): "factory-c",
    ("city-kit-industrial", "building-h"): "factory-h",
    ("city-kit-industrial", "shipping-container-a"): "container-a",
    ("city-kit-industrial", "shipping-container-b"): "container-b",
    ("city-kit-roads", "construction-barrier"): "barrier",
    ("city-kit-roads", "construction-cone"): "cone",
    ("city-kit-roads", "construction-light"): "work-light",
    ("city-kit-roads", "construction-fence"): "fence",
    ("city-kit-roads", "dumpster"): "dumpster",
    ("city-kit-roads", "light-square"): "street-light",
    ("city-kit-roads", "road-straight"): "road",
    ("train-kit", "train-electric-city-a"): "train-city-a",  # S2 station: the commuter car (nose) and its middle car
    ("train-kit", "train-electric-city-c"): "train-city-c",
}


def prepare_texture(asset_id: str) -> None:
    folder = SOURCE / f"{asset_id}_1K-PNG"
    colour = folder / f"{asset_id}_1K-PNG_Color.png"
    if not colour.exists():  # a 1K-JPG download is fine too (the same colour picture)
        folder = SOURCE / f"{asset_id}_1K-JPG"
        colour = folder / f"{asset_id}_1K-JPG_Color.jpg"
    if not colour.exists():
        raise FileNotFoundError(f"{colour} is missing: unzip {asset_id}_1K-PNG.zip into {folder}")
    image = Image.open(colour).convert("RGB").resize((TEXTURE_SIZE, TEXTURE_SIZE), Image.LANCZOS)
    image.save(TEXTURES / f"{asset_id}.png", optimize=True)


def bake_model(kit: str, model: str, name: str) -> None:
    folder = SOURCE / f"kenney_{kit}" / "Models" / "OBJ format"
    obj_path = folder / f"{model}.obj"
    palette_path = folder / "Textures" / "colormap.png"
    if not obj_path.exists() or not palette_path.exists():
        raise FileNotFoundError(f"{obj_path} or its palette is missing: unzip kenney_{kit}.zip into {SOURCE / ('kenney_' + kit)}")
    palette = Image.open(palette_path).convert("RGB")
    width, height = palette.size

    positions: list[str] = []
    normals: list[str] = []
    uvs: list[tuple[float, float]] = []
    faces_by_colour: dict[tuple[int, int, int], list[str]] = {}
    for line_number, line in enumerate(obj_path.read_text(encoding="utf-8").splitlines(), start=1):
        tokens = line.split()
        if not tokens:
            continue
        if tokens[0] == "v":
            positions.append(line)
        elif tokens[0] == "vn":
            normals.append(line)
        elif tokens[0] == "vt":
            uvs.append((float(tokens[1]), float(tokens[2])))
        elif tokens[0] == "f":
            corners = [t.split("/") for t in tokens[1:]]
            if any(len(c) < 2 or not c[1] for c in corners):
                raise ValueError(f"{obj_path}:{line_number}: a face corner without a texture coordinate")
            u = sum(uvs[int(c[1]) - 1][0] for c in corners) / len(corners)
            v = sum(uvs[int(c[1]) - 1][1] for c in corners) / len(corners)
            x = min(width - 1, max(0, int((u % 1.0) * width)))
            y = min(height - 1, max(0, int((1.0 - (v % 1.0)) * height)))  # OBJ's v runs up, the image's rows run down
            colour = palette.getpixel((x, y))
            face = "f " + " ".join(f"{c[0]}//{c[2]}" if len(c) > 2 and c[2] else c[0] for c in corners)
            faces_by_colour.setdefault(colour, []).append(face)

    lines = [f"# {name}: Kenney ({kit}/{model}.obj, CC0), palette colours baked per face by tools/stage-assets/prepare.py", f"mtllib {name}.mtl"]
    lines += positions + normals
    mtl = [f"# {name}: Kd from Kenney's colormap.png (CC0)"]
    for (r, g, b), faces in sorted(faces_by_colour.items()):
        material = f"c_{r:02x}{g:02x}{b:02x}"
        lines.append(f"usemtl {material}")
        lines += faces
        mtl += [f"newmtl {material}", f"Kd {r / 255:.4f} {g / 255:.4f} {b / 255:.4f}"]
    (MODELS / f"{name}.obj").write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
    (MODELS / f"{name}.mtl").write_text("\n".join(mtl) + "\n", encoding="utf-8", newline="\n")


def main() -> int:
    TEXTURES.mkdir(parents=True, exist_ok=True)
    MODELS.mkdir(parents=True, exist_ok=True)
    for asset_id in TEXTURE_IDS:
        prepare_texture(asset_id)
    for (kit, model), name in MODEL_IDS.items():
        bake_model(kit, model, name)
    print(f"{len(TEXTURE_IDS)} textures -> {TEXTURES}, {len(MODEL_IDS)} models -> {MODELS}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
