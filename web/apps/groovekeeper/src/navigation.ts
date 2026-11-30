import { createTemplate } from '@groovekeeper/core';
import { useNavigate } from 'react-router';
import { useIsPhone } from './phone';
import { addSongs } from './library/library';
import { toastFailure } from './library/limits';

/**
 * Whether the page was opened right after making what it shows (New song, New setlist), from the router's
 * location state. The state can be anything, so it's checked rather than assumed.
 */
export const isNewFrom = (state: unknown): boolean =>
  typeof state === 'object' && state !== null && 'isNew' in state && state.isNew === true;

/**
 * New song: a song from the template, added to the library and opened in the editor (on a phone too, where
 * songs otherwise open to be read), marked as just made.
 */
export function useNewSong(): () => void {
  const navigate = useNavigate();
  const phone = useIsPhone();
  return () => {
    addSongs([createTemplate()]).then(
      ([id]) => navigate(phone ? `/songs/${id}/edit` : `/songs/${id}`, { state: { isNew: true } }),
      (error: unknown) => toastFailure(error, "Couldn't make a new song", 'Reload the page and try again.'),
    );
  };
}
