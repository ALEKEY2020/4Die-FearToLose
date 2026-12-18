using System;
using System.Linq;
using FourDie.Multiplayer;

// Ejecutable sin Unity ni servicios remotos. Tools/validate_coop_stage1.py lo compila y ejecuta.
internal static class CoopLobbyStateChecks
{
    private static int checks;
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
        checks++;
    }

    public static void Main()
    {
        var lobby = new CoopLobbyState();
        Check(!lobby.CanStart && !lobby.BeginStart(), "Una sala vacía no inicia");
        Check(!lobby.SetReady(99, true) && !lobby.Select(99, 0), "No acepta órdenes de desconocidos");
        Check(!lobby.Join(1, -1) && !lobby.Join(1, 3), "Valida los tres personajes");
        Check(lobby.Join(0) && !lobby.Join(0), "El host tiene un único slot");
        Check(lobby.SetReady(0, true) && !lobby.CanStart, "Un host solo, incluso listo, no inicia");
        Check(lobby.Join(7, 2), "Admite un personaje repetido");
        Check(!lobby.CanStart, "Un participante pendiente bloquea el inicio");
        Check(lobby.SetReady(7, true) && lobby.CanStart, "Dos participantes listos habilitan inicio");
        Check(lobby.Select(7, 1) && !lobby.CanStart, "Cambiar personaje cancela Listo");
        Check(!lobby.Snapshot.Single(p => p.ClientId == 7).Ready, "Listo se cancela solo en ese jugador");
        Check(lobby.Snapshot.Single(p => p.ClientId == 0).Ready, "Conserva el Listo del otro jugador");
        Check(lobby.SetReady(7, true) && lobby.Select(7, 1) && lobby.CanStart, "Elegir el mismo modelo no desmarca Listo");
        Check(!lobby.Select(7, 8) && lobby.CanStart, "Una selección inválida no altera el estado");
        Check(lobby.Join(42, 0) && lobby.Join(100, 1) && !lobby.Join(101), "Capacidad máxima de cuatro");
        Check(lobby.SetReady(42, true) && lobby.SetReady(100, true) && lobby.CanStart, "Cuatro listos pueden iniciar");
        Check(lobby.BeginStart() && !lobby.BeginStart(), "Inicio único, incluso con doble clic");
        Check(!lobby.Join(102) && !lobby.Select(7, 0) && !lobby.SetReady(7, false), "Congela el roster al iniciar");
        Check(lobby.Remove(42), "Procesa una desconexión durante la carga");
        lobby.CancelStart();
        Check(!lobby.Starting && lobby.Snapshot.All(p => !p.Ready), "Un inicio fallido exige confirmar Listo de nuevo");
        Check(lobby.Join(43), "Permite sustituir un participante tras cancelar");
        Check(lobby.Remove(7) && lobby.Remove(43) && lobby.Remove(100), "Elimina participantes sin slots fantasma");
        lobby.SetReady(0, true);
        Check(!lobby.CanStart, "Salir hasta quedar uno bloquea el inicio");
        var snapshot = lobby.Snapshot;
        snapshot[0] = new CoopLobbyState.Participant(123, 0, true);
        Check(lobby.Snapshot[0].ClientId == 0, "Las vistas no permiten mutar el estado del servidor");
        foreach (int count in new[] { 2, 3, 4 })
        {
            var group = new CoopLobbyState();
            for (ulong id = 0; id < (ulong)count; id++) { group.Join(id, 1); group.SetReady(id, true); }
            Check(group.CanStart && group.BeginStart(), $"Inicio válido con {count} jugadores y modelos repetidos");
        }
        Console.WriteLine($"PASS: {checks} comprobaciones de las reglas del lobby.");
        CoopAvatarSpawnChecks.Run();
        CoopMovementChecks.Run();
        CoopAnimationChecks.Run();
        CoopHealthChecks.Run();
        CoopGuardianChecks.Run();
    }
}
