import bpy, pathlib, sys
args = sys.argv[sys.argv.index("--") + 1:]
source = pathlib.Path(args[0])
root = pathlib.Path(__file__).resolve().parents[1] / "Assets/Resources/Pocket"
for rel in args[1:]:
    relative = pathlib.Path(rel)
    path = source/"assets"/relative
    target = (root/"Models"/relative).with_suffix(".fbx")
    if target.exists() or not path.exists():
        print("SKIP", rel); continue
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
    print("OK", rel)
