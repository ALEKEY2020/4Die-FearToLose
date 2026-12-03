using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menú 4Die > IA > Crear Guardián en la escena abierta.
/// Añade (si falta) la rejilla de navegación A* y un Guardián listo para jugar cerca de la meta.
/// </summary>
public static class CrearGuardianIA
{
    private const string CarpetaMateriales = "Assets/_Project/Materials";
    private const string RutaMaterial = CarpetaMateriales + "/IA_Guardian.mat";

    [MenuItem("4Die/IA/Crear Guardián en la escena abierta")]
    private static void Crear()
    {
        // 1) Rejilla de navegación (una sola por escena)
        GridNavegacion grid = Object.FindAnyObjectByType<GridNavegacion>();
        if (grid == null)
        {
            GameObject goGrid = new GameObject("NavegacionIA");
            grid = goGrid.AddComponent<GridNavegacion>();
            Undo.RegisterCreatedObjectUndo(goGrid, "Crear NavegacionIA");
        }

        // 2) Posición inicial: junto a la meta (el Guardián custodia la salida) o el centro de la vista
        Vector3 posicion = Vector3.zero;
        GameObject meta = null;
        try { meta = GameObject.FindWithTag("MetaLaberinto"); } catch (UnityException) { }
        if (meta != null) posicion = meta.transform.position;
        else if (SceneView.lastActiveSceneView != null) posicion = SceneView.lastActiveSceneView.pivot;

        // 3) Cuerpo del Guardián (cápsula; el CharacterController hace de colisionador)
        GameObject guardian = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        guardian.name = "Guardian";
        Object.DestroyImmediate(guardian.GetComponent<CapsuleCollider>());
        guardian.transform.position = new Vector3(posicion.x, posicion.y + 1f, posicion.z);

        Material material = ObtenerMaterial();
        if (material != null) guardian.GetComponent<MeshRenderer>().sharedMaterial = material;

        CharacterController cc = guardian.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.4f;
        cc.center = Vector3.zero;

        guardian.AddComponent<PercepcionEnemigo>();
        EnemigoGuardianIA ia = guardian.AddComponent<EnemigoGuardianIA>();

        // 4) "Ojos": luz que cambia de color según el estado de la FSM
        GameObject ojos = new GameObject("Ojos");
        ojos.transform.SetParent(guardian.transform, false);
        ojos.transform.localPosition = new Vector3(0f, 0.6f, 0.35f);
        Light luz = ojos.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.range = 4f;
        luz.intensity = 2f;
        luz.color = ia.colorPatrulla;
        ia.luzOjos = luz;

        Undo.RegisterCreatedObjectUndo(guardian, "Crear Guardián");
        ConfigurarModeloGuardian.Aplicar(ia); // Cambia la cápsula por el modelo, si está en el proyecto
        Selection.activeGameObject = guardian;
        EditorSceneManager.MarkSceneDirty(guardian.scene);

        Debug.Log("[4Die IA] Guardián creado. Muévelo a un pasillo libre; la ruta de patrulla se genera sola al dar Play " +
                  "(o asigna tus propios puntos en 'Puntos Patrulla').");
    }

    private static Material ObtenerMaterial()
    {
        Material existente = AssetDatabase.LoadAssetAtPath<Material>(RutaMaterial);
        if (existente != null) return existente;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        if (!AssetDatabase.IsValidFolder(CarpetaMateriales))
            AssetDatabase.CreateFolder("Assets/_Project", "Materials");

        Material mat = new Material(shader) { name = "IA_Guardian" };
        Color rojoOscuro = new Color(0.35f, 0.05f, 0.05f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", rojoOscuro);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", rojoOscuro);

        AssetDatabase.CreateAsset(mat, RutaMaterial);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
