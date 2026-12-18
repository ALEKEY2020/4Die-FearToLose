using System;

namespace FourDie.Multiplayer
{
    public enum CoopAnimationPhase : byte { Locomotion, JumpStart, InAir, JumpLand }

    /// <summary>Una muestra de animación calculada por el Host a partir de un paso físico.</summary>
    public sealed class CoopAnimationMotion
    {
        private const float AirDelay = 0.10f;
        private const float TakeoffTime = 0.22f;
        private const float LandingTime = 0.24f;
        private CoopAnimationPhase phase;
        private bool hasGrounded;
        private float airTime, remaining;

        public ushort Step(float planarSpeed, bool grounded, bool jumped, float dt)
        {
            remaining = Math.Max(0f, remaining - dt);
            if (jumped)
            {
                phase = CoopAnimationPhase.JumpStart;
                remaining = TakeoffTime;
                airTime = 0f;
            }
            else if (grounded)
            {
                hasGrounded = true;
                airTime = 0f;
                if (phase == CoopAnimationPhase.JumpStart || phase == CoopAnimationPhase.InAir)
                {
                    phase = CoopAnimationPhase.JumpLand;
                    remaining = LandingTime;
                }
                else if (remaining <= 0f) phase = CoopAnimationPhase.Locomotion;
            }
            else
            {
                airTime += dt;
                // El pequeño descenso inicial del spawn y los bordes de un escalón no disparan InAir.
                if (phase == CoopAnimationPhase.JumpStart)
                {
                    if (remaining <= 0f) phase = CoopAnimationPhase.InAir;
                }
                else if (hasGrounded && airTime >= AirDelay) phase = CoopAnimationPhase.InAir;
                else if (phase == CoopAnimationPhase.JumpLand && remaining <= 0f)
                    phase = CoopAnimationPhase.Locomotion;
            }
            return Pack(phase, planarSpeed);
        }

        public static ushort Pack(CoopAnimationPhase phase, float planarSpeed)
        {
            int speed = float.IsNaN(planarSpeed) || float.IsInfinity(planarSpeed) || planarSpeed < 0.10f
                ? 0 : (int)Math.Round(Math.Min(planarSpeed, 12f) * 20f);
            return (ushort)(((int)phase << 8) | speed);
        }

        public static CoopAnimationPhase Phase(ushort sample) => (CoopAnimationPhase)((sample >> 8) & 3);
        public static float Speed(ushort sample) => (sample & 255) / 20f;
    }
}
