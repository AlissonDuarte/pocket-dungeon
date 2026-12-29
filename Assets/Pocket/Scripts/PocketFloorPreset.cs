using UnityEngine;

namespace PocketDungeon
{
    /// <summary>
    /// Preset de piso por bioma para o shader unico ContinuousFloor.
    /// Camada A = piso principal (albedo + normal + height no canal B do mask);
    /// Camada B = preenchimento das frestas (terra, musgo, areia, neve, cinza).
    /// Por enquanto so a Floresta tem preset; os outros livros seguem no modo antigo.
    /// </summary>
    /// <summary>
    /// Biome Ground Ratio: fatia de celulas 4x4 m por classe. Wilderness = terra/raiz/folha/musgo (sem pedra),
    /// Path = rota principal entrada -> quests -> chefe, Ruin = laje so onde existe construcao real.
    /// </summary>
    public sealed class GroundRatio
    {
        public float wildernessMin = .65f;
        public float pathMin = .15f, pathMax = .20f, pathTarget = .17f;
        public float ruinMin = .10f, ruinMax = .15f;
    }

    public sealed class FloorPreset
    {
        public string name;
        public bool useHeightMap = true;
        public Color groutColor = new(.180f, .165f, .157f);
        public float stoneContrast = .65f;
        public float fillAmount = .14f;
        public float fillSharpness = 3.2f;
        public float wetSmoothness = .40f;
        public float drySmoothness = .08f;
        public Color biomeTint = Color.white;
        /// <summary>Contrato de proporcao do chao por zona (null = livro ainda fora do contrato).</summary>
        public GroundRatio ground;

        public static FloorPreset For(int book) => book switch
        {
            5 => new FloorPreset {
                name = "Floresta Assombrada",
                groutColor = new Color(.180f, .165f, .157f), // #2E2A28
                stoneContrast = .65f,
                fillAmount = .14f,
                fillSharpness = 3.2f,
                wetSmoothness = .40f,
                drySmoothness = .08f,
                // Floresta: mata organica domina; pedra so na trilha principal e nas ruinas reais.
                ground = new GroundRatio { wildernessMin = .65f, pathMin = .15f, pathMax = .20f, pathTarget = .17f, ruinMin = .10f, ruinMax = .15f }
            },
            // Minas/Cripta (quando entrarem no contrato): mesma estrutura com a proporcao invertida,
            // ex.: ground = new GroundRatio { wildernessMin = .15f, pathMin = .55f, pathMax = .70f, pathTarget = .6f, ruinMin = .15f, ruinMax = .30f }
            _ => null
        };

        public void Apply(Material material, Material primarySurface)
        {
            var mask = primarySurface ? primarySurface.GetTexture("_MetallicGlossMap") : null;
            bool height = useHeightMap && mask;
            if (height) material.SetTexture("_HeightMap", mask);
            material.SetFloat("_UseHeightMap", height ? 1 : 0);
            material.SetColor("_GroutColor", groutColor);
            material.SetFloat("_StoneContrast", stoneContrast);
            material.SetFloat("_FillAmount", fillAmount);
            material.SetFloat("_FillSharpness", fillSharpness);
            material.SetFloat("_WetSmoothness", wetSmoothness);
            material.SetFloat("_DrySmoothness", drySmoothness);
            material.SetColor("_BiomeTint", biomeTint);
        }
    }
}
