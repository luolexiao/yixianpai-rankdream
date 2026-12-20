using System.Globalization;

namespace YxRankDream
{
    public static class RankDreamMessages
    {
        public const string ModName = "道尊体验卡";
        public const string LogPrefix = ModName + "：";
    }

    /// <summary>
    /// Pure display helpers. The game shows score and delta as rich text; the
    /// record row is rebuilt here with the configured score while keeping the
    /// original match delta and the original 道心/天梯 line selection.
    /// </summary>
    public static class ScoreRules
    {
        public const int DefaultScore = 6000; // 道尊 threshold
        public const int ShowOriginal = -1;
        public const string NegativeColor = "#8A2C2C";
        public const string PositiveColor = "#1A722D";

        public static int ClampScore(int value)
        {
            return value < 0 ? 0 : value;
        }

        public static string BuildRecordRankText(
            bool isDaoXinRank, bool showLadderLine,
            string daoLabel, string ladderLabel,
            int rankScore, int daoXinScore,
            int diffRankScore, int diffDaoXinScore)
        {
            string rankLine = Int(rankScore) + Delta(diffRankScore);
            if (!isDaoXinRank) return rankLine;

            string daoLine = daoLabel + ":\n" + Int(daoXinScore) + Delta(diffDaoXinScore);
            if (showLadderLine)
            {
                return ladderLabel + ":\n" + rankLine + "\n" + daoLine;
            }
            return daoLine;
        }

        static string Delta(int diff)
        {
            string color = diff < 0 ? NegativeColor : PositiveColor;
            string sign = diff < 0 ? "" : "+";
            return "<color=" + color + ">(" + sign + Int(diff) + ")</color>";
        }

        static string Int(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
