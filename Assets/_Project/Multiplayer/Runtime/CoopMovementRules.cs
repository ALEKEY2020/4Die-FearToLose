using System;

namespace FourDie.Multiplayer
{
    public readonly struct CoopMovementInput
    {
        public readonly float X, Z, Yaw;
        public readonly bool Sprint, JumpHeld, Active;
        public readonly uint Sequence, JumpSerial;

        public CoopMovementInput(float x, float z, float yaw, bool sprint, bool jumpHeld, uint sequence, uint jumpSerial, bool active = true)
        { X = x; Z = z; Yaw = yaw; Sprint = sprint; JumpHeld = jumpHeld; Sequence = sequence; JumpSerial = jumpSerial; Active = active; }
    }

    /// <summary>Un buzón por avatar. Solo acepta entrada del propietario, usando tiempo del servidor.</summary>
    public sealed class CoopInputGate
    {
        public const double Timeout = 0.5;
        public const int MaxPacketsPerSecond = 60;
        private readonly ulong owner;
        private bool received, pendingJump;
        private CoopMovementInput last;
        private double receivedAt, window;
        private int packets;
        public int Accepted { get; private set; }
        public int Rejected { get; private set; }
        internal double LastAcceptedAt => receivedAt;

        public CoopInputGate(ulong ownerId) { owner = ownerId; }
        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Newer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;

        public bool Accept(ulong sender, CoopMovementInput input, double now)
        {
            long jumps = received ? unchecked((int)(input.JumpSerial - last.JumpSerial)) : (long)input.JumpSerial;
            if (sender != owner || double.IsNaN(now) || double.IsInfinity(now) || now < 0
                || !Finite(input.X) || !Finite(input.Z) || !Finite(input.Yaw)
                || Math.Abs(input.X) > 1.01f || Math.Abs(input.Z) > 1.01f || Math.Abs(input.Yaw) > 360f
                || (received && (!Newer(input.Sequence, last.Sequence) || now < receivedAt))
                || jumps < 0 || jumps > 8)
            { Rejected++; return false; }
            if (!received || now - window >= 1) { window = now; packets = 0; }
            if (packets >= MaxPacketsPerSecond) { Rejected++; return false; }
            float length = (float)Math.Sqrt(input.X * input.X + input.Z * input.Z);
            float divisor = Math.Max(1f, length);
            float yaw = (input.Yaw % 360f + 360f) % 360f;
            last = new CoopMovementInput(input.Active ? input.X / divisor : 0, input.Active ? input.Z / divisor : 0, yaw,
                input.Active && input.Sprint, input.Active && input.JumpHeld, input.Sequence, input.JumpSerial, input.Active);
            pendingJump = input.Active && (pendingJump || jumps > 0);
            receivedAt = now;
            received = true;
            packets++;
            Accepted++;
            return true;
        }

        public bool Read(double now, out CoopMovementInput input, out bool jumpPressed)
        {
            bool fresh = received && now >= receivedAt && now - receivedAt <= Timeout;
            input = fresh ? last : new CoopMovementInput(0, 0, last.Yaw, false, false, last.Sequence, last.JumpSerial, false);
            jumpPressed = fresh && pendingJump;
            // Un paso con una marca anterior a la recepción no debe consumir el flanco.
            if (received && now >= receivedAt) pendingJump = false;
            return fresh;
        }
    }

    public struct CoopMotorTuning
    {
        public float Walk, Sprint, Acceleration, RotationSmooth, Height, Gravity;
        public float Coyote, Buffer, JumpCooldown, JumpCut, FallMultiplier;
    }

    /// <summary>Salto/gravedad sin entrada global ni física local del cliente; lo avanza únicamente el host.</summary>
    public sealed class CoopJumpMotion
    {
        public float Velocity { get; private set; }
        private float coyote, buffer, cooldown;
        private bool cut;

        public float Step(CoopMotorTuning settings, bool grounded, bool pressed, bool held, float dt)
        {
            cooldown = Math.Max(0, cooldown - dt);
            buffer = pressed ? settings.Buffer : Math.Max(0, buffer - dt);
            // El apoyo habilita un salto. Solo HitGround, tras el contacto físico, frena una caída.
            if (grounded && Velocity <= 0)
            { coyote = settings.Coyote; cut = false; }
            else coyote = Math.Max(0, coyote - dt);
            if (buffer > 0 && coyote > 0 && cooldown <= 0)
            {
                Velocity = (float)Math.Sqrt(settings.Height * -2 * settings.Gravity);
                buffer = coyote = 0;
                cooldown = settings.JumpCooldown;
                cut = false;
            }
            if (Velocity > 0 && !held && !cut) { Velocity *= settings.JumpCut; cut = true; }
            Velocity = Math.Max(-53, Velocity + settings.Gravity * (Velocity < 0 ? settings.FallMultiplier : 1) * dt);
            return Velocity;
        }

        internal void CancelPending() { buffer = 0f; }
        public void HitCeiling() { Velocity = Math.Min(0, Velocity); }
        public void HitGround() { if (Velocity < 0) Velocity = -2; }
    }
}
