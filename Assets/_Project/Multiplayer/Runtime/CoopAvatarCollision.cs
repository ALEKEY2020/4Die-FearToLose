using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>Resuelve un paso de física del avatar. El motor de red solo lo llama en el servidor.</summary>
    public sealed class CoopAvatarCollision
    {
        public const string AvatarLayer = "CoopAvatar";
        private const float ProbeLift = 0.08f;
        private readonly CharacterController body;
        private readonly PhysicsScene world;
        private readonly CoopJumpMotion jump = new CoopJumpMotion();
        private readonly float stepOffset;
        private readonly float minGroundNormal;
        private readonly int groundMask;
        private readonly RaycastHit[] groundHits = new RaycastHit[16];

        public bool Grounded { get; private set; }
        public bool HadSupport { get; private set; }
        public bool StartedJump { get; private set; }
        public CollisionFlags Contacts { get; private set; }
        public float VerticalVelocity => jump.Velocity;
        internal void CancelPendingJump() => jump.CancelPending();

        public static bool HasCollisionSetup(CharacterController controller)
        {
            int layer = LayerMask.NameToLayer(AvatarLayer);
            return controller != null && layer >= 0 && controller.gameObject.layer == layer
                && Physics.GetIgnoreLayerCollision(layer, layer) && !Physics.GetIgnoreLayerCollision(layer, 0);
        }

        public CoopAvatarCollision(CharacterController controller)
        {
            body = controller;
            world = body.gameObject.scene.GetPhysicsScene();
            stepOffset = body.stepOffset;
            minGroundNormal = Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad);
            int layer = body.gameObject.layer;
            for (int other = 0; other < 32; other++)
                if (other != layer && !Physics.GetIgnoreLayerCollision(layer, other)) groundMask |= 1 << other;
        }

        public Vector3 Move(Vector3 horizontalVelocity, CoopMotorTuning tuning, bool pressed, bool held, float dt)
        {
            HadSupport = jump.Velocity <= 0 && HasWalkableSupport();
            float beforeImpulse = jump.Velocity;
            float vertical = jump.Step(tuning, HadSupport, pressed, held, dt);
            StartedJump = beforeImpulse <= 0 && vertical > 0;

            // Una cápsula en el aire no puede usar el escalón automático para trepar un borde.
            float step = HadSupport && vertical <= 0 ? stepOffset : 0f;
            if (body.stepOffset != step) body.stepOffset = step;
            Vector3 start = body.transform.position;
            Contacts = body.Move((horizontalVelocity + Vector3.up * vertical) * dt);

            if ((Contacts & CollisionFlags.Above) != 0) jump.HitCeiling();
            Grounded = vertical <= 0 && (Contacts & CollisionFlags.Below) != 0 && HasWalkableSupport();
            if (Grounded) jump.HitGround();
            return body.transform.position - start;
        }

        private bool HasWalkableSupport()
        {
            float probeRadius = body.radius * 0.9f;
            // La cápsula del avatar tiene escala 1 y su eje permanece vertical.
            Vector3 center = body.transform.TransformPoint(body.center);
            Vector3 origin = center + Vector3.up * (body.radius - body.height * 0.5f + ProbeLift);
            float distance = ProbeLift + (body.radius - probeRadius) + 2.5f * body.skinWidth;
            int count = world.SphereCast(origin, probeRadius, Vector3.down, groundHits,
                distance, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (groundHits[i].normal.y >= minGroundNormal) return true;
            return false;
        }
    }
}
