using System;
using System.Linq;
using FourDie.Multiplayer;

internal static class CoopAvatarSpawnChecks
{
    private static int checks;
    private static void Check(bool value, string why)
    {
        if (!value) throw new Exception("Aparición: " + why);
        checks++;
    }

    public static void Run()
    {
        // Todas las combinaciones de personajes para 2, 3 y 4 clientes, incluidos modelos repetidos.
        for (int count = 2; count <= 4; count++)
        for (int variant = 0; variant < (int)Math.Pow(3, count); variant++)
        {
            int code = variant;
            var roster = new CoopLobbyState.Participant[count];
            for (int i = 0; i < count; i++)
            {
                roster[i] = new CoopLobbyState.Participant((ulong)(i * 17), code % 3, true);
                code /= 3;
            }
            var avatars = roster.Select((p, i) => new CoopAvatarSpawnRules.Avatar(p.ClientId,
                (ulong)(900 + i), p.CharacterIndex, true, true)).Reverse().ToArray();
            Check(CoopAvatarSpawnRules.ValidateStart(roster, roster.Reverse().Select(p => p.ClientId).ToArray(), out _), "identidad no depende del orden ni del personaje");
            Check(CoopAvatarSpawnRules.ValidateSnapshot(roster, avatars, out _), "propietario y modelo corresponden al roster");
        }
        var pair = new[] { new CoopLobbyState.Participant(0, 2, true), new CoopLobbyState.Participant(17, 2, true) };
        var ok = new[] { new CoopAvatarSpawnRules.Avatar(0, 90, 2, true, true), new CoopAvatarSpawnRules.Avatar(17, 91, 2, true, true) };
        var tooMany = Enumerable.Range(0, 5).Select(i => new CoopLobbyState.Participant((ulong)i, 0, true)).ToArray();
        Check(!CoopAvatarSpawnRules.ValidateStart(tooMany, tooMany.Select(p => p.ClientId).ToArray(), out _), "rechaza cinco participantes");
        Check(!CoopAvatarSpawnRules.ValidateStart(pair, new ulong[] { 0, 18 }, out _), "rechaza conexión ajena");
        Check(!CoopAvatarSpawnRules.ValidateStart(pair, new ulong[] { 0, 0 }, out _), "rechaza cliente duplicado");
        Check(!CoopAvatarSpawnRules.ValidateStart(new[] { pair[0], pair[0] }, new ulong[] { 0, 17 }, out _), "rechaza roster duplicado");
        Check(!CoopAvatarSpawnRules.ValidateStart(new[] { pair[0] }, new ulong[] { 0 }, out _), "no inicia con uno");
        Check(!CoopAvatarSpawnRules.ValidateStart(new[] { pair[0], new CoopLobbyState.Participant(17, 3, true) }, new ulong[] { 0, 17 }, out _), "rechaza personaje inválido");
        Check(!CoopAvatarSpawnRules.ValidateStart(new[] { pair[0], new CoopLobbyState.Participant(17, 2, false) }, new ulong[] { 0, 17 }, out _), "exige Listo al comenzar");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0] }, out _), "detecta avatar ausente");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0], ok[0] }, out _), "detecta duplicación de avatar");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0], new CoopAvatarSpawnRules.Avatar(17, 90, 2, true, true) }, out _), "detecta NetworkObjectId duplicado");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0], new CoopAvatarSpawnRules.Avatar(17, 91, 0, true, true) }, out _), "detecta modelo equivocado");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0], new CoopAvatarSpawnRules.Avatar(18, 91, 2, true, true) }, out _), "detecta propietario equivocado");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0], new CoopAvatarSpawnRules.Avatar(17, 91, 2, false, true) }, out _), "exige PlayerObject");
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(pair, new[] { ok[0], new CoopAvatarSpawnRules.Avatar(17, 91, 2, true, false) }, out _), "exige visual configurado");
        var remaining = new[] { pair[0] };
        Check(!CoopAvatarSpawnRules.ValidateSnapshot(remaining, ok, out _), "detecta objeto huérfano al salir un cliente");
        Check(CoopAvatarSpawnRules.ValidateSnapshot(remaining, new[] { ok[0] }, out _), "acepta limpieza sin crear reemplazo ni exigir reiniciar");
        Check(CoopAvatarSpawnRules.ValidateSnapshot(Array.Empty<CoopLobbyState.Participant>(), Array.Empty<CoopAvatarSpawnRules.Avatar>(), out _), "estado vacío tras limpiar");
        Console.WriteLine($"PASS: {checks} comprobaciones de identidad, cantidad, modelos y limpieza de aparición.");
    }
}
