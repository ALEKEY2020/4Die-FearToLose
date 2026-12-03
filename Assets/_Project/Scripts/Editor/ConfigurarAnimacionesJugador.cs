using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menú 4Die > Animaciones > Poner animaciones de miedo y daño al jugador.
///   • caminarAsustado y correrAsustado sustituyen a caminar/correr en JugadorLaberinto.controller,
///     con el ritmo ajustado a la velocidad del jugador y los eventos del sonido de pasos.
///     Al caminar se levanta la cabeza, que en el original mira al suelo (CaminarAsustadoAlFrente.anim).
///   • recibirDanio va en una capa aparte que solo mueve torso, cabeza y brazos (trigger "Danio").
///   • El jugador de la ruleta pasa a usar el mismo Animator que el del laberinto.
/// Todo es Humanoid: sirve para Alberto, Judy y Andrés. Se puede ejecutar varias veces.
/// </summary>
public static class ConfigurarAnimacionesJugador
{
    private const string Carpeta = "Assets/_Project/Animations/";
    private const string RutaController = Carpeta + "JugadorLaberinto.controller";
    private const string RutaCaminarAlFrente = Carpeta + "CaminarAsustadoAlFrente.anim";
    // Estos FBX de Mixamo vienen sin modelo: su pose de reposo es el primer cuadro, no una pose en T, y
    // Unity deformaría el cuerpo entero. Se usa el avatar del Guardián, que tiene el mismo esqueleto bien.
    private const string RutaAvatarReferencia = "Assets/_Project/Personajes/guardian.fbx";
    private const string RutaMascara = Carpeta + "TorsoJugador.mask";
    private const string EscenaRuleta = "Assets/_Project/Scenes/RuletaCastigo_3D.unity";
    private const string NombreCapa = "Danio";

    // Velocidades del ThirdPersonController y velocidad propia de cada animación (m/s)
    private const float VelocidadCaminar = 2f, VelocidadCorrer = 5.335f;
    private const float ClipCaminar = 1.38f, ClipCorrer = 4.38f;

    // Momentos (0-1) en que cada pie toca el suelo: ahí suena el paso
    private static readonly float[] PasosCaminar = { 0.27f, 0.73f };
    private static readonly float[] PasosCorrer = { 0.10f, 0.31f, 0.59f, 0.85f };

    // Cuánto se corrige la cabeza al caminar, en grados, repartido a medias entre cuello y cabeza
    private const float SubirCabeza = 36f, GirarCabeza = -14f;

    [MenuItem("4Die/Animaciones/Poner animaciones de miedo y daño al jugador")]
    public static void Aplicar()
    {
        AnimationClip caminar = Importar("caminarAsustado", "CaminarAsustado", PasosCaminar);
        AnimationClip correr = Importar("correrAsustado", "CorrerAsustado", PasosCorrer);
        AnimationClip danio = Importar("recibirDanio", "RecibirDanio", null);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(RutaController);
        if (caminar == null || correr == null || danio == null || controller == null)
        {
            Debug.LogWarning("[4Die] Falta alguna animación, guardian.fbx como Humanoid (4Die > IA > Poner el modelo al Guardián) o JugadorLaberinto.controller: no se cambió nada.");
            return;
        }

        PonerLocomocion(controller, MirarAlFrente(caminar), correr);
        PonerReaccionDanio(controller, danio);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        PonerEnRuleta(controller);
        Debug.Log("[4Die] Animaciones de miedo y daño del jugador listas.");
    }

    // ------------------------------------------------------------------ Importación

    private static AnimationClip Importar(string archivo, string nombre, float[] pasos)
    {
        string ruta = Carpeta + archivo + ".fbx";
        var importer = AssetImporter.GetAtPath(ruta) as ModelImporter;
        Avatar referencia = AssetDatabase.LoadAllAssetsAtPath(RutaAvatarReferencia).OfType<Avatar>().FirstOrDefault(a => a.isValid && a.isHuman);
        if (importer == null || referencia == null) return null;

        bool ciclo = pasos != null;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = referencia;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;

        ModelImporterClipAnimation clip = importer.defaultClipAnimations[0];
        clip.name = nombre;
        clip.loopTime = ciclo;
        clip.loopPose = ciclo;
        clip.lockRootRotation = true;
        clip.keepOriginalOrientation = true;
        clip.lockRootHeightY = true;
        clip.keepOriginalPositionY = true;
        clip.heightOffset = 0f;
        // En los ciclos el avance se separa como root motion (que no se aplica): se mueven en el sitio
        clip.lockRootPositionXZ = !ciclo;
        clip.keepOriginalPositionXZ = !ciclo;
        if (ciclo)
            clip.events = pasos.Select(t => new AnimationEvent { functionName = "OnFootstep", time = t }).ToArray();
        importer.clipAnimations = new[] { clip };
        importer.SaveAndReimport();

        return AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
    }

    /// <summary>Copia del clip con el cuello y la cabeza levantados (el clip de un FBX no se puede editar).</summary>
    private static AnimationClip MirarAlFrente(AnimationClip original)
    {
        AnimationClip copia = Object.Instantiate(original);
        copia.name = "CaminarAsustadoAlFrente";
        foreach (EditorCurveBinding curva in AnimationUtility.GetCurveBindings(copia))
        {
            float grados;
            if (curva.propertyName is "Neck Nod Down-Up" or "Head Nod Down-Up") grados = SubirCabeza;
            else if (curva.propertyName is "Neck Turn Left-Right" or "Head Turn Left-Right") grados = GirarCabeza;
            else continue;

            AnimationCurve valores = AnimationUtility.GetEditorCurve(copia, curva);
            Keyframe[] claves = valores.keys;
            for (int i = 0; i < claves.Length; i++) claves[i].value += grados * 0.5f / 40f; // Músculo 1 = 40 grados
            valores.keys = claves;
            AnimationUtility.SetEditorCurve(copia, curva, valores);
        }

        var existente = AssetDatabase.LoadAssetAtPath<AnimationClip>(RutaCaminarAlFrente);
        if (existente == null)
        {
            AssetDatabase.CreateAsset(copia, RutaCaminarAlFrente);
            return copia;
        }
        EditorUtility.CopySerialized(copia, existente); // Conserva el GUID
        Object.DestroyImmediate(copia);
        return existente;
    }

    // ------------------------------------------------------------------ Animator

    private static void PonerLocomocion(AnimatorController controller, AnimationClip caminar, AnimationClip correr)
    {
        AnimatorState estado = controller.layers[0].stateMachine.states.Select(s => s.state).First(s => s.name == "Idle Walk Run Blend");
        var arbol = (BlendTree)estado.motion;
        ChildMotion[] hijos = arbol.children; // 0 = quieto, 1 = caminar, 2 = correr
        hijos[1].motion = caminar;
        hijos[1].threshold = VelocidadCaminar;
        hijos[1].timeScale = VelocidadCaminar / ClipCaminar;
        hijos[2].motion = correr;
        hijos[2].threshold = VelocidadCorrer;
        hijos[2].timeScale = VelocidadCorrer / ClipCorrer;
        arbol.children = hijos;
        EditorUtility.SetDirty(arbol);
    }

    private static void PonerReaccionDanio(AnimatorController controller, AnimationClip danio)
    {
        AvatarMask mascara = AssetDatabase.LoadAssetAtPath<AvatarMask>(RutaMascara);
        if (mascara == null)
        {
            mascara = new AvatarMask();
            for (var parte = AvatarMaskBodyPart.Root; parte < AvatarMaskBodyPart.LastBodyPart; parte++)
                mascara.SetHumanoidBodyPartActive(parte, parte is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head
                    or AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm
                    or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers);
            AssetDatabase.CreateAsset(mascara, RutaMascara);
        }

        if (controller.parameters.All(p => p.name != "Danio"))
            controller.AddParameter("Danio", AnimatorControllerParameterType.Trigger);
        if (controller.layers.Any(l => l.name == NombreCapa)) return;

        controller.AddLayer(NombreCapa);
        AnimatorControllerLayer[] capas = controller.layers;
        AnimatorControllerLayer capa = capas[capas.Length - 1];
        capa.defaultWeight = 1f;
        capa.avatarMask = mascara;
        capa.blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = capas;

        AnimatorStateMachine maquina = capa.stateMachine;
        AnimatorState nada = maquina.AddState("Nada"); // Sin animación: manda la capa base
        maquina.defaultState = nada;
        AnimatorState reaccion = maquina.AddState("RecibirDanio");
        reaccion.motion = danio;
        reaccion.speed = 1.5f;

        AnimatorStateTransition entrar = maquina.AddAnyStateTransition(reaccion);
        entrar.AddCondition(AnimatorConditionMode.If, 0f, "Danio");
        entrar.hasExitTime = false;
        entrar.hasFixedDuration = true;
        entrar.duration = 0.08f;
        entrar.canTransitionToSelf = true;

        AnimatorStateTransition salir = reaccion.AddTransition(nada);
        salir.hasExitTime = true;
        salir.exitTime = 0.65f;
        salir.hasFixedDuration = true;
        salir.duration = 0.25f;
    }

    // ------------------------------------------------------------------ Escena de la ruleta

    private static void PonerEnRuleta(AnimatorController controller)
    {
        var escena = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(EscenaRuleta);
        bool estabaAbierta = escena.IsValid() && escena.isLoaded;
        if (!estabaAbierta) escena = EditorSceneManager.OpenScene(EscenaRuleta, OpenSceneMode.Additive);

        foreach (GameObject raiz in escena.GetRootGameObjects())
        {
            foreach (CargadorPersonaje3D cargador in raiz.GetComponentsInChildren<CargadorPersonaje3D>(true))
            {
                Animator animator = cargador.GetComponent<Animator>();
                if (animator == null || animator.runtimeAnimatorController == controller) continue;
                animator.runtimeAnimatorController = controller;
                EditorUtility.SetDirty(animator);
                EditorSceneManager.MarkSceneDirty(escena);
            }
        }

        if (estabaAbierta) return; // La guarda el usuario
        if (escena.isDirty) EditorSceneManager.SaveScene(escena);
        EditorSceneManager.CloseScene(escena, true);
    }
}
