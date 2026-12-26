using UnityEngine;

namespace PocketDungeon.Art
{
    [CreateAssetMenu(fileName = "BookArtProfile", menuName = "Pocket Dungeon/Art/Book Art Profile")]
    public class BookArtProfile : ScriptableObject
    {
        [Header("Identidade")]
        [Range(1, 8)] public int bookIndex = 1;
        public string bookId = "cripta";
        public string displayName = "Livro 1 — Cripta do Aprendiz";
        public float tileSize = 4f;

        [Header("Directional Light")]
        public Color sunColor = new Color(1f, 0.91f, 0.80f);
        public float sunIntensity = 1.15f;
        public Vector3 sunEuler = new Vector3(52f, -35f, 0f);
        [Range(0f, 1f)] public float shadowStrength = 0.78f;

        [Header("Ambient Trilight & Sky")]
        public Color ambientSky = new Color(0.482f, 0.459f, 0.659f);
        public Color ambientEquator = new Color(0.306f, 0.278f, 0.420f);
        public Color ambientGround = new Color(0.149f, 0.129f, 0.200f);
        public Color cameraBackground = new Color(0.090f, 0.075f, 0.122f);

        [Header("Fog")]
        public bool fogEnabled = true;
        public FogMode fogMode = FogMode.Linear;
        public Color fogColor = new Color(0.153f, 0.129f, 0.212f);
        public float fogStart = 24f;
        public float fogEnd = 68f;
        public float fogDensity = 0.015f;

        [Header("URP Post-Processing (ACES)")]
        public float bloomThreshold = 1.05f;
        public float bloomIntensity = 0.35f;
        [Range(0f, 1f)] public float bloomScatter = 0.62f;

        [Range(0f, 1f)] public float vignetteIntensity = 0.24f;
        [Range(0.01f, 1f)] public float vignetteSmoothness = 0.45f;
        public Color vignetteColor = Color.black;

        public float postExposure = 0.10f;
        public float contrast = 8f;
        public float saturation = 6f;

        public Color splitToningShadows = new Color(0.184f, 0.157f, 0.290f);
        public Color splitToningHighlights = new Color(1f, 0.914f, 0.800f);
        public float splitToningBalance = 0f;

        [Header("Texturas PBR (prefixos em Assets/Art/Textures/)")]
        public string primaryTexturePrefix = "L01_cripta_piso_laje";
        public string secondaryTexturePrefix = "L01_cripta_acido_fosso";
        public float primaryTiling = 1f;
        public float secondaryTiling = 1f;
        public float primaryEmissionIntensity = 0f;
        public float secondaryEmissionIntensity = 1.15f;

        [Header("Prefabs Modulares (preencher após importar KayKit/Polytope)")]
        public GameObject[] floorPrefabs;
        public GameObject[] wallPrefabs;
        public GameObject[] edgePropPrefabs;
        public GameObject[] vistaPrefabs;
    }
}
