using System.Collections.Generic;
using System.Linq;

namespace FourDie.Multiplayer
{
    /// <summary>Reglas del lobby. Solo el servidor modifica esta instancia.</summary>
    public sealed class CoopLobbyState
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4;

        public readonly struct Participant
        {
            public readonly ulong ClientId;
            public readonly int CharacterIndex;
            public readonly bool Ready;

            public Participant(ulong clientId, int characterIndex, bool ready)
            {
                ClientId = clientId;
                CharacterIndex = characterIndex;
                Ready = ready;
            }
        }

        private readonly SortedDictionary<ulong, Participant> players = new SortedDictionary<ulong, Participant>();
        public bool Starting { get; private set; }
        public Participant[] Snapshot => players.Values.ToArray();
        public bool CanStart => !Starting && players.Count >= MinPlayers && players.Count <= MaxPlayers
                                && players.Values.All(p => p.Ready);

        public bool Join(ulong clientId, int characterIndex = 2)
        {
            if (Starting || players.Count >= MaxPlayers || players.ContainsKey(clientId) || !ValidCharacter(characterIndex))
                return false;
            players.Add(clientId, new Participant(clientId, characterIndex, false));
            return true;
        }

        public bool Remove(ulong clientId) => players.Remove(clientId);

        public bool Select(ulong clientId, int characterIndex)
        {
            if (Starting || !ValidCharacter(characterIndex) || !players.TryGetValue(clientId, out Participant player))
                return false;
            if (player.CharacterIndex != characterIndex)
                players[clientId] = new Participant(clientId, characterIndex, false);
            return true;
        }

        public bool SetReady(ulong clientId, bool ready)
        {
            if (Starting || !players.TryGetValue(clientId, out Participant player)) return false;
            players[clientId] = new Participant(clientId, player.CharacterIndex, ready);
            return true;
        }

        public bool BeginStart()
        {
            if (!CanStart) return false;
            Starting = true;
            return true;
        }

        public void CancelStart()
        {
            Starting = false;
            foreach (Participant player in Snapshot)
                players[player.ClientId] = new Participant(player.ClientId, player.CharacterIndex, false);
        }

        public static bool ValidCharacter(int index) => index >= 0 && index <= 2;
    }
}
