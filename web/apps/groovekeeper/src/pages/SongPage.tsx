import { useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router';
import { LibraryPanel } from '../components/LibraryPanel';
import { SongEditor } from '../editor/SongEditor';
import { openSong } from '../library/library';
import { isNewFrom } from '../navigation';
import { useIsPhone } from '../phone';
import { SongReader } from './SongReader';

/** A song: in the editor, or on a phone in the reading view; `editing` is the phone's way into the editor. */
export function SongPage({ editing = false }: { editing?: boolean }) {
  const { id = '' } = useParams();
  const phone = useIsPhone();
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
  if (phone && !editing) {
    // On a phone, songs open in the reading view; Edit opens the editor.
    return ready?.song ? (
      <SongReader song={ready.song.song} notes={ready.song.notes} editTo={`/songs/${id}/edit`} />
    ) : ready ? (
      <NotFound />
    ) : null;
  }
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
            doneTo={phone ? `/songs/${id}` : undefined}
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
