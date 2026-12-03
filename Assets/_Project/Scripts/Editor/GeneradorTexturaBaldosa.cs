using UnityEngine;
using UnityEditor;
using System.IO;

public class GeneradorTexturaBaldosa : EditorWindow
{
    [MenuItem("Tools/4Die/Generar Baldosa Sucia Fabrica")]
    public static void GenerarBaldosaSucia()
    {
        int size = 1024;
        int tilesPerSide = 4; // 4x4 baldosas por repetición
        float tileSize = (float)size / tilesPerSide;

        string dirMaterials = "Assets/_Project/Materials";
        string dirTextures = "Assets/_Project/Textures";
        if (!Directory.Exists(dirMaterials)) Directory.CreateDirectory(dirMaterials);
        if (!Directory.Exists(dirTextures)) Directory.CreateDirectory(dirTextures);

        Texture2D albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D heightMap = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Texture2D smoothnessMap = new Texture2D(size, size, TextureFormat.RGBA32, true);

        Color baseTileLight = new Color(0.76f, 0.75f, 0.71f);   // Baldosa clara envejecida
        Color groutDark = new Color(0.20f, 0.19f, 0.17f);       // Junta oscura sucia
        Color grimeColor = new Color(0.32f, 0.30f, 0.24f);      // Suciedad / tierra
        Color mossTint = new Color(0.24f, 0.28f, 0.20f);        // Humedad / verdín

        float seed = 42.7f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int tx = Mathf.FloorToInt(x / tileSize);
                int ty = Mathf.FloorToInt(y / tileSize);

                float localX = (x % tileSize) / tileSize;
                float localY = (y % tileSize) / tileSize;

                // Variación sutil de tono por cada baldosa individual
                float tileHash = Mathf.PerlinNoise(tx * 13.7f + seed, ty * 29.3f + seed);
                Color tileColor = baseTileLight * Mathf.Lerp(0.88f, 1.05f, tileHash);

                // Borde irregular (junta descuidada y astillada)
                float edgeNoise = Mathf.PerlinNoise(x * 0.06f + seed, y * 0.06f + seed) * 0.018f;
                float borderWidth = 0.024f + edgeNoise;

                float distEdgeX = Mathf.Min(localX, 1f - localX);
                float distEdgeY = Mathf.Min(localY, 1f - localY);
                float minDistEdge = Mathf.Min(distEdgeX, distEdgeY);

                // Grietas finas dentro de algunas baldosas
                float crackNoise = Mathf.PerlinNoise(x * 0.018f + tx * 5f, y * 0.018f + ty * 5f);
                float crackLine = Mathf.Abs(crackNoise - 0.5f);
                bool hasCrack = (tileHash > 0.55f) && (crackLine < 0.008f);

                // Manchas grandes de suciedad y humedad (seamless usando coordenadas periódicas)
                float nx = (float)x / size;
                float ny = (float)y / size;
                float macroGrime = SeamlessNoise(nx, ny, 4f, seed);
                float microGrime = SeamlessNoise(nx, ny, 18f, seed + 10f);
                float dampPatch = SeamlessNoise(nx, ny, 2.5f, seed + 25f);

                float dirtFactor = Mathf.Clamp01((macroGrime * 0.65f + microGrime * 0.35f - 0.35f) * 1.6f);
                float mossFactor = Mathf.Clamp01((dampPatch - 0.58f) * 2.4f);

                Color finalColor = Color.Lerp(tileColor, grimeColor, dirtFactor * 0.68f);
                finalColor = Color.Lerp(finalColor, mossTint, mossFactor * 0.45f);

                float heightVal = 0.85f - dirtFactor * 0.15f + (microGrime - 0.5f) * 0.08f;
                float smoothVal = Mathf.Lerp(0.32f, 0.08f, dirtFactor); // Polvo opaco vs cerámica gastada
                if (mossFactor > 0.35f)
                    smoothVal = Mathf.Lerp(smoothVal, 0.58f, mossFactor); // Zona húmeda refleja más

                // Aplicar junta entre baldosas
                if (minDistEdge < borderWidth)
                {
                    float groutBlend = 1f - Mathf.SmoothStep(0f, borderWidth, minDistEdge);
                    finalColor = Color.Lerp(finalColor, groutDark, groutBlend * 0.92f);
                    heightVal = Mathf.Lerp(heightVal, 0.15f, groutBlend);
                    smoothVal = Mathf.Lerp(smoothVal, 0.05f, groutBlend);
                }
                else if (hasCrack)
                {
                    finalColor = Color.Lerp(finalColor, groutDark, 0.72f);
                    heightVal -= 0.35f;
                    smoothVal = 0.08f;
                }

                albedo.SetPixel(x, y, finalColor);
                heightMap.SetPixel(x, y, new Color(heightVal, heightVal, heightVal, 1f));
                // En URP Lit, el canal Alpha de MetallicGlossMap controla Smoothness
                smoothnessMap.SetPixel(x, y, new Color(0f, 0f, 0f, smoothVal));
            }
        }

        albedo.Apply();
        heightMap.Apply();
        smoothnessMap.Apply();

        string albedoPath = $"{dirTextures}/BaldosaFabrica_Albedo.png";
        string normalPath = $"{dirTextures}/BaldosaFabrica_Normal.png";
        string smoothPath = $"{dirTextures}/BaldosaFabrica_Smoothness.png";

        File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
        File.WriteAllBytes(normalPath, heightMap.EncodeToPNG());
        File.WriteAllBytes(smoothPath, smoothnessMap.EncodeToPNG());

        AssetDatabase.Refresh();

        // Configurar el mapa de normales correctamente
        TextureImporter normalImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
        if (normalImporter != null)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.convertToNormalmap = true;
            normalImporter.heightmapScale = 0.04f;
            normalImporter.SaveAndReimport();
        }

        // Crear el Material URP Lit
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Material mat = new Material(urpLit);
        Texture2D texAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        Texture2D texNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        Texture2D texSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>(smoothPath);

        mat.SetTexture("_BaseMap", texAlbedo);
        mat.SetTexture("_BumpMap", texNormal);
        mat.SetFloat("_BumpScale", 1.2f);
        mat.SetTexture("_MetallicGlossMap", texSmooth);
        mat.SetFloat("_Smoothness", 1.0f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");

        // Tiling inicial pensado para un suelo grande
        mat.mainTextureScale = new Vector2(12f, 12f);

        string matPath = $"{dirMaterials}/Suelo_Baldosa_Fabrica.mat";
        AssetDatabase.CreateAsset(mat, matPath);
        AssetDatabase.SaveAssets();

        Selection.activeObject = mat;
        Debug.Log($"<color=green>Material creado en {matPath}</color>");
    }

    // Ruido Perlin periódico para que el tiling no marque costuras visibles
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