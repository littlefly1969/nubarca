import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ApiError,
  PARTY_CREW_ASSIGNABLE_ROLES,
  createPartyCollaborator,
  getPartyCrew,
  revealPartyCollaboratorCode,
  revokePartyCollaborator,
  revokePartyCollaboratorDevice,
  rotatePartyCollaboratorInvite,
  updatePartyCollaborator,
  type PartyCollaborator,
  type PartyCollaboratorInvite,
  type PartyCollaboratorPairingCode,
  type PartyCrewOverview,
} from '@nubarca/api-client';
import { useAuth } from '../../auth/useAuth';
import { useI18n } from '../../i18n';
import type { MessageKey } from '../../i18n';
import { Badge, Button, Notice, Panel, PanelSkeleton, Row } from './ui';

// "CHI TI AIUTA" — the people who run the evening with the host.
//
// THE PANEL IS ABOUT PEOPLE, NOT ABOUT ACCESS. A host adds a name, an address
// and what that person is there to do; everything underneath — the link, the
// code, the devices, the capabilities — is the product's problem. The words
// "capability", "token", "grant", "challenge" and "collaborator id" appear
// nowhere a host can read them.
//
// THE LINK IS SHOWN ONCE. It comes back from the call that created it and is
// never re-read, so the panel holds it in memory for as long as the host is
// looking at it and offers a new one afterwards — which is also what stops the
// old one working. That is stated plainly rather than implied.
//
// TWO DEVICES, SAID OUT LOUD. "1/2" is not a diagnostic: it is how a host knows
// why their co-organizer's new phone will not pair, and the row next to it is
// how they fix it without removing the person.

type Draft = { displayName: string; email: string; roleKey: string };

const EMPTY: Draft = { displayName: '', email: '', roleKey: PARTY_CREW_ASSIGNABLE_ROLES[0] };

const ROLE_LABEL: Record<string, MessageKey> = {
  co_organizer: 'party.crew.role.coOrganizer',
  director: 'party.crew.role.director',
  dj: 'party.crew.role.dj',
  reception: 'party.crew.role.reception',
  honoree: 'party.crew.role.honoree',
};

const ROLE_HELP: Record<string, MessageKey> = {
  co_organizer: 'party.crew.role.coOrganizer.help',
  director: 'party.crew.role.director.help',
};

/** An error code from the server, as one sentence a host can act on. */
const FAILURE: Record<string, MessageKey> = {
  invalid_name: 'party.crew.error.name',
  invalid_email: 'party.crew.error.email',
  email_in_use: 'party.crew.error.emailInUse',
  invalid_role: 'party.crew.error.role',
  role_not_assignable: 'party.crew.error.role',
  version_conflict: 'party.crew.error.conflict',
  mail_unavailable: 'party.crew.error.mail',
};

export function PartyCrewPanel({ partyId }: { partyId: string }) {
  const { t } = useI18n();
  const { invalidateAuth } = useAuth();
  const [load, setLoad] = useState<'loading' | 'ready' | 'failed'>('loading');
  const [overview, setOverview] = useState<PartyCrewOverview | null>(null);
  const [adding, setAdding] = useState(false);
  // The freshly minted link, by collaborator. Never read back from the server.
  const [links, setLinks] = useState<Record<string, PartyCollaboratorInvite>>({});

  const reload = useCallback(async () => {
    try {
      const next = await getPartyCrew(partyId);
      setOverview(next);
      setLinks((current) => Object.fromEntries(Object.entries(current).filter(([id, invite]) =>
        next.collaborators.some((person) => person.id === id && person.hasPendingInvite
          && (!person.inviteExpiresAt || sameTime(person.inviteExpiresAt, invite.expiresAt))),
      )));
      setLoad('ready');
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setLoad('failed');
    }
  }, [partyId, invalidateAuth]);

  useEffect(() => { void reload(); }, [reload]);

  const remember = (invite: PartyCollaboratorInvite) =>
    setLinks((prev) => ({ ...prev, [invite.collaboratorId]: invite }));

  const forget = (collaboratorId: string) =>
    setLinks((prev) => {
      const next = { ...prev };
      delete next[collaboratorId];
      return next;
    });

  return (
    <Panel
      title={t('party.crew.heading')}
      note={t('party.crew.help')}
      testId="party-crew"
      actions={load === 'ready' && !adding ? (
        <Button data-testid="party-crew-add" onClick={() => setAdding(true)}>
          {t('party.crew.add')}
        </Button>
      ) : undefined}
    >
      {load === 'loading' && <PanelSkeleton rows={2} />}

      {load === 'failed' && (
        <Notice tone="error" testId="party-crew-failed">
          <p>{t('party.crew.loadFailed')}</p>
          <Button onClick={() => { setLoad('loading'); void reload(); }}>
            {t('party.console.retry')}
          </Button>
        </Notice>
      )}

      {load === 'ready' && overview && (
        <>
          {!overview.mailAvailable && (
            <Notice tone="warn" testId="party-crew-no-mail">
              <p>{t(overview.invitesAvailable === false ? 'party.crew.error.mail' : 'party.crew.noMail')}</p>
            </Notice>
          )}

          {overview.collaborators.length === 0 && !adding && (
            <p className="pw-small pw-muted" data-testid="party-crew-empty">
              {t('party.crew.empty')}
            </p>
          )}

          {overview.collaborators.length > 0 && (
            <div className="pw-rows" data-testid="party-crew-list">
              {overview.collaborators.map((person) => (
                <CollaboratorRow
                  key={person.id}
                  partyId={partyId}
                  person={person}
                  roles={overview.assignableRoles}
                  invitesAvailable={overview.invitesAvailable ?? overview.mailAvailable}
                  link={links[person.id] ?? null}
                  onLink={remember}
                  onLinkDone={() => forget(person.id)}
                  onChanged={() => void reload()}
                />
              ))}
            </div>
          )}

          {adding && (
            <CollaboratorForm
              testId="party-crew-new"
              roles={overview.assignableRoles}
              initial={EMPTY}
              submitLabel={t('party.crew.addSubmit')}
              onCancel={() => setAdding(false)}
              onSubmit={async (draft) => {
                const invite = await createPartyCollaborator(partyId, draft);
                remember(invite);
                setAdding(false);
                await reload();
              }}
            />
          )}
        </>
      )}
    </Panel>
  );
}

function CollaboratorRow({
  partyId, person, roles, invitesAvailable, link, onLink, onLinkDone, onChanged,
}: {
  partyId: string;
  person: PartyCollaborator;
  roles: string[];
  invitesAvailable: boolean;
  link: PartyCollaboratorInvite | null;
  onLink(invite: PartyCollaboratorInvite): void;
  onLinkDone(): void;
  onChanged(): void;
}) {
  const { t } = useI18n();
  const { invalidateAuth } = useAuth();
  const [editing, setEditing] = useState(false);
  const [removing, setRemoving] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState<MessageKey | null>(null);

  async function guarded(work: () => Promise<void>) {
    setBusy(true); setFailed(null);
    try {
      await work();
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      const code = (err as ApiError).body as { error?: string } | undefined;
      setFailed(FAILURE[code?.error ?? ''] ?? 'party.overview.saveFailed');
    } finally { setBusy(false); }
  }

  const roleLabel = t(ROLE_LABEL[person.roleKey] ?? 'party.crew.role.other');

  return (
    <div className="pw-crew" data-testid={`party-crew-row-${person.id}`}>
      <Row
        label={person.displayName}
        note={(
          <>
            {roleLabel}
            {' · '}
            {/* The host chose this address and must be able to check it. */}
            <span className="pw-crew-email">{person.email}</span>
          </>
        )}
      >
        <Badge
          kind={person.activeDevices >= person.maxDevices ? 'warn' : 'plain'}
          testId={`party-crew-devices-${person.id}`}
        >
          {t('party.crew.devices', {
            used: person.activeDevices, max: person.maxDevices,
          })}
        </Badge>
      </Row>

      {!editing && !removing && (
        <div className="pw-crew-actions">
          <Button
            data-testid={`party-crew-edit-${person.id}`}
            onClick={() => setEditing(true)}
          >
            {t('party.crew.edit')}
          </Button>
          <Button
            busy={busy}
            disabled={!invitesAvailable}
            data-testid={`party-crew-relink-${person.id}`}
            onClick={() => void guarded(async () => {
              onLink(await rotatePartyCollaboratorInvite(partyId, person.id));
              onChanged();
            })}
          >
            {person.hasPendingInvite ? t('party.crew.newLink') : t('party.crew.link')}
          </Button>
          <Button
            tone="quiet"
            data-testid={`party-crew-remove-${person.id}`}
            onClick={() => setRemoving(true)}
          >
            {t('party.crew.remove')}
          </Button>
        </div>
      )}

      {!editing && !removing && (link || person.hasPendingInvite) && (
        <div className={link ? 'pw-crew-link' : undefined}
          data-testid={link ? `party-crew-link-${person.id}` : undefined}>
          {link && (
            <>
              <p className="pw-small">{t('party.crew.linkReady', { name: person.displayName })}</p>
              <CrewLink key={link.inviteUrl} url={link.inviteUrl} />
              <p className="pw-small pw-muted">{t('party.crew.linkOnce')}</p>
            </>
          )}
          <CrewCode
            key={link?.inviteUrl ?? person.inviteExpiresAt}
            partyId={partyId}
            person={person}
            invite={link}
            disabled={busy}
          />
          {link && (
            <>
              <p className="pw-small pw-muted">{t('party.crew.linkChannel')}</p>
              <Button onClick={onLinkDone} data-testid={`party-crew-link-done-${person.id}`}>
                {t('party.crew.linkDone')}
              </Button>
            </>
          )}
        </div>
      )}

      {person.devices.length > 0 && (
        <ul className="pw-crew-devices" data-testid={`party-crew-device-list-${person.id}`}>
          {person.devices.map((device) => (
            <li key={device.grantId} className="pw-crew-device">
              <span className="pw-crew-device-text">
                <span>{device.label}</span>
                <span className="pw-small pw-muted">
                  {t('party.crew.device.paired', { when: formatWhen(device.pairedAt) })}
                </span>
              </span>
              <Button
                tone="quiet"
                busy={busy}
                data-testid={`party-crew-device-revoke-${device.grantId}`}
                onClick={() => void guarded(async () => {
                  await revokePartyCollaboratorDevice(partyId, person.id, device.grantId);
                  onChanged();
                })}
              >
                {t('party.crew.device.remove')}
              </Button>
            </li>
          ))}
        </ul>
      )}

      {removing && (
        <Notice tone="warn" testId={`party-crew-confirm-${person.id}`}>
          <p>{t('party.crew.removeConfirm', { name: person.displayName })}</p>
          <div className="pw-crew-actions">
            <Button
              tone="danger"
              busy={busy}
              data-testid={`party-crew-remove-confirm-${person.id}`}
              onClick={() => void guarded(async () => {
                await revokePartyCollaborator(partyId, person.id);
                onLinkDone();
                setRemoving(false);
                onChanged();
              })}
            >
              {t('party.crew.removeYes')}
            </Button>
            <Button onClick={() => setRemoving(false)}>{t('party.crew.cancel')}</Button>
          </div>
        </Notice>
      )}

      {editing && (
        <CollaboratorForm
          testId={`party-crew-edit-form-${person.id}`}
          roles={roles}
          initial={{
            displayName: person.displayName, email: person.email, roleKey: person.roleKey,
          }}
          submitLabel={t('party.overview.save')}
          onCancel={() => setEditing(false)}
          onSubmit={async (draft) => {
            await updatePartyCollaborator(partyId, person.id, {
              ...draft, version: person.version,
            });
            if (draft.email !== person.email) onLinkDone();
            setEditing(false);
            onChanged();
          }}
        />
      )}

      {failed && <Notice tone="error"><p>{t(failed)}</p></Notice>}
    </div>
  );
}

function CollaboratorForm({
  testId, roles, initial, submitLabel, onCancel, onSubmit,
}: {
  testId: string;
  roles: string[];
  initial: Draft;
  submitLabel: string;
  onCancel(): void;
  onSubmit(draft: Draft): Promise<void>;
}) {
  const { t } = useI18n();
  const { invalidateAuth } = useAuth();
  const [draft, setDraft] = useState<Draft>(initial);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState<MessageKey | null>(null);

  const incomplete = draft.displayName.trim() === '' || draft.email.trim() === '';

  async function submit() {
    if (incomplete) return;
    setBusy(true); setFailed(null);
    try {
      await onSubmit({
        displayName: draft.displayName.trim(),
        email: draft.email.trim(),
        roleKey: draft.roleKey,
      });
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      const code = (err as ApiError).body as { error?: string } | undefined;
      setFailed(FAILURE[code?.error ?? ''] ?? 'party.overview.saveFailed');
    } finally { setBusy(false); }
  }

  const offered = roles.length > 0 ? roles : [...PARTY_CREW_ASSIGNABLE_ROLES];

  return (
    <form
      className="pw-crew-form"
      data-testid={testId}
      onSubmit={(event) => { event.preventDefault(); void submit(); }}
    >
      <label className="pw-field">
        <span className="pw-field-label">{t('party.crew.field.name')}</span>
        <input
          value={draft.displayName}
          data-testid={`${testId}-name`}
          onChange={(event) => setDraft((d) => ({ ...d, displayName: event.target.value }))}
        />
      </label>

      <label className="pw-field">
        <span className="pw-field-label">{t('party.crew.field.email')}</span>
        <input
          type="email"
          inputMode="email"
          autoComplete="email"
          value={draft.email}
          data-testid={`${testId}-email`}
          onChange={(event) => setDraft((d) => ({ ...d, email: event.target.value }))}
        />
        <span className="pw-field-help">{t('party.crew.field.emailHelp')}</span>
      </label>

      {/* The stacked option pattern the workspace already uses wherever a
          choice needs a sentence: each role says what it grants, so a host is
          not asked to guess what "Regista" means. */}
      <fieldset className="pw-options">
        <legend>{t('party.crew.field.role')}</legend>
        {offered.map((role) => (
          <label key={role} className="pw-option" data-testid={`${testId}-role-${role}`}>
            <input
              type="radio"
              name={`${testId}-role`}
              value={role}
              checked={draft.roleKey === role}
              onChange={() => setDraft((d) => ({ ...d, roleKey: role }))}
            />
            <span>
              <span className="pw-option-title">
                {t(ROLE_LABEL[role] ?? 'party.crew.role.other')}
              </span>
              {ROLE_HELP[role] && (
                <span className="pw-option-help">{t(ROLE_HELP[role])}</span>
              )}
            </span>
          </label>
        ))}
      </fieldset>

      <div className="pw-crew-actions">
        <Button tone="primary" type="submit" busy={busy} disabled={incomplete}>
          {submitLabel}
        </Button>
        <Button onClick={onCancel}>{t('party.crew.cancel')}</Button>
      </div>

      {failed && <Notice tone="error"><p>{t(failed)}</p></Notice>}
    </form>
  );
}

function sameTime(a: string, b: string) {
  return Date.parse(a) === Date.parse(b);
}

/** Only a fresh invite or an explicit owner action may reveal these digits. */
function CrewCode({ partyId, person, invite, disabled }: {
  partyId: string;
  person: PartyCollaborator;
  invite: PartyCollaboratorInvite | null;
  disabled: boolean;
}) {
  const { t } = useI18n();
  const { invalidateAuth } = useAuth();
  const field = useRef<HTMLInputElement>(null);
  const request = useRef<AbortController | null>(null);
  const [shown, setShown] = useState<PartyCollaboratorPairingCode | null>(() =>
    invite?.pairingCode ? {
      pairingCode: invite.pairingCode, expiresAt: invite.expiresAt, inviteExpiresAt: invite.expiresAt,
    } : null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<MessageKey | null>(null);

  useEffect(() => () => request.current?.abort(), []);
  useEffect(() => {
    if (!shown) return;
    // Hide an unattended code even if the invitation has not been opened yet.
    const delay = Math.min(10 * 60_000, Date.parse(shown.expiresAt) - Date.now());
    const timer = window.setTimeout(() => { setShown(null); setNotice(null); }, Math.max(0, delay));
    return () => window.clearTimeout(timer);
  }, [shown]);

  async function reveal(copy: boolean) {
    // Re-check on copy. A resend, replacement link or successful pairing in
    // another browser may have invalidated the digits currently on screen.
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setNotice(null);
    try {
      const current = await revealPartyCollaboratorCode(partyId, person.id, controller.signal);
      if (controller.signal.aborted) return;
      const expected = invite?.expiresAt ?? person.inviteExpiresAt;
      if (expected && !sameTime(current.inviteExpiresAt, expected)) {
        setShown(null);
        setNotice('party.crew.error.conflict');
        return;
      }
      setShown(current);
      if (copy) {
        try {
          await navigator.clipboard.writeText(current.pairingCode);
          setNotice('party.crew.codeCopied');
        } catch {
          setNotice('party.crew.codeCopyFailed');
        }
      }
    } catch (err) {
      if (controller.signal.aborted) return;
      setShown(null);
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setNotice(err instanceof ApiError && err.status === 404
        ? 'party.crew.codeUnavailable' : 'party.crew.loadFailed');
    } finally { setBusy(false); }
  }

  useEffect(() => {
    if (notice === 'party.crew.codeCopyFailed') field.current?.select();
  }, [notice]);

  return (
    <div className="pw-crew-code">
      {shown && <span className="pw-field-label">{t('party.crew.codeLabel')}</span>}
      <div className="pw-crew-link-row">
        {shown && (
          <input
            ref={field}
            readOnly
            autoComplete="off"
            value={shown.pairingCode}
            aria-label={t('party.crew.codeLabel')}
            onFocus={(event) => event.currentTarget.select()}
          />
        )}
        <Button busy={busy} disabled={disabled} onClick={() => void reveal(!!shown)}>
          {t(shown ? 'party.crew.codeCopy' : 'party.crew.codeShow')}
        </Button>
        {shown && (
          <Button tone="quiet" disabled={busy} onClick={() => { setShown(null); setNotice(null); }}>
            {t('party.crew.codeHide')}
          </Button>
        )}
      </div>
      <span aria-live="polite" className="pw-small pw-muted">{notice && t(notice)}</span>
      {shown && <p className="pw-small pw-muted">{t('party.crew.codeHelp')}</p>}
    </div>
  );
}

/**
 * The link itself, once.
 *
 * A read-only field plus a copy button, and no QR: this link is handed to ONE
 * named person through whatever channel the host already talks to them on, and
 * a code posted on a wall is the opposite of what it is for. Copy can fail —
 * clipboard access needs a secure context — so the field is selectable and the
 * failure says to copy it by hand instead of pretending it worked.
 */
function CrewLink({ url }: { url: string }) {
  const { t } = useI18n();
  const field = useRef<HTMLInputElement>(null);
  const [copy, setCopy] = useState<'idle' | 'copied' | 'failed'>('idle');
  const canShare = typeof navigator !== 'undefined' && typeof navigator.share === 'function';

  return (
    <div className="pw-crew-link-row">
      <input
        ref={field}
        readOnly
        value={url}
        aria-label={t('party.crew.linkLabel')}
        data-testid="party-crew-link-url"
        onFocus={(event) => event.currentTarget.select()}
      />
      {/* Share the link alone. The digits never enter this payload. */}
      {canShare && (
        <Button
          data-testid="party-crew-link-share"
          onClick={() => {
            void navigator.share({ url }).catch(() => { /* dismissed, or refused */ });
          }}
        >
          {t('party.crew.linkShare')}
        </Button>
      )}

      <Button
        data-testid="party-crew-link-copy"
        onClick={() => {
          void Promise.resolve().then(() => navigator.clipboard.writeText(url))
            .then(() => setCopy('copied'))
            .catch(() => { setCopy('failed'); field.current?.select(); });
        }}
      >
        {t('party.crew.linkCopy')}
      </Button>
      <span aria-live="polite" className="pw-small pw-muted">
        {copy === 'copied' && t('party.crew.linkCopied')}
        {copy === 'failed' && t('party.crew.linkCopyFailed')}
      </span>
    </div>
  );
}

// A date, in the reader's locale, with no time: "paired on 14 September" is
// what a person needs to tell two phones apart, and the minute is noise.
function formatWhen(iso: string): string {
  const parsed = new Date(iso);
  return Number.isNaN(parsed.getTime())
    ? iso
    : parsed.toLocaleDateString(undefined, { day: 'numeric', month: 'short' });
}
