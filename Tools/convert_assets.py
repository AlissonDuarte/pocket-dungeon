import bpy
import json
import pathlib
import sys

source = pathlib.Path(sys.argv[sys.argv.index("--") + 1])
root = pathlib.Path(__file__).resolve().parents[1] / "Assets/Resources/Pocket"
data = json.loads((root / "Atlas.json").read_text(encoding="utf-8"))
models = {"res://assets/models/guardian.glb", "res://assets/models/book.glb",
          "res://assets/models/crown.glb", "res://assets/dungeon/chest.gltf",
          "res://assets/dungeon/torch_lit.gltf"}
def collect(item):
    if isinstance(item, str) and item.startswith("res://assets/") and item.endswith((".gltf",".glb")):
        models.add(item)
    elif isinstance(item, list):
        for value in item: collect(value)
    elif isinstance(item, dict):
        for value in item.values(): collect(value)
collect(data)
for path in (source/"assets/dungeon").glob("wall*.gltf"):
    models.add("res://assets/dungeon/"+path.name)
failures = []
for model in sorted(models):
    relative = pathlib.Path(model.removeprefix("res://assets/"))
    path = source/"assets"/relative
    target = (root/"Models"/relative).with_suffix(".fbx")
    if target.exists(): continue
    if not path.exists():
        failures.append(model)
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path))
    for obj in list(bpy.data.objects):
        if "icosphere" in obj.name.lower() or any("gltf_not_exported" in c.name.lower() for c in obj.users_collection):
            bpy.data.objects.remove(obj, do_unlink=True)
    target.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(target), object_types={"ARMATURE","MESH","EMPTY"},
        apply_unit_scale=True, add_leaf_bones=False, path_mode="COPY", embed_textures=True,
        bake_anim=relative.parts[0] in {"models","skeletons","swamp","worlds"},
        bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True)
print("MISSING_MODELS:",failures)
