import { useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router';
import { LibraryPanel } from '../components/LibraryPanel';
import { SongEditor, type Steps } from '../editor/SongEditor';
import { openSong } from '../library/library';
import { isNewFrom } from '../navigation';

interface Props {
  /** The song, when it isn't the one in the address (a setlist's song). */
  songId?: string;
  /** Where "←" goes, when not the library: the setlist the song is played from. */
  back?: { to: string; label: string };
  /** In a setlist: the songs before and after. */
  steps?: Steps;
}

/** A song in the editor, on every screen. */
export function SongPage({ songId, back, steps }: Props) {
  const params = useParams();
  const id = songId ?? params.id ?? '';
  // Set by New song: a new song left empty is removed again when it's closed.
  const isNew = isNewFrom(useLocation().state);
  // The song is read once when it's opened; from then on the editor holds it and saves it.
  const [loaded, setLoaded] = useState<{ id: string; song: Awaited<ReturnType<typeof openSong>> } | null>(null);

  useEffect(() => {
    let current = true;
    void openSong(id).then((song) => current && setLoaded({ id, song }));
    return () => {
      current = false;
    };
  }, [id]);

  const ready = loaded?.id === id ? loaded : null;
  return (
    <div className="flex min-h-0 flex-1">
      <LibraryPanel activeId={id} className="hidden w-72 shrink-0 border-r border-line p-4 lg:flex" />
      <main className="flex min-w-0 flex-1 flex-col">
        {ready && !ready.song && <NotFound />}
        {ready?.song && (
          <SongEditor
            key={id}
            id={id}
            initial={ready.song.song}
            notes={ready.song.notes}
            isNew={isNew}
            back={back}
            steps={steps}
          />
        )}
      </main>
    </div>
  );
}

function NotFound() {
  return (
    <div className="p-10">
      <p>This song isn't in your library.</p>
      <Link to="/" className="mt-2 inline-block text-accent hover:underline">
        Back to the library
      </Link>
    </div>
  );
}
