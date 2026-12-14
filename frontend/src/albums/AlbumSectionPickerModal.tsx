import { useState } from 'react';
import {
  ApiError,
  assignAlbumSection,
  createAlbumSection,
  type AlbumSection,
} from '@nubarca/api-client';
import { useAuth } from '../auth/useAuth';
import { useI18n } from '../i18n';
import { Modal } from '../components/Overlay';
import { albumSectionErrorKey } from './AlbumSectionBar';

// «Move to subalbum» for the picks of an album wall: one of the album's
// subalbums, «No subalbum», or a new one made on the spot. A photo is in at most
// one subalbum of an album, so moving it takes it out of the one it was in.
// Same shape as the list picker: choose, then confirm.

interface Props {
  albumId: string;
  sections: AlbumSection[];
  fileItemIds: string[];
  onClose(): void;
  /** Photos moved: the message to show. */
  onMoved(message: string): void;
}

// The chooser's value for «No subalbum»; distinct from every section id.
const NONE = '';

export function AlbumSectionPickerModal({ albumId, sections, fileItemIds, onClose, onMoved }: Props) {
  const { t, tn } = useI18n();
  const { invalidateAuth } = useAuth();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [newName, setNewName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const name = newName.trim();

  async function run(action: () => Promise<string>) {
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      onMoved(await action());
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setError(t(albumSectionErrorKey(err)));
    } finally {
      setBusy(false);
    }
  }

  const moveToSelected = () => selectedId !== null && run(async () => {
    if (selectedId === NONE) {
      const r = await assignAlbumSection(albumId, null, fileItemIds);
      return tn(r.moved, 'albumSections.movedOut');
    }
    const r = await assignAlbumSection(albumId, selectedId, fileItemIds);
    const target = sections.find((s) => s.id === selectedId);
    return tn(r.moved, 'albumSections.moved', { name: target?.name ?? '' });
  });

  const createAndMove = () => name.length > 0 && run(async () => {
    const created = await createAlbumSection(albumId, name);
    const r = await assignAlbumSection(albumId, created.id, fileItemIds);
    return tn(r.moved, 'albumSections.moved', { name: created.name });
  });

  const destination = (id: string, label: string, meta: number | null) => (
    <li key={id || 'none'}>
      <button
        type="button"
        className={`album-dest${id === selectedId ? ' is-selected' : ''}`}
        data-testid="album-section-destination"
        data-section={id}
        aria-pressed={id === selectedId}
        disabled={busy}
        onClick={() => setSelectedId(id)}
      >
        <span className="album-dest-text">
          <span className="album-dest-name">{label}</span>
          {meta !== null && <span className="album-dest-meta muted">{meta}</span>}
        </span>
      </button>
    </li>
  );

  return (
    <Modal
      title={t('albumSections.moveAction')}
      onClose={onClose}
      dismissable={!busy}
      testId="album-section-picker"
      ownsKeyboard
      layer="workspace"
      footer={(
        <>
          <button type="button" className="row-action" onClick={onClose} disabled={busy}>
            {t('common.close')}
          </button>
          <button
            type="button"
            className="row-action-primary"
            data-testid="album-section-move"
            disabled={busy || selectedId === null}
            onClick={() => void moveToSelected()}
          >
            {t('albumSections.move')}
          </button>
        </>
      )}
    >
      <div className="album-picker">
        <ul className="album-picker-list">
          {/* The product's own subalbum is filled by the product (the server refuses a move into it). */}
          {sections.filter((s) => !s.isSystem).map((s) => destination(s.id, s.name, s.itemCount))}
          {destination(NONE, t('albumSections.noSection'), null)}
        </ul>
        <div className="album-picker-create">
          <input
            type="text"
            placeholder={t('albumSections.newSection')}
            aria-label={t('albumSections.newSection')}
            value={newName}
            maxLength={80}
            disabled={busy}
            onChange={(e) => setNewName(e.target.value)}
            data-testid="album-section-picker-new-name"
          />
          <button
            type="button"
            className="row-action"
            disabled={busy || name.length === 0}
            onClick={() => void createAndMove()}
            data-testid="album-section-picker-create"
          >
            {t('albumSections.createAndMove')}
          </button>
        </div>
      </div>
      {error && <p className="inline-error" role="alert">{error}</p>}
    </Modal>
  );
}
