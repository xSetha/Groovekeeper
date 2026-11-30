using SongCreator.ViewModels;

namespace SongCreator.Tests
{
    public class WebImportViewModelTests
    {
        // As copied from a chord site: headings, chords over lyrics, non-breaking spaces between chords.
        private static readonly string Sheet = string.Join("\n",
            "[Verse 1]",
            " G                 G7        C",
            "Amazing grace, how sweet the sound",
            "",
            "[Chorus]",
            "D    G",
            "la la");

        [Fact]
        public void TurnsAChordSheetIntoSectionsAndChords()
        {
            var import = new WebImportViewModel();

            Assert.True(import.Import(Sheet, "AMAZING GRACE CHORDS by John Newton @ Ultimate-Guitar.Com"));

            var song = import.ImportedSong!;
            Assert.Equal("Amazing Grace", song.Title);
            Assert.Equal("John Newton", song.Artist);
            Assert.Equal(["Verse 1", "Chorus"], song.Sections.Select(s => s.Name));
            var line = Assert.Single(song.Sections[0].Lines);
            Assert.Equal("Amazing grace, how sweet the sound", line.Text);
            Assert.Equal(["G", "G7", "C"], line.Chords.Select(c => c.Name));
            Assert.Equal([1, 19, 29], line.Chords.Select(c => c.Position));
            Assert.Equal([0, 5], song.Sections[1].Lines[0].Chords.Select(c => c.Position));
            Assert.Null(import.Error);
        }

        [Fact]
        public void TextWithoutHeadingsGoesIntoAVerse()
        {
            var import = new WebImportViewModel();
            Assert.True(import.Import("C       G\nTwinkle twinkle", "Twinkle"));
            Assert.Equal("Verse 1", Assert.Single(import.ImportedSong!.Sections).Name);
        }

        [Fact]
        public void ChordsWithoutLyricsBecomeASequenceOfChanges()
        {
            var import = new WebImportViewModel();

            // As a chord grid gives them: beat by beat, with "N" where nothing is played.
            Assert.True(import.Import("G\nG\nG\nEm\nN\nEm\nC\nC\nD", "Song"));

            var line = Assert.Single(Assert.Single(import.ImportedSong!.Sections).Lines);
            Assert.Equal(["G", "Em", "C", "D"], line.Chords.Select(c => c.Name));
            Assert.Equal([0, 6, 12, 18], line.Chords.Select(c => c.Position));
            Assert.Equal("", line.Text);
        }

        [Fact]
        public void ALongSequenceWrapsEightChordsToALine()
        {
            var import = new WebImportViewModel();

            Assert.True(import.Import("C Dm Em F G Am Bdim C7 F", "Song"));

            var lines = import.ImportedSong!.Sections[0].Lines;
            Assert.Equal([8, 1], lines.Select(l => l.Chords.Count));
            Assert.Equal(["F"], lines[1].Chords.Select(c => c.Name));
        }

        [Fact]
        public void ImportsAChordifyGridNamedAfterThePage()
        {
            var import = new WebImportViewModel();
            string[] beats = ["N", "N", "F:min", "F:min", "Db:maj", "Db:maj", "C:min", "Bb:min", "Bb:min", "Eb:maj"];

            Assert.True(import.ImportChordGrid(beats, "Akcent - Dragoste de inchiriat Chords - Chordify"));

            var song = import.ImportedSong!;
            Assert.Equal("Dragoste de inchiriat", song.Title);
            Assert.Equal("Akcent", song.Artist);
            Assert.Equal(["Fm", "Db", "Cm", "Bbm", "Eb"], song.Sections[0].Lines.Single().Chords.Select(c => c.Name));
        }

        [Fact]
        public void ALoopIsWrittenOnceWithHowManyTimesItPlays()
        {
            var import = new WebImportViewModel();

            Assert.True(import.ImportChordGrid(["F:min", "Db:maj", "C:min", "F:min", "Db:maj", "C:min", "F:min", "Db:maj", "C:min", "Eb:maj"],
                "Akcent - Dragoste de inchiriat (Official Video) - Chordify"));

            var song = import.ImportedSong!;
            Assert.Equal("Dragoste de inchiriat", song.Title);
            var lines = song.Sections[0].Lines;
            Assert.Equal(["Fm", "Db", "Cm"], lines[0].Chords.Select(c => c.Name));
            Assert.Equal("×3", lines[0].Text);
            Assert.Equal(["Eb"], lines[1].Chords.Select(c => c.Name));
            Assert.Equal("", lines[1].Text);
        }

        [Theory]
        [InlineData("F:min", "Fm")]
        [InlineData("Db:maj", "Db")]
        [InlineData("C#:min7", "C#m7")]
        [InlineData("G:7", "G7")]
        [InlineData("A:maj7", "Amaj7")]
        [InlineData("B:hdim7", "Bm7b5")]
        [InlineData("C:maj/E", "C/E")]
        [InlineData("C:maj/3", "C")]
        [InlineData("E:sus4", "Esus4")]
        [InlineData("N", "N")]
        public void ReadsChordGridCodes(string code, string name)
        {
            Assert.Equal(name, WebImportViewModel.FromChordGrid(code));
        }

        [Fact]
        public void AChordGridCodeWithoutANoteIsNotAChord()
        {
            Assert.Null(WebImportViewModel.FromChordGrid("X:what"));
        }

        [Fact]
        public void RejectsAChordGridWithNothingPlayed()
        {
            var import = new WebImportViewModel();
            Assert.False(import.ImportChordGrid(["N", "N"], "Song"));
            Assert.StartsWith("No chords found", import.Error);
        }

        [Fact]
        public void RejectsAGridWithNothingPlayed()
        {
            Assert.False(new WebImportViewModel().Import("N\nN", "Song"));
        }

        [Fact]
        public void RejectsTextWithoutChords()
        {
            var import = new WebImportViewModel();

            Assert.False(import.Import("Just some lyrics\nand nothing else", "Some page"));

            Assert.Null(import.ImportedSong);
            Assert.StartsWith("No chords found", import.Error);
        }

        [Theory]
        [InlineData("AMAZING GRACE CHORDS by John Newton @ Ultimate-Guitar.Com", "Amazing Grace", "John Newton")]
        [InlineData("Wonderwall Chords by Oasis | E-Chords", "Wonderwall", "Oasis")]
        [InlineData("Scarborough Fair (Lyrics and Chords) - Some Site", "Scarborough Fair", "")]
        [InlineData("Oh Susanna Chords and Lyrics", "Oh Susanna", "")]
        [InlineData("Chords", "Chords", "")]
        [InlineData("Auld Lang Syne", "Auld Lang Syne", "")]
        [InlineData("", "", "")]
        public void GuessesTitleAndArtistFromThePageTitle(string pageTitle, string title, string artist)
        {
            Assert.Equal((title, artist), WebImportViewModel.GuessTitle(pageTitle));
        }

        [Fact]
        public void SearchesForTheSongsChords()
        {
            Assert.Equal("https://duckduckgo.com/?q=Amazing%20Grace%20chords", WebImportViewModel.SearchUrl(" Amazing Grace "));
        }
    }
}
