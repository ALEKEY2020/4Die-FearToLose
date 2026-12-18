using System;
using System.Collections.Generic;
using System.Linq;

namespace FourDie.Multiplayer
{
    /// <summary>Contrato de aparición independiente de Unity, compartido por runtime y pruebas.</summary>
    public static class CoopAvatarSpawnRules
    {
        public readonly struct Avatar
        {
            public readonly ulong OwnerId, ObjectId;
            public readonly int Character;
            public readonly bool IsPlayerObject, VisualReady;

            public Avatar(ulong ownerId, ulong objectId, int character, bool isPlayerObject, bool visualReady)
            {
                OwnerId = ownerId;
                ObjectId = objectId;
                Character = character;
                IsPlayerObject = isPlayerObject;
                VisualReady = visualReady;
            }
        }

        public static bool ValidateStart(CoopLobbyState.Participant[] roster, ulong[] connected, out string error)
        {
            error = "";
            if (roster == null || connected == null || roster.Length < CoopLobbyState.MinPlayers
                || roster.Length > CoopLobbyState.MaxPlayers)
                error = "La aparición inicial requiere entre 2 y 4 participantes.";
            else if (roster.Select(p => p.ClientId).Distinct().Count() != roster.Length
                     || connected.Distinct().Count() != connected.Length
                     || !new HashSet<ulong>(connected).SetEquals(roster.Select(p => p.ClientId)))
                error = "El roster y los clientes conectados no coinciden o contienen duplicados.";
            else if (roster.Any(p => !p.Ready || !CoopLobbyState.ValidCharacter(p.CharacterIndex)))
                error = "Falta una selección válida o la confirmación Listo.";
            return error.Length == 0;
        }

        // Durante la partida se permite quedar con un solo participante: salir no genera reemplazos.
        public static bool ValidateSnapshot(CoopLobbyState.Participant[] roster, Avatar[] avatars, out string error)
        {
            error = "";
            if (roster == null || avatars == null || roster.Length > CoopLobbyState.MaxPlayers
                || roster.Select(p => p.ClientId).Distinct().Count() != roster.Length
                || roster.Any(p => !CoopLobbyState.ValidCharacter(p.CharacterIndex)))
                error = "Roster inválido.";
            else if (avatars.Length != roster.Length)
                error = $"Esperando objetos: {avatars.Length}/{roster.Length}.";
            else if (avatars.Select(a => a.OwnerId).Distinct().Count() != avatars.Length
                     || avatars.Select(a => a.ObjectId).Distinct().Count() != avatars.Length)
                error = "Se detectaron avatares o propietarios duplicados.";
            else
            {
                foreach (var player in roster)
                {
                    var matches = avatars.Where(a => a.OwnerId == player.ClientId).ToArray();
                    if (matches.Length != 1 || matches[0].Character != player.CharacterIndex
                        || !matches[0].IsPlayerObject || !matches[0].VisualReady)
                    {
                        error = $"Avatar, propietario o personaje incorrecto para cliente {player.ClientId}.";
                        break;
                    }
                }
            }
            return error.Length == 0;
        }
    }
}
