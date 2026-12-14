import { useCallback, useEffect, useState } from 'react';
import {
  ApiError,
  createAlbumSection,
  deleteAlbumSection,
  listAlbumSections,
  renameAlbumSection,
  NO_ALBUM_SECTION,
  type AlbumSectionList,
} from '@nubarca/api-client';
import { useAuth } from '../auth/useAuth';
import { useI18n } from '../i18n';
import type { MessageKey } from '../i18n';

// SUBALBUMS: album-local groups of photos. The row of chips under an album's
// header narrows its wall to one subalbum (or to the photos in none), and — for
// whoever may curate the album — creates, renames and deletes them. Shared by
// the owner's and the member's album page: the server's `canEdit` decides the
// edit affordances, never the page.

export interface AlbumSectionsState {
  list: AlbumSectionList | null;
  reload(): void;
}

/** The album's subalbums, re-read on demand (after a move changes the counts). */
export function useAlbumSections(albumId: string): AlbumSectionsState {
  const { invalidateAuth } = useAuth();
  // The list is kept WITH the album it was read for: another album's subalbums
  // are never offered, not even for the moment before its own list arrives.
  const [loaded, setLoaded] = useState<{ albumId: string; list: AlbumSectionList } | null>(null);
  const [token, setToken] = useState(0);

  useEffect(() => {
    const ctrl = new AbortController();
    listAlbumSections(albumId, ctrl.signal)
      .then((list) => {
        // An answer for an album (or a read) that is no longer current.
        if (ctrl.signal.aborted) return;
        setLoaded({ albumId, list });
      })
      .catch((err) => {
        if (ctrl.signal.aborted || (err as Error).name === 'AbortError') return;
        if (err instanceof ApiError && err.status === 401) invalidateAuth();
        // Anything else: the row simply stays hidden; the album still works.
        setLoaded(null);
      });
    return () => ctrl.abort();
  }, [albumId, token, invalidateAuth]);

  const reload = useCallback(() => setToken((n) => n + 1), []);
  return { list: loaded?.albumId === albumId ? loaded.list : null, reload };
}

/** The message for a failed subalbum write, by the server's answer. */
export function albumSectionErrorKey(err: unknown): MessageKey {
  if (err instanceof ApiError) {
    const code = (err.body as { error?: string } | null | undefined)?.error;
    if (err.status === 409 && code === 'too_many_sections') return 'albumSections.tooMany';
    if (err.status === 409) return 'albumSections.duplicate';
    if (err.status === 400) return 'albumSections.invalidName';
    if (err.status === 403) return 'albumSections.forbidden';
  }
  return 'albumSections.error';
}

interface Props {
  albumId: string;
  list: AlbumSectionList | null;
  /** The open subalbum id, NO_ALBUM_SECTION, or null for the whole album. */
  selected: string | null;
  onSelect(section: string | null): void;
  /** The subalbums changed (created, renamed, deleted): re-read them. */
  onChanged(): void;
  onNotice(message: string): void;
}

type Editing = { kind: 'create' } | { kind: 'rename'; sectionId: string } | null;

export function AlbumSectionBar({ albumId, list, selected, onSelect, onChanged, onNotice }: Props) {
  const { t } = useI18n();
  const { invalidateAuth } = useAuth();
  const [editing, setEditing] = useState<Editing>(null);
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (list === null) return null;
  const { sections, canEdit } = list;
  // Nothing to filter and nothing the caller may make: no row at all.
  if (sections.length === 0 && !canEdit) return null;

  const active = sections.find((s) => s.id === selected) ?? null;

  async function run(action: () => Promise<void>) {
    if (busy) return;
    setBusy(true);
    setError(null);
    try {
      await action();
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setError(t(albumSectionErrorKey(err)));
    } finally {
      setBusy(false);
    }
  }

  const startCreate = () => { setEditing({ kind: 'create' }); setName(''); setError(null); };
  const startRename = () => {
    if (!active) return;
    setEditing({ kind: 'rename', sectionId: active.id });
    setName(active.name);
    setError(null);
  };
  const cancel = () => { setEditing(null); setError(null); };

  const submit = () => run(async () => {
    const trimmed = name.trim();
    if (editing?.kind === 'create') {
      const created = await createAlbumSection(albumId, trimmed);
      onSelect(created.id);
    } else if (editing?.kind === 'rename') {
      await renameAlbumSection(albumId, editing.sectionId, trimmed);
    }
    setEditing(null);
    onChanged();
  });

  const remove = () => {
    if (!active) return;
    if (!window.confirm(t('albumSections.confirmDelete', { name: active.name }))) return;
    void run(async () => {
      await deleteAlbumSection(albumId, active.id);
      onSelect(null);
      onChanged();
      onNotice(t('albumSections.deleted'));
    });
  };

  const chip = (key: string, value: string | null, label: string, count: number | null) => (
    <li key={key}>
      <button
        type="button"
        className={`ws-chip-toggle${selected === value ? ' ws-chip-toggle--on' : ''}`}
        aria-pressed={selected === value}
        data-testid="album-section-chip"
        data-section={value ?? ''}
        disabled={busy}
        onClick={() => onSelect(value)}
      >
        <span>{label}</span>
        {count !== null && <span className="muted">{count}</span>}
      </button>
    </li>
  );

  return (
    <div className="ws-chips" role="group" aria-label={t('albumSections.label')} data-testid="album-sections">
      <ul className="ws-chips-list">
        {sections.length > 0 && chip('all', null, t('albumSections.all'), null)}
        {sections.map((s) => chip(s.id, s.id, s.name, s.itemCount))}
        {sections.length > 0 && chip('none', NO_ALBUM_SECTION, t('albumSections.none'), list.unsectionedCount)}
        {canEdit && editing === null && (
          <li>
            <button type="button" className="ws-chip-toggle" data-testid="album-section-add"
              disabled={busy} onClick={startCreate}>
              {t('albumSections.add')}
            </button>
          </li>
        )}
      </ul>

      {canEdit && active && editing === null && (
        <>
          <button type="button" className="row-action" data-testid="album-section-rename"
            disabled={busy} onClick={startRename}>
            {t('albumSections.rename')}
          </button>
          <button type="button" className="row-action" data-testid="album-section-delete"
            disabled={busy} onClick={remove}>
            {t('albumSections.delete')}
          </button>
        </>
      )}

      {canEdit && editing !== null && (
        <form
          className="album-picker-create"
          onSubmit={(e) => { e.preventDefault(); if (name.trim().length > 0) void submit(); }}
        >
          <input
            type="text"
            autoFocus
            placeholder={t('albumSections.newName')}
            aria-label={t('albumSections.newName')}
            value={name}
            maxLength={80}
            disabled={busy}
            onChange={(e) => setName(e.target.value)}
            data-testid="album-section-name"
          />
          <button type="submit" className="row-action-primary" data-testid="album-section-save"
            disabled={busy || name.trim().length === 0}>
            {editing.kind === 'create' ? t('albumSections.create') : t('common.save')}
          </button>
          <button type="button" className="row-action" disabled={busy} onClick={cancel}>
            {t('common.cancel')}
          </button>
        </form>
      )}

      {error && <p className="inline-error" role="alert" data-testid="album-section-error">{error}</p>}
    </div>
  );
}
