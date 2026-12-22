import { useEffect, useMemo, useRef, useState } from 'react';
import {
  ApiError,
  getPartyPreSubmissionStatus,
  sendPartyPreSubmissions,
  type PartyPreSubmissionDoor,
  type PartyPreSubmissionStatus,
} from '@nubarca/api-client';
import { useI18n } from '../i18n';
import './PartyRsvp.css';
import './PartyPreSubmission.css';

// "Send us your photos for the party" — on the invitation, before the party.
//
// Drawn only when the host offers it (the server says `open`). The guest sees
// what they picked before sending it — each photo or video as a preview they
// can take back — and is told plainly that nothing is shown until the host has
// looked at it. The budget is the host's: what is left is said, and a pick
// larger than that is trimmed with a word rather than refused at the end.

type Picked = { file: File; url: string; video: boolean };

export function PartyPreSubmissionCard({ door }: { door: PartyPreSubmissionDoor }) {
  const { t, tn } = useI18n();
  const [status, setStatus] = useState<PartyPreSubmissionStatus | null>(null);
  const [picked, setPicked] = useState<Picked[]>([]);
  const [sending, setSending] = useState(false);
  const [notice, setNotice] = useState<{ tone: 'ok' | 'warn' | 'error'; text: string } | null>(null);
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    const ctrl = new AbortController();
    getPartyPreSubmissionStatus(door, ctrl.signal)
      .then(setStatus)
      .catch(() => setStatus(null));
    return () => ctrl.abort();
  }, [door.kind, door.token]);

  // Object URLs live exactly as long as the preview that shows them. Every URL
  // created is registered here and revoked exactly once: when its preview is
  // taken back, when it has been sent, or when the card goes away. Never from an
  // effect keyed on the list (that would revoke previews still on screen) and
  // never inside a state setter (StrictMode runs those twice).
  const urls = useRef(new Set<string>());
  useEffect(() => {
    const live = urls.current;
    return () => {
      live.forEach((url) => URL.revokeObjectURL(url));
      live.clear();
    };
  }, []);
  const release = (url: string) => {
    if (urls.current.delete(url)) URL.revokeObjectURL(url);
  };

  const remaining = status?.remaining ?? 0;
  const room = useMemo(() => Math.max(0, remaining - picked.length), [remaining, picked.length]);

  if (!status?.open) return null;

  function choose(files: FileList | null) {
    if (!files || files.length === 0) return;
    const wanted = Array.from(files).filter((f) => f.type.startsWith('image/') || f.type.startsWith('video/'));
    const taken = wanted.slice(0, room);
    setNotice(wanted.length > taken.length
      ? { tone: 'warn', text: tn(remaining, 'partyPreSubmit.guest.trimmed') }
      : null);
    const added = taken.map((file) => {
      const url = URL.createObjectURL(file);
      urls.current.add(url);
      return { file, url, video: file.type.startsWith('video/') };
    });
    setPicked((prev) => [...prev, ...added]);
    if (input.current) input.current.value = '';
  }

  function drop(gone: Picked) {
    release(gone.url);
    setPicked((prev) => prev.filter((p) => p !== gone));
  }

  async function send() {
    if (picked.length === 0 || sending) return;
    const sent = picked;
    setSending(true); setNotice(null);
    try {
      const result = await sendPartyPreSubmissions(door, sent.map((p) => p.file));
      setStatus((prev) => prev && { ...prev, remaining: result.remaining, used: prev.max - result.remaining });
      sent.forEach((p) => release(p.url));
      setPicked((prev) => prev.filter((p) => !sent.includes(p)));
      setNotice(result.accepted > 0
        ? {
          tone: result.rejected + result.quotaRejected > 0 ? 'warn' : 'ok',
          text: tn(result.accepted, 'partyPreSubmit.guest.sent')
            + (result.rejected + result.quotaRejected > 0
              ? ` ${tn(result.rejected + result.quotaRejected, 'partyPreSubmit.guest.notSent')}`
              : ''),
        }
        : { tone: 'error', text: t('partyPreSubmit.guest.failed') });
    } catch (err) {
      setNotice({
        tone: 'error',
        text: err instanceof ApiError && err.status === 404
          ? t('partyPreSubmit.guest.closed')
          : t('partyPreSubmit.guest.failed'),
      });
    } finally {
      setSending(false);
    }
  }

  return (
    <section className="party-rsvp party-presubmit" data-testid="party-presubmit" aria-labelledby="party-presubmit-title">
      <h2 className="party-rsvp-title" id="party-presubmit-title">{t('partyPreSubmit.guest.title')}</h2>
      <p className="party-rsvp-for">{tn(status.max, 'partyPreSubmit.guest.body')}</p>
      <p className="party-presubmit-left" data-testid="party-presubmit-remaining">
        {remaining > 0
          ? tn(remaining, 'partyPreSubmit.guest.remaining')
          : t('partyPreSubmit.guest.none')}
      </p>

      {picked.length > 0 && (
        <ul className="party-presubmit-picks" data-testid="party-presubmit-picks">
          {picked.map((p) => (
            <li key={p.url} className="party-presubmit-pick">
              {p.video
                ? <video src={p.url} muted playsInline preload="metadata" aria-label={p.file.name} />
                : <img src={p.url} alt={p.file.name} />}
              <button
                type="button" className="party-presubmit-drop" disabled={sending}
                aria-label={t('partyPreSubmit.guest.remove', { name: p.file.name })}
                onClick={() => drop(p)}
              >
                ×
              </button>
            </li>
          ))}
        </ul>
      )}

      {remaining > 0 && (
        <div className="party-presubmit-actions">
          <input
            ref={input} type="file" accept="image/*,video/*" multiple hidden
            data-testid="party-presubmit-input"
            onChange={(e) => choose(e.target.files)}
          />
          <button
            type="button" className="party-rsvp-change" disabled={sending || room === 0}
            data-testid="party-presubmit-choose"
            onClick={() => input.current?.click()}
          >
            {t('partyPreSubmit.guest.choose')}
          </button>
          {picked.length > 0 && (
            <button
              type="button" className="party-presubmit-send" disabled={sending}
              aria-busy={sending || undefined} data-testid="party-presubmit-send"
              onClick={() => void send()}
            >
              {sending ? t('partyPreSubmit.guest.sending') : tn(picked.length, 'partyPreSubmit.guest.send')}
            </button>
          )}
        </div>
      )}

      {notice && (
        <p className={`party-rsvp-notice party-rsvp-notice--${notice.tone === 'ok' ? 'ok' : notice.tone === 'warn' ? 'warn' : 'error'}`}
          role={notice.tone === 'error' ? 'alert' : 'status'} data-testid="party-presubmit-notice">
          {notice.text}
        </p>
      )}
      <p className="party-presubmit-note">{t('partyPreSubmit.guest.approvalNote')}</p>
    </section>
  );
}
