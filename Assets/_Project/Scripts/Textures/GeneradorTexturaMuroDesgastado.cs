using UnityEngine;
using UnityEditor;
using System.IO;

public class GeneradorTexturaMuroDesgastado : EditorWindow
{
    [MenuItem("Tools/4Die/Generar Pared Desgastada Fabrica")]
    public static void GenerarParedDesgastada()
    {
        int size = 1024;
        string dirMaterials = "Assets/_Project/Materials";
        string dirTextures = "Assets/_Project/Textures";
        if (!Directory.Exists(dirMaterials)) Directory.CreateDirectory(dirMaterials);
        if (!Directory.Exists(dirTextures)) Directory.CreateDirectory(dirTextures);

        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D heightMap = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D smoothnessMap = new Texture2D(size, size, TextureFormat.RGBA32, true);

        // Tonos opacos y sucios de fábrica abandonada
        Color plasterFaded = new Color(0.56f, 0.54f, 0.48f);   // Revoque viejo descolorido
        Color concreteRaw = new Color(0.27f, 0.26f, 0.24f);    // Hormigón / bloque oscuro expuesto
        Color grimeDark = new Color(0.12f, 0.11f, 0.10f);      // Mugre profunda y manchas negras
        Color dampGreen = new Color(0.19f, 0.23f, 0.17f);      // Humedad / moho apagado
        Color rustStreak = new Color(0.34f, 0.20f, 0.14f);     // Chorreado oxidado sutil

        float seed = 137.4f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float v = (float)y / size;

                // Capas de desgaste (periódicas para repetir sin costura)
                float patchMask = SeamlessNoise(u, v, 3.5f, seed);
                float fineGrain = SeamlessNoise(u, v, 22f, seed + 19f);
                float dampMask = SeamlessNoise(u, v, 2.2f, seed + 41f);

                // Chorreados verticales (humedad y suciedad escurriendo hacia abajo)
                float dripNoise = SeamlessNoise(u * 3.0f, v * 0.45f, 4.0f, seed + 73f);
                float dripFactor = Mathf.Clamp01((dripNoise - 0.56f) * 2.6f);

                // Grietas irregulares en el revoque
                float crackA = Mathf.Abs(SeamlessNoise(u, v, 6.0f, seed + 101f) - 0.5f);
                float crackB = Mathf.Abs(SeamlessNoise(u, v, 13.0f, seed + 157f) - 0.5f);
                float crackStrength = 0f;
                if (crackA < 0.012f)
                    crackStrength = Mathf.Max(crackStrength, 1f - (crackA / 0.012f));
                if (crackB < 0.008f && patchMask > 0.42f)
                    crackStrength = Mathf.Max(crackStrength, (1f - (crackB / 0.008f)) * 0.75f);

                // Desconchones: donde patchMask baja, se cae el revoque claro y asoma el muro oscuro
                float peelThreshold = 0.48f + (fineGrain - 0.5f) * 0.12f;
                float peelFactor = 1f - Mathf.SmoothStep(peelThreshold - 0.08f, peelThreshold + 0.06f, patchMask);

                Color col = Color.Lerp(plasterFaded, concreteRaw, peelFactor);

                // Borde oscuro en el desconchón para dar grosor al revoque caído
                float peelEdge = Mathf.Exp(-Mathf.Pow((patchMask - peelThreshold) * 26f, 2f));
                col = Color.Lerp(col, grimeDark, peelEdge * 0.65f);

                // Humedad, chorreados y mugre
                float dirtAmount = Mathf.Clamp01(dripFactor * 0.65f + (1f - fineGrain) * 0.25f);
                float dampAmount = Mathf.Clamp01((dampMask - 0.55f) * 2.2f);
                float rustAmount = Mathf.Clamp01((dripNoise - 0.68f) * 3.2f) * peelFactor;

                col = Color.Lerp(col, dampGreen, dampAmount * 0.55f);
                col = Color.Lerp(col, rustStreak, rustAmount * 0.45f);
                col = Color.Lerp(col, grimeDark, dirtAmount * 0.65f);

                // Aplicar grietas oscuras
                col = Color.Lerp(col, grimeDark * 0.55f, crackStrength * 0.9f);

                // Relieve (HeightMap): revoque más alto que el desconchón y las grietas
                float hVal = Mathf.Lerp(0.78f, 0.32f, peelFactor);
                hVal += peelEdge * 0.14f;
                hVal += (fineGrain - 0.5f) * 0.14f;
                hVal -= crackStrength * 0.32f;

                // Rugosidad (Smoothness bajo para aspecto mate/feo; leve brillo solo en humedad)
                float smoothVal = Mathf.Lerp(0.14f, 0.06f, dirtAmount);
                smoothVal = Mathf.Lerp(smoothVal, 0.42f, dampAmount * 0.5f);

                albedo.SetPixel(x, y, col);
                heightMap.SetPixel(x, y, new Color(Mathf.Clamp01(hVal), Mathf.Clamp01(hVal), Mathf.Clamp01(hVal), 1f));
                smoothnessMap.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.Clamp01(smoothVal)));
            }
        }

        albedo.Apply();
        heightMap.Apply();
        smoothnessMap.Apply();

        string albedoPath = $"{dirTextures}/MuroDesgastado_Albedo.png";
        string normalPath = $"{dirTextures}/MuroDesgastado_Normal.png";
        string smoothPath = $"{dirTextures}/MuroDesgastado_Smoothness.png";

        File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
        File.WriteAllBytes(normalPath, heightMap.EncodeToPNG());
        File.WriteAllBytes(smoothPath, smoothnessMap.EncodeToPNG());

        AssetDatabase.Refresh();

        TextureImporter normalImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (normalImporter != null)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.convertToNormalmap = true;
            normalImporter.heightmapScale = 0.065f;
            normalImporter.SaveAndReimport();
        }

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Material mat = new Material(urpLit);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        mat.SetFloat("_BumpScale", 1.4f);
        mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(smoothPath));
        mat.SetFloat("_Smoothness", 1.0f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.mainTextureScale = new Vector2(3f, 1.5f);

        string matPath = $"{dirMaterials}/Muro_Desgastado_Fabrica.mat";
        AssetDatabase.CreateAsset(mat, matPath);
        AssetDatabase.SaveAssets();

        Selection.activeObject = mat;
        Debug.Log($"<color=green>Material creado en {matPath}</color>");
    }

    private static float SeamlessNoise(float u, float v, float scale, float offset)
    {
        float x = u * scale;
        float y = v * scale;

        float n00 = Mathf.PerlinNoise(x + offset, y + offset);
        float n10 = Mathf.PerlinNoise(x - scale + offset, y + offset);
        float n01 = Mathf.PerlinNoise(x + offset, y - scale + offset);
        float n11 = Mathf.PerlinNoise(x - scale + offset, y - scale + offset);

        float nx0 = Mathf.Lerp(n00, n10, u);
        float nx1 = Mathf.Lerp(n01, n11, u);
        return Mathf.Lerp(nx0, nx1, v);
    }
}