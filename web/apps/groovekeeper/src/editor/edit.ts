// Edits to a song in the editor. Each returns a new song and leaves the old one as it was.
import {
  applyTextChange, chordLine, isChordLine, joinLines, normalizeChord, splitAt, textChange, type ChordPlacement, type Song,
  type SongLine,
} from '@groovekeeper/core';
import type { SongNote } from '../library/db';
import { newId as newNoteId } from '../library/ids';

// The editor's copy of a song gives every section, line and chord an id, so React keeps each text box and
// chord with its own content when lines are split, joined or moved. The ids are never saved.
export interface KeyedChord extends ChordPlacement {
  id: string;
}

export interface KeyedLine {
  id: string;
  text: string;
  chords: KeyedChord[];
}

export interface KeyedSection {
  id: string;
  name: string;
  repeat: boolean;
  lines: KeyedLine[];
}

export interface KeyedSong extends Song {
  sections: KeyedSection[];
  /** The notes floating over the song, kept here so undo covers them; they aren't part of the song's text. */
  notes: SongNote[];
}

let lastId = 0;
const newId = (): string => String(++lastId);

/** The song with an id on every section, line and chord, and its notes. */
export const withIds = (song: Song, notes: SongNote[] = []): KeyedSong => ({
  ...song,
  notes,
  sections: song.sections.map((section) => ({
    ...section,
    id: newId(),
    lines: section.lines.map((line) => ({
      ...line,
      id: newId(),
      chords: line.chords.map((chord) => ({ ...chord, id: newId() })),
    })),
  })),
});

/** A line of the song: the index of its section, and of the line within the section. */
export interface LineAt {
  section: number;
  line: number;
}

/** Where the caret goes after an edit: a line (by id, which stays put when lines move) and a place in it. */
export interface Focus {
  lineId: string;
  caret: number;
}

export const lineAt = (song: KeyedSong, at: LineAt): KeyedLine | undefined => song.sections[at.section]?.lines[at.line];

/** Where the line with this id is in the song, or null if it's gone. */
export function findLine(song: KeyedSong, lineId: string): LineAt | null {
  for (const [section, s] of song.sections.entries()) {
    const line = s.lines.findIndex((l) => l.id === lineId);
    if (line >= 0) return { section, line };
  }
  return null;
}

/** The song with the lines of one section replaced. */
function withLines(song: KeyedSong, section: number, change: (lines: KeyedLine[]) => KeyedLine[]): KeyedSong {
  return {
    ...song,
    sections: song.sections.map((s, i) => (i === section ? { ...s, lines: change(s.lines) } : s)),
  };
}

const emptyLine = (): KeyedLine => ({ id: newId(), text: '', chords: [] });

const withLine = (song: KeyedSong, at: LineAt, change: (line: KeyedLine) => KeyedLine): KeyedSong =>
  withLines(song, at.section, (lines) => lines.map((l, i) => (i === at.line ? change(l) : l)));

/** The line's lyrics changed to `text` by typing, with the caret now at `caret`; the chords stay on their letters. */
export function editText(song: KeyedSong, at: LineAt, text: string, caret: number): KeyedSong {
  return withLine(song, at, (line) => {
    const change = textChange(line.text, text, caret);
    return { ...line, chords: applyTextChange(line, change.offset, change.removed, change.added).chords, text };
  });
}

/** Enter: the line is cut at the caret, and the rest goes onto a new line below it. */
export function splitLine(song: KeyedSong, at: LineAt, caret: number): { song: KeyedSong; focus: Focus } | null {
  const line = lineAt(song, at);
  if (!line) return null;
  const [head, tail] = splitAt(line, caret);
  const newLine = { ...tail, id: newId() };
  return {
    song: withLines(song, at.section, (lines) => [
      ...lines.slice(0, at.line),
      { ...head, id: line.id },
      newLine,
      ...lines.slice(at.line + 1),
    ]),
    focus: { lineId: newLine.id, caret: 0 },
  };
}

/**
 * Backspace at the start of a line: joins it onto the line above in its section, or removes it if it has
 * no lyrics (its chords go with it: joined on, they would land past the line above's lyrics). A section's
 * only line goes too, which leaves the section empty (its heading alone);
 * the caret goes to the end of the line before it in the song, or the start of the one after (none when the
 * song has no other line). Null when there's nothing to do.
 */
export function joinWithPrevious(song: KeyedSong, at: LineAt): { song: KeyedSong; focus: Focus | null } | null {
  const lines = song.sections[at.section]?.lines;
  const line = lines?.[at.line];
  if (!lines || !line) return null;

  const previous = lines[at.line - 1];
  if (previous && line.text.length > 0) {
    const joined = { ...joinLines(previous, line), id: previous.id };
    return {
      song: withLines(song, at.section, (all) =>
        all.flatMap((l, i) => (i === at.line - 1 ? [joined] : i === at.line ? [] : [l]))),
      focus: { lineId: previous.id, caret: previous.text.length },
    };
  }
  if (previous) {
    return {
      song: withLines(song, at.section, (all) => all.filter((_, i) => i !== at.line)),
      focus: { lineId: previous.id, caret: previous.text.length },
    };
  }
  if (line.text.length > 0) return null;
  const caretAfter = (): Focus | null => {
    const next = lines[1];
    if (next) return { lineId: next.id, caret: 0 };
    const before = neighbourLine(song, line.id, -1);
    const beforeAt = before === null ? null : findLine(song, before);
    if (before !== null && beforeAt) return { lineId: before, caret: lineAt(song, beforeAt)?.text.length ?? 0 };
    const after = neighbourLine(song, line.id, 1);
    return after === null ? null : { lineId: after, caret: 0 };
  };
  return { song: withLines(song, at.section, (all) => all.slice(1)), focus: caretAfter() };
}

/** A place in the lyrics: a line, by id, and the letter it's before. */
export interface TextPosition {
  lineId: string;
  index: number;
}

/** Lyrics selected across lines: from `start` to `end`, in the song's order. */
export interface TextRange {
  start: TextPosition;
  end: TextPosition;
}

/** The range between two places given in either order; null if a line is gone. */
export function rangeBetween(song: KeyedSong, anchor: TextPosition, active: TextPosition): TextRange | null {
  const order = song.sections.flatMap((s) => s.lines.map((l) => l.id));
  const [a, b] = [order.indexOf(anchor.lineId), order.indexOf(active.lineId)];
  if (a < 0 || b < 0) return null;
  const backwards = b < a || (a === b && active.index < anchor.index);
  return backwards ? { start: active, end: anchor } : { start: anchor, end: active };
}

/**
 * The part of a line in the range: from a letter to another, or to the end of the line (`to` null); null when
 * the line isn't in it.
 */
export function partInRange(song: KeyedSong, range: TextRange, lineId: string): { from: number; to: number | null } | null {
  const order = song.sections.flatMap((s) => s.lines.map((l) => l.id));
  const [line, first, last] = [order.indexOf(lineId), order.indexOf(range.start.lineId), order.indexOf(range.end.lineId)];
  if (line < 0 || first < 0 || line < first || line > last) return null;
  return { from: line === first ? range.start.index : 0, to: line === last ? range.end.index : null };
}

/** The ids of the sections whose headings deleting the range removes: after the one it starts in, up to the one it ends in. */
export function sectionsInRange(song: KeyedSong, range: TextRange): string[] {
  const start = findLine(song, range.start.lineId);
  const end = findLine(song, range.end.lineId);
  if (!start || !end) return [];
  return song.sections.slice(start.section + 1, end.section + 1).map((s) => s.id);
}

/**
 * Deletes the range and the chords above it, as a text editor deletes a selection: the rest of its last line
 * joins its first line, and the lines and section headings in between go (what's left of the last section joins
 * the first one). Null if a line of the range is gone (an undo since it was selected).
 */
export function deleteRange(song: KeyedSong, range: TextRange): { song: KeyedSong; focus: Focus } | null {
  const startAt = findLine(song, range.start.lineId);
  const endAt = findLine(song, range.end.lineId);
  const first = startAt && lineAt(song, startAt);
  const last = endAt && lineAt(song, endAt);
  if (!startAt || !endAt || !first || !last) return null;
  const [head] = splitAt(first, range.start.index);
  const [, tail] = splitAt(last, range.end.index);
  const joined = { ...joinLines(head, tail), id: first.id };
  const firstSection = song.sections[startAt.section];
  const lastSection = song.sections[endAt.section];
  if (!firstSection || !lastSection) return null;
  const merged = {
    ...firstSection,
    lines: [...firstSection.lines.slice(0, startAt.line), joined, ...lastSection.lines.slice(endAt.line + 1)],
  };
  return {
    song: { ...song, sections: [...song.sections.slice(0, startAt.section), merged, ...song.sections.slice(endAt.section + 1)] },
    focus: { lineId: first.id, caret: head.text.length },
  };
}

/** The id of the line above (-1) or below (+1), across sections; null at the start or end of the song. */
export function neighbourLine(song: KeyedSong, lineId: string, direction: -1 | 1): string | null {
  const all = song.sections.flatMap((section) => section.lines.map((line) => line.id));
  const index = all.indexOf(lineId);
  return index < 0 ? null : (all[index + direction] ?? null);
}

/** A chord placed at a column: it replaces a chord already there, or is added. */
export function placeChord(song: KeyedSong, at: LineAt, column: number, name: string): KeyedSong {
  const position = Math.max(0, column);
  return withLine(song, at, (line) => ({
    ...line,
    chords: line.chords.some((c) => c.position === position)
      ? line.chords.map((c) => (c.position === position ? { ...c, name } : c))
      : [...line.chords, { position, name, id: newId() }],
  }));
}

/**
 * A chord typed above the letter at `position`: it renames the chord already there, or is added; an empty name
 * removes that chord. Null if the name isn't a chord, since a chord row with a non-chord in it reads back as lyrics.
 */
export function setChord(song: KeyedSong, at: LineAt, position: number, name: string): KeyedSong | null {
  const trimmed = name.trim();
  const existing = lineAt(song, at)?.chords.find((c) => c.position === position);
  if (trimmed.length === 0) return existing ? removeChord(song, at, existing.id) : song;
  // Typed as letters or as Do Re Mi; the song keeps letters.
  const chord = normalizeChord(trimmed);
  if (chord === null) return null;
  // Unchanged, so it's no undo step and nothing to save.
  return existing?.name === chord ? song : placeChord(song, at, position, chord);
}

export function moveChord(song: KeyedSong, at: LineAt, chordId: string, position: number): KeyedSong {
  return withLine(song, at, (line) => ({
    ...line,
    chords: line.chords.map((c) => (c.id === chordId ? { ...c, position: Math.max(0, position) } : c)),
  }));
}

export function removeChord(song: KeyedSong, at: LineAt, chordId: string): KeyedSong {
  return withLine(song, at, (line) => ({ ...line, chords: line.chords.filter((c) => c.id !== chordId) }));
}

// ---- Song details ----

export const setTitle = (song: KeyedSong, title: string): KeyedSong => ({ ...song, title });
export const setArtist = (song: KeyedSong, artist: string): KeyedSong => ({ ...song, artist });
export const setKey = (song: KeyedSong, key: string): KeyedSong => ({ ...song, key });

// ---- Sections ----

/** The name a new section gets; the user renames it. */
export const NEW_SECTION_NAME = 'New section';

/** A new section with one empty line, focused: right after the section with the id `after`, or at the end of the song. */
export function addSection(song: KeyedSong, after: string | null = null): { song: KeyedSong; focus: Focus } {
  const line = emptyLine();
  // The section may be gone (an undo removed it); then the new one goes at the end.
  const index = song.sections.findIndex((s) => s.id === after);
  const at = index >= 0 ? index + 1 : song.sections.length;
  return {
    song: { ...song, sections: song.sections.toSpliced(at, 0, { id: newId(), name: NEW_SECTION_NAME, repeat: false, lines: [line] }) },
    focus: { lineId: line.id, caret: 0 },
  };
}

/** A new empty line at the end of a section, focused. */
export function addLine(song: KeyedSong, section: number): { song: KeyedSong; focus: Focus } {
  const line = emptyLine();
  return { song: withLines(song, section, (lines) => [...lines, line]), focus: { lineId: line.id, caret: 0 } };
}

export const renameSection = (song: KeyedSong, section: number, name: string): KeyedSong => ({
  ...song,
  sections: song.sections.map((s, i) => (i === section ? { ...s, name } : s)),
});

/** The section moved one place up (-1) or down (+1); unchanged at either end. */
export function moveSection(song: KeyedSong, section: number, direction: -1 | 1): KeyedSong {
  const target = section + direction;
  const moving = song.sections[section];
  const other = song.sections[target];
  if (!moving || !other) return song;
  return { ...song, sections: song.sections.with(section, other).with(target, moving) };
}

/**
 * The section moved so it comes before the section at `insertAt` (counted before the move), or to the end when
 * `insertAt` is the number of sections; unchanged when that's where it already is.
 */
export function moveSectionTo(song: KeyedSong, section: number, insertAt: number): KeyedSong {
  const moving = song.sections[section];
  const to = Math.min(Math.max(insertAt > section ? insertAt - 1 : insertAt, 0), song.sections.length - 1);
  if (!moving || to === section) return song;
  return { ...song, sections: song.sections.toSpliced(section, 1).toSpliced(to, 0, moving) };
}

/** A copy of the section right after it, with new ids. */
export function duplicateSection(song: KeyedSong, section: number): KeyedSong {
  const original = song.sections[section];
  if (!original) return song;
  const copy: KeyedSection = {
    ...original,
    id: newId(),
    lines: original.lines.map((line) => ({ ...line, id: newId(), chords: line.chords.map((c) => ({ ...c, id: newId() })) })),
  };
  return { ...song, sections: song.sections.toSpliced(section + 1, 0, copy) };
}

export const deleteSection = (song: KeyedSong, section: number): KeyedSong => ({
  ...song,
  sections: song.sections.toSpliced(section, 1),
});

/** "Play this section again": a repeat of it at the end of the song. */
export function repeatSection(song: KeyedSong, section: number): KeyedSong {
  const original = song.sections[section];
  if (!original) return song;
  return { ...song, sections: [...song.sections, { id: newId(), name: original.name, repeat: true, lines: [] }] };
}

// ---- Notes ----

/** An empty note at a spot (see SongNote), and its id, to put the caret in it. */
export function addNote(song: KeyedSong, column: number, top: number): { song: KeyedSong; id: string } {
  const note: SongNote = { id: newNoteId(), text: '', column: Math.max(0, column), top: Math.max(0, top), printRow: 0 };
  return { song: { ...song, notes: [...song.notes, note] }, id: note.id };
}

const withNote = (song: KeyedSong, id: string, change: (note: SongNote) => SongNote): KeyedSong => ({
  ...song,
  notes: song.notes.map((note) => (note.id === id ? change(note) : note)),
});

export const setNoteText = (song: KeyedSong, id: string, text: string): KeyedSong => withNote(song, id, (note) => ({ ...note, text }));

export const moveNote = (song: KeyedSong, id: string, column: number, top: number): KeyedSong =>
  withNote(song, id, (note) => ({ ...note, column: Math.max(0, column), top: Math.max(0, top) }));

export const deleteNote = (song: KeyedSong, id: string): KeyedSong =>
  song.notes.some((note) => note.id === id) ? { ...song, notes: song.notes.filter((note) => note.id !== id) } : song;

/** The caret left a note: a note left empty is removed. */
export function finishNote(song: KeyedSong, id: string): KeyedSong {
  const note = song.notes.find((n) => n.id === id);
  return note && note.text.trim().length === 0 ? deleteNote(song, id) : song;
}

/**
 * The notes with the rows they're over now (by id); the song itself when none of them changed. Rows are kept to
 * a hundredth of a line, so the same song laid out a pixel differently on another device isn't a change to save.
 */
export function withPrintRows(song: KeyedSong, rows: ReadonlyMap<string, number>): KeyedSong {
  const rowOf = (note: SongNote) => {
    const row = rows.get(note.id);
    return row === undefined ? note.printRow : Math.round(row * 100) / 100;
  };
  if (song.notes.every((note) => rowOf(note) === note.printRow)) return song;
  return { ...song, notes: song.notes.map((note) => ({ ...note, printRow: rowOf(note) })) };
}

// ---- Pasting ----

const HEADING = /^\[(.+)\]$/;
const TOKEN = /\S+/g;

/**
 * Text with several lines pasted at the caret: each row becomes a lyric line, a "[Name]" row starts a new
 * section, and a row of chords (chords over lyrics, as on chord sites) puts its chords above the lyric row
 * below it. The rest of the line pasted into goes after the pasted text.
 */
export function pasteLines(song: KeyedSong, at: LineAt, caret: number, text: string): { song: KeyedSong; focus: Focus } | null {
  const original = lineAt(song, at);
  if (!original) return null;
  // Copies of the sections and their line lists, changed in place below; the song passed in stays as it was.
  const sections = song.sections.map((s) => ({ ...s, lines: [...s.lines] }));
  let section = sections[at.section]!;
  const [head, rest] = splitAt(original, caret);
  const line: KeyedLine = { ...head, id: original.id, chords: [...head.chords] };
  section.lines[at.line] = line;
  const tail: KeyedLine = { ...rest, id: newId() };
  let insertAt = at.line + 1;
  let last = line;
  let pendingChords: KeyedLine | null = null; // a chord row waiting for the lyric row below it
  let startedSections = false;

  // Chord sites often line chords up with non-breaking spaces.
  const rows = text.replaceAll('\u00a0', ' ').replaceAll('\r\n', '\n').replaceAll('\r', '\n').split('\n');
  rows.forEach((raw, i) => {
    const row = raw.trimEnd();
    const heading = HEADING.exec(row.trim());
    if (heading) {
      // Lines after the insertion point belong after the new heading.
      const started: KeyedSection = { id: newId(), name: heading[1]!, repeat: false, lines: section.lines.splice(insertAt) };
      sections.splice(sections.indexOf(section) + 1, 0, started);
      section = started;
      startedSections = true;
      insertAt = 0;
      pendingChords = null;
    } else if (row.trim().length > 0 && isChordLine(row)) {
      // The first chord row goes into the line pasted into, if that line is still blank.
      if (i === 0 && line.text.length === 0 && line.chords.length === 0) {
        last = line;
      } else {
        last = emptyLine();
        section.lines.splice(insertAt++, 0, last);
      }
      for (const token of row.matchAll(TOKEN)) last.chords.push({ position: token.index, name: token[0], id: newId() });
      pendingChords = last;
    } else if (pendingChords && row.trim().length > 0) {
      pendingChords.text = row;
      pendingChords = null;
    } else if (i === 0) {
      line.text += row;
    } else if (row.trim().length > 0) {
      last = { id: newId(), text: row, chords: [] };
      section.lines.splice(insertAt++, 0, last);
    } else {
      pendingChords = null; // a blank row: the chords above were a chord-only line
    }
  });

  if (tail.text.length > 0 || tail.chords.length > 0) section.lines.splice(insertAt, 0, tail);

  // Pasting a whole song into a blank line shouldn't leave that blank line (or its empty section) behind.
  if (line.text.length === 0 && line.chords.length === 0 && last !== line) {
    const home = sections.find((s) => s.lines.includes(line))!;
    home.lines.splice(home.lines.indexOf(line), 1);
    if (home.lines.length === 0) sections.splice(sections.indexOf(home), 1);
  }

  // A pasted song with its own sections replaces the empty ones (a new song's blank Intro, Verse 1, …), which
  // saving would drop anyway.
  const kept = startedSections
    ? sections.filter((s) => s.repeat || s.lines.some((l) => l.text.length > 0 || l.chords.length > 0) || s.lines.includes(last))
    : sections;

  return { song: { ...song, sections: kept }, focus: { lineId: last.id, caret: last.text.length } };
}

// ---- Copying with chords ----

/**
 * The chords above the lyrics from `start` to `end`; when the part reaches the end of the lyrics, the chords
 * past them count too (a chord-only line has no lyrics under its chords).
 */
export function chordsIn<C extends ChordPlacement>(line: SongLine<C>, start: number, end: number): C[] {
  const from = Math.min(Math.max(start, 0), line.text.length);
  const to = Math.min(Math.max(end, from), line.text.length);
  const toEnd = to === line.text.length;
  return line.chords.filter((c) => c.position >= from && (toEnd || c.position < to));
}

/**
 * The lyrics from `start` to `end` with their chords on a row above, as in a song's text, so pasting brings
 * the chords back; just the lyrics when there are no chords over them.
 */
export function copyText(line: SongLine, start: number, end: number): string {
  const from = Math.min(Math.max(start, 0), line.text.length);
  const to = Math.min(Math.max(end, from), line.text.length);
  const part: SongLine = {
    text: line.text.slice(from, to),
    chords: chordsIn(line, from, to).map((c) => ({ position: c.position - from, name: c.name })),
  };
  if (part.chords.length === 0) return part.text;
  const chords = chordLine(part);
  return part.text.length === 0 ? chords : `${chords}\n${part.text}`;
}

/**
 * The range's lyrics and chords as text (see {@link copyText}), with a "[Name]" row where it enters another
 * section; null if a line of it is gone.
 */
export function rangeText(song: KeyedSong, range: TextRange): string | null {
  const lines = song.sections.flatMap((section) => section.lines.map((line) => ({ section, line })));
  const first = lines.findIndex((l) => l.line.id === range.start.lineId);
  const last = lines.findIndex((l) => l.line.id === range.end.lineId);
  if (first < 0 || last < 0) return null;
  const rows: string[] = [];
  for (let i = first; i <= last; i++) {
    const { section, line } = lines[i]!;
    if (i > first && section !== lines[i - 1]!.section) rows.push(`[${section.name}]`);
    rows.push(copyText(line, i === first ? range.start.index : 0, i === last ? range.end.index : line.text.length));
  }
  return rows.join('\n');
}

/** Cutting part of a line: the lyrics from `start` to `end` go, with the chords over them. */
export function cutPart(song: KeyedSong, at: LineAt, start: number, end: number): { song: KeyedSong; focus: Focus } | null {
  const line = lineAt(song, at);
  if (!line || end <= start) return null;
  const cut = new Set(chordsIn(line, start, end));
  const kept = { ...line, chords: line.chords.filter((c) => !cut.has(c)) };
  const removed = Math.min(end, line.text.length) - start;
  return {
    song: withLine(song, at, () => ({
      ...kept,
      chords: applyTextChange(kept, start, removed, 0).chords,
      text: line.text.slice(0, start) + line.text.slice(start + removed),
    })),
    focus: { lineId: line.id, caret: start },
  };
}

/**
 * The chords of copied lines (chords over lyrics) put on the line at `at` and the lines after it, one copied
 * line each, in place of their own chords; their lyrics stay. Null when the text has no chords.
 */
export function pasteChords(song: KeyedSong, at: LineAt, text: string): KeyedSong | null {
  const scratch: KeyedSong = { ...song, sections: [{ id: newId(), name: '', repeat: false, lines: [emptyLine()] }] };
  const copied = pasteLines(scratch, { section: 0, line: 0 }, 0, text)?.song.sections.flatMap((s) => s.lines) ?? [];
  const order = song.sections.flatMap((s) => s.lines.map((l) => l.id));
  const from = order.indexOf(lineAt(song, at)?.id ?? '');
  if (from < 0 || !copied.some((l) => l.chords.length > 0)) return null;
  const chordsFor = new Map(copied.slice(0, order.length - from).map((l, i) => [order[from + i]!, l.chords]));
  return {
    ...song,
    sections: song.sections.map((section) => ({
      ...section,
      lines: section.lines.map((line) => {
        const chords = chordsFor.get(line.id);
        return chords ? { ...line, chords: chords.map((c) => ({ ...c, id: newId() })) } : line;
      }),
    })),
  };
}

/** The chords of the song, each once, in the order they first appear. */
export const chordsInSong = (song: Song): string[] => [...new Set(allChords(song))];

/** Every chord of the song in playing order (repeats aside), as key detection reads them. */
export const allChords = (song: Song): string[] =>
  song.sections.flatMap((s) => s.lines).flatMap((l) => l.chords.toSorted((a, b) => a.position - b.position)).map((c) => c.name);
