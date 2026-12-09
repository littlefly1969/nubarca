import { useEffect, useLayoutEffect, useRef, useState, type InputHTMLAttributes } from 'react';
import { useI18n } from '../i18n';

type Props = Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'value' | 'onChange' | 'min' | 'max' | 'step'> & {
  value: number | null | undefined;
  onChange: (value: number) => void;
  min?: number;
  max?: number;
};

/** "20,5" and "20.5" are the same number; anything else is not one (yet). */
export function parseDecimal(text: string): number | null {
  const normal = text.trim().replace(',', '.');
  if (!/^-?\d+(\.\d*)?$|^-?\.\d+$/.test(normal)) return null;
  const value = Number(normal);
  return Number.isFinite(value) ? value : null;
}

/** Bubbles from a DecimalInput whenever its own validity changes. */
export const DECIMAL_VALIDITY_EVENT = 'nubarca-decimal-validity';

/**
 * A millimetre field that accepts both the comma and the dot. A native
 * number input reports an empty value while "20," is being typed (and in
 * some locales refuses the comma altogether), which a controlled field then
 * resets; here the typed text is kept as is and only a complete number is
 * passed on.
 */
export function DecimalInput({ value, onChange, min, max, onBlur, ...rest }: Props) {
  const { t, formatNumber } = useI18n();
  const ref = useRef<HTMLInputElement>(null);
  const show = (v: number | null | undefined) =>
    v == null || !Number.isFinite(v) ? '' : formatNumber(v, { useGrouping: false, maximumFractionDigits: 3 });
  const [draft, setDraft] = useState(() => show(value));
  // Follow changes made elsewhere (a reset, a preset), not the echo of our own typing.
  useEffect(() => {
    setDraft((old) => (parseDecimal(old) === value ? old : show(value)));
  }, [value]);
  const parsed = parseDecimal(draft);
  const invalid = parsed === null || (min != null && parsed < min) || (max != null && parsed > max);
  // What is typed is what counts. An empty, unfinished ("-", ",") or
  // non-numeric field, or one out of range, is a constraint failure the form
  // sees (checkValidity, native submit), never the last good number silently
  // standing in for it.
  const message = invalid ? t('lithophane.numberInvalid') : '';
  useLayoutEffect(() => {
    const input = ref.current;
    if (!input) return;
    input.setCustomValidity(message);
    input.dispatchEvent(new Event(DECIMAL_VALIDITY_EVENT, { bubbles: true }));
  }, [message]);
  return <input {...rest} ref={ref} type="text" inputMode="decimal" autoComplete="off" value={draft}
    aria-invalid={invalid || undefined}
    onChange={(e) => {
      setDraft(e.target.value);
      const next = parseDecimal(e.target.value);
      if (next !== null) onChange(next);
    }}
    onBlur={(e) => { if (parseDecimal(draft) !== null) setDraft(show(parseDecimal(draft))); onBlur?.(e); }} />;
}
