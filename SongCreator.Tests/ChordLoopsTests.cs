using SongCreator.Music;

namespace SongCreator.Tests
{
    public class ChordLoopsTests
    {
        private static List<(string Chords, int Times)> Fold(string changes) =>
            ChordLoops.Fold(changes.Split(' ')).Select(run => (string.Join(" ", run.Chords), run.Times)).ToList();

        [Fact]
        public void ChordsThatDontRepeatAreOneRun()
        {
            Assert.Equal([("C G Am F", 1)], Fold("C G Am F"));
        }

        [Fact]
        public void ALoopIsCountedWithTheChordsAroundIt()
        {
            Assert.Equal([("Eb", 1), ("Fm Db Cm", 3), ("Bb Eb", 1)], Fold("Eb Fm Db Cm Fm Db Cm Fm Db Cm Bb Eb"));
        }

        [Fact]
        public void APassWithOneChordHeardMajorInsteadOfMinorStillCounts()
        {
            Assert.Equal([("Fm Bbm Cm", 3)], Fold("Fm Bbm Cm Fm Bbm C Fm Bbm Cm"));
        }

        [Fact]
        public void APassWithTwoChordsChangedEndsTheLoop()
        {
            Assert.Equal([("Fm Bbm Cm", 2), ("Fm Bb C", 1)], Fold("Fm Bbm Cm Fm Bbm Cm Fm Bb C"));
        }

        [Fact]
        public void AnotherRootIsNotTheSameLoop()
        {
            Assert.Equal([("Fm Bbm Cm", 2), ("Fm Bbm Eb", 1)], Fold("Fm Bbm Cm Fm Bbm Cm Fm Bbm Eb"));
        }

        [Fact]
        public void TheLoopShowsTheChordHeardMostOften()
        {
            Assert.Equal([("Fm Bbm C", 3)], Fold("Fm Bbm C Fm Bbm Cm Fm Bbm C"));
        }

        [Fact]
        public void ALoopThatComesBackStartsOnTheSameChord()
        {
            // The second time it comes in one chord late ("Cm Fm Db Cm Fm Db…"); the Cm goes before it.
            Assert.Equal([("Fm Db Cm", 2), ("Eb Cm", 1), ("Fm Db Cm", 2)], Fold("Fm Db Cm Fm Db Cm Eb Cm Fm Db Cm Fm Db Cm"));
        }

        [Fact]
        public void TheLoopCoveringTheMostChordsWins()
        {
            Assert.Equal([("A B C D", 2)], Fold("A B C D A B C D"));
        }
    }
}
