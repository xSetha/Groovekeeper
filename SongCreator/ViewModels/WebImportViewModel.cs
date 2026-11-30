using System.Globalization;
using System.Text.RegularExpressions;
using SongCreator.IO;
using SongCreator.Models;
using SongCreator.Music;

namespace SongCreator.ViewModels
{
    /// <summary>
    /// The Import from Web window: the user finds a song page in the built-in browser, and the chords-over-lyrics
    /// text they select (or the page's chord sheet) becomes a new song. The app itself never fetches songs.
    /// </summary>
    public partial class WebImportViewModel : ObservableObject
    {
        private const string SearchEngine = "https://duckduckgo.com/?q=";
        private const string FirstSection = "Verse 1";
        private const string NoChordsFound = "No chords found. Select the song's chords and lyrics on the page, then press Import.";
        private const string ChordifySuffix = " - Chordify";
        private const int SequenceChordsPerLine = 8;
        private const int SequenceColumnWidth = 6;

        private string _searchText = "";
        private string? _error;

        // "… Chords", "… Chords and Lyrics", "… (Lyrics and Chords)": what the page is, not part of the song's name.
        [GeneratedRegex(@"(\s*[\(\[][^\)\]]*\b(chords?|tabs?|lyrics)\b[^\)\]]*[\)\]]|(\s+(and|&|\+))?\s+(chords?|tabs?|lyrics|ukulele|guitar)\b)+\s*$", RegexOptions.IgnoreCase)]
        private static partial Regex PageWordsRegex();

        // Chordify names songs after their videos: "… (Official Video)", "… [Official Audio]".
        [GeneratedRegex(@"\s*[\(\[][^\)\]]*\b(official|video|audio|visuali[sz]er)\b[^\)\]]*[\)\]]", RegexOptions.IgnoreCase)]
        private static partial Regex VideoWordsRegex();

        // What chord grids show where nothing is played, or between bars.
        [GeneratedRegex(@"^(N|N\.?C\.?|\|)$", RegexOptions.IgnoreCase)]
        private static partial Regex NoChordRegex();

        [GeneratedRegex(@"\S+")]
        private static partial Regex TokenRegex();

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value);
        }

        /// <summary>Why the last import failed, or null.</summary>
        public string? Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        /// <summary>The song made by the last successful import, for the window's caller to open.</summary>
        public Song? ImportedSong { get; private set; }

        /// <summary>A web search for the song's chords.</summary>
        public static string SearchUrl(string songName) => SearchEngine + Uri.EscapeDataString($"{songName.Trim()} chords");

        /// <summary>
        /// Turns chords-over-lyrics text into a song (as pasting does), named after the page. Returns false, with
        /// <see cref="Error"/> set, if the text has no chord row.
        /// </summary>
        public bool Import(string text, string pageTitle)
        {
            string[] rows = text.Replace(' ', ' ').Replace("\r\n", "\n").Split('\n');
            if (!rows.Any(row => row.Trim().Length > 0 && SongTextReader.IsChordLine(row)))
            {
                Error = NoChordsFound;
                return false;
            }

            var song = new Song();
            if (rows.All(row => TokenRegex().Matches(row).All(t => Chord.IsValid(t.Value) || NoChordRegex().IsMatch(t.Value))))
            {
                song.Sections.Add(ChordSequence(rows));
            }
            else
            {
                var line = new SongLine();
                var section = new Section(FirstSection);
                section.Lines.Add(line);
                song.Sections.Add(section);
                new SongDocumentViewModel(song).PasteLines(line, 0, text);
            }

            (song.Title, song.Artist) = GuessTitle(pageTitle);
            ImportedSong = song;
            Error = null;
            return true;
        }

        /// <summary>
        /// Turns a chord grid's beats into a song: Chordify writes each beat's chord as a code such as "F:min", "Db:maj"
        /// or "N" (nothing played). Returns false, with <see cref="Error"/> set, if no beat has a chord.
        /// </summary>
        public bool ImportChordGrid(IEnumerable<string> beats, string pageTitle)
        {
            var names = beats.Select(FromChordGrid).OfType<string>().ToList();
            if (names.Count == 0)
            {
                Error = NoChordsFound;
                return false;
            }
            return Import(string.Join("\n", names), pageTitle);
        }

        /// <summary>
        /// A chord grid's code as a chord name: "F:min" → "Fm", "Db:maj" → "Db", "G:7/B" → "G7/B"; "N" stays "N";
        /// null if it isn't a chord. A chord type the app doesn't know keeps its root (and minor, if it is).
        /// </summary>
        public static string? FromChordGrid(string code)
        {
            code = code.Trim();
            if (NoChordRegex().IsMatch(code))
                return code;
            string[] rootAndRest = code.Split(':', 2);
            string root = rootAndRest[0];
            if (!Chord.IsValid(root))
                return null;
            string[] typeAndBass = (rootAndRest.Length > 1 ? rootAndRest[1] : "").Split('/', 2);
            string type = typeAndBass[0] switch
            {
                "maj" => "",
                "hdim7" => "m7b5",
                var other when other.StartsWith("min") => "m" + other["min".Length..],
                var other => other,
            };
            // A bass given as an interval ("/3") rather than a note is left out.
            string bass = typeAndBass.Length > 1 && Chord.IsValid(typeAndBass[1]) ? "/" + typeAndBass[1] : "";
            string name = root + type + bass;
            if (Chord.IsValid(name))
                return name;
            return type.StartsWith('m') && !type.StartsWith("maj") ? root + "m" : root;
        }

        /// <summary>
        /// Chords with no lyrics, as chord-grid sites (e.g. Chordify) give them beat by beat: just the changes, in
        /// order. Each loop is written once, with how many times it plays ("×4") under it; the chords between loops
        /// go a few to a line.
        /// </summary>
        private static Section ChordSequence(IEnumerable<string> rows)
        {
            var names = new List<string>();
            foreach (Match token in rows.SelectMany(row => TokenRegex().Matches(row)))
            {
                if (!NoChordRegex().IsMatch(token.Value) && (names.Count == 0 || names[^1] != token.Value))
                    names.Add(token.Value);
            }

            var section = new Section(FirstSection);
            foreach (var run in ChordLoops.Fold(names))
            {
                if (run.Times > 1)
                {
                    section.Lines.Add(ChordRow(run.Chords, $"×{run.Times}"));
                    continue;
                }
                foreach (string[] chunk in run.Chords.Chunk(SequenceChordsPerLine))
                    section.Lines.Add(ChordRow(chunk, ""));
            }
            return section;
        }

        private static SongLine ChordRow(IEnumerable<string> names, string text)
        {
            var line = new SongLine(text);
            int column = 0;
            foreach (string name in names)
            {
                line.Chords.Add(new ChordPlacement(column, name));
                column += Math.Max(SequenceColumnWidth, name.Length + 1);
            }
            return line;
        }

        /// <summary>
        /// Title and artist from a page title, e.g. "AMAZING GRACE CHORDS by John Newton @ Ultimate-Guitar.Com"
        /// → ("Amazing Grace", "John Newton"). Either part may be empty.
        /// </summary>
        public static (string Title, string Artist) GuessTitle(string pageTitle)
        {
            // Chordify: "Artist - Title Chords - Chordify".
            if (pageTitle.EndsWith(ChordifySuffix, StringComparison.OrdinalIgnoreCase)
                && pageTitle[..^ChordifySuffix.Length].Split(" - ", 2) is [var by, var song])
                return (Tidy(song), Tidy(by));

            string title = pageTitle;
            // Site names come after " @ ", " | " or " - ".
            foreach (string separator in new[] { " @ ", " | ", " - " })
            {
                int index = title.IndexOf(separator, StringComparison.Ordinal);
                if (index > 0)
                    title = title[..index];
            }

            string artist = "";
            var byArtist = Regex.Match(title, @"^(.*?)\s+by\s+(.+)$", RegexOptions.IgnoreCase);
            if (byArtist.Success)
            {
                title = byArtist.Groups[1].Value;
                artist = byArtist.Groups[2].Value;
            }
            return (Tidy(title), Tidy(artist));
        }

        private static string Tidy(string text)
        {
            string tidy = PageWordsRegex().Replace(VideoWordsRegex().Replace(text.Trim(), ""), "").Trim();
            // ALL-CAPS page titles read better as Title Case.
            return tidy.Any(char.IsLetter) && tidy == tidy.ToUpperInvariant()
                ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(tidy.ToLowerInvariant())
                : tidy;
        }
    }
}
