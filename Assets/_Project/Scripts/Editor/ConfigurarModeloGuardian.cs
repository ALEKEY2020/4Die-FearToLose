using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menú 4Die > IA > Poner el modelo al Guardián.
/// Prepara guardian.fbx y runGuardian.fbx (Humanoid, clips, texturas y materiales), crea el
/// Animator Controller y sustituye la cápsula del Guardián de la escena abierta por el modelo.
/// Se puede ejecutar las veces que haga falta.
/// </summary>
public static class ConfigurarModeloGuardian
{
    public const string NombreController = "GuardianAnimator";

    private const string RutaModelo = "Assets/_Project/Personajes/guardian.fbx";
    private const string RutaCorrer = "Assets/_Project/Animations/runGuardian.fbx";
    private const string RutaController = "Assets/_Project/Animations/" + NombreController + ".controller";
    private const string CarpetaTexturas = "Assets/_Project/Personajes/texturesGuardian";
    private const string CarpetaMateriales = "Assets/_Project/Materials";
    private const string CarpetaStarter = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations";
    private const string NombreModelo = "Modelo";

    // Trozo útil del clip de ataque (30 fps): sin la espera inicial ni la pose de guardia del final.
    private const float AtaqueInicio = 9f, AtaqueFin = 51f;

    // Velocidad (m/s) para la que está hecha cada animación: define el ritmo de los pasos.
    private const float VelocidadClipCaminar = 2f;     // MoveSpeed de Starter Assets
    private const float VelocidadClipCorrer = 2.94f;   // runGuardian avanza 2,35 m en 0,8 s

    [MenuItem("4Die/IA/Poner el modelo al Guardián (escena abierta)")]
    private static void Menu()
    {
        EnemigoGuardianIA guardian = Object.FindAnyObjectByType<EnemigoGuardianIA>();
        if (guardian == null)
        {
            Debug.LogWarning("[4Die IA] No hay ningún Guardián en la escena abierta.");
            return;
        }
        Aplicar(guardian);
    }

    public static void Aplicar(EnemigoGuardianIA guardian)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RutaModelo) == null)
        {
            Debug.LogWarning($"[4Die IA] Falta {RutaModelo}: el Guardián se queda con la cápsula.");
            return;
        }

        PrepararTexturasYMateriales();
        ImportarClip(RutaModelo, "GuardianAtacar", false, null);
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(RutaModelo).OfType<Avatar>().FirstOrDefault();
        ImportarClip(RutaCorrer, "GuardianCorrer", true, avatar);
        PonerEnEscena(guardian, CrearController(guardian));
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ Importación

    private static void ImportarClip(string ruta, string nombre, bool ciclo, Avatar avatar)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ruta);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = avatar != null ? ModelImporterAvatarSetup.CopyFromOther : ModelImporterAvatarSetup.CreateFromThisModel;
        importer.sourceAvatar = avatar;
        importer.importCameras = false;
        importer.importLights = false;

        ModelImporterClipAnimation clip = importer.defaultClipAnimations[0];
        clip.name = nombre;
        clip.loopTime = ciclo;
        clip.loopPose = ciclo;
        clip.lockRootRotation = true;
        clip.keepOriginalOrientation = true;
        clip.lockRootHeightY = true;
        clip.keepOriginalPositionY = true;
        // Al correr, el avance del clip se separa como root motion (que no se aplica): corre en el sitio.
        clip.lockRootPositionXZ = !ciclo;
        clip.keepOriginalPositionXZ = true;
        if (!ciclo)
        {
            clip.firstFrame = AtaqueInicio;
            clip.lastFrame = AtaqueFin;
        }
        importer.clipAnimations = new[] { clip };
        importer.SaveAndReimport();
    }

    private static void PrepararTexturasYMateriales()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(RutaModelo);
        string difusa = CarpetaTexturas + "/Yakuzombie_diffuse.png";
        string normal = CarpetaTexturas + "/Yakuzombie_normal.png";

        if (!File.Exists(difusa))
        {
            Directory.CreateDirectory(CarpetaTexturas);
            importer.ExtractTextures(CarpetaTexturas);
            AssetDatabase.Refresh();
            // Solo las usaba el material antiguo (especular / máscara)
            AssetDatabase.DeleteAsset(CarpetaTexturas + "/Yakuzombie_.png");
            AssetDatabase.DeleteAsset(CarpetaTexturas + "/Yakuzombie_specular.png");
        }

        var importerNormal = (TextureImporter)AssetImporter.GetAtPath(normal);
        if (importerNormal.textureType != TextureImporterType.NormalMap)
        {
            importerNormal.textureType = TextureImporterType.NormalMap;
            importerNormal.SaveAndReimport();
        }

        Texture2D texDifusa = AssetDatabase.LoadAssetAtPath<Texture2D>(difusa);
        Texture2D texNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        Remapear(importer, "yaku_zombie_material", ObtenerMaterial("Guardian_Cuerpo", texDifusa, texNormal, false));
        Remapear(importer, "yifu", ObtenerMaterial("Guardian_Ropa", texDifusa, texNormal, true));
        importer.SaveAndReimport();
    }

    private static void Remapear(ModelImporter importer, string nombreEnFbx, Material material)
    {
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nombreEnFbx), material);
    }

    private static Material ObtenerMaterial(string nombre, Texture2D difusa, Texture2D normal, bool ropaRota)
    {
        string ruta = $"{CarpetaMateriales}/{nombre}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap", difusa);
        mat.SetTexture("_BumpMap", normal);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Smoothness", 0.25f);
        if (ropaRota)
        {
            // Los bordes rasgados de la chaqueta están en el alfa de la textura y se ve también por dentro
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.doubleSidedGI = true;
        }
        AssetDatabase.CreateAsset(mat, ruta);
        return mat;
    }

    // ------------------------------------------------------------------ Animator

    private static AnimationClip Clip(string ruta)
    {
        return AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
    }

    private static AnimatorController CrearController(EnemigoGuardianIA ia)
    {
        var existente = AssetDatabase.LoadAssetAtPath<AnimatorController>(RutaController);
        if (existente != null) return existente;

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(RutaController);
        controller.AddParameter("Velocidad", AnimatorControllerParameterType.Float);
        controller.AddParameter("Atacando", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Atacar", AnimatorControllerParameterType.Trigger);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "RitmoAtaque", type = AnimatorControllerParameterType.Float, defaultFloat = 1f
        });

        // Quieto → caminar → correr según los m/s reales
        AnimatorState locomocion = controller.CreateBlendTreeInController("Locomocion", out BlendTree arbol);
        arbol.blendType = BlendTreeType.Simple1D;
        arbol.blendParameter = "Velocidad";
        arbol.useAutomaticThresholds = false;
        arbol.AddChild(Clip(CarpetaStarter + "/Stand--Idle.anim.fbx"), 0f);
        arbol.AddChild(Clip(CarpetaStarter + "/Locomotion--Walk_N.anim.fbx"), ia.velocidadPatrulla);
        arbol.AddChild(Clip(RutaCorrer), ia.velocidadPersecucion);
        // Ajusta el ritmo de los pasos a la velocidad de la IA para que los pies no patinen
        ChildMotion[] hijos = arbol.children;
        hijos[1].timeScale = ia.velocidadPatrulla / VelocidadClipCaminar;
        hijos[2].timeScale = ia.velocidadPersecucion / VelocidadClipCorrer;
        arbol.children = hijos;

        AnimatorStateMachine maquina = controller.layers[0].stateMachine;
        maquina.defaultState = locomocion;
        AnimatorState ataque = maquina.AddState("Atacar");
        ataque.motion = Clip(RutaModelo);
        ataque.speedParameterActive = true;
        ataque.speedParameter = "RitmoAtaque";

        AnimatorStateTransition aAtaque = maquina.AddAnyStateTransition(ataque);
        aAtaque.AddCondition(AnimatorConditionMode.If, 0f, "Atacar");
        aAtaque.canTransitionToSelf = true;
        aAtaque.hasExitTime = false;
        aAtaque.hasFixedDuration = true;
        aAtaque.duration = 0.1f;

        AnimatorStateTransition alTerminar = ataque.AddTransition(locomocion);
        alTerminar.hasExitTime = true;
        alTerminar.exitTime = 0.85f;
        alTerminar.hasFixedDuration = true;
        alTerminar.duration = 0.15f;

        // Si el jugador escapa a mitad del golpe, vuelve a correr en lugar de deslizarse
        AnimatorStateTransition alPerseguir = ataque.AddTransition(locomocion);
        alPerseguir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Atacando");
        alPerseguir.hasExitTime = false;
        alPerseguir.hasFixedDuration = true;
        alPerseguir.duration = 0.15f;

        return controller;
    }

    // ------------------------------------------------------------------ Escena

    private static void PonerEnEscena(EnemigoGuardianIA guardian, AnimatorController controller)
    {
        GameObject go = guardian.gameObject;

        // Fuera la cápsula: solo era visual, el que choca es el CharacterController
        if (go.TryGetComponent(out MeshRenderer render)) Undo.DestroyObjectImmediate(render);
        if (go.TryGetComponent(out MeshFilter malla)) Undo.DestroyObjectImmediate(malla);
        Transform anterior = go.transform.Find(NombreModelo);
        if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);

        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RutaModelo), go.transform);
        modelo.name = NombreModelo;
        Undo.RegisterCreatedObjectUndo(modelo, "Modelo del Guardián");

        // Los pies en la base del CharacterController (que flota 'skinWidth' sobre el suelo)
        CharacterController cc = go.GetComponent<CharacterController>();
        modelo.transform.localPosition = new Vector3(0f, cc.center.y - cc.height * 0.5f - cc.skinWidth, 0f);
        modelo.transform.localRotation = Quaternion.identity;

        Animator animator = modelo.GetComponent<Animator>();
        if (animator == null) animator = modelo.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        AnimadorGuardian puente = go.GetComponent<AnimadorGuardian>();
        if (puente == null) puente = Undo.AddComponent<AnimadorGuardian>(go);
        puente.animator = animator;

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("[4Die IA] Modelo del Guardián listo. Guarda la escena (Ctrl+S).");
    }
}
