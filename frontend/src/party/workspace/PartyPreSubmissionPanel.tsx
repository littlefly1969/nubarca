import { useCallback, useEffect, useState } from 'react';
import {
  ApiError,
  getPartyPreSubmissionSettings,
  PARTY_PRESUBMISSION_MAX_PER_GUEST,
  setPartyPreSubmissionSettings,
  type PartyPreSubmissionSettings,
  type PartySlideshowSource,
} from '@nubarca/api-client';
import { useAuth } from '../../auth/useAuth';
import { useI18n, type MessageKey } from '../../i18n';
import { Badge, ChoiceCard, ChoiceGroup, Notice, Panel } from './ui';

// MEDIA SENT BEFORE THE PARTY, from the host's side.
//
// Two decisions, each saved on its own:
//   * how many photos/videos one guest may send from the invitation (0 = the
//     invitation offers no upload) — `budget`, shown while preparing;
//   * what the slideshow plays during the party — `slideshow`, shown in the
//     live section, where the regia decides it standing up.
// Everything sent waits in the ordinary photo queue, with its own panel there.
//
// Owner-only: the settings live on the host's own party link, and a
// collaborator's request is refused by the server, so the panel simply stays
// away when it cannot be read.

const SOURCES: { value: PartySlideshowSource; title: MessageKey; note: MessageKey }[] = [
  { value: 'mixed', title: 'partyPreSubmit.sourceMixed', note: 'partyPreSubmit.sourceMixedNote' },
  { value: 'presubmitted', title: 'partyPreSubmit.sourcePre', note: 'partyPreSubmit.sourcePreNote' },
  { value: 'live', title: 'partyPreSubmit.sourceLive', note: 'partyPreSubmit.sourceLiveNote' },
];

export function PartyPreSubmissionPanel({ albumId, show }: { albumId: string; show: 'budget' | 'slideshow' }) {
  const { t, tn } = useI18n();
  const { invalidateAuth } = useAuth();
  const [settings, setSettings] = useState<PartyPreSubmissionSettings | null>(null);
  const [draft, setDraft] = useState('');
  const [busy, setBusy] = useState(false);
  const [status, setStatus] = useState<'idle' | 'saved' | 'invalid' | 'failed'>('idle');

  const adopt = useCallback((next: PartyPreSubmissionSettings) => {
    setSettings(next);
    setDraft(String(next.maxPerGuest));
  }, []);

  useEffect(() => {
    const ctrl = new AbortController();
    getPartyPreSubmissionSettings(albumId, ctrl.signal)
      .then(adopt)
      .catch((err) => {
        if ((err as Error).name === 'AbortError') return;
        if (err instanceof ApiError && err.status === 401) invalidateAuth();
        setSettings(null);
      });
    return () => ctrl.abort();
  }, [albumId, adopt, invalidateAuth]);

  if (!settings) return null;

  async function save(patch: { maxPerGuest?: number; slideshowSource?: PartySlideshowSource }) {
    setBusy(true); setStatus('idle');
    try {
      adopt(await setPartyPreSubmissionSettings(albumId, patch));
      setStatus('saved');
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) { invalidateAuth(); return; }
      setStatus('failed');
    } finally { setBusy(false); }
  }

  function saveBudget() {
    const value = Number(draft);
    if (draft.trim() === '' || !Number.isInteger(value) || value < 0 || value > PARTY_PRESUBMISSION_MAX_PER_GUEST) {
      setStatus('invalid');
      return;
    }
    void save({ maxPerGuest: value });
  }

  const counts = (
    <>
      {settings.pendingCount > 0 && (
        <Badge kind="warn">{tn(settings.pendingCount, 'partyPreSubmit.pendingCount')}</Badge>
      )}
    </>
  );

  return (
    <Panel
      title={show === 'budget' ? t('partyPreSubmit.panelTitle') : t('partyPreSubmit.slideshowTitle')}
      note={show === 'budget' ? t('partyPreSubmit.panelNote') : t('partyPreSubmit.slideshowNote')}
      aside={counts}
      testId={show === 'budget' ? 'party-presubmit-budget' : 'party-presubmit-slideshow'}
    >
      {show === 'budget' ? (
        <div className="pw-settings-block">
          <div className="pw-numbers">
            <label className="pw-number">
              <span>{t('partyPreSubmit.maxPerGuest')}</span>
              <input
                type="number" inputMode="numeric" min={0} max={PARTY_PRESUBMISSION_MAX_PER_GUEST}
                value={draft} disabled={busy}
                aria-label={t('partyPreSubmit.maxPerGuest')}
                data-testid="party-presubmit-max"
                onChange={(e) => setDraft(e.target.value)}
              />
              <span className="pw-number-suffix">{t('partyPreSubmit.zeroMeansOff')}</span>
            </label>
          </div>
          <div className="pw-form-foot">
            <button
              type="button" className="pw-btn pw-btn--primary" data-testid="party-presubmit-save"
              disabled={busy} aria-busy={busy || undefined} onClick={saveBudget}
            >
              {t('party.saveSettings')}
            </button>
            <span aria-live="polite">
              {status === 'saved' && <span className="pw-small pw-muted" role="status">{t('party.settingsSaved')}</span>}
            </span>
          </div>
          <p className="pw-small pw-muted" data-testid="party-presubmit-counts">
            {t('partyPreSubmit.counts', { approved: settings.approvedCount, pending: settings.pendingCount })}
          </p>
        </div>
      ) : (
        <ChoiceGroup label={t('partyPreSubmit.sourceLabel')} testId="party-presubmit-source">
          {SOURCES.map((source) => (
            <ChoiceCard
              key={source.value}
              name={`party-slideshow-source-${albumId}`}
              value={source.value}
              checked={settings.slideshowSource === source.value}
              disabled={busy}
              title={t(source.title)}
              note={t(source.note)}
              testId={`party-presubmit-source-${source.value}`}
              onSelect={(value) => void save({ slideshowSource: value as PartySlideshowSource })}
            />
          ))}
        </ChoiceGroup>
      )}
      {status === 'invalid' && <p className="pw-field-error" role="alert">{t('partyPreSubmit.invalid')}</p>}
      {status === 'failed' && <Notice tone="error"><p>{t('party.settingsFailed')}</p></Notice>}
    </Panel>
  );
}
