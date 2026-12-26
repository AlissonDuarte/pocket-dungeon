using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        [Serializable] sealed class SurfaceCatalog { public ModelPalette[] models; }
        [Serializable] sealed class ModelPalette { public string key; public ModelSurface[] materials; }
        [Serializable] sealed class ModelSurface
        {
            public string name,texture;
            public float r,g,b,a,smoothness;
        }
        Dictionary<string,ModelPalette> palettes;
        readonly Dictionary<string,Material> modelMaterials=new();

        void ApplyModelSurfaces(string key,Renderer[] renderers)
        {
            if(palettes==null)
            {
                var data=Resources.Load<TextAsset>("Pocket/ModelSurfaces");
                palettes=data?JsonUtility.FromJson<SurfaceCatalog>(data.text).models.ToDictionary(p=>p.key):new();
            }
            if(!palettes.TryGetValue(key,out var palette))return;
            foreach(var renderer in renderers)
            {
                if(renderer is SkinnedMeshRenderer skinned)skinned.updateWhenOffscreen=true;
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    string materialName=slots[i]?slots[i].name:"";
                    var slot=Array.Find(palette.materials,x=>string.Equals(x.name,materialName,StringComparison.OrdinalIgnoreCase))
                        ??(palette.materials.Length==1?palette.materials[0]:null);
                    if(slot==null)continue;
                    string id=key+"/"+slot.name;
                    if(!modelMaterials.TryGetValue(id,out var material))
                    {
                        material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        material.color=new Color(slot.r,slot.g,slot.b,slot.a).gamma;
                        material.SetFloat("_Smoothness",Mathf.Min(.50f,slot.smoothness));
                        if(!string.IsNullOrEmpty(slot.texture))
                            material.mainTexture=Resources.Load<Texture2D>("Pocket/Palettes/"+slot.texture);
                        modelMaterials[id]=material;
                    }
                    slots[i]=material;
                }
                renderer.sharedMaterials=slots;
            }
        }
    }
}
