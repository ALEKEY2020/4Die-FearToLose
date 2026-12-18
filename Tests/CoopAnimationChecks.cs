using System;
using FourDie.Multiplayer;

internal static class CoopAnimationChecks
{
    private static int checks;

    public static void Run()
    {
        const float dt = .02f;
        var avatar = new CoopAnimationMotion();
        var duplicate = new CoopAnimationMotion();
        Check(avatar.Step(0, false, false, dt) == 0, "el descenso inicial del spawn conserva el reposo");
        Check(avatar.Step(2, true, false, dt) == CoopAnimationMotion.Pack(CoopAnimationPhase.Locomotion, 2),
            "la marcha usa la velocidad real");
        var sprint = avatar.Step(5.335f, true, false, dt);
        Check(Math.Abs(CoopAnimationMotion.Speed(sprint) - 5.335f) <= .025f, "cuantización de carrera a pasos de 0,05 m/s");
        Check(avatar.Step(.04f, true, false, dt) == 0, "contra una pared, el movimiento residual no mantiene la carrera");
        Phase(avatar.Step(2, false, true, dt), CoopAnimationPhase.JumpStart, "un impulso aceptado inicia el salto");
        Phase(duplicate.Step(0, true, false, dt), CoopAnimationPhase.Locomotion, "otro avatar tiene un estado independiente");
        for (int i = 0; i < 6; i++) Phase(avatar.Step(2, false, false, dt), CoopAnimationPhase.JumpStart, "despegue visible entre ticks");
        for (int i = 0; i < 10; i++) avatar.Step(2, false, false, dt);
        Phase(avatar.Step(1, false, false, dt), CoopAnimationPhase.InAir, "el salto pasa a caída");
        Phase(avatar.Step(1, true, false, dt), CoopAnimationPhase.JumpLand, "contacto después del vuelo inicia aterrizaje");
        for (int i = 0; i < 8; i++) Phase(avatar.Step(1, true, false, dt), CoopAnimationPhase.JumpLand, "aterrizaje sostenido");
        for (int i = 0; i < 10; i++) avatar.Step(1, true, false, dt);
        Phase(avatar.Step(1, true, false, dt), CoopAnimationPhase.Locomotion, "vuelve a locomoción tras aterrizar");
        Phase(avatar.Step(1, false, false, dt), CoopAnimationPhase.Locomotion, "un escalón breve no dispara caída");
        for (int i = 0; i < 8; i++) avatar.Step(1, false, false, dt);
        Phase(avatar.Step(1, false, false, dt), CoopAnimationPhase.InAir, "salir de un borde muestra caída sin salto");
        Phase(avatar.Step(1, true, false, dt), CoopAnimationPhase.JumpLand, "aterrizaje también al caer de un borde");
        Phase(avatar.Step(1, false, true, dt), CoopAnimationPhase.JumpStart, "otro impulso válido interrumpe el aterrizaje");
        Check(CoopAnimationMotion.Speed(CoopAnimationMotion.Pack(CoopAnimationPhase.InAir, 99)) == 12, "velocidad acotada");
        Check(CoopAnimationMotion.Speed(CoopAnimationMotion.Pack(CoopAnimationPhase.InAir, float.NaN)) == 0, "velocidad no finita");
        Console.WriteLine($"PASS: {checks} comprobaciones de animación por movimiento y contacto del Host.");
    }

    private static void Phase(ushort sample, CoopAnimationPhase expected, string reason)
        => Check(CoopAnimationMotion.Phase(sample) == expected, reason);

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new Exception("Animación: " + reason);
        checks++;
    }
}
