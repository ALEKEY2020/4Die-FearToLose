using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Configuración AUTOMÁTICA de la animación de muerte para todos los personajes.
/// La ejecución automática es opcional (menú 4Die > Animaciones), desactivada por defecto.
/// La revisión manual conserva el comportamiento original. Abrir/importar el proyecto
/// no debe guardar escenas ni reimportar personajes sin una acción explícita.
///
/// 1) Todo FBX "*@Muerte*.fbx" en Assets/_Project/Animations se importa como Humanoid, sin loop
///    y con la raíz horneada (sirve para Alberto, Judy, Andrés y cualquier personaje Humanoid nuevo).
/// 2) Todos los AnimatorController de Assets/_Project reciben el trigger "Die" + estado "Die"
///    (incluye LobbyCharacterController y JugadorLaberinto, que es la copia del de Starter Assets).
/// 3) El jugador de cada escena con Laberinto3DController usa JugadorLaberinto.controller.
/// 4) El prefab de red del coop recibe un modelo humanoide si todavía es solo una cápsula.
/// </summary>
[InitializeOnLoad]
public class ConfigurarAnimacionMuerte : AssetPostprocessor
{
    private const string CarpetaProyecto = "Assets/_Project";
    private const string CarpetaAnimaciones = "Assets/_Project/Animations";
    private const string CarpetaEscenas = "Assets/_Project/Scenes";
    private const string RutaControllerOriginal = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
    private const string RutaControllerJugador = "Assets/_Project/Animations/JugadorLaberinto.controller";
    private const string RutaPrefabCoop = "Assets/_Project/Multiplayer/Generated/CoopPlayer_Network.prefab";

    public const string ParametroMuerte = "Die";
    public const string EstadoMuerte = "Die";

    private static bool programado;
    private static bool ejecutando;
    private const string ClaveAutomatica = "4Die.Animaciones.ConfiguracionAutomatica";

    [MenuItem("4Die/Animaciones/Configuración automática")]
    private static void AlternarAutomatica()
    {
        EditorPrefs.SetBool(ClaveAutomatica, !EditorPrefs.GetBool(ClaveAutomatica, false));
        Programar();
    }

    [MenuItem("4Die/Animaciones/Configuración automática", true)]
    private static bool MostrarAutomatica()
    {
        Menu.SetChecked("4Die/Animaciones/Configuración automática", EditorPrefs.GetBool(ClaveAutomatica, false));
        return true;
    }

    static ConfigurarAnimacionMuerte()
    {
        EditorApplication.playModeStateChanged += estado =>
        {
            if (estado == PlayModeStateChange.EnteredEditMode) Programar();
        };
        Programar();
    }

    private static void Programar()
    {
        if (!EditorPrefs.GetBool(ClaveAutomatica, false) || Application.isBatchMode) return;
        if (programado) return;
        programado = true;
        EditorApplication.delayCall += () =>
        {
            programado = false;
            if (!EditorPrefs.GetBool(ClaveAutomatica, false) || Application.isBatchMode) return;
            Ejecutar(false);
        };
    }

    private static void OnPostprocessAllAssets(string[] importados, string[] borrados, string[] movidos, string[] origenMovidos)
    {
        if (ejecutando) return;
        bool relevante = importados.Concat(movidos).Any(p =>
            p.StartsWith(CarpetaProyecto, StringComparison.Ordinal) &&
            (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".controller", StringComparison.OrdinalIgnoreCase)));
        if (relevante) Programar();
    }

    [MenuItem("4Die/Animaciones/Revisar animación de muerte ahora")]
    private static void EjecutarManual() => Ejecutar(true);

    private static void Ejecutar(bool informar)
    {
        if (ejecutando) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            Programar(); // Reintentar cuando el editor termine de compilar/importar.
            return;
        }

        ejecutando = true;
        var cambios = new List<string>();
        try
        {
            string rutaFbx = BuscarFbxMuerte();
            if (rutaFbx == null)
            {
                if (informar)
                    EditorUtility.DisplayDialog("4Die", $"No hay ningún '*@Muerte*.fbx' en {CarpetaAnimaciones}.", "OK");
                return;
            }

            if (ConfigurarImportacion(rutaFbx)) cambios.Add($"importado como Humanoid: {Path.GetFileName(rutaFbx)}");

            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(rutaFbx)
                .OfType<AnimationClip>()
                .FirstOrDefault(a => !a.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (clip == null)
            {
                Debug.LogWarning($"[4Die] {rutaFbx} no contiene un clip de animación.");
                return;
            }

            AnimatorController controllerJugador = AsegurarControllerJugador(cambios);

            foreach (string guid in AssetDatabase.FindAssets("t:AnimatorController", new[] { CarpetaProyecto }))
            {
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(AssetDatabase.GUIDToAssetPath(guid));
                if (controller == null || controller.name == ConfigurarModeloGuardian.NombreController) continue; // El Guardián no muere
                if (AsegurarEstadoMuerte(controller, clip))
                    cambios.Add($"estado Die en {controller.name}");
            }

            if (controllerJugador != null) AsignarEnEscenas(controllerJugador, cambios);
            AsegurarModeloCoop(cambios);

            if (cambios.Count > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[4Die] Animación de muerte configurada automáticamente:\n• " + string.Join("\n• ", cambios));
            }

            if (informar)
                EditorUtility.DisplayDialog("4Die", cambios.Count > 0
                    ? "Cambios aplicados:\n• " + string.Join("\n• ", cambios)
                    : "Todo estaba configurado. No hubo cambios.", "OK");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            ejecutando = false;
        }
    }

    private static string BuscarFbxMuerte()
    {
        return AssetDatabase.FindAssets("t:Model", new[] { CarpetaAnimaciones })
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => Path.GetFileName(p).IndexOf("@Muerte", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static bool ConfigurarImportacion(string rutaFbx)
    {
        var importer = AssetImporter.GetAtPath(rutaFbx) as ModelImporter;
        if (importer == null) return false;

        bool cambia = importer.animationType != ModelImporterAnimationType.Human
                      || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                      || !importer.importAnimation;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
            cambia = true;
        }

        foreach (ModelImporterClipAnimation c in clips)
        {
            // El jugador usa CharacterController sin root motion: la raíz se hornea en la pose
            // para que el cuerpo caiga visualmente sin desplazar el GameObject.
            cambia |= c.name != "Muerte" || c.loopTime || c.loopPose
                      || !c.lockRootRotation || !c.keepOriginalOrientation
                      || !c.lockRootHeightY || !c.keepOriginalPositionY
                      || !c.lockRootPositionXZ || !c.keepOriginalPositionXZ;

            c.name = "Muerte";
            c.loopTime = false;
            c.loopPose = false;
            c.lockRootRotation = true;
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalPositionXZ = true;
        }

        if (!cambia) return false;

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return true;
    }

    private static AnimatorController AsegurarControllerJugador(List<string> cambios)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(RutaControllerJugador) == null)
        {
            if (!AssetDatabase.CopyAsset(RutaControllerOriginal, RutaControllerJugador))
            {
                Debug.LogWarning($"[4Die] No se pudo duplicar {RutaControllerOriginal}.");
                return null;
            }
            cambios.Add("creado JugadorLaberinto.controller (copia de Starter Assets)");
        }
        return AssetDatabase.LoadAssetAtPath<AnimatorController>(RutaControllerJugador);
    }

    private static bool AsegurarEstadoMuerte(AnimatorController controller, AnimationClip clip)
    {
        if (controller.layers.Length == 0) return false;
        bool cambio = false;

        if (!controller.parameters.Any(p => p.name == ParametroMuerte && p.type == AnimatorControllerParameterType.Trigger))
        {
            controller.AddParameter(ParametroMuerte, AnimatorControllerParameterType.Trigger);
            cambio = true;
        }

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState estado = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == EstadoMuerte);
        if (estado == null)
        {
            estado = sm.AddState(EstadoMuerte, new Vector3(500f, -120f, 0f));
            cambio = true;
        }

        if (estado.motion != clip)
        {
            estado.motion = clip;
            cambio = true;
        }

        // Any State -> Die una sola vez. Die no tiene salidas: el cuerpo queda en el suelo.
        bool tieneTransicion = sm.anyStateTransitions.Any(t =>
            t.destinationState == estado && t.conditions.Any(c => c.parameter == ParametroMuerte));
        if (!tieneTransicion)
        {
            AnimatorStateTransition alMorir = sm.AddAnyStateTransition(estado);
            alMorir.AddCondition(AnimatorConditionMode.If, 0f, ParametroMuerte);
            alMorir.hasExitTime = false;
            alMorir.duration = 0.15f;
            alMorir.canTransitionToSelf = false;
            cambio = true;
        }

        if (cambio) EditorUtility.SetDirty(controller);
        return cambio;
    }

    private static void AsignarEnEscenas(AnimatorController controllerJugador, List<string> cambios)
    {
        string guidController = AssetDatabase.AssetPathToGUID(RutaControllerJugador);
        string guidScript = GuidDeScript(nameof(Laberinto3DController));
        string guidCursor = GuidDeScript(nameof(ControlCursorJuego));
        if (string.IsNullOrEmpty(guidScript)) return;

        foreach (string rutaEscena in AssetDatabase.FindAssets("t:Scene", new[] { CarpetaEscenas }).Select(AssetDatabase.GUIDToAssetPath))
        {
            Scene escena = SceneManager.GetSceneByPath(rutaEscena);
            bool estabaAbierta = escena.IsValid() && escena.isLoaded;

            if (!estabaAbierta)
            {
                // Filtro rápido sin abrir la escena: debe usar el script y aún faltarle el controller o el control de cursor.
                string texto = File.ReadAllText(rutaEscena);
                bool completa = texto.Contains(guidController) && (string.IsNullOrEmpty(guidCursor) || texto.Contains(guidCursor));
                if (!texto.Contains(guidScript) || completa) continue;
                escena = EditorSceneManager.OpenScene(rutaEscena, OpenSceneMode.Additive);
            }

            bool estabaSucia = estabaAbierta && escena.isDirty;
            bool asignado = false;

            foreach (GameObject raiz in escena.GetRootGameObjects())
            {
                foreach (Laberinto3DController jugador in raiz.GetComponentsInChildren<Laberinto3DController>(true))
                {
                    // Control de cursor fijo en la escena para que su sensibilidad se edite y se guarde en el Inspector.
                    if (jugador.GetComponent<ControlCursorJuego>() == null)
                    {
                        jugador.gameObject.AddComponent<ControlCursorJuego>();
                        cambios.Add($"ControlCursorJuego agregado al jugador de {escena.name}");
                        asignado = true;
                    }

                    Animator animator = jugador.GetComponent<Animator>();
                    if (animator == null || animator.runtimeAnimatorController == controllerJugador) continue;
                    animator.runtimeAnimatorController = controllerJugador;
                    EditorUtility.SetDirty(animator);
                    asignado = true;
                }
            }

            if (asignado)
            {
                EditorSceneManager.MarkSceneDirty(escena);
                // No guardar por el usuario si ya tenía cambios sin guardar en esa escena.
                if (!estabaSucia) EditorSceneManager.SaveScene(escena);
                cambios.Add($"escena {escena.name} actualizada (Animator con Die + control de cursor)");
            }

            if (!estabaAbierta) EditorSceneManager.CloseScene(escena, true);
        }
    }

    private static string GuidDeScript(string nombreClase)
    {
        return AssetDatabase.FindAssets(nombreClase + " t:MonoScript")
            .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == nombreClase);
    }

    private static void AsegurarModeloCoop(List<string> cambios)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RutaPrefabCoop) == null) return;

        GameObject raiz = PrefabUtility.LoadPrefabContents(RutaPrefabCoop);
        try
        {
            if (raiz.GetComponentInChildren<Animator>(true) != null) return;
            if (!FourDie.Multiplayer.Editor.CreateCoopPrototype.AgregarModeloHumanoide(raiz)) return;
            PrefabUtility.SaveAsPrefabAsset(raiz, RutaPrefabCoop);
            cambios.Add("modelo humanoide agregado a CoopPlayer_Network");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(raiz);
        }
    }
}
