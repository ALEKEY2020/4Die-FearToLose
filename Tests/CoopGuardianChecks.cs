using System;
using FourDie.Multiplayer;

internal static class CoopGuardianChecks
{
    private static int checks;

    public static void Run()
    {
        ulong none = CoopGuardianRules.NoTarget;
        var group = new[]
        {
            new CoopGuardianCandidate(0, 4, true, true, true),
            new CoopGuardianCandidate(1, 2, true, true, true),
            new CoopGuardianCandidate(2, 1, false, true, true),
            new CoopGuardianCandidate(3, 1, true, false, true)
        };
        for (int players = 2; players <= 4; players++)
        {
            Check(CoopGuardianRules.Select(group, players, none, true) == 1, "adquiere al cliente visible más cercano");
            Check(CoopGuardianRules.Select(group, players, 0, true) == 0, "conserva al objetivo visible aunque otro se acerque");
        }
        group[0] = new CoopGuardianCandidate(0, 4, true, false, true);
        Check(CoopGuardianRules.Select(group, 4, 0, true) == 1, "cambia al perder visión del objetivo");
        group[1] = new CoopGuardianCandidate(1, 2, false, true, true);
        Check(CoopGuardianRules.Select(group, 4, 1, true) == -1, "eliminados y desconectados no se seleccionan");
        Check(CoopGuardianRules.Select(group, 4, none, false) == 3, "elige pasos audibles sin línea de visión");
        group[3] = new CoopGuardianCandidate(3, 4, true, false, true);
        Check(CoopGuardianRules.Select(group, 4, none, false) == 0, "desempate estable por ID");
        Check(CoopGuardianRules.Select(group, 0, none, true) == -1, "sin participantes vuelve al comportamiento sin objetivo");

        var strike = new CoopGuardianStrike();
        Check(!strike.Resolve(1, true, 1f, 2f), "no acierta sin preparación");
        strike.Begin(1);
        Check(!strike.Resolve(0, true, 1f, 2f), "un golpe no se transfiere a otro participante");
        Check(!strike.Resolve(1, true, 1f, 2f), "el intento fallido se consume una vez");
        strike.Begin(1);
        Check(!strike.Resolve(1, false, 1f, 2f), "no acierta si perdió visión o el objetivo dejó de ser elegible");
        strike.Begin(1);
        Check(!strike.Resolve(1, true, 3f, 2f), "puede esquivarse saliendo de alcance");
        strike.Begin(0);
        Check(strike.Resolve(0, true, 2f, 2f), "confirma un golpe válido al objetivo preparado");
        Check(!strike.Resolve(0, true, 1f, 2f), "no duplica daño al resolver dos veces la misma secuencia");
        Check(strike.Sequence == 4, "cada preparación tiene una secuencia independiente");
        Console.WriteLine($"PASS: {checks} comprobaciones de objetivos y golpes cooperativos.");
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new Exception("Guardián: " + reason);
        checks++;
    }
}
