# Web app changelog

What changed in Groovekeeper on the web (groovekeeper.app), for the people using it. The web app has
no version numbers: it updates itself whenever a change is deployed, so everyone is always on the
latest, and each entry here is headed by the day it went live. The desktop app has its own changelog
in [CHANGELOG.md](../CHANGELOG.md).

## 2026-12-01

### Added
- Edit songs on a phone: songs open in the editor, the same view as on a computer, from the library
  and from a setlist (with ‹ › for the previous and next song of the setlist). The separate reading
  view is gone. New song is in the phone's library too; importing songs, song files and PDFs are
  still for a bigger screen.

## 2026-11-30

### Added
- Copying lyrics (Ctrl+C or Ctrl+X, in one line or selected across lines, or your phone's Copy) takes
  the chords above them too, chord-only lines included, and pasting puts them back. On a computer,
  Ctrl+Shift+V puts copied chords on the line with the caret and the lines below it, keeping their
  lyrics: handy for a second verse.

### Fixed
- Deleting a line's lyrics (or the end of them) no longer piles their chords up at the start of the
  line: the chords stay where they were. Backspace on a line with chords and no lyrics now deletes
  the line with its chords, instead of moving them onto the end of the line above.

## 2026-10-10

### Added
- Settings: choose how chords are written, the size of the text in the editor, and what an export
  starts with. They are kept on your device, also when you aren't signed in.
- Do Re Mi: show and type chords as Do Re Mi Fa Sol La Si, and choose letters, Do Re Mi or Roman
  numerals when you export.
- Settings → About links to the desktop app's installer.

### Changed
- The privacy page says what we see about visits (only the totals Cloudflare keeps) and when an
  individual account is looked at.

## 2026-10-09

### Added
- Groovekeeper is on the web at groovekeeper.app: write chord sheets, transpose, keep notes over a song,
  build setlists and export songs, setlists and songbooks as PDF. Your songs stay in your browser, and
  the app can be installed and used without a connection.
- Accounts: create one to have the same songs on every device, with a settings page and an account
  menu. Emails (confirm your address, reset your password) come in Groovekeeper's words.
- Your data is yours: export the whole library, or delete your account and everything in it.
