import { afterEach, describe, expect, it, vi } from 'vitest';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { DEFAULT_PHOTO_TEXT, validPhotoText } from '@nubarca/contracts';
import { I18nProvider } from '../i18n';
import { PhotoTextOverlay } from './PhotoTextOverlay';
import { PhotoTextControls } from './PhotoTextControls';

afterEach(cleanup);
describe('positioning photo text', () => {
  it('draws plain text at the saved position and supports keyboard movement', () => {
    const changed = vi.fn();
    render(<I18nProvider><PhotoTextOverlay text="<b>Auguri</b>" layout={{ ...DEFAULT_PHOTO_TEXT, mode: 'bubble', x: 1, y: 0 }} onChange={changed} /></I18nProvider>);
    const overlay = screen.getByTestId('photo-text-overlay');
    expect(overlay.style.left).toBe('35%'); expect(overlay.style.top).toBe('0%');
    expect(overlay.querySelector('b')).toBeNull();
    fireEvent.keyDown(overlay, { key: 'ArrowLeft' });
    expect(changed).toHaveBeenCalledWith(expect.objectContaining({ x: .99, y: 0 }));
    fireEvent.keyDown(overlay, { key: 'ArrowUp' });
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({ x: 1, y: 0 }));
  });
  it('drags in normalized coordinates and clamps at the frame edges', () => {
    const changed = vi.fn();
    const layout = { ...DEFAULT_PHOTO_TEXT, mode: 'overlay' as const, width: .5, height: .5 };
    render(<I18nProvider><div><PhotoTextOverlay text="Auguri" layout={layout} onChange={changed} /></div></I18nProvider>);
    const overlay = screen.getByTestId('photo-text-overlay');
    overlay.setPointerCapture = vi.fn();
    vi.spyOn(overlay.parentElement!, 'getBoundingClientRect').mockReturnValue({ width: 400, height: 200 } as DOMRect);
    fireEvent.pointerDown(overlay, { button: 0, pointerId: 1, clientX: 100, clientY: 100 });
    fireEvent.pointerMove(overlay, { pointerId: 1, clientX: 120, clientY: 110 });
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({ x: .6, y: .6 }));
    fireEvent.pointerMove(overlay, { pointerId: 1, clientX: 1000, clientY: -1000 });
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({ x: 1, y: 0 }));
    fireEvent.pointerUp(overlay, { pointerId: 1 });
    changed.mockClear();
    fireEvent.pointerMove(overlay, { pointerId: 1, clientX: 130, clientY: 110 });
    expect(changed).not.toHaveBeenCalled();
  });
});

describe('bubble shape and transparency', () => {
  it('keeps the historical rectangle when a stored layout has no shape', () => {
    const { mode, x, y, width, height, tail } = { ...DEFAULT_PHOTO_TEXT, mode: 'bubble' as const };
    render(<I18nProvider><PhotoTextOverlay text="Ciao" layout={{ mode, x, y, width, height, tail }} /></I18nProvider>);
    const overlay = screen.getByTestId('photo-text-overlay');
    expect(overlay.dataset.shape).toBe('rect');
    expect(overlay.querySelector('ellipse')).toBeNull();
    expect((overlay.querySelector('svg') as SVGElement).style.fillOpacity).toBe('1');
  });
  it('draws a cloud with trailing puffs and the chosen fill opacity', () => {
    render(<I18nProvider><PhotoTextOverlay text="Ciao" layout={{ ...DEFAULT_PHOTO_TEXT, mode: 'bubble', shape: 'cloud', opacity: .3 }} /></I18nProvider>);
    const overlay = screen.getByTestId('photo-text-overlay');
    expect(overlay.dataset.shape).toBe('cloud');
    expect(overlay.querySelectorAll('ellipse')).toHaveLength(2);
    expect((overlay.querySelector('svg') as SVGElement).style.fillOpacity).toBe('0.3');
    expect((overlay.querySelector('.photo-text-overlay-words') as HTMLElement).style.left).toBe('19%');
  });
  it('validates shape and opacity in the shared contract', () => {
    expect(validPhotoText({ ...DEFAULT_PHOTO_TEXT, shape: 'cloud', opacity: 0 })).toBe(true);
    expect(validPhotoText({ ...DEFAULT_PHOTO_TEXT, opacity: 1.2 })).toBe(false);
    expect(validPhotoText({ ...DEFAULT_PHOTO_TEXT, shape: 'star' as 'cloud' })).toBe(false);
  });
  it('lets the controls choose the cloud and its transparency', () => {
    const changed = vi.fn();
    const value = { ...DEFAULT_PHOTO_TEXT, mode: 'bubble' as const };
    render(<I18nProvider><PhotoTextControls value={value} onChange={changed} /></I18nProvider>);
    fireEvent.change(screen.getByTestId('photo-text-shape'), { target: { value: 'cloud' } });
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({ shape: 'cloud' }));
    fireEvent.change(screen.getByTestId('photo-text-transparency'), { target: { value: '40' } });
    expect(changed).toHaveBeenLastCalledWith(expect.objectContaining({ opacity: .6 }));
  });
});
