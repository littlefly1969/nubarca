import { afterEach, describe, expect, it } from 'vitest';
import { useState } from 'react';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { I18nProvider } from '../i18n';
import { DecimalInput, parseDecimal } from './DecimalInput';

afterEach(cleanup);

function Field({ seen }: { seen: number[] }) {
  const [value, setValue] = useState(20);
  return <label>Foro<DecimalInput value={value} min={4} max={52} onChange={(v) => { seen.push(v); setValue(v); }} /></label>;
}

describe('decimal millimetre field', () => {
  it('reads the comma and the dot, and nothing that is not a number', () => {
    expect(parseDecimal('20,5')).toBe(20.5);
    expect(parseDecimal('20.5')).toBe(20.5);
    expect(parseDecimal('20,')).toBe(20);
    expect(parseDecimal('')).toBeNull();
    expect(parseDecimal(',')).toBeNull();
    expect(parseDecimal('2a')).toBeNull();
  });
  it('keeps what is being typed and never resets an unfinished decimal to zero', () => {
    const seen: number[] = [];
    render(<I18nProvider><Field seen={seen} /></I18nProvider>);
    const input = screen.getByLabelText('Foro') as HTMLInputElement;
    for (const text of ['2', '20', '20,', '20,5']) {
      fireEvent.change(input, { target: { value: text } });
      expect(input.value).toBe(text);
    }
    fireEvent.change(input, { target: { value: '' } });
    expect(input.value).toBe('');
    fireEvent.change(input, { target: { value: '19.7' } });
    expect(seen).not.toContain(0);
    expect(seen.at(-1)).toBe(19.7);
  });
  it('reports what is typed to the form, so an invalid field can never submit the last good number', () => {
    const seen: number[] = [];
    render(<I18nProvider><form><Field seen={seen} /></form></I18nProvider>);
    const input = screen.getByLabelText('Foro') as HTMLInputElement;
    const form = input.form!;
    for (const text of ['abc', '', '-', ',', '3', '60']) {
      fireEvent.change(input, { target: { value: text } });
      expect(input.validity.valid).toBe(false);
      expect(form.checkValidity()).toBe(false);
    }
    fireEvent.change(input, { target: { value: '20,5' } });
    expect(input.validity.valid).toBe(true);
    expect(form.checkValidity()).toBe(true);
    expect(seen.at(-1)).toBe(20.5);
  });
});
