using Xunit;

namespace YxRankDream.Tests
{
    public sealed class ScoreRulesTests
    {
        [Fact]
        public void NegativeScoresClampToZero()
        {
            Assert.Equal(0, ScoreRules.ClampScore(-5));
            Assert.Equal(0, ScoreRules.ClampScore(0));
            Assert.Equal(6000, ScoreRules.ClampScore(6000));
        }

        [Fact]
        public void LadderOnlyRecordUsesConfiguredTotalAndOriginalDelta()
        {
            string text = ScoreRules.BuildRecordRankText(
                false, false, "道心", "天梯", 6000, 6000, 20, 10);
            Assert.Equal("6000<color=#1A722D>(+20)</color>", text);
        }

        [Fact]
        public void DaoXinRecordShowsBothLinesWhenLadderLineWasShown()
        {
            string text = ScoreRules.BuildRecordRankText(
                true, true, "道心", "天梯", 6000, 5900, -5, 20);
            Assert.Equal(
                "天梯:\n6000<color=#8A2C2C>(-5)</color>\n道心:\n5900<color=#1A722D>(+20)</color>",
                text);
        }

        [Fact]
        public void DaoXinOnlyRecordKeepsOriginalLineChoice()
        {
            string text = ScoreRules.BuildRecordRankText(
                true, false, "道心", "天梯", 6000, 5900, -5, 0);
            Assert.Equal("道心:\n5900<color=#1A722D>(+0)</color>", text);
        }
    }
}
