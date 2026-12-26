using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

namespace PocketDungeon.Art
{
    /// <summary>
    /// Presets calibrados v3 dos 8 livros do Pocket Dungeon (Fog aproximado para câmera 3/4 + Bloom calibrado).
    /// </summary>
    public static class BookArtPresets
    {
        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : Color.white;
        }

        public static void PopulatePreset(BookArtProfile p, int bookIndex)
        {
            p.bookIndex = Mathf.Clamp(bookIndex, 1, 8);
            p.tileSize = 4f;
            p.fogEnabled = true;

            switch (p.bookIndex)
            {
                case 1: // Cripta do Aprendiz
                    p.bookId = "cripta";
                    p.displayName = "Livro 1 — Cripta do Aprendiz";
                    p.sunColor = Hex("#FFE8CC"); p.sunIntensity = 1.15f; p.sunEuler = new Vector3(52f, -35f, 0f); p.shadowStrength = 0.78f;
                    p.ambientSky = Hex("#7B75A8"); p.ambientEquator = Hex("#4E476B"); p.ambientGround = Hex("#262133");
                    p.cameraBackground = Hex("#17131F");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#272136"); p.fogStart = 16f; p.fogEnd = 48f;
                    p.bloomThreshold = 0.90f; p.bloomIntensity = 0.55f; p.bloomScatter = 0.66f;
                    p.vignetteIntensity = 0.24f; p.vignetteSmoothness = 0.45f; p.vignetteColor = Hex("#0E0B14");
                    p.postExposure = 0.10f; p.contrast = 8f; p.saturation = 6f;
                    p.splitToningShadows = Hex("#2F284A"); p.splitToningHighlights = Hex("#FFE9CC");
                    p.primaryTexturePrefix = "L01_cripta_piso_laje"; p.secondaryTexturePrefix = "L01_cripta_acido_fosso";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 1.15f;
                    break;

                case 2: // Pântano Podre
                    p.bookId = "pantano";
                    p.displayName = "Livro 2 — Pântano Podre";
                    p.sunColor = Hex("#F6CF91"); p.sunIntensity = 0.77f; p.sunEuler = new Vector3(34f, -33f, 0f); p.shadowStrength = 0.72f;
                    p.ambientSky = Hex("#566F60"); p.ambientEquator = Hex("#414D39"); p.ambientGround = Hex("#1C261D");
                    p.cameraBackground = Hex("#22332A");
                    p.fogMode = FogMode.ExponentialSquared; p.fogColor = Hex("#345243"); p.fogDensity = 0.033f;
                    p.bloomThreshold = 0.80f; p.bloomIntensity = 0.72f; p.bloomScatter = 0.72f;
                    p.vignetteIntensity = 0.28f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#0C1A16");
                    p.postExposure = -0.12f; p.contrast = 15f; p.saturation = -6f;
                    p.splitToningShadows = Hex("#1C3338"); p.splitToningHighlights = Hex("#F2D29B");
                    p.primaryTexturePrefix = "L02_pantano_turfa_musgo"; p.secondaryTexturePrefix = "L02_pantano_lama_tabuas";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 3: // Minas Desabando
                    p.bookId = "minas";
                    p.displayName = "Livro 3 — Minas Desabando";
                    p.sunColor = Hex("#FFD39E"); p.sunIntensity = 0.85f; p.sunEuler = new Vector3(58f, -40f, 0f); p.shadowStrength = 0.85f;
                    p.ambientSky = Hex("#4A566B"); p.ambientEquator = Hex("#38322E"); p.ambientGround = Hex("#1A1512");
                    p.cameraBackground = Hex("#141110");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#241C19"); p.fogStart = 14f; p.fogEnd = 42f;
                    p.bloomThreshold = 0.82f; p.bloomIntensity = 0.75f; p.bloomScatter = 0.68f;
                    p.vignetteIntensity = 0.32f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#0D0A09");
                    p.postExposure = 0.15f; p.contrast = 14f; p.saturation = 4f;
                    p.splitToningShadows = Hex("#1E2633"); p.splitToningHighlights = Hex("#FFCA8A");
                    p.primaryTexturePrefix = "L03_minas_rocha_cascalho"; p.secondaryTexturePrefix = "L03_minas_parede_veio";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 1.35f;
                    break;

                case 4: // Templo das Areias
                    p.bookId = "areias";
                    p.displayName = "Livro 4 — Templo das Areias";
                    p.sunColor = Hex("#FFDFAA"); p.sunIntensity = 1.25f; p.sunEuler = new Vector3(36f, -50f, 0f); p.shadowStrength = 0.82f;
                    p.ambientSky = Hex("#6E7B9E"); p.ambientEquator = Hex("#A67C58"); p.ambientGround = Hex("#4A3326");
                    p.cameraBackground = Hex("#2E2330");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#C99A63"); p.fogStart = 18f; p.fogEnd = 54f;
                    p.bloomThreshold = 0.95f; p.bloomIntensity = 0.45f; p.bloomScatter = 0.62f;
                    p.vignetteIntensity = 0.22f; p.vignetteSmoothness = 0.45f; p.vignetteColor = Hex("#2B1B12");
                    p.postExposure = -0.05f; p.contrast = 12f; p.saturation = 6f;
                    p.splitToningShadows = Hex("#422E47"); p.splitToningHighlights = Hex("#FFE1AD");
                    p.primaryTexturePrefix = "L04_areias_arenito_templo"; p.secondaryTexturePrefix = "L04_areias_duna_ondulada";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 5: // Fortaleza de Gelo
                    p.bookId = "gelo";
                    p.displayName = "Livro 5 — Fortaleza de Gelo";
                    p.sunColor = Hex("#D6ECFF"); p.sunIntensity = 1.05f; p.sunEuler = new Vector3(42f, -30f, 0f); p.shadowStrength = 0.75f;
                    p.ambientSky = Hex("#8EB3D9"); p.ambientEquator = Hex("#5C7B9E"); p.ambientGround = Hex("#2B3B52");
                    p.cameraBackground = Hex("#1C2A3B");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#8BAAD0"); p.fogStart = 15f; p.fogEnd = 46f;
                    p.bloomThreshold = 0.92f; p.bloomIntensity = 0.52f; p.bloomScatter = 0.66f;
                    p.vignetteIntensity = 0.24f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#162436");
                    p.postExposure = -0.08f; p.contrast = 10f; p.saturation = 4f;
                    p.splitToningShadows = Hex("#233A5C"); p.splitToningHighlights = Hex("#E8F4FF");
                    p.primaryTexturePrefix = "L05_gelo_neve_compacta"; p.secondaryTexturePrefix = "L05_gelo_lago_rachado";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 6: // Floresta Assombrada (v3: luar legível + neblina densa + bloom de fungos)
                    p.bookId = "floresta";
                    p.displayName = "Livro 6 — Floresta Assombrada";
                    p.sunColor = Hex("#9BC2F5"); p.sunIntensity = 0.88f; p.sunEuler = new Vector3(46f, 35f, 0f); p.shadowStrength = 0.78f;
                    p.ambientSky = Hex("#3D547A"); p.ambientEquator = Hex("#2B3B54"); p.ambientGround = Hex("#182230");
                    p.cameraBackground = Hex("#0E1522");
                    p.fogMode = FogMode.ExponentialSquared; p.fogColor = Hex("#182840"); p.fogDensity = 0.032f;
                    p.bloomThreshold = 0.75f; p.bloomIntensity = 0.85f; p.bloomScatter = 0.74f;
                    p.vignetteIntensity = 0.30f; p.vignetteSmoothness = 0.52f; p.vignetteColor = Hex("#080E1A");
                    p.postExposure = 0.25f; p.contrast = 12f; p.saturation = 8f;
                    p.splitToningShadows = Hex("#162845"); p.splitToningHighlights = Hex("#FFD8A6");
                    p.primaryTexturePrefix = "L06_floresta_solo_humus"; p.secondaryTexturePrefix = "L06_floresta_pedra_musgo";
                    p.primaryTiling = 1.75f; p.secondaryTiling = 1.5f;
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 7: // Forja Vulcânica (v3: fog vermelho-escuro #521810 13-40m + Bloom 1.15 Thr 0.72)
                    p.bookId = "vulcao";
                    p.displayName = "Livro 7 — Forja Vulcânica";
                    p.sunColor = Hex("#FFC79E"); p.sunIntensity = 0.95f; p.sunEuler = new Vector3(50f, -42f, 0f); p.shadowStrength = 0.85f;
                    p.ambientSky = Hex("#4A3238"); p.ambientEquator = Hex("#6E3426"); p.ambientGround = Hex("#9E3614");
                    p.cameraBackground = Hex("#1C0D0C");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#521810"); p.fogStart = 13f; p.fogEnd = 40f;
                    p.bloomThreshold = 0.72f; p.bloomIntensity = 1.15f; p.bloomScatter = 0.76f;
                    p.vignetteIntensity = 0.30f; p.vignetteSmoothness = 0.50f; p.vignetteColor = Hex("#1A0805");
                    p.postExposure = 0.08f; p.contrast = 16f; p.saturation = 10f;
                    p.splitToningShadows = Hex("#2B1418"); p.splitToningHighlights = Hex("#FFAE6B");
                    p.primaryTexturePrefix = "L07_vulcao_basalto_brasas"; p.secondaryTexturePrefix = "L07_vulcao_lava_crosta";
                    p.primaryEmissionIntensity = 1.60f; p.secondaryEmissionIntensity = 2.40f;
                    break;

                case 8: // Torre do Cartógrafo (v3: fog #222552 16-48m + Bloom 0.78 Thr 0.80)
                    p.bookId = "torre";
                    p.displayName = "Livro 8 — Torre do Cartógrafo";
                    p.sunColor = Hex("#DCE8FF"); p.sunIntensity = 1.00f; p.sunEuler = new Vector3(48f, -38f, 0f); p.shadowStrength = 0.76f;
                    p.ambientSky = Hex("#5E6BB0"); p.ambientEquator = Hex("#3D3B66"); p.ambientGround = Hex("#211D38");
                    p.cameraBackground = Hex("#101226");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#222552"); p.fogStart = 16f; p.fogEnd = 48f;
                    p.bloomThreshold = 0.80f; p.bloomIntensity = 0.78f; p.bloomScatter = 0.70f;
                    p.vignetteIntensity = 0.26f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#0C0D1F");
                    p.postExposure = 0.06f; p.contrast = 11f; p.saturation = 8f;
                    p.splitToningShadows = Hex("#24234F"); p.splitToningHighlights = Hex("#FFE5B4");
                    p.primaryTexturePrefix = "L08_torre_marmore_astral"; p.secondaryTexturePrefix = "L08_torre_madeira_mogno";
                    p.primaryEmissionIntensity = 1.25f; p.secondaryEmissionIntensity = 0f;
                    break;
            }
        }

#if UNITY_EDITOR
        [MenuItem("PocketDungeon/Art/Generate All 8 Book Art Profiles")]
        public static void GenerateAllProfiles()
        {
            const string folder = "Assets/Resources/Pocket/Profiles";
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            for (int i = 1; i <= 8; i++)
            {
                var tmp = ScriptableObject.CreateInstance<BookArtProfile>();
                PopulatePreset(tmp, i);
                string assetPath = $"{folder}/Book0{i}_{tmp.bookId}_ArtProfile.asset";
                var existing = AssetDatabase.LoadAssetAtPath<BookArtProfile>(assetPath);
                if (existing != null)
                {
                    PopulatePreset(existing, i);
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(tmp);
                }
                else
                {
                    AssetDatabase.CreateAsset(tmp, assetPath);
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PocketDungeon.Art] 8 BookArtProfiles v3 gerados em Assets/Resources/Pocket/Profiles/");
        }
#endif
    }
}
