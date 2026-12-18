using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FourDie.Multiplayer.Editor
{
    public static class CoopAnimationChecks
    {
        private const string Controller = "Assets/_Project/Multiplayer/Resources/CoopLocomotion.controller";
        private const string Characters = "Assets/_Project/Personajes/";
        private const float Dt = 0.02f;

        [MenuItem("4Die/Multiplayer/Probar animaciones de los tres personajes")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Ejecuta esta prueba fuera de Play Mode.");

            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
            string[] clips = { "Idle", "CaminarAsustadoAlFrente", "CorrerAsustado", "JumpStart",
                "InAir", "JumpLand", "Walk_N_Land", "Run_N_Land" };
            Require(controller != null && clips.All(name => controller.animationClips.Any(
                clip => clip.name == name && clip.humanMotion && clip.length > 0)), "clips Humanoid originales");

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                string[] names = { "personajeAlberto", "Judy", "personajeAndres", "Judy" };
                var views = new CoopAvatarAnimation[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    string path = Characters + names[i] + ".fbx";
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var rig = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>()
                        .FirstOrDefault(a => a.isHuman && a.isValid);
                    Require(model != null && rig != null, names[i] + " tiene Avatar Humanoid válido");
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                    instance.transform.position = Vector3.right * (3 * i);
                    views[i] = new CoopAvatarAnimation(instance, rig, controller, 0);
                    Require(views[i].Animator.GetBoneTransform(HumanBodyBones.Hips) != null
                        && views[i].Animator.GetBoneTransform(HumanBodyBones.LeftFoot) != null,
                        names[i] + " enlaza huesos del modelo");
                    AssertClip(views[i], "Idle");
                }

                foreach (var view in views)
                {
                    var model = view.Animator.transform;
                    var initialPosition = model.position;
                    var initialRotation = model.rotation;
                    var foot = view.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var initialFoot = foot.localRotation;
                    Settle(view, CoopAnimationPhase.Locomotion, 2);
                    AssertClip(view, "CaminarAsustadoAlFrente");
                    Require(Quaternion.Angle(initialFoot, foot.localRotation) > 0.1f, "el clip mueve huesos del personaje");
                    float time = view.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    Settle(view, CoopAnimationPhase.Locomotion, 5.335f);
                    AssertClip(view, "CorrerAsustado");
                    Require(view.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime > time,
                        "el cambio de velocidad conserva el ciclo");

                    Settle(view, CoopAnimationPhase.JumpStart, 2);
                    AssertClip(view, "JumpStart");
                    Settle(view, CoopAnimationPhase.InAir, 2);
                    AssertClip(view, "InAir");
                    Settle(view, CoopAnimationPhase.JumpLand, 0);
                    AssertClip(view, "JumpLand");
                    Settle(view, CoopAnimationPhase.JumpLand, 2);
                    AssertClip(view, "Walk_N_Land");
                    Settle(view, CoopAnimationPhase.JumpLand, 5.335f);
                    AssertClip(view, "Run_N_Land");
                    Settle(view, CoopAnimationPhase.Locomotion, 0);
                    AssertClip(view, "Idle");
                    Require(Vector3.Distance(model.position, initialPosition) < 0.001f
                        && Quaternion.Angle(model.rotation, initialRotation) < 0.1f,
                        "las animaciones no desplazan ni giran el modelo");
                }

                Settle(views[1], CoopAnimationPhase.Locomotion, 2);
                AssertClip(views[1], "CaminarAsustadoAlFrente");
                AssertClip(views[3], "Idle");
                Debug.Log("[4Die Animación] PASS: ocho clips, tres rigs y Judy repetida con estado independiente.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void Settle(CoopAvatarAnimation view, CoopAnimationPhase phase, float speed)
        {
            ushort sample = CoopAnimationMotion.Pack(phase, speed);
            for (int i = 0; i < 20; i++)
            {
                view.Apply(sample, Dt);
                view.Animator.Update(Dt);
            }
        }

        private static void AssertClip(CoopAvatarAnimation view, string name)
        {
            var clip = view.Animator.GetCurrentAnimatorClipInfo(0).OrderByDescending(c => c.weight).FirstOrDefault().clip;
            Require(clip != null && clip.name == name, view.Animator.name + ": se esperaba " + name
                + ", se obtuvo " + (clip != null ? clip.name : "ningún clip"));
        }

        private static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException("[4Die Animación] FAIL: " + reason);
        }
    }
}
