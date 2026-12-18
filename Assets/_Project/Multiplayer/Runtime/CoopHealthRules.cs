using System;

namespace FourDie.Multiplayer
{
    public static class CoopHealthRules
    {
        public static float Damage(float hp, float amount) =>
            hp > 0f && PositiveFinite(amount) ? Math.Max(0f, hp - amount) : hp;

        public static float Heal(float hp, float maximum, float amount) =>
            hp > 0f && PositiveFinite(amount) ? Math.Min(maximum, hp + amount) : hp;

        public static bool PositiveFinite(float value) =>
            value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        public static float ZoneDamage(float hp, bool instant, float rate, float stepSeconds)
            => instant ? hp : rate * stepSeconds;

        public static bool TryConsume(ref uint consumed, int index)
        {
            if (index < 0 || index >= 32) return false;
            uint bit = 1u << index;
            if ((consumed & bit) != 0) return false;
            consumed |= bit;
            return true;
        }
    }

    public struct CoopZoneExposure
    {
        private ulong previousStep;
        public float Seconds { get; private set; }

        public bool TrySample(ulong step, float dt)
        {
            if (step <= previousStep || !CoopHealthRules.PositiveFinite(dt)) return false;
            if (step != previousStep + 1) Seconds = 0f;
            Seconds += dt;
            previousStep = step;
            return true;
        }
    }

    // La ventana de contacto procede de Laberinto3DController.OnControllerColliderHit.
    public struct CoopCrystalContact
    {
        private const float Grace = 0.15f;
        private float remaining;
        public bool Active => remaining > 0f;
        public float Exposure { get; private set; }

        public float Step(bool touched, float dt, float impact, float perSecond)
        {
            bool started = touched && !Active;
            float damage = started ? impact : 0f;
            if (started) Exposure = 0f;
            if (touched) remaining = Grace;
            float timeInContact = Math.Min(remaining, dt);
            remaining = Math.Max(0f, remaining - dt);
            Exposure += timeInContact;
            return damage + timeInContact * perSecond;
        }
    }
}
