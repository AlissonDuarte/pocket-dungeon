#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PocketDungeon.Art
{
    /// <summary>
    /// Configura importação PBR (NormalMap / Linear Mask) e cria os 16 materiais URP/Lit
    /// a partir das texturas entregues em Assets/Art/Textures/.
    /// </summary>
    public static class BookMaterialBuilder
    {
        private const string TexturesFolder = "Assets/Art/Textures";
        private const string MaterialsFolder = "Assets/Resources/Pocket/Surfaces";

        private static readonly (string prefix, float smoothness, float normalScale, float emissionIntensity)[] MaterialSpecs =
        {
            ("L01_cripta_piso_laje",      0.38f, 1.00f, 0.00f),
            ("L01_cripta_acido_fosso",    0.85f, 0.85f, 1.15f),
            ("L02_pantano_turfa_musgo",   0.45f, 1.00f, 0.00f),
            ("L02_pantano_lama_tabuas",   0.68f, 1.10f, 0.00f),
            ("L03_minas_rocha_cascalho",  0.42f, 1.15f, 0.00f),
            ("L03_minas_parede_veio",     0.55f, 1.20f, 1.35f),
            ("L04_areias_arenito_templo", 0.34f, 1.05f, 0.00f),
            ("L04_areias_duna_ondulada",  0.30f, 0.80f, 0.00f),
            ("L05_gelo_neve_compacta",    0.52f, 0.75f, 0.00f),
            ("L05_gelo_lago_rachado",     0.92f, 1.00f, 0.00f),
            ("L06_floresta_solo_humus",   0.40f, 1.10f, 0.00f),
            ("L06_floresta_pedra_musgo",  0.38f, 1.10f, 0.00f),
            ("L07_vulcao_basalto_brasas", 0.45f, 1.20f, 1.65f),
            ("L07_vulcao_lava_crosta",    0.60f, 0.90f, 2.10f),
            ("L08_torre_marmore_astral",  0.76f, 0.90f, 1.25f),
            ("L08_torre_madeira_mogno",   0.64f, 0.85f, 0.00f),
        };

        [MenuItem("PocketDungeon/Art/Build All 16 URP Materials")]
        public static void BuildAllMaterials()
        {
            if (!Directory.Exists(TexturesFolder))
            {
                Debug.LogError($"[BookMaterialBuilder] Copie as texturas de PocketDungeonUnity_arte/texturas/ para {TexturesFolder} primeiro.");
                return;
            }
            if (!Directory.Exists(MaterialsFolder)) Directory.CreateDirectory(MaterialsFolder);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[BookMaterialBuilder] Shader 'Universal Render Pipeline/Lit' não encontrado.");
                return;
            }

            int created = 0;
            foreach (var spec in MaterialSpecs)
            {
                string albedoPath = $"{TexturesFolder}/{spec.prefix}_albedo.png";
                string normalPath = $"{TexturesFolder}/{spec.prefix}_normal.png";
                string maskPath   = $"{TexturesFolder}/{spec.prefix}_mask.png";
                string emisPath   = $"{TexturesFolder}/{spec.prefix}_emission.png";

                ConfigureImporter(albedoPath, isNormal: false, sRGB: true);
                ConfigureImporter(normalPath, isNormal: true,  sRGB: false);
                ConfigureImporter(maskPath,   isNormal: false, sRGB: false);
                if (File.Exists(emisPath)) ConfigureImporter(emisPath, isNormal: false, sRGB: true);

                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                var mask   = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
                var emis   = AssetDatabase.LoadAssetAtPath<Texture2D>(emisPath);

                if (albedo == null) continue;

                string matPath = $"{MaterialsFolder}/M_{spec.prefix}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                bool lavaCrust = spec.prefix == "L07_vulcao_lava_crosta";
                mat.SetTexture("_BaseMap", albedo);
                mat.SetColor("_BaseColor", lavaCrust ? new Color(1f, 0.62f, 0.24f) : Color.white);

                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", spec.normalScale);
                    mat.EnableKeyword("_NORMALMAP");
                }

                if (mask != null)
                {
                    // Mask: R=Metallic, G=AO, B=Height, A=Smoothness (compatível com URP Lit MetallicGlossMap + OcclusionMap)
                    mat.SetTexture("_MetallicGlossMap", mask);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Smoothness", spec.smoothness);
                    mat.SetTexture("_OcclusionMap", mask);
                    mat.SetFloat("_OcclusionStrength", 0.65f);
                }

                if (emis != null && spec.emissionIntensity > 0f)
                {
                    mat.SetTexture("_EmissionMap", emis);
                    Color emisTint = lavaCrust ? new Color(1f, 0.38f, 0.08f) * 0.85f : Color.white * spec.emissionIntensity;
                    mat.SetColor("_EmissionColor", emisTint);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }

                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                created++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BookMaterialBuilder] {created} materiais URP/Lit criados/atualizados em {MaterialsFolder}/");
        }

        private static void ConfigureImporter(string assetPath, bool isNormal, bool sRGB)
        {
            if (!File.Exists(assetPath)) return;
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;

            bool dirty = false;
            var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != targetType) { imp.textureType = targetType; dirty = true; }
            if (!isNormal && imp.sRGBTexture != sRGB) { imp.sRGBTexture = sRGB; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (imp.anisoLevel != 4) { imp.anisoLevel = 4; dirty = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }

            if (dirty) imp.SaveAndReimport();
        }
    }
}
#endif
