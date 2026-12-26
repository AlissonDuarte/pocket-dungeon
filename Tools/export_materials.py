import base64, hashlib, json, pathlib, struct, sys

source=pathlib.Path(sys.argv[1])/"assets"
root=pathlib.Path(__file__).resolve().parents[1]/"Assets/Resources/Pocket"
target=root/"Palettes"
target.mkdir(exist_ok=True)
models=[]
for path in (root/"Models").rglob("*.fbx"):
    key=path.relative_to(root/"Models").with_suffix("").as_posix()
    file=source/(key+".glb")
    if file.exists():
        raw=file.read_bytes()
        size,=struct.unpack_from("<I",raw,12)
        doc=json.loads(raw[20:20+size])
        binary=raw[28+size:]
    else:
        file=source/(key+".gltf")
        if not file.exists():continue
        doc=json.loads(file.read_text(encoding="utf-8"))
        binary=None
    mats=[]
    for mat in doc.get("materials",[]):
        pbr=mat.get("pbrMetallicRoughness",{})
        factor=pbr.get("baseColorFactor",[1,1,1,1])
        row=dict(name=mat.get("name","Material"),r=factor[0],g=factor[1],b=factor[2],a=factor[3],
                 smoothness=1-pbr.get("roughnessFactor",.78))
        if "baseColorTexture" in pbr:
            image=doc["images"][doc["textures"][pbr["baseColorTexture"]["index"]]["source"]]
            mime=image.get("mimeType","")
            if "bufferView" in image and binary is not None:
                view=doc["bufferViews"][image["bufferView"]]
                at=view.get("byteOffset",0)
                payload=binary[at:at+view["byteLength"]]
            else:
                uri=image["uri"]
                if uri.startswith("data:"):payload=base64.b64decode(uri.split(",",1)[1])
                else:
                    from urllib.parse import unquote
                    payload=(file.parent/unquote(uri)).read_bytes()
            ext=".jpg" if mime=="image/jpeg" or payload.startswith(b"\xff\xd8") else ".png"
            name=hashlib.sha256(payload).hexdigest()[:16]
            (target/(name+ext)).write_bytes(payload)
            row["texture"]=name
        mats.append(row)
    if mats:models.append(dict(key=key,materials=mats))
(root/"ModelSurfaces.json").write_text(json.dumps(dict(models=models),ensure_ascii=False),encoding="utf-8")
print("Model palettes",len(models),"textures",len(list(target.iterdir())))
