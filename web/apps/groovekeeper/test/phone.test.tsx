import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from '../src/App';
import { resetSettings, updateSettings } from '../src/settings';
import { db } from '../src/library/db';
import { PHONE_QUERY } from '../src/phone';

const TEXT = 'Amazing Grace\nJohn Newton\n\nKey: G\n\n[Verse 1]\nG          C\nAmazing grace\n';

const renderApp = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );

beforeEach(async () => {
  await db.songs.clear();
  // The app asks whether it runs on a phone; here it does.
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: query === PHONE_QUERY,
    addEventListener: () => {},
    removeEventListener: () => {},
  }));
});

afterEach(() => {
  vi.unstubAllGlobals();
  resetSettings();
});

describe('on a phone', () => {
  it('a song opens in the editor, with its notes, and without song files or PDFs', async () => {
    await db.songs.add({
      id: 'grace', title: 'Amazing Grace', artist: 'John Newton', key: 'G', text: TEXT, updatedAt: 0, version: 0, dirty: 1,
      notes: [{ id: 'n1', text: 'Capo 2', column: 4, top: 0, printRow: 0 }],
    });
    renderApp('/songs/grace');

    expect(await screen.findByRole('textbox', { name: 'Lyrics' })).toHaveValue('Amazing grace');
    expect(screen.getByDisplayValue('Capo 2')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Export PDF' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Save as file' })).not.toBeInTheDocument();
  });

  it('the start page is the library, with New song but without importing', async () => {
    const user = userEvent.setup();
    renderApp('/');

    await user.click(await screen.findByRole('button', { name: 'Try the sample songs' }));

    expect(await screen.findByText('Amazing Grace')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: '+ New song' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Import songs/ })).not.toBeInTheDocument();
  });

  it('New song opens the editor', async () => {
    const user = userEvent.setup();
    renderApp('/');

    await user.click(await screen.findByRole('button', { name: '+ New song' }));

    expect(await screen.findByRole('textbox', { name: 'Title' })).toBeInTheDocument();
  });

  it('shows the key chip in the library in Do Re Mi', async () => {
    await db.songs.add({ id: 'grace', title: 'Amazing Grace', artist: 'John Newton', key: 'G', text: TEXT, updatedAt: 0, version: 0, dirty: 1 });
    updateSettings({ chords: 'solfege' });
    renderApp('/');

    expect(await screen.findByText('Amazing Grace')).toBeInTheDocument();
    expect(screen.getByTitle('Key of Sol')).toHaveTextContent('Sol');
  });
});
