using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    /// <summary>Variacao do kit de set dressing por bioma: a mesma rocha/tufo, so cor e cobertura mudam.</summary>
    public sealed class KitPreset
    {
        public string name;
        public Color coverColor;
        public float coverAmount;
        public float coverSharpness = 5f;
        public Color coverEmission = Color.black;
        public float lift = .15f;
        public float smoothness = .15f;

        public static KitPreset For(int book) => book switch
        {
            // Floresta: musgo verde-oliva por cima das pedras e restos.
            5 => new KitPreset { name = "Floresta", coverColor = new Color(.27f, .36f, .20f), coverAmount = .38f, coverSharpness = 3.5f, lift = .22f },
            // Pantano: limo verde-musgo umido por cima de tocos e pedras.
            1 => new KitPreset { name = "Pantano", coverColor = new Color(.22f, .30f, .16f), coverAmount = .34f, coverSharpness = 3.2f, lift = .18f, smoothness = .32f },
            // Gelo: neve acumulada no topo de pinheiros, rochas e ruinas.
            4 => new KitPreset { name = "Gelo", coverColor = new Color(.86f, .91f, .97f), coverAmount = .46f, coverSharpness = 3.0f, lift = .25f, smoothness = .3f },
            // Areias: poeira dourada assentada no topo de pedras, colunas e ossos.
            3 => new KitPreset { name = "Areias", coverColor = new Color(.84f, .66f, .40f), coverAmount = .42f, coverSharpness = 2.8f, lift = .24f, smoothness = .08f },
            // Vulcao: cinza vulcanica cinza-escura assentada no topo de rochas e troncos carbonizados.
            6 => new KitPreset { name = "Vulcao", coverColor = new Color(.46f, .42f, .39f), coverAmount = .44f, coverSharpness = 2.6f, lift = .3f, smoothness = .05f },
            // Torre: poeira arcana lilas-acinzentada sobre estantes, livros e blocos.
            7 => new KitPreset { name = "Torre", coverColor = new Color(.58f, .54f, .66f), coverAmount = .22f, coverSharpness = 3.2f, lift = .2f, smoothness = .12f },
            // Minas: po de carvao e terra escura assentado nas pedras, caixotes e sucata.
            2 => new KitPreset { name = "Minas", coverColor = new Color(.30f, .26f, .22f), coverAmount = .3f, coverSharpness = 3f, lift = .2f, smoothness = .1f },
            _ => null
        };
    }

    public enum KitPart { Rocha, Vegetacao, Resto }

    public sealed partial class PocketGame
    {
        readonly Dictionary<(Material, KitPart, int), Material> kitMaterials = new();
        Shader kitShader;

        /// <summary>
        /// Troca os materiais do objeto pelo KitCamaleao do livro atual. A tinta muda o matiz sem escurecer;
        /// pedras e restos recebem cobertura por cima, vegetacao so a tinta (e um pouco mais de brilho).
        /// </summary>
        void ApplyKitCamaleao(GameObject go, KitPart part, Color? tint = null, float tintAmount = .55f)
        {
            var preset = KitPreset.For(selectedBook);
            if (!go || preset == null) return;
            if (!kitShader) kitShader = Resources.Load<Shader>("Pocket/KitCamaleao");
            if (!kitShader || !kitShader.isSupported) return;
            int tintKey = tint.HasValue ? tint.Value.GetHashCode() : 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    var src = shared[i];
                    if (!src) continue;
                    if (src.IsKeywordEnabled("_EMISSION") && src.HasProperty("_EmissionColor") && src.GetColor("_EmissionColor").maxColorComponent > .05f)
                        continue; // brilhos (cogumelos, velas) ficam com o material proprio
                    var key = (src, part, tintKey);
                    if (!kitMaterials.TryGetValue(key, out var mat))
                    {
                        mat = new Material(kitShader) { name = $"Kit {preset.name} {part} {src.name}" };
                        var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                        if (!tex && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
                        if (tex) mat.SetTexture("_BaseMap", tex);
                        if (src.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                        if (src.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                        else if (src.HasProperty("_Color")) mat.SetColor("_BaseColor", src.GetColor("_Color"));
                        bool clip = (src.HasProperty("_AlphaClip") && src.GetFloat("_AlphaClip") > .5f) || src.IsKeywordEnabled("_ALPHATEST_ON");
                        mat.SetFloat("_AlphaClip", clip ? 1 : 0);
                        if (src.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", src.GetFloat("_Cutoff"));
                        mat.SetColor("_Tint", tint ?? Color.white);
                        mat.SetFloat("_TintAmount", tint.HasValue ? tintAmount : 0);
                        mat.SetFloat("_Lift", part == KitPart.Vegetacao ? preset.lift + .15f : preset.lift);
                        mat.SetColor("_CoverColor", preset.coverColor);
                        mat.SetFloat("_CoverAmount", part == KitPart.Vegetacao ? 0 : preset.coverAmount);
                        mat.SetFloat("_CoverSharpness", preset.coverSharpness);
                        mat.SetColor("_CoverEmission", preset.coverEmission);
                        mat.SetFloat("_Smoothness", preset.smoothness);
                        mat.SetFloat("_FoliageUp", part == KitPart.Vegetacao ? .7f : 0);
                        kitMaterials[key] = mat;
                    }
                    shared[i] = mat;
                }
                r.sharedMaterials = shared;
                r.SetPropertyBlock(null);
            }
        }
    }
}
