namespace SongCreator.Music
{
    /// <summary>
    /// Chords played <see cref="Times"/> times in a row: a loop when <see cref="Times"/> is 2 or more, otherwise chords
    /// played once between loops.
    /// </summary>
    public record ChordRun(IReadOnlyList<string> Chords, int Times);

    /// <summary>
    /// Finds the loops in a song's chord changes (as a chord grid gives them, without lyrics), so each loop can be
    /// written once with how many times it plays.
    /// </summary>
    public static class ChordLoops
    {
        private const int MinLoopLength = 2;
        private const int MaxLoopLength = 4;

        /// <summary>
        /// Splits <paramref name="changes"/> (chords in order, none the same as the one before) into loops and the
        /// chords between them. A pass of a loop may differ from it in one chord of the same root (C for Cm: chord
        /// detection often mixes them up); the loop shows each chord as it was heard most often. A loop heard before
        /// keeps its starting chord when it comes back.
        /// </summary>
        public static IReadOnlyList<ChordRun> Fold(IReadOnlyList<string> changes)
        {
            var runs = new List<ChordRun>();
            var once = new List<string>();
            var known = new List<IReadOnlyList<string>>();
            int i = 0;

            void FlushOnce()
            {
                if (once.Count > 0)
                    runs.Add(new ChordRun(once.ToList(), 1));
                once.Clear();
            }

            while (i < changes.Count)
            {
                // A known loop starting here, or a few chords on.
                var (skip, loop) = FindKnownLoop(changes, i, known);
                if (loop == null)
                {
                    loop = FindNewLoop(changes, i);
                    if (loop == null)
                    {
                        once.Add(changes[i++]);
                        continue;
                    }
                    known.Add(loop);
                }
                once.AddRange(changes.Skip(i).Take(skip));
                i += skip;
                FlushOnce();

                int times = Passes(changes, i, loop);
                runs.Add(new ChordRun(MostHeard(changes, i, loop.Count, times), times));
                i += times * loop.Count;
            }
            FlushOnce();
            return runs;
        }

        private static (int Skip, IReadOnlyList<string>? Loop) FindKnownLoop(
            IReadOnlyList<string> changes, int start, List<IReadOnlyList<string>> known)
        {
            for (int skip = 0; skip < MaxLoopLength; skip++)
                foreach (var loop in known)
                    if (skip < loop.Count && Passes(changes, start + skip, loop) >= 2)
                        return (skip, loop);
            return (0, null);
        }

        /// <summary>The loop starting at <paramref name="start"/> that covers the most chords, the shorter on a tie.</summary>
        private static IReadOnlyList<string>? FindNewLoop(IReadOnlyList<string> changes, int start)
        {
            IReadOnlyList<string>? best = null;
            int covered = 0;
            for (int length = MinLoopLength; length <= MaxLoopLength && start + length <= changes.Count; length++)
            {
                var loop = changes.Skip(start).Take(length).ToList();
                int passes = Passes(changes, start, loop);
                if (passes >= 2 && passes * length > covered)
                {
                    best = loop;
                    covered = passes * length;
                }
            }
            return best;
        }

        /// <summary>How many times in a row <paramref name="loop"/> is played from <paramref name="start"/>.</summary>
        private static int Passes(IReadOnlyList<string> changes, int start, IReadOnlyList<string> loop)
        {
            int passes = 0;
            while (start + (passes + 1) * loop.Count <= changes.Count && IsPass(changes, start + passes * loop.Count, loop))
                passes++;
            return passes;
        }

        private static bool IsPass(IReadOnlyList<string> changes, int start, IReadOnlyList<string> loop)
        {
            int differences = 0;
            for (int i = 0; i < loop.Count; i++)
            {
                if (changes[start + i] == loop[i])
                    continue;
                if (++differences > 1 || !SameRoot(changes[start + i], loop[i]))
                    return false;
            }
            return true;
        }

        private static bool SameRoot(string a, string b) =>
            Chord.TryParse(a, out var first) && Chord.TryParse(b, out var second)
            && first.Root.PitchClass == second.Root.PitchClass && first.Bass == second.Bass;

        private static List<string> MostHeard(IReadOnlyList<string> changes, int start, int length, int times) =>
            Enumerable.Range(0, length)
                .Select(position => Enumerable.Range(0, times)
                    .Select(pass => changes[start + pass * length + position])
                    .GroupBy(name => name)
                    .OrderByDescending(group => group.Count())
                    .First().Key)
                .ToList();
    }
}
