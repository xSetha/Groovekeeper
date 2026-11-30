using SongCreator.Models;
using SongCreator.ViewModels;

namespace SongCreator.Tests
{
    public class SongDocumentViewModelTests
    {
        private readonly Song _song = new();
        private readonly SongDocumentViewModel _document;
        private FocusRequest? _focus;

        public SongDocumentViewModelTests()
        {
            _document = new SongDocumentViewModel(_song);
            _document.FocusRequested += (_, request) => _focus = request;
        }

        private Section AddSection(string name, params string[] lines)
        {
            var section = new Section(name);
            foreach (string line in lines)
                section.Lines.Add(new SongLine(line));
            _song.Sections.Add(section);
            return section;
        }

        [Fact]
        public void SplitInsertsTheTailBelowAndFocusesIt()
        {
            var verse = AddSection("Verse", "hello world");
            _document.SplitLine(verse.Lines[0], 6);

            Assert.Equal(["hello ", "world"], verse.Lines.Select(l => l.Text));
            Assert.Equal(new FocusRequest(verse.Lines[1], 0), _focus);
        }

        [Fact]
        public void MergeJoinsOntoThePreviousLine()
        {
            var verse = AddSection("Verse", "hello ", "world");
            _document.MergeWithPrevious(verse.Lines[1]);

            Assert.Equal("hello world", Assert.Single(verse.Lines).Text);
            Assert.Equal(new FocusRequest(verse.Lines[0], 6), _focus);
        }

        [Fact]
        public void MergeRemovesAnEmptyFirstLine()
        {
            var verse = AddSection("Verse", "", "second");
            _document.MergeWithPrevious(verse.Lines[0]);
            Assert.Equal("second", Assert.Single(verse.Lines).Text);
        }

        [Fact]
        public void MergeRemovesASectionsOnlyEmptyLineAndGoesToTheLineBefore()
        {
            var intro = AddSection("Intro", "la la");
            var verse = AddSection("Verse", "");
            _document.MergeWithPrevious(verse.Lines[0]);

            Assert.Empty(verse.Lines);
            Assert.Equal(new FocusRequest(intro.Lines[0], 5), _focus);
        }

        [Fact]
        public void MergeOfTheSongsFirstLineGoesToTheLineAfter()
        {
            var intro = AddSection("Intro", "");
            var verse = AddSection("Verse", "la");
            _document.MergeWithPrevious(intro.Lines[0]);

            Assert.Empty(intro.Lines);
            Assert.Equal(new FocusRequest(verse.Lines[0], 0), _focus);
        }

        [Fact]
        public void MergeRemovesAChordOnlyLineWithItsChords()
        {
            var verse = AddSection("Verse", "hello", "");
            verse.Lines[1].WithChord(0, "G").WithChord(6, "D");
            _document.MergeWithPrevious(verse.Lines[1]);

            var line = Assert.Single(verse.Lines);
            Assert.Equal("hello", line.Text);
            Assert.Empty(line.Chords);
            Assert.Equal(new FocusRequest(line, 5), _focus);
        }

        [Fact]
        public void MergeRemovesAChordOnlyFirstLine()
        {
            var verse = AddSection("Verse", "", "second");
            verse.Lines[0].WithChord(0, "G");
            _document.MergeWithPrevious(verse.Lines[0]);

            Assert.Equal("second", Assert.Single(verse.Lines).Text);
        }

        [Fact]
        public void MergeKeepsAFirstLineWithLyrics()
        {
            var intro = AddSection("Intro", "a");
            var verse = AddSection("Verse", "b");
            _document.MergeWithPrevious(verse.Lines[0]);

            Assert.Equal(["a"], intro.Lines.Select(l => l.Text));
            Assert.Equal(["b"], verse.Lines.Select(l => l.Text));
        }

        [Fact]
        public void MoveFocusCrossesSections()
        {
            var intro = AddSection("Intro", "a");
            var verse = AddSection("Verse", "b");
            _document.MoveFocus(intro.Lines[0], 1, 3);
            Assert.Equal(new FocusRequest(verse.Lines[0], 3), _focus);
        }

        [Fact]
        public void PastingASongIntoABlankLineBuildsSections()
        {
            var blank = AddSection("Verse 1", "");
            _document.PasteLines(blank.Lines[0], 0, "[Verse]\r\nfirst line\r\nsecond line\r\n\r\n[Chorus]\r\nla la la");

            Assert.Equal(["Verse", "Chorus"], _song.Sections.Select(s => s.Name));
            Assert.Equal(["first line", "second line"], _song.Sections[0].Lines.Select(l => l.Text));
            Assert.Equal(["la la la"], _song.Sections[1].Lines.Select(l => l.Text));
            Assert.Equal(new FocusRequest(_song.Sections[1].Lines[0], 8), _focus);
        }

        [Fact]
        public void PastingMidLineKeepsTheTailAfterThePastedLines()
        {
            var verse = AddSection("Verse", "startend");
            _document.PasteLines(verse.Lines[0], 5, "one\ntwo");
            Assert.Equal(["startone", "two", "end"], verse.Lines.Select(l => l.Text));
        }

        [Fact]
        public void SectionsMoveUpAndDownWithinTheSong()
        {
            var intro = AddSection("Intro", "a");
            var verse = AddSection("Verse", "b");

            _document.MoveSectionUpCommand.Execute(verse);
            Assert.Equal([verse, intro], _song.Sections);
            _document.MoveSectionUpCommand.Execute(verse);
            _document.MoveSectionDownCommand.Execute(intro);
            Assert.Equal([verse, intro], _song.Sections);
        }

        [Theory]
        [InlineData(0, new[] { "C", "A", "B", "D" })]   // before the first
        [InlineData(1, new[] { "A", "C", "B", "D" })]
        [InlineData(2, new[] { "A", "B", "C", "D" })]   // where it is: nothing moves
        [InlineData(3, new[] { "A", "B", "C", "D" })]   // just after itself: nothing moves either
        [InlineData(4, new[] { "A", "B", "D", "C" })]   // to the end
        public void ASectionDraggedToAPlaceLandsThere(int insertAt, string[] expected)
        {
            foreach (string name in new[] { "A", "B", "C", "D" })
                AddSection(name, name.ToLowerInvariant());

            _document.MoveSectionTo(_song.Sections[2], insertAt);

            Assert.Equal(expected, _song.Sections.Select(s => s.Name));
        }

        [Fact]
        public void MovingASectionIsOneUndoStep()
        {
            var intro = AddSection("Intro", "a");
            var verse = AddSection("Verse", "b");
            var chorus = AddSection("Chorus", "c");
            _document.History.Commit();

            _document.MoveSectionTo(chorus, 0);
            _document.History.Undo();

            Assert.Equal(["Intro", "Verse", "Chorus"], _song.Sections.Select(s => s.Name));
        }

        [Fact]
        public void NewSectionGoesAfterTheSectionWithTheCaret()
        {
            var intro = AddSection("Intro", "a");
            var verse = AddSection("Verse", "b", "c");
            AddSection("Chorus", "d");

            _document.SetCaret(intro.Lines[0]);
            _document.AddSectionCommand.Execute(null);
            Assert.Equal(["Intro", "New Section", "Verse", "Chorus"], _song.Sections.Select(s => s.Name));

            _document.CaretSection = verse;   // e.g. the caret in the section's name
            _document.AddSectionCommand.Execute(null);
            Assert.Equal(["Intro", "New Section", "Verse", "New Section", "Chorus"], _song.Sections.Select(s => s.Name));
            Assert.Equal(new FocusRequest(_song.Sections[3].Lines[0], 0), _focus);
        }

        [Fact]
        public void NewSectionGoesAtTheEndWithoutACaretInTheSong()
        {
            var intro = AddSection("Intro", "a");
            AddSection("Verse", "b");

            _document.AddSectionCommand.Execute(null);
            Assert.Equal("New Section", _song.Sections[^1].Name);

            _document.CaretSection = new Section("Gone");   // e.g. replaced by an undo
            _document.AddSectionCommand.Execute(null);
            Assert.Equal(["Intro", "Verse", "New Section", "New Section"], _song.Sections.Select(s => s.Name));
        }

        [Fact]
        public void DuplicateInsertsAnIndependentCopyBelow()
        {
            var chorus = AddSection("Chorus", "la la");
            chorus.Lines[0].Chords.Add(new ChordPlacement(0, "G"));
            AddSection("Verse", "b");

            _document.DuplicateSectionCommand.Execute(chorus);
            var copy = _song.Sections[1];
            copy.Lines[0].Chords[0].Name = "D";

            Assert.Equal(["Chorus", "Chorus", "Verse"], _song.Sections.Select(s => s.Name));
            Assert.Equal("la la", copy.Lines[0].Text);
            Assert.Equal("G", chorus.Lines[0].Chords[0].Name);
        }

        [Fact]
        public void RepeatAddsAMarkerAtTheEnd()
        {
            var chorus = AddSection("Chorus", "la la");
            AddSection("Verse", "b");

            _document.RepeatSectionCommand.Execute(chorus);

            var repeat = _song.Sections[2];
            Assert.Equal("Chorus", repeat.Name);
            Assert.True(repeat.IsRepeat);
            Assert.Empty(repeat.Lines);
        }

        [Theory]
        [MemberData(nameof(AllKeys))]
        public void TransposingKeepsTheKeyInTheKeyDropdown(string key)
        {
            _song.Key = key;
            _document.TransposeUpCommand.Execute(null);
            Assert.Contains(_song.Key, Music.MusicKeys.All);
            _document.TransposeDownCommand.Execute(null);
            _document.TransposeDownCommand.Execute(null);
            Assert.Contains(_song.Key, Music.MusicKeys.All);
        }

        public static TheoryData<string> AllKeys() => new(Music.MusicKeys.All);

        [Fact]
        public void TransposeMovesTheChordsAndLeavesTheKey()
        {
            _song.Key = "G";
            AddSection("Verse", "x").Lines[0].Chords.Add(new ChordPlacement(0, "Em"));

            _document.TransposeUpCommand.Execute(null);
            _document.TransposeUpCommand.Execute(null);

            Assert.Equal("G", _song.Key);
            Assert.Equal("F#m", _song.Sections[0].Lines[0].Chords[0].Name);
        }

        [Fact]
        public void CommandsEditTheSong()
        {
            var verse = AddSection("Verse", "x");
            verse.Lines[0].Chords.Add(new ChordPlacement(0, "Am"));

            _document.TransposeUpCommand.Execute(null);
            _document.AddLineCommand.Execute(verse);
            _document.AddSectionCommand.Execute(null);
            _document.DeleteSectionCommand.Execute(verse);

            Assert.Equal("Bbm", verse.Lines[0].Chords[0].Name);   // Am moves to Bb minor, written with flats
            Assert.Equal(2, verse.Lines.Count);
            Assert.Equal("New Section", Assert.Single(_song.Sections).Name);
        }

        [Fact]
        public void SongKeyFollowsTheSongsKey()
        {
            _song.Key = "G";
            var changed = new List<string?>();
            _document.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            Assert.Equal("G", _document.SongKey);
            _song.Key = "A";
            Assert.Equal("A", _document.SongKey);
            Assert.Equal(1, changed.Count(name => name == nameof(SongDocumentViewModel.SongKey)));
        }

        [Fact]
        public void PastingChordsOverLyricsPlacesTheChords()
        {
            var blank = AddSection("Verse 1", "");
            _document.PasteLines(blank.Lines[0], 0,
                "[Verse 1]\r\n G\u00A0\u00A0\u00A0\u00A0\u00A0\u00A0C\r\nAmazing grace\r\n\r\n[Chorus]\r\nAm  F\r\n\r\nla la");

            var verse = Assert.Single(_song.Sections[0].Lines);
            Assert.Equal("Amazing grace", verse.Text);
            Assert.Equal([(1, "G"), (8, "C")], verse.Chords.Select(c => (c.Position, c.Name)));

            // A chord row followed by a blank row stays a chord-only line.
            Assert.Equal(["", "la la"], _song.Sections[1].Lines.Select(l => l.Text));
            Assert.Equal(["Am", "F"], _song.Sections[1].Lines[0].Chords.Select(c => c.Name));
        }

        [Fact]
        public void PastedChordsStartingABlankLineGoIntoIt()
        {
            var verse = AddSection("Verse", "");
            _document.PasteLines(verse.Lines[0], 0, "D    G\nhello there\nworld");

            Assert.Equal(["hello there", "world"], verse.Lines.Select(l => l.Text));
            Assert.Equal(["D", "G"], verse.Lines[0].Chords.Select(c => c.Name));
            Assert.Empty(verse.Lines[1].Chords);
        }

        [Fact]
        public void PastedChordsAfterTextStartANewLine()
        {
            var verse = AddSection("Verse", "keep me");
            _document.PasteLines(verse.Lines[0], 7, "\nEm\nla");

            Assert.Equal(["keep me", "la"], verse.Lines.Select(l => l.Text));
            Assert.Equal("Em", Assert.Single(verse.Lines[1].Chords).Name);
        }

        [Fact]
        public void TheKeyBoxShowsNothingForASongWithoutAKey()
        {
            Assert.Null(_document.KeyChoice);
            _song.Key = "H";                                       // not a key the box offers
            Assert.Null(_document.KeyChoice);
        }

        [Fact]
        public void TheKeyBoxFollowsAndSetsTheSongKey()
        {
            var changed = new List<string?>();
            _document.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            _song.Key = "G";
            Assert.Equal("G", _document.KeyChoice);
            Assert.Contains(nameof(SongDocumentViewModel.KeyChoice), changed);

            _document.KeyChoice = "Em";
            Assert.Equal("Em", _song.Key);
        }

        [Fact]
        public void AClearedKeyBoxLeavesTheKeyAlone()
        {
            _song.Key = "G";
            _document.KeyChoice = null;
            Assert.Equal("G", _song.Key);
        }

        // ---- Selecting across lines ----

        private static TextPosition At(SongLine line, int index) => new(line, index);

        [Fact]
        public void ASelectionIsKeptInSongOrder()
        {
            var verse = AddSection("Verse", "one", "two");
            _document.Select(At(verse.Lines[1], 2), At(verse.Lines[0], 1));
            Assert.Equal(new TextRange(At(verse.Lines[0], 1), At(verse.Lines[1], 2)), _document.Selection);

            _document.Select(At(verse.Lines[0], 3), At(verse.Lines[0], 1));
            Assert.Equal(new TextRange(At(verse.Lines[0], 1), At(verse.Lines[0], 3)), _document.Selection);
        }

        [Fact]
        public void DeletingASelectionJoinsItsFirstAndLastLines()
        {
            var verse = AddSection("Verse", "Amazing grace, how sweet", "That saved a wretch like me", "I once was lost, but now", "am found");
            verse.Lines[0].WithChord(0, "G").WithChord(13, "C");
            verse.Lines[1].WithChord(4, "D");
            verse.Lines[2].WithChord(5, "Em").WithChord(17, "C");

            _document.Select(At(verse.Lines[0], 10), At(verse.Lines[2], 13));
            _document.DeleteSelection();

            Assert.Equal(["Amazing grst, but now", "am found"], verse.Lines.Select(l => l.Text));
            // The chords over the deleted text go; the kept tail's chords stay over their letters.
            Assert.Equal([(0, "G"), (14, "C")], verse.Lines[0].Chords.Select(c => (c.Position, c.Name)));
            Assert.Equal(new FocusRequest(verse.Lines[0], 10), _focus);
            Assert.Null(_document.Selection);
        }

        [Fact]
        public void DeletingASelectionWithinOneLine()
        {
            var verse = AddSection("Verse", "hello big world");
            verse.Lines[0].WithChord(6, "C").WithChord(10, "G");

            _document.Select(At(verse.Lines[0], 6), At(verse.Lines[0], 10));
            _document.DeleteSelection();

            Assert.Equal("hello world", verse.Lines[0].Text);
            Assert.Equal([(6, "G")], verse.Lines[0].Chords.Select(c => (c.Position, c.Name)));
        }

        [Fact]
        public void DeletingASelectionAcrossSectionsRemovesTheHeadingsInBetween()
        {
            var verse = AddSection("Verse", "verse one", "verse two");
            var repeat = new Section("Verse", isRepeat: true);
            _song.Sections.Add(repeat);
            var chorus = AddSection("Chorus", "chorus one", "chorus two", "chorus three");
            var bridge = AddSection("Bridge", "bridge");

            _document.Select(At(verse.Lines[0], 6), At(chorus.Lines[1], 7));
            Assert.Equal([repeat, chorus], _document.SectionsInSelection);
            _document.DeleteSelection();

            Assert.Equal([verse, bridge], _song.Sections);
            Assert.Equal(["verse two", "chorus three"], verse.Lines.Select(l => l.Text));
        }

        [Fact]
        public void SelectingWholeLinesDeletesThem()
        {
            var verse = AddSection("Verse", "one", "two", "three");

            _document.Select(At(verse.Lines[0], 3), At(verse.Lines[2], 0));
            _document.DeleteSelection();

            Assert.Equal(["onethree"], verse.Lines.Select(l => l.Text));
        }

        [Fact]
        public void DeletingASelectionIsOneUndoStep()
        {
            var verse = AddSection("Verse", "one", "two", "three");
            var chorus = AddSection("Chorus", "four");
            _document.History.Commit();

            _document.Select(At(verse.Lines[1], 1), At(chorus.Lines[0], 2));
            _document.DeleteSelection();
            _document.History.Undo();

            Assert.Equal(["Verse", "Chorus"], _song.Sections.Select(s => s.Name));
            Assert.Equal(["one", "two", "three"], _song.Sections[0].Lines.Select(l => l.Text));
            Assert.Equal(["four"], _song.Sections[1].Lines.Select(l => l.Text));
        }

        [Fact]
        public void CopyingLyricsWithoutChordsCopiesJustTheLyrics()
        {
            var line = new SongLine("hello world").WithChord(0, "G");
            Assert.Equal("world", SongDocumentViewModel.CopyText(line, 6, 11));
        }

        [Fact]
        public void CopyingLyricsTakesTheChordsAboveThemShiftedToTheStart()
        {
            var line = new SongLine("hello world").WithChord(0, "G").WithChord(6, "Em").WithChord(9, "C");
            Assert.Equal($"Em C{Environment.NewLine}world", SongDocumentViewModel.CopyText(line, 6, 11));
            Assert.Equal($"G{Environment.NewLine}hello", SongDocumentViewModel.CopyText(line, 0, 5));
        }

        [Fact]
        public void CopyingToTheEndOfTheLyricsTakesTheChordsPastThem()
        {
            var line = new SongLine("hi").WithChord(0, "G").WithChord(6, "D");
            Assert.Equal($"G     D{Environment.NewLine}hi", SongDocumentViewModel.CopyText(line, 0, 2));
            Assert.Equal("G     D", SongDocumentViewModel.CopyText(new SongLine().WithChord(0, "G").WithChord(6, "D"), 0, 0));
        }

        [Fact]
        public void CopyingASelectionTakesChordOnlyLinesAndHeadings()
        {
            var verse = AddSection("Verse", "", "one two");
            verse.Lines[0].WithChord(0, "G").WithChord(4, "C");
            verse.Lines[1].WithChord(4, "D");
            var chorus = AddSection("Chorus", "la la");
            chorus.Lines[0].WithChord(3, "Em");

            _document.Select(At(verse.Lines[0], 0), At(chorus.Lines[0], 2));

            Assert.Equal(string.Join(Environment.NewLine, "G   C", "    D", "one two", "[Chorus]", "la"), _document.SelectionText());
        }

        [Fact]
        public void PastingCopiedLinesBringsTheirChordsBack()
        {
            var verse = AddSection("Verse", "one two");
            verse.Lines[0].WithChord(4, "D");
            var blank = AddSection("Chorus", "");

            _document.PasteLines(blank.Lines[0], 0, SongDocumentViewModel.CopyText(verse.Lines[0], 0, 7));

            var pasted = _song.Sections[1].Lines.Single();
            Assert.Equal("one two", pasted.Text);
            Assert.Equal([(4, "D")], pasted.Chords.Select(c => (c.Position, c.Name)));
        }

        [Fact]
        public void PastingChordsPutsThemOnTheLinesBelowAndKeepsTheirLyrics()
        {
            var verse2 = AddSection("Verse 2", "new words", "more words", "last");
            verse2.Lines[1].WithChord(0, "A");
            verse2.Lines[2].WithChord(0, "B");
            string copied = string.Join(Environment.NewLine, "G   C", "old words", "old lyrics");   // the second line had no chords

            _document.PasteChords(verse2.Lines[0], copied);

            Assert.Equal(["new words", "more words", "last"], verse2.Lines.Select(l => l.Text));
            Assert.Equal([(0, "G"), (4, "C")], verse2.Lines[0].Chords.Select(c => (c.Position, c.Name)));
            Assert.Empty(verse2.Lines[1].Chords);
            Assert.Equal([(0, "B")], verse2.Lines[2].Chords.Select(c => (c.Position, c.Name)));
        }

        [Fact]
        public void PastingChordsIsOneUndoStep()
        {
            var verse = AddSection("Verse", "one", "two");
            _document.History.Commit();

            _document.PasteChords(verse.Lines[0], string.Join(Environment.NewLine, "G", "a", "D", "b"));
            _document.History.Undo();

            Assert.All(_song.Sections[0].Lines, line => Assert.Empty(line.Chords));
        }

        [Fact]
        public void PastingTextWithoutChordsAsChordsChangesNothing()
        {
            var verse = AddSection("Verse", "one");
            verse.Lines[0].WithChord(0, "G");

            _document.PasteChords(verse.Lines[0], "just words");

            Assert.Equal([(0, "G")], verse.Lines[0].Chords.Select(c => (c.Position, c.Name)));
        }

        [Fact]
        public void ASelectionOfLinesThatAreGoneDeletesNothing()
        {
            var verse = AddSection("Verse", "one", "two");
            _document.History.Commit();
            _document.Select(At(verse.Lines[0], 1), At(verse.Lines[1], 1));
            _document.AddLineCommand.Execute(verse);
            _document.History.Undo();   // the song gets copies of its lines back

            _document.DeleteSelection();

            Assert.Equal(["one", "two"], _song.Sections[0].Lines.Select(l => l.Text));
            Assert.Null(_document.Selection);
        }

        // ---- Notes ----

        [Fact]
        public void NotesAreAddedMovedAndRemovedOneUndoStepAtATime()
        {
            AddSection("Verse", "la");
            SongNote? focused = null;
            _document.FocusNoteRequested += (_, note) => focused = note;
            _document.History.Commit();

            var note = _document.AddNote(4, 30);
            Assert.Same(note, focused);
            note.Text = "softer";
            _document.History.Commit();
            _document.MoveNote(note, 10, 90);
            _document.DeleteNoteCommand.Execute(note);
            Assert.Empty(_song.Notes);

            _document.History.Undo();   // the delete
            Assert.Equal((10.0, 90.0), (_song.Notes[0].Column, _song.Notes[0].Top));
            _document.History.Undo();   // the move
            Assert.Equal((4.0, 30.0, "softer"), (_song.Notes[0].Column, _song.Notes[0].Top, _song.Notes[0].Text));
            _document.History.Undo();   // the typing
            _document.History.Undo();   // the new note
            Assert.Empty(_song.Notes);
        }

        [Fact]
        public void ANoteLeftEmptyIsRemoved()
        {
            var empty = _document.AddNote(0, 0);
            var written = _document.AddNote(0, 50);
            written.Text = "keep me";

            _document.FinishNote(empty);
            _document.FinishNote(written);

            Assert.Equal([written], _song.Notes);
        }

        [Fact]
        public void ACopyOfTheSongHasCopiesOfItsNotes()
        {
            _song.Notes.Add(new SongNote("hey", 1, 2, 3));
            var copy = _song.Clone();
            copy.Notes[0].Text = "changed";
            Assert.Equal("hey", _song.Notes[0].Text);
            Assert.Equal(3, copy.Notes[0].PrintRow);
        }

        [Theory]
        [InlineData(100, 0)]      // the first line's top
        [InlineData(125, 0.5)]    // halfway down the first line, towards the second
        [InlineData(150, 1)]
        [InlineData(220, 1.5)]    // halfway across the gap to the next section's first line
        [InlineData(75, -0.5)]    // above the first line, in its height
        [InlineData(340, 3)]      // past the last line, in its height
        public void ANotesPrintRowIsTheLineUnderItAndHowFarTowardsTheNext(double top, double row)
        {
            (double, double)[] lines = [(100, 50), (150, 50), (290, 50)];   // a heading sits between lines 1 and 2
            Assert.Equal(row, SongNote.RowAt(lines, top), 3);
        }
    }
}
