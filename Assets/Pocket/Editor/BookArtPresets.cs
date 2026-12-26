using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
#endif

namespace PocketDungeon.Art
{
    /// <summary>
    /// Presets calibrados v2 dos 8 livros do Pocket Dungeon (espelham exatamente GUIA_MAPAS.md).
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
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#272136"); p.fogStart = 24f; p.fogEnd = 68f;
                    p.bloomThreshold = 1.05f; p.bloomIntensity = 0.35f; p.bloomScatter = 0.62f;
                    p.vignetteIntensity = 0.24f; p.vignetteSmoothness = 0.45f; p.vignetteColor = Hex("#0E0B14");
                    p.postExposure = 0.10f; p.contrast = 8f; p.saturation = 6f;
                    p.splitToningShadows = Hex("#2F284A"); p.splitToningHighlights = Hex("#FFE9CC");
                    p.primaryTexturePrefix = "L01_cripta_piso_laje"; p.secondaryTexturePrefix = "L01_cripta_acido_fosso";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 1.15f;
                    break;

                case 2: // Pântano Podre
                    p.bookId = "pantano";
                    p.displayName = "Livro 2 — Pântano Podre";
                    p.sunColor = Hex("#D8F0B8"); p.sunIntensity = 0.95f; p.sunEuler = new Vector3(46f, -28f, 0f); p.shadowStrength = 0.72f;
                    p.ambientSky = Hex("#5E8074"); p.ambientEquator = Hex("#3C594D"); p.ambientGround = Hex("#1B2B23");
                    p.cameraBackground = Hex("#142622");
                    p.fogMode = FogMode.ExponentialSquared; p.fogColor = Hex("#2D4F45"); p.fogDensity = 0.018f;
                    p.bloomThreshold = 0.95f; p.bloomIntensity = 0.45f; p.bloomScatter = 0.68f;
                    p.vignetteIntensity = 0.28f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#0C1A16");
                    p.postExposure = 0.05f; p.contrast = 10f; p.saturation = 8f;
                    p.splitToningShadows = Hex("#1C3338"); p.splitToningHighlights = Hex("#DCF2B6");
                    p.primaryTexturePrefix = "L02_pantano_turfa_musgo"; p.secondaryTexturePrefix = "L02_pantano_lama_tabuas";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 3: // Minas Desabando
                    p.bookId = "minas";
                    p.displayName = "Livro 3 — Minas Desabando";
                    p.sunColor = Hex("#FFD39E"); p.sunIntensity = 0.85f; p.sunEuler = new Vector3(58f, -40f, 0f); p.shadowStrength = 0.85f;
                    p.ambientSky = Hex("#4A566B"); p.ambientEquator = Hex("#38322E"); p.ambientGround = Hex("#1A1512");
                    p.cameraBackground = Hex("#141110");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#261F1C"); p.fogStart = 20f; p.fogEnd = 58f;
                    p.bloomThreshold = 1.00f; p.bloomIntensity = 0.42f; p.bloomScatter = 0.60f;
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
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#C79B68"); p.fogStart = 28f; p.fogEnd = 78f;
                    p.bloomThreshold = 1.15f; p.bloomIntensity = 0.28f; p.bloomScatter = 0.55f;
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
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#8FAAC7"); p.fogStart = 24f; p.fogEnd = 70f;
                    p.bloomThreshold = 1.10f; p.bloomIntensity = 0.32f; p.bloomScatter = 0.60f;
                    p.vignetteIntensity = 0.24f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#162436");
                    p.postExposure = -0.08f; p.contrast = 10f; p.saturation = 4f;
                    p.splitToningShadows = Hex("#233A5C"); p.splitToningHighlights = Hex("#E8F4FF");
                    p.primaryTexturePrefix = "L05_gelo_neve_compacta"; p.secondaryTexturePrefix = "L05_gelo_lago_rachado";
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 6: // Floresta Assombrada (v2: luar legível + brilhos de fungos, sem breu)
                    p.bookId = "floresta";
                    p.displayName = "Livro 6 — Floresta Assombrada";
                    p.sunColor = Hex("#9BC2F5"); p.sunIntensity = 0.88f; p.sunEuler = new Vector3(46f, 35f, 0f); p.shadowStrength = 0.78f;
                    p.ambientSky = Hex("#3D547A"); p.ambientEquator = Hex("#2B3B54"); p.ambientGround = Hex("#182230");
                    p.cameraBackground = Hex("#0E1522");
                    p.fogMode = FogMode.ExponentialSquared; p.fogColor = Hex("#1A2940"); p.fogDensity = 0.020f;
                    p.bloomThreshold = 0.88f; p.bloomIntensity = 0.52f; p.bloomScatter = 0.68f;
                    p.vignetteIntensity = 0.30f; p.vignetteSmoothness = 0.52f; p.vignetteColor = Hex("#080E1A");
                    p.postExposure = 0.25f; p.contrast = 12f; p.saturation = 8f;
                    p.splitToningShadows = Hex("#162845"); p.splitToningHighlights = Hex("#FFD8A6");
                    p.primaryTexturePrefix = "L06_floresta_solo_humus"; p.secondaryTexturePrefix = "L06_floresta_pedra_musgo";
                    p.primaryTiling = 1.75f; p.secondaryTiling = 1.5f;
                    p.primaryEmissionIntensity = 0f; p.secondaryEmissionIntensity = 0f;
                    break;

                case 7: // Forja Vulcânica
                    p.bookId = "vulcao";
                    p.displayName = "Livro 7 — Forja Vulcânica";
                    p.sunColor = Hex("#FFC79E"); p.sunIntensity = 0.95f; p.sunEuler = new Vector3(50f, -42f, 0f); p.shadowStrength = 0.85f;
                    p.ambientSky = Hex("#4A3238"); p.ambientEquator = Hex("#6E3426"); p.ambientGround = Hex("#9E3614");
                    p.cameraBackground = Hex("#1C0D0C");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#361814"); p.fogStart = 22f; p.fogEnd = 64f;
                    p.bloomThreshold = 0.92f; p.bloomIntensity = 0.52f; p.bloomScatter = 0.66f;
                    p.vignetteIntensity = 0.30f; p.vignetteSmoothness = 0.50f; p.vignetteColor = Hex("#1A0805");
                    p.postExposure = 0.08f; p.contrast = 16f; p.saturation = 10f;
                    p.splitToningShadows = Hex("#2B1418"); p.splitToningHighlights = Hex("#FFAE6B");
                    p.primaryTexturePrefix = "L07_vulcao_basalto_brasas"; p.secondaryTexturePrefix = "L07_vulcao_lava_crosta";
                    p.primaryEmissionIntensity = 1.45f; p.secondaryEmissionIntensity = 1.35f;
                    break;

                case 8: // Torre do Cartógrafo
                    p.bookId = "torre";
                    p.displayName = "Livro 8 — Torre do Cartógrafo";
                    p.sunColor = Hex("#DCE8FF"); p.sunIntensity = 1.00f; p.sunEuler = new Vector3(48f, -38f, 0f); p.shadowStrength = 0.76f;
                    p.ambientSky = Hex("#5E6BB0"); p.ambientEquator = Hex("#3D3B66"); p.ambientGround = Hex("#211D38");
                    p.cameraBackground = Hex("#101226");
                    p.fogMode = FogMode.Linear; p.fogColor = Hex("#222447"); p.fogStart = 26f; p.fogEnd = 74f;
                    p.bloomThreshold = 0.95f; p.bloomIntensity = 0.45f; p.bloomScatter = 0.65f;
                    p.vignetteIntensity = 0.26f; p.vignetteSmoothness = 0.48f; p.vignetteColor = Hex("#0C0D1F");
                    p.postExposure = 0.06f; p.contrast = 11f; p.saturation = 8f;
                    p.splitToningShadows = Hex("#24234F"); p.splitToningHighlights = Hex("#FFE5B4");
                    p.primaryTexturePrefix = "L08_torre_marmore_astral"; p.secondaryTexturePrefix = "L08_torre_madeira_mogno";
                    p.primaryEmissionIntensity = 1.10f; p.secondaryEmissionIntensity = 0f;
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
            Debug.Log("[PocketDungeon.Art] 8 BookArtProfiles gerados em Assets/Resources/Pocket/Profiles/");
        }
#endif
    }
}
