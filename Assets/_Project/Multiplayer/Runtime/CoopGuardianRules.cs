namespace FourDie.Multiplayer
{
    public readonly struct CoopGuardianCandidate
    {
        public readonly ulong Id;
        public readonly float Distance;
        public readonly bool Eligible, Visible, Audible;

        public CoopGuardianCandidate(ulong id, float distance, bool eligible, bool visible, bool audible)
        {
            Id = id;
            Distance = distance;
            Eligible = eligible;
            Visible = visible;
            Audible = audible;
        }
    }

    public static class CoopGuardianRules
    {
        public const ulong NoTarget = ulong.MaxValue;

        public static int Select(CoopGuardianCandidate[] candidates, int count, ulong current, bool sight)
        {
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                var candidate = candidates[i];
                if (!candidate.Eligible || !(sight ? candidate.Visible : candidate.Audible)) continue;
                if (sight && candidate.Id == current) return i;
                if (best < 0 || candidate.Distance < candidates[best].Distance
                    || (candidate.Distance == candidates[best].Distance && candidate.Id < candidates[best].Id))
                    best = i;
            }
            return best;
        }
    }

    public struct CoopGuardianStrike
    {
        private ulong target;
        private bool pending;
        public uint Sequence { get; private set; }

        public void Begin(ulong id)
        {
            target = id;
            pending = id != CoopGuardianRules.NoTarget;
            Sequence++;
        }

        public bool Resolve(ulong id, bool eligible, float distance, float reach)
        {
            if (!pending) return false;
            pending = false;
            return eligible && id == target && distance <= reach;
        }
    }
}
