using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menú 4Die > Gameplay: crea plataformas móviles, zonas de peligro, vendajes y el paralaje del menú
/// en la escena abierta, en el punto que se está mirando en la vista Scene.
/// </summary>
public static class CrearObjetosGameplay
{
    private const string CarpetaMateriales = "Assets/_Project/Materials";

    [MenuItem("4Die/Gameplay/Crear plataforma móvil")]
    private static void CrearPlataforma()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "PlataformaMovil";
        go.transform.localScale = new Vector3(3f, 0.3f, 3f);
        go.transform.position = PuntoEnSuelo() + Vector3.up * 0.15f;
        AsignarMaterial(go, "Gameplay_Plataforma", new Color(0.25f, 0.3f, 0.35f));
        go.AddComponent<PlataformaMovil>();
        Terminar(go, "Plataforma creada. Ajusta 'Desplazamiento' en el Inspector: la línea cian muestra el recorrido.");
    }

    [MenuItem("4Die/Gameplay/Crear zona de peligro")]
    private static void CrearZonaPeligro()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "ZonaPeligro";
        go.transform.localScale = new Vector3(3f, 0.05f, 3f);
        go.transform.position = PuntoEnSuelo() + Vector3.up * 0.03f;
        AsignarMaterial(go, "Gameplay_ZonaPeligro", new Color(0.9f, 0.1f, 0.05f), emisivo: true);

        BoxCollider col = go.GetComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0f, 10f, 0f);   // El trigger cubre el espacio sobre el suelo, no solo la placa fina
        col.size = new Vector3(1f, 20f, 1f);     // (en escala local: 0.05 * 20 = 1 m de alto)

        go.AddComponent<ZonaPeligro>();
        Terminar(go, "Zona de peligro creada. Marca 'Eliminar Al Instante' si es un foso.");
    }

    [MenuItem("4Die/Gameplay/Crear vendaje (coleccionable)")]
    private static void CrearVendaje()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Vendaje";
        go.transform.localScale = new Vector3(0.4f, 0.12f, 0.4f);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.position = PuntoEnSuelo() + Vector3.up * 0.8f;
        AsignarMaterial(go, "Gameplay_Vendaje", new Color(0.2f, 0.95f, 0.45f), emisivo: true);

        Object.DestroyImmediate(go.GetComponent<Collider>());
        SphereCollider col = go.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 1.5f; // En escala local; ≈ 0.6 m de radio en el mundo

        go.AddComponent<ColeccionableCura>();
        Terminar(go, "Vendaje creado: cura 20 de vida al tocarlo.");
    }

    [MenuItem("4Die/Gameplay/Añadir paralaje al menú")]
    private static void AnadirParallaxMenu()
    {
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("4Die", "No hay ningún Canvas en la escena abierta. Abre MenuScene.", "OK");
            return;
        }

        ParallaxMenu parallax = canvas.GetComponent<ParallaxMenu>();
        if (parallax == null) parallax = Undo.AddComponent<ParallaxMenu>(canvas.gameObject);

        // Fondo con el desplazamiento completo; el resto de hijos directos del Canvas con menos
        MenuBackgroundScroller fondo = Object.FindAnyObjectByType<MenuBackgroundScroller>();
        parallax.capas.Clear();
        if (fondo != null)
            parallax.capas.Add(new ParallaxMenu.Capa { rect = fondo.GetComponent<RectTransform>(), factor = 1f });

        foreach (Transform hijo in canvas.transform)
        {
            RectTransform rt = hijo as RectTransform;
            if (rt == null || (fondo != null && rt == fondo.transform)) continue;
            bool esBoton = hijo.GetComponent<UnityEngine.UI.Button>() != null;
            parallax.capas.Add(new ParallaxMenu.Capa { rect = rt, factor = esBoton ? 0.1f : 0.35f });
        }

        // El Canvas ya existía: solo se marca como modificado (no se registra como "creado" en el Undo)
        EditorUtility.SetDirty(parallax);
        Selection.activeGameObject = canvas.gameObject;
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Debug.Log($"[4Die] Paralaje añadido al Canvas con {parallax.capas.Count} capas. Ajusta los factores en el Inspector.");
    }

    // ------------------------------------------------------------------ Utilidades

    /// <summary>Punto del suelo bajo el centro de la vista Scene.</summary>
    private static Vector3 PuntoEnSuelo()
    {
        SceneView vista = SceneView.lastActiveSceneView;
        Vector3 pivote = vista != null ? vista.pivot : Vector3.zero;
        if (Physics.Raycast(pivote + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return pivote;
    }

    private static void AsignarMaterial(GameObject go, string nombre, Color color, bool emisivo = false)
    {
        string ruta = $"{CarpetaMateriales}/{nombre}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return;

            if (!AssetDatabase.IsValidFolder(CarpetaMateriales))
                AssetDatabase.CreateFolder("Assets/_Project", "Materials");

            mat = new Material(shader) { name = nombre };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (emisivo && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 1.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(mat, ruta);
            AssetDatabase.SaveAssets();
        }
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Terminar(GameObject go, string mensaje)
    {
        Undo.RegisterCreatedObjectUndo(go, go.name);
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[4Die] {mensaje}");
    }
}
