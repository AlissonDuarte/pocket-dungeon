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

        static (string tex, bool clip) PolytopeSlot(string matName)
        {
            string n = (matName ?? "").ToLowerInvariant();
            if (n.Contains("mushroom")) return ("PT_Mushrooms_01", false);
            if (n.Contains("rock")) return ("PT_Rocks_01", false);
            if (n.Contains("pine") && n.Contains("leav")) return ("PT_Pine_Tree_01", true);
            if (n.Contains("fruit") && n.Contains("foliage")) return ("PT_Fruit_Tree_Leaves_01", true);
            if (n.Contains("leav")) return ("PT_Generic_Tree_Leaves_01", true);
            if (n.Contains("grass")) return ("PT_Grass_01", true);
            if (n.Contains("poppy")) return ("PT_Poppy_01", true);
            return ("PT_Tree_Trunk_01", false);
        }

        void ApplyModelSurfaces(string key,Renderer[] renderers)
        {
            if (key.StartsWith("polytope/", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var renderer in renderers)
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string matName = slots[i] ? slots[i].name : "";
                        var (texName, clip) = PolytopeSlot(matName);
                        string id = "polytope/" + texName + (clip ? "_clip" : "");
                        if (!modelMaterials.TryGetValue(id, out var mat))
                        {
                            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                            mat.color = Color.white;
                            mat.SetFloat("_Smoothness", 0.16f);
                            var tex = Resources.Load<Texture2D>("Pocket/Palettes/" + texName);
                            if (tex) mat.SetTexture("_BaseMap", tex);
                            if (clip)
                            {
                                mat.SetFloat("_AlphaClip", 1f);
                                mat.SetFloat("_Cutoff", 0.42f);
                                mat.SetFloat("_Cull", 0f);
                                mat.EnableKeyword("_ALPHATEST_ON");
                                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                            }
                            mat.enableInstancing = true;
                            modelMaterials[id] = mat;
                        }
                        slots[i] = mat;
                    }
                    renderer.sharedMaterials = slots;
                }
                return;
            }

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
                            material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Pocket/Palettes/"+slot.texture));
                        material.enableInstancing=true;
                        modelMaterials[id]=material;
                    }
                    slots[i]=material;
                }
                renderer.sharedMaterials=slots;
            }
        }
    }
}
