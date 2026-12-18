using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer.Editor
{
    /// <summary>Pruebas de CharacterController en una escena temporal con física aislada.</summary>
    public static class CoopCollisionChecks
    {
        private const float Dt = 0.02f;
        private const float Sprint = 5.335f;
        private static readonly CoopMotorTuning Tuning = new CoopMotorTuning
        {
            Height = 1.2f, Gravity = -15f, Coyote = 0.15f, Buffer = 0.15f,
            JumpCooldown = 0.3f, JumpCut = 0.5f, FallMultiplier = 1.5f
        };

        [MenuItem("4Die/Multiplayer/Probar colisiones en escena temporal (Play Mode)")]
        public static void Run()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Inicia Play Mode en el menú para ejecutar esta prueba.");
            var prefab = Resources.Load<GameObject>("CoopLevelAvatar");
            var template = prefab != null ? prefab.GetComponent<CharacterController>() : null;
            Require(CoopAvatarCollision.HasCollisionSetup(template), "capa CoopAvatar y matriz del prefab");

            var scene = SceneManager.CreateScene("[Prueba colisiones 4Die]", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try
            {
                Walls(scene, template);
                CrossPlayers(scene, template);
                Steps(scene, template);
                Slopes(scene, template);
                CeilingAndFall(scene, template);
                Debug.Log("[4Die Colisiones] PASS: paredes finas, esquina, deslizamiento, cruce, escalones, pendientes, techo y caída.");
            }
            finally
            {
                SceneManager.UnloadSceneAsync(scene);
            }
        }

        private static void Walls(Scene scene, CharacterController template)
        {
            Floor(scene, Vector3.zero);
            Box(scene, new Vector3(0, 2, 0), new Vector3(0.06f, 4, 12));
            Box(scene, new Vector3(-3, 2, 3), new Vector3(6, 4, 0.06f));
            var body = Body(scene, template, new Vector3(-2, 0.08f, 0));
            var motor = new CoopAvatarCollision(body);
            Advance(motor, Vector3.right * Sprint, 60);
            Require(body.transform.position.x < -0.40f && (motor.Contacts & CollisionFlags.Sides) != 0,
                "carrera frontal detenida por pared fina");
            Advance(motor, Vector3.forward * 2f, 20);
            Require(body.transform.position.z > 0.65f && body.transform.position.x < -0.40f,
                "avance paralelo pegado a la pared");
            Advance(motor, new Vector3(1, 0, 1).normalized * Sprint, 65);
            Require(body.transform.position.z > 2.1f && body.transform.position.z < 2.6f
                && body.transform.position.x < -0.40f, "avance diagonal hasta la esquina sin atravesarla");
            Advance(motor, Vector3.left * 2f, 30);
            Require(body.transform.position.x < -1.3f, "el avatar se separa de la esquina");
        }

        private static void CrossPlayers(Scene scene, CharacterController template)
        {
            var origin = Vector3.forward * 30;
            Floor(scene, origin);
            Box(scene, origin + new Vector3(2.5f, 2, 0), new Vector3(0.06f, 4, 6));
            var a = Body(scene, template, origin + new Vector3(-1.5f, 0.08f, 0));
            var b = Body(scene, template, origin + new Vector3(1.5f, 0.08f, 0));
            var first = new CoopAvatarCollision(a);
            var second = new CoopAvatarCollision(b);
            for (int i = 0; i < 58; i++)
            {
                first.Move(Vector3.right * Sprint, Tuning, false, false, Dt);
                second.Move(Vector3.left * Sprint, Tuning, false, false, Dt);
            }
            Require(a.transform.position.x > 1.8f && b.transform.position.x < -1.8f, "las dos cápsulas se cruzan");
            Require(a.transform.position.x < 2.1f && (first.Contacts & CollisionFlags.Sides) != 0,
                "después del cruce la pared sigue bloqueando");

            var upper = Body(scene, template, origin + new Vector3(-1.5f, 3, 2));
            var lower = Body(scene, template, origin + new Vector3(-1.5f, 0.08f, 2));
            var fall = new CoopAvatarCollision(upper);
            Advance(fall, Vector3.zero, 75);
            Require(fall.Grounded && upper.transform.position.y < 0.12f && lower.enabled,
                "otro avatar tampoco sirve de suelo");
        }

        private static void Steps(Scene scene, CharacterController template)
        {
            var origin = Vector3.forward * 60;
            Floor(scene, origin);
            Box(scene, origin + new Vector3(0.5f, 0.1f, 0), new Vector3(1, 0.2f, 5));
            Box(scene, origin + new Vector3(1.6f, 0.5f, 0), new Vector3(1.2f, 1, 5));
            var body = Body(scene, template, origin + new Vector3(-1.2f, 0.08f, 0));
            var motor = new CoopAvatarCollision(body);
            Advance(motor, Vector3.right * 2f, 42);
            Require(body.transform.position.x > 0.2f && body.transform.position.y > 0.17f,
                "sube un escalón de 0,20 m desde el suelo");
            Advance(motor, Vector3.right * Sprint, 35);
            Require(body.transform.position.x < 0.65f && body.transform.position.y < 0.35f,
                "la cápsula no trepa el escalón alto");
        }

        private static void Slopes(Scene scene, CharacterController template)
        {
            var origin = Vector3.forward * 90;
            Floor(scene, origin);
            Ramp(scene, origin, 25f);
            var body = Body(scene, template, origin + new Vector3(-1, 0.08f, 0));
            Advance(new CoopAvatarCollision(body), Vector3.right * 2f, 63);
            Require(body.transform.position.y > 0.52f, "sube rampa caminable de 25°");

            var steepOrigin = origin + new Vector3(0, 2, 7);
            Ramp(scene, steepOrigin, 60f);
            var steep = Body(scene, template, steepOrigin + new Vector3(0.7f, 3f, 0));
            var motor = new CoopAvatarCollision(steep);
            bool hitSlope = false;
            for (int i = 0; i < 42; i++)
            {
                motor.Move(Vector3.zero, Tuning, hitSlope, true, Dt);
                if (motor.Contacts != CollisionFlags.None) hitSlope = true;
                Require(!motor.Grounded && !motor.StartedJump, "la cara de 60° no da apoyo ni permite saltar");
                if (hitSlope && i >= 30) break;
            }
            Require(hitSlope, "la cápsula tocó la pendiente no caminable");
        }

        private static void CeilingAndFall(Scene scene, CharacterController template)
        {
            var origin = Vector3.forward * 120;
            Floor(scene, origin);
            Box(scene, origin + new Vector3(-3, 2.35f, 0), new Vector3(2, 0.2f, 4));
            var body = Body(scene, template, origin + new Vector3(-3, 0.08f, 0));
            var motor = new CoopAvatarCollision(body);
            Advance(motor, Vector3.zero, 15);
            Require(motor.Grounded, "suelo debajo del techo");
            motor.Move(Vector3.zero, Tuning, true, true, Dt);
            Require(motor.StartedJump && body.stepOffset == 0, "el salto desactiva el escalón automático");
            bool touchedCeiling = false;
            for (int i = 0; i < 25; i++)
            {
                motor.Move(Vector3.zero, Tuning, false, true, Dt);
                if ((motor.Contacts & CollisionFlags.Above) != 0)
                    touchedCeiling |= motor.VerticalVelocity <= 0;
            }
            Require(touchedCeiling && motor.Grounded && body.transform.position.y < 0.12f,
                "techo corta el ascenso y la cápsula vuelve al suelo");

            Box(scene, origin + new Vector3(1, 0.75f, 0), new Vector3(2, 1.5f, 4));
            var ledge = Body(scene, template, origin + new Vector3(1, 1.58f, 0));
            var drop = new CoopAvatarCollision(ledge);
            Advance(drop, Vector3.zero, 15);
            Require(drop.Grounded, "apoyo en superficie elevada");
            bool falling = false;
            for (int i = 0; i < 65; i++)
            {
                drop.Move(Vector3.right * 2f, Tuning, false, false, Dt);
                falling |= !drop.Grounded && drop.VerticalVelocity < -3f && ledge.stepOffset == 0;
            }
            Require(falling && drop.Grounded && ledge.transform.position.y < 0.12f,
                "caída desde el borde y aterrizaje estable");
        }

        private static void Advance(CoopAvatarCollision motor, Vector3 velocity, int steps)
        {
            for (int i = 0; i < steps; i++) motor.Move(velocity, Tuning, false, false, Dt);
        }

        private static CharacterController Body(Scene scene, CharacterController template, Vector3 position)
        {
            var go = new GameObject("Cápsula de prueba") { layer = template.gameObject.layer };
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = position;
            var body = go.AddComponent<CharacterController>();
            body.center = template.center;
            body.radius = template.radius;
            body.height = template.height;
            body.slopeLimit = template.slopeLimit;
            body.stepOffset = template.stepOffset;
            body.skinWidth = template.skinWidth;
            body.minMoveDistance = template.minMoveDistance;
            Physics.SyncTransforms();
            return body;
        }

        private static void Floor(Scene scene, Vector3 origin)
            => Box(scene, origin + Vector3.down * 0.5f, new Vector3(25, 1, 12));

        private static void Ramp(Scene scene, Vector3 foot, float angle)
        {
            var rotation = Quaternion.Euler(0, 0, angle);
            Box(scene, foot + rotation * new Vector3(2, -0.125f, 0), new Vector3(4, 0.25f, 4), rotation);
        }

        private static void Box(Scene scene, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject("Geometría de prueba");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[4Die Colisiones] FAIL: " + message);
        }
    }
}
