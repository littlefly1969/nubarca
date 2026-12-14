import { api } from './client';

// Web transport for SUBALBUMS: album-local groups of photographs. A subalbum
// belongs to its album (never a tag on the file), is seen by everybody who
// sees the album and curated by its owner and Editors. A photograph is in at
// most one subalbum of an album; deleting a subalbum keeps its photographs.

export interface AlbumSection {
  id: string;
  name: string;
  /** Made by the product (e.g. a party's "sent before" subalbum); still renamable. */
  isSystem: boolean;
  itemCount: number;
}

export interface AlbumSectionList {
  albumId: string;
  sections: AlbumSection[];
  unsectionedCount: number;
  canEdit: boolean;
}

export interface AssignAlbumSectionResult {
  requested: number;
  moved: number;
}

/** The wire value that selects the album's photographs in no subalbum. */
export const NO_ALBUM_SECTION = 'none';

export function listAlbumSections(albumId: string, signal?: AbortSignal): Promise<AlbumSectionList> {
  return api<AlbumSectionList>(`/api/albums/${albumId}/sections`, { signal });
}

export function createAlbumSection(albumId: string, name: string): Promise<AlbumSection> {
  return api<AlbumSection>(`/api/albums/${albumId}/sections`, { method: 'POST', json: { name } });
}

export function renameAlbumSection(albumId: string, sectionId: string, name: string): Promise<AlbumSection> {
  return api<AlbumSection>(`/api/albums/${albumId}/sections/${sectionId}`, { method: 'PATCH', json: { name } });
}

export function deleteAlbumSection(albumId: string, sectionId: string): Promise<void> {
  return api<void>(`/api/albums/${albumId}/sections/${sectionId}`, { method: 'DELETE' });
}

/** Moves photographs into `sectionId`, or out of every subalbum when it is null. */
export function assignAlbumSection(
  albumId: string,
  sectionId: string | null,
  fileItemIds: string[],
): Promise<AssignAlbumSectionResult> {
  return api<AssignAlbumSectionResult>(`/api/albums/${albumId}/sections/assign`, {
    method: 'POST',
    json: { sectionId, fileItemIds },
  });
}
