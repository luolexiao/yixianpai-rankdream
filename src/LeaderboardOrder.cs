namespace YxRankDream
{
    internal sealed class LeaderboardOrder
    {
        public const int Self = -1;
        public readonly int[] Sources;
        public readonly int[] Ranks;
        public readonly int SelfRank;

        LeaderboardOrder(int[] sources, int[] ranks, int selfRank)
        {
            Sources = sources;
            Ranks = ranks;
            SelfRank = selfRank;
        }

        public static LeaderboardOrder Build(int[] scores, int selfIndex, int target, int charId)
        {
            if (target < 0 || scores == null || scores.Length == 0
                || selfIndex < -1 || selfIndex >= scores.Length) return null;

            int ahead = 0;
            for (int i = 0; i < scores.Length; i++)
            {
                if (i > 0 && scores[i] > scores[i - 1]) return null;
                if (i != selfIndex && scores[i] >= target) ahead++;
            }

            bool eligible = target >= (charId == 0 ? 6001 : 3001);
            int selfSlot = -1;
            if (eligible && target >= scores[scores.Length - 1])
            {
                if (selfIndex >= 0 && scores[selfIndex] == target) selfSlot = selfIndex;
                else if (ahead < scores.Length) selfSlot = ahead;
            }

            int count = scores.Length;
            if (selfSlot < 0 && selfIndex >= 0) count--;
            int[] sources = new int[count];
            int[] ranks = new int[count];
            int selfRank = eligible ? 0 : -1;
            int source = 0;
            int previousScore = 0;
            for (int slot = 0; slot < count; slot++)
            {
                if (source == selfIndex) source++;
                int index = slot == selfSlot ? Self : source++;
                int score = index == Self ? target : scores[index];
                sources[slot] = index;
                ranks[slot] = slot > 0 && score == previousScore ? ranks[slot - 1] : slot + 1;
                if (index == Self) selfRank = ranks[slot];
                previousScore = score;
            }
            return new LeaderboardOrder(sources, ranks, selfRank);
        }
    }
}
