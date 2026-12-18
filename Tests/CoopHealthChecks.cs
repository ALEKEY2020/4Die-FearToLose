using System;
using FourDie.Multiplayer;

internal static class CoopHealthChecks
{
    private static int checks;

    public static void Run()
    {
        // Valores de la escena existente y de PlayerState, usados como casos de prueba.
        const float max = 100f;
        const float dt = .02f;
        float[] group = { max, max, max, max };
        group[1] = CoopHealthRules.Damage(group[1], 20f * dt);
        Check(group[1] < max && group[0] == max && group[2] == max && group[3] == max,
            "solo pierde vida el avatar en la zona");
        group[3] = CoopHealthRules.Damage(group[3], 12);
        Check(group[3] == 88f && group[1] > group[3], "dos fuentes pueden afectar a dos participantes a la vez");
        group[3] = CoopHealthRules.Heal(group[3], max, 20);
        Check(group[3] == max && group[1] < max, "vendaje satura al máximo del receptor");
        Check(CoopHealthRules.Heal(50, max, 20) == 70, "vendaje aplica la cantidad de la escena");
        float zero = CoopHealthRules.Damage(group[1], max);
        Check(zero == 0 && CoopHealthRules.Damage(zero, 15) == 0, "vida acotada a cero");
        Check(CoopHealthRules.Heal(zero, max, 20) == 0, "un eliminado no resucita con un vendaje");
        foreach (float invalid in new[] { 0f, -10f, float.NaN, float.PositiveInfinity })
        {
            Check(CoopHealthRules.Damage(50, invalid) == 50, "ignora daño inválido");
            Check(CoopHealthRules.Heal(50, max, invalid) == 50, "ignora curación inválida");
        }

        var crystal = new CoopCrystalContact();
        Check(Near(crystal.Step(true, dt, 12, 15), 12.3f), "impacto y primer paso de contacto");
        for (int i = 0; i < 8; i++)
            Check(Near(crystal.Step(true, dt, 12, 15), .3f), "contacto sostenido sin duplicar impacto");
        Check(crystal.Active, "la fricción sigue activa durante el contacto");
        Check(Near(crystal.Step(false, dt, 12, 15), .3f), "cola breve de daño de cristal");
        Check(Near(crystal.Step(true, dt, 12, 15), .3f), "una interrupción breve no rearma el impacto");
        for (int i = 0; i < 10; i++) crystal.Step(false, dt, 12, 15);
        Check(!crystal.Active && crystal.Step(false, dt, 12, 15) == 0, "separarse termina el daño y la fricción");
        Check(Near(crystal.Step(true, dt, 12, 15), 12.3f), "un encuentro nuevo sí vuelve a impactar");
        var otherCrystal = new CoopCrystalContact();
        Check(Near(otherCrystal.Step(true, dt, 12, 15), 12.3f), "cada avatar tiene su ventana de contacto");

        var exposure = new CoopZoneExposure();
        var otherZone = new CoopZoneExposure();
        var otherPlayer = new CoopZoneExposure();
        float toxinHp = max;
        for (ulong step = 1; step <= 50; step++)
        {
            // Dos resultados solapados del mismo origen llegan en el mismo paso.
            for (int hit = 0; hit < 2; hit++)
                if (exposure.TrySample(step, dt))
                    toxinHp = CoopHealthRules.Damage(toxinHp, CoopHealthRules.ZoneDamage(toxinHp, false, 20f, dt));
            if (step == 1) Check(Near(toxinHp, 99.6f), "primer contacto: 0,4 PV, incluso con duplicación");
        }
        Check(Near(toxinHp, 80f) && Near(exposure.Seconds, 1f), "50 pasos contabilizan un segundo a 20 PV/s");
        Check(!exposure.TrySample(49, dt), "un paso retrasado no se contabiliza otra vez");
        Check(exposure.TrySample(55, dt) && Near(exposure.Seconds, dt), "salir y reentrar inicia una exposición nueva");
        Check(otherZone.TrySample(55, dt) && otherPlayer.TrySample(55, dt),
            "una fuente distinta o un avatar distinto conservan su propio contacto");
        Check(CoopHealthRules.Damage(max, CoopHealthRules.ZoneDamage(max, true, 20f, dt)) == 0,
            "la eliminación instantánea requiere la regla explícita de esa zona");
        Check(Near(CoopHealthRules.Damage(max, CoopHealthRules.ZoneDamage(max, false, 20f, .05f)), 99f),
            "un paso largo permitido tampoco mata al entrar a la zona continua");
        float prolonged = max;
        for (int i = 0; i < 249; i++)
            prolonged = CoopHealthRules.Damage(prolonged, CoopHealthRules.ZoneDamage(prolonged, false, 20f, dt));
        Check(Near(prolonged, .4f) && prolonged > 0f, "una zona continua solo elimina tras acumular suficiente exposición");
        for (int i = 0; i < 2; i++)
            prolonged = CoopHealthRules.Damage(prolonged, CoopHealthRules.ZoneDamage(prolonged, false, 20f, dt));
        Check(prolonged == 0f, "la exposición acumulada válida acaba en cero y el estado eliminado");

        uint floorPickups = 0;
        Check(CoopHealthRules.TryConsume(ref floorPickups, 2), "primer contacto consume vendaje");
        for (int i = 0; i < 4; i++)
            Check(!CoopHealthRules.TryConsume(ref floorPickups, 2), "varios contactos o participantes no lo recogen de nuevo");
        Check(CoopHealthRules.TryConsume(ref floorPickups, 0) && floorPickups == 5u, "cada vendaje tiene identidad separada");
        Check(!CoopHealthRules.TryConsume(ref floorPickups, -1) && !CoopHealthRules.TryConsume(ref floorPickups, 32)
            && floorPickups == 5u, "índice inválido no altera otros vendajes");
        uint newRound = 0;
        Check(CoopHealthRules.TryConsume(ref newRound, 2) && newRound == 4u, "otra partida reinicia los consumos");
        Console.WriteLine($"PASS: {checks} comprobaciones de salud, cristal y consumo único.");
    }

    private static bool Near(float actual, float expected) => Math.Abs(actual - expected) < 0.001f;
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("Salud: " + description);
        checks++;
    }
}
