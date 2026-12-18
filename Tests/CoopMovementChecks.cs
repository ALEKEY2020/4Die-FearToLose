using System;
using FourDie.Multiplayer;

internal static class CoopMovementChecks
{
    private static int checks;
    private static void Check(bool condition, string reason)
    { if (!condition) throw new Exception("Movimiento: " + reason); checks++; }
    private static CoopMovementInput Input(uint sequence, uint jump = 0, float x = 1, float z = 0,
        float yaw = 0, bool held = false, bool active = true) =>
        new CoopMovementInput(x, z, yaw, true, held, sequence, jump, active);

    public static void Run()
    {
        var gate = new CoopInputGate(42);
        Check(!gate.Accept(0, Input(1), 0), "otro cliente no controla este avatar");
        Check(!gate.Read(0, out _, out _), "una orden ajena no crea entrada");
        Check(gate.Accept(42, Input(1, x: 1, z: 1, yaw: -10), 0), "acepta propietario y dirección diagonal");
        Check(gate.Read(0, out var command, out bool jump) && !jump, "entrada válida disponible");
        Check(Math.Abs(command.X * command.X + command.Z * command.Z - 1) < 0.0001, "diagonal no aumenta velocidad");
        Check(command.Yaw == 350, "orientación normalizada");
        Check(!gate.Accept(42, Input(1), .01) && !gate.Accept(42, Input(0), .01), "rechaza repetición y paquetes antiguos");
        Check(!gate.Accept(0, Input(999), .01), "no acepta cambiar el remitente con secuencia mayor");
        Check(gate.Read(.49, out _, out _) && !gate.Read(.51, out command, out jump), "caducidad con tiempo del servidor");
        Check(command.X == 0 && command.Z == 0 && !command.Active && !command.JumpHeld && !jump, "caducidad detiene entrada y salto pendiente");
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 2f, -2f })
        {
            Check(!gate.Accept(42, Input(2, x: bad), .1), "rechaza eje X inválido");
            Check(!gate.Accept(42, Input(2, z: bad), .1), "rechaza eje Z inválido");
        }
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -361f, 361f })
            Check(!gate.Accept(42, Input(2, yaw: bad), .1), "rechaza orientación inválida");
        Check(!gate.Accept(42, Input(2), double.NaN) && !gate.Accept(42, Input(2), -.1), "rechaza tiempo inválido");
        Check(gate.Accept(42, Input(4, jump: 1, held: true), .2), "un paquete perdido no pierde la pulsación de salto");
        Check(gate.Read(.2, out _, out jump) && jump, "salto nuevo se consume");
        Check(gate.Read(.21, out _, out jump) && !jump, "no duplica salto en FixedUpdates sucesivos");
        Check(gate.Accept(42, Input(5, jump: 1, held: true), .22), "puede mantener espacio");
        Check(gate.Read(.22, out _, out jump) && !jump, "mantener espacio no repite la pulsación");
        Check(!gate.Accept(42, Input(6, jump: 0), .23), "no permite rebobinar contador de salto");
        Check(!gate.Accept(42, Input(6, jump: 100), .23), "no permite una ráfaga ficticia de saltos");
        Check(gate.Accept(42, Input(6, jump: 2, held: true), .24), "segunda pulsación válida");
        Check(gate.Accept(42, Input(7, jump: 2, active: false), .25), "neutraliza al liberar cursor/foco");
        Check(gate.Read(.25, out command, out jump) && !jump && command.X == 0 && !command.Sprint && !command.Active,
            "neutral cancela también una pulsación pendiente");
        Check(gate.Accept(42, Input(8, jump: 2), .26) && gate.Read(.26, out _, out jump) && !jump,
            "recuperar foco no reproduce el salto cancelado");
        var other = new CoopInputGate(0);
        Check(other.Accept(0, Input(1, x: -1), .3) && other.Read(.3, out command, out _) && command.X == -1,
            "host tiene su propio buzón");
        Check(gate.Read(.3, out command, out _) && command.X == 1, "movimiento simultáneo no comparte estado");
        var wrap = new CoopInputGate(1);
        Check(wrap.Accept(1, Input(uint.MaxValue), 0) && wrap.Accept(1, Input(0), .02), "secuencia admite wrap uint");
        Check(!wrap.Accept(1, Input(uint.MaxValue), .03), "rechaza paquete anterior al wrap");
        var budget = new CoopInputGate(7);
        for (uint i = 0; i < CoopInputGate.MaxPacketsPerSecond; i++)
            Check(budget.Accept(7, Input(i), i * .01), "acepta presupuesto de entrada");
        Check(!budget.Accept(7, Input(60), .8), "limita frecuencia por avatar");
        Check(budget.Accept(7, Input(61), 1.01), "recupera presupuesto en la siguiente ventana");
        var expireJump = new CoopInputGate(2);
        expireJump.Accept(2, Input(1, jump: 1), 0);
        Check(!expireJump.Read(1, out _, out jump) && !jump, "un salto caducado no se ejecuta tarde");

        var settings = new CoopMotorTuning { Height = 1.2f, Gravity = -15, Coyote = .15f, Buffer = .15f,
            JumpCooldown = .3f, JumpCut = .5f, FallMultiplier = 1.5f };
        var earlyPacket = new CoopInputGate(2);
        Check(earlyPacket.Accept(2, Input(1, jump: 1, held: true), 10.018), "NGO recibe entrada antes del paso físico");
        Check(!earlyPacket.Read(10.000, out _, out _), "el reloj fijo anterior a la recepción reproduce el falso vencimiento");
        Check(earlyPacket.Read(10.019, out var freshPacket, out bool pending) && pending && freshPacket.X == 1,
            "el reloj común conserva dirección y salto, incluso tras una lectura anterior");
        var earlyMotion = new CoopJumpMotion();
        Check(earlyMotion.Step(settings, true, pending, freshPacket.JumpHeld, .02f) > 5f,
            "la recepción antes de física preserva el impulso completo");
        Check(earlyPacket.Read(10.039, out _, out pending) && !pending, "no repite el salto en otro paso del mismo frame");
        Check(!earlyPacket.Read(10.600, out _, out pending), "la caducidad real sigue aplicada");
        var tapGate = new CoopInputGate(42);
        Check(tapGate.Accept(42, Input(1), 0), "el propietario comienza sin pulsación");
        Check(tapGate.Accept(42, Input(3, jump: 1, held: false), .07), "el propietario ya soltó Espacio al llegar el paquete");
        Check(tapGate.Read(.08, out var tap, out bool tapped) && tapped && !tap.JumpHeld,
            "el contador conserva el toque breve incluso si se perdió el primer paquete");
        var shortJump = new CoopJumpMotion();
        Check(shortJump.Step(settings, true, tapped, tap.JumpHeld, .02f) > 0,
            "un toque breve conserva impulso ascendente aunque Espacio ya esté suelto");
        Check(tapGate.Accept(42, Input(4, jump: 1, held: false), .10)
            && tapGate.Read(.11, out _, out tapped) && !tapped, "el mismo toque no vuelve a saltar");
        var motion = new CoopJumpMotion();
        var approaching = new CoopJumpMotion();
        for (int i = 0; i < 20; i++) approaching.Step(settings, false, false, false, .02f);
        float fallingVelocity = approaching.Velocity;
        Check(approaching.Step(settings, true, false, false, .02f) < fallingVelocity,
            "proximidad del suelo no frena la caída antes del contacto");
        approaching.HitGround();
        Check(approaching.Velocity == -2, "el contacto real frena la caída");
        float launch = motion.Step(settings, true, true, true, .02f);
        Check(launch > 5 && launch < 6, "impulso de salto configurado");
        Check(motion.Step(settings, false, true, true, .02f) < launch, "sin doble salto en el aire");
        float cut = motion.Step(settings, false, false, false, .02f);
        Check(cut > 0 && cut < launch * .6f, "soltar espacio recorta la subida");
        Check(Math.Abs(motion.Step(settings, false, false, false, .02f) - (cut - .3f)) < .001,
            "recorte de salto se aplica una sola vez");
        motion.HitCeiling();
        Check(motion.Velocity == 0 && motion.Step(settings, false, false, true, .02f) < 0, "techo interrumpe subida");
        for (int i = 0; i < 400; i++) motion.Step(settings, false, false, false, .02f);
        Check(motion.Velocity == -53, "gravedad limitada a velocidad terminal");
        motion.HitGround();
        Check(motion.Velocity == -2, "contacto con suelo detiene caída");
        var coyote = new CoopJumpMotion();
        coyote.Step(settings, true, false, false, .02f);
        Check(coyote.Step(settings, false, true, true, .02f) > 0, "coyote time permite salto inmediato tras el borde");
        var late = new CoopJumpMotion();
        late.Step(settings, true, false, false, .02f);
        for (int i = 0; i < 10; i++) late.Step(settings, false, false, false, .02f);
        Check(late.Step(settings, false, true, true, .02f) < 0, "no salta después de caducar coyote time");
        var buffered = new CoopJumpMotion();
        buffered.Step(settings, false, true, true, .02f);
        buffered.HitGround();
        Check(buffered.Step(settings, true, false, true, .02f) > 0, "buffer conserva pulsación antes de aterrizar");
        var eliminatedInAir = new CoopJumpMotion();
        eliminatedInAir.Step(settings, false, true, true, .02f);
        eliminatedInAir.CancelPending();
        eliminatedInAir.HitGround();
        Check(eliminatedInAir.Step(settings, true, false, false, .02f) < 0,
            "al eliminarse en el aire no salta al aterrizar con la pulsación anterior");
        var delayed = new CoopJumpMotion();
        delayed.Step(settings, false, true, true, .02f);
        for (int i = 0; i < 10; i++) delayed.Step(settings, false, false, true, .02f);
        delayed.HitGround();
        Check(delayed.Step(settings, true, false, true, .02f) < 0, "no reproduce buffer caducado al aterrizar");
        var cooldown = new CoopJumpMotion();
        cooldown.Step(settings, true, true, true, .02f);
        cooldown.HitCeiling();
        Check(cooldown.Step(settings, true, true, true, .02f) < 0, "respeta enfriamiento del salto");
        Console.WriteLine($"PASS: {checks} comprobaciones de propiedad, entrada, secuencia, caducidad, frecuencia y salto/gravedad.");
    }
}
