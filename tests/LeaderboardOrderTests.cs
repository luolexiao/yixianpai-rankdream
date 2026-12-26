using Xunit;

namespace YxRankDream.Tests
{
    public sealed class LeaderboardOrderTests
    {
        const int Character = 1000001;

        [Fact]
        public void UnlistedPlayerMovesFrom633ToThirdWithoutChangingTheSource()
        {
            int[] scores = { 10462, 10152, 8786, 8444, 8283, 7855, 7773, 7596, 7340 };
            LeaderboardOrder order = LeaderboardOrder.Build(scores, -1, 10000, Character);
            Assert.Equal(3, order.SelfRank);
            Assert.Equal(new[] { 0, 1, LeaderboardOrder.Self, 2, 3, 4, 5, 6, 7 }, order.Sources);
            Assert.Equal(8786, scores[2]);
            Assert.Equal(7340, scores[8]);
        }

        [Fact]
        public void TieFarBelowThirdPlaceDoesNotCancelTheProjection()
        {
            int[] scores = new int[100];
            scores[0] = 10424;
            scores[1] = 10152;
            scores[2] = 8786;
            for (int i = 3; i < scores.Length; i++) scores[i] = 8500 - i;
            scores[48] = scores[47];

            LeaderboardOrder order = LeaderboardOrder.Build(scores, -1, 10000, Character);

            Assert.Equal(3, order.SelfRank);
            Assert.Equal(LeaderboardOrder.Self, order.Sources[2]);
            Assert.Equal(8786, scores[order.Sources[3]]);
            Assert.Equal(49, order.Ranks[48]);
            Assert.Equal(49, order.Ranks[49]);
            Assert.Equal(51, order.Ranks[50]);
        }

        [Fact]
        public void ExistingRowMovesInEitherDirectionOnlyOnce()
        {
            int[] scores = { 9300, 8800, 8100, 7900 };
            LeaderboardOrder up = LeaderboardOrder.Build(scores, 2, 9400, 0);
            Assert.Equal(1, up.SelfRank);
            Assert.Equal(new[] { -1, 0, 1, 3 }, up.Sources);
            LeaderboardOrder down = LeaderboardOrder.Build(scores, 0, 8000, 0);
            Assert.Equal(3, down.SelfRank);
            Assert.Equal(new[] { 1, 2, -1, 3 }, down.Sources);
        }

        [Fact]
        public void TiesPreserveTheOriginalOrderAndNewTiesGoLast()
        {
            int[] scores = { 9300, 9000, 9000, 8100 };
            LeaderboardOrder existing = LeaderboardOrder.Build(scores, 2, 9000, 0);
            Assert.Equal(2, existing.SelfRank);
            Assert.Equal(new[] { 0, 1, -1, 3 }, existing.Sources);
            Assert.Equal(new[] { 1, 2, 2, 4 }, existing.Ranks);

            LeaderboardOrder inserted = LeaderboardOrder.Build(scores, -1, 9000, 0);
            Assert.Equal(2, inserted.SelfRank);
            Assert.Equal(new[] { 0, 1, 2, -1 }, inserted.Sources);
            Assert.Equal(new[] { 1, 2, 2, 2 }, inserted.Ranks);
            Assert.Equal(0, LeaderboardOrder.Build(scores, -1, 8100, 0).SelfRank);
        }

        [Fact]
        public void LeavingAndJoiningTiesUpdatesTheRankOfEachGroup()
        {
            int[] scores = { 10424, 10152, 10152, 8786, 8444, 8444, 8000 };
            LeaderboardOrder order = LeaderboardOrder.Build(scores, 1, 8444, Character);
            Assert.Equal(new[] { 0, 2, 3, 4, 5, -1, 6 }, order.Sources);
            Assert.Equal(new[] { 1, 2, 3, 4, 4, 4, 7 }, order.Ranks);
            Assert.Equal(4, order.SelfRank);
        }

        [Fact]
        public void TiedLeadersCountAsTwoPlayersAhead()
        {
            int[] scores = { 10424, 10424, 8786, 8444 };
            LeaderboardOrder order = LeaderboardOrder.Build(scores, -1, 10000, Character);
            Assert.Equal(new[] { 1, 1, 3, 4 }, order.Ranks);
            Assert.Equal(3, order.SelfRank);
        }

        [Fact]
        public void DroppingOutRemovesOnlySelfWithoutInventingTheNextPlayer()
        {
            LeaderboardOrder order = LeaderboardOrder.Build(new[] { 9500, 8300, 8000 }, 1, 7900, 0);
            Assert.Equal(0, order.SelfRank);
            Assert.Equal(new[] { 0, 2 }, order.Sources);
        }

        [Theory]
        [InlineData(0, 6000, -1)]
        [InlineData(0, 6001, 0)]
        [InlineData(Character, 3000, -1)]
        [InlineData(Character, 3001, 0)]
        public void DistinguishesNoRankFromBeyondTheLoadedWindow(int charId, int target, int rank)
        {
            LeaderboardOrder order = LeaderboardOrder.Build(new[] { 9200, 8900 }, -1, target, charId);
            Assert.Equal(rank, order.SelfRank);
            Assert.Equal(new[] { 0, 1 }, order.Sources);
        }

        [Fact]
        public void InsertingIntoAFullBoardKeepsOneHundredSlotsAndDropsTheOldLastRow()
        {
            int[] scores = new int[100];
            for (int i = 0; i < scores.Length; i++) scores[i] = 9000 - i * 2;
            LeaderboardOrder order = LeaderboardOrder.Build(scores, -1, 8803, 0);
            Assert.Equal(100, order.SelfRank);
            Assert.Equal(100, order.Sources.Length);
            Assert.Equal(98, order.Sources[98]);
            Assert.Equal(LeaderboardOrder.Self, order.Sources[99]);
        }

        [Fact]
        public void DisabledOrInvalidInputUsesTheOriginalBoard()
        {
            Assert.Null(LeaderboardOrder.Build(new[] { 9000 }, 0, -1, 0));
            Assert.Null(LeaderboardOrder.Build(null, -1, 9000, 0));
            Assert.Null(LeaderboardOrder.Build(new int[0], -1, 9000, 0));
            Assert.Null(LeaderboardOrder.Build(new[] { 8100, 9200 }, -1, 9000, 0));
        }
    }
}
