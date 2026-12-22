import { useEffect, useRef, useState } from 'react';
import type { LithophanePreview } from '@nubarca/api-client';
import { useI18n } from '../i18n';

// Orthographic projection around the vertical axis. Each scan line is a
// cross-section of the solid. Walk from far to near so ridges hide valleys.
export function panelPixels(map: ImageData, preview: LithophanePreview, angle: number, lit: boolean, size: number) {
  const { widthMm, heightMm } = preview.panel!;
  const min = preview.minThicknessMm!;
  const max = preview.maxThicknessMm!;
  const { width, height, data } = map;
  const frame = new Uint8ClampedArray(size * size * 4);
  const radians = angle * Math.PI / 180;
  const sin = Math.sin(radians), cos = Math.cos(radians);
  const scale = (size - 4) / Math.max(Math.hypot(widthMm, max), heightMm);
  const dx = widthMm / (width - 1), dy = heightMm / (height - 1);
  const depth = (x: number, y: number) => max - (max - min) * data[4 * (y * width + x)] / 255;
  const project = (x: number, z: number) =>
    size / 2 + scale * ((x * dx - widthMm / 2) * cos + (z - max / 2) * sin);
  const far = sin >= 0 ? width - 1 : 0;
  const near = width - 1 - far;
  const step = far ? -1 : 1;
  for (let row = 0; row < size; row++) {
    const v = (row + 0.5 - size / 2) / (scale * heightMm) + 0.5;
    if (v < 0 || v > 1) continue;
    const y = Math.round(v * (height - 1));
    function span(a: number, b: number, shade: number) {
      const end = Math.round(Math.max(a, b));
      for (let i = Math.round(Math.min(a, b)); i < end; i++) {
        const offset = (row * size + i) * 4;
        frame[offset] = shade;
        frame[offset + 1] = shade * 0.96;
        frame[offset + 2] = shade * 0.88;
        frame[offset + 3] = 255;
      }
    }
    if (cos < 0) {
      span(project(far, 0), project(near, 0), 90 - 105 * cos);
    } else {
      let last = project(far, depth(far, y));
      for (let x = far; x !== near; x += step) {
        const z = depth(x, y);
        const nextZ = depth(x + step, y);
        const next = project(x + step, nextZ);
        let shade = 25 + 225 * (max - (z + nextZ) / 2) / (max - min);
        if (!lit) {
          const slope = (nextZ - z) / (step * dx);
          const down = (depth(x, Math.min(height - 1, y + 1)) - depth(x, Math.max(0, y - 1))) / (2 * dy);
          const light = (0.65 * (cos + slope * sin) - 0.52 * (sin - slope * cos) + 0.55 * down);
          shade = 55 + 194 * Math.max(0, light / Math.hypot(1, slope, down));
        }
        span(last, next, shade);
        last = next;
      }
    }
    span(project(near, 0), project(near, depth(near, y)), 95 + 35 * Math.abs(sin));
  }
  return frame;
}

export function LithophanePanelPreview({ preview }: { preview: LithophanePreview }) {
  const { t } = useI18n();
  const canvas = useRef<HTMLCanvasElement>(null);
  const drag = useRef<{ id: number; x: number; angle: number } | null>(null);
  const [angle, setAngle] = useState(0);
  const [lit, setLit] = useState(true);
  const [expanded, setExpanded] = useState(false);
  const [map, setMap] = useState<ImageData | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    setFailed(false);
    setMap(null);
    const image = new Image();
    image.onload = () => {
      const scratch = document.createElement('canvas');
      const scale = Math.min(1, 1200 / Math.max(image.width, image.height));
      scratch.width = Math.max(2, Math.round(image.width * scale));
      scratch.height = Math.max(2, Math.round(image.height * scale));
      const ctx = scratch.getContext('2d');
      if (!ctx) { setFailed(true); return; }
      ctx.drawImage(image, 0, 0, scratch.width, scratch.height);
      setMap(ctx.getImageData(0, 0, scratch.width, scratch.height));
    };
    image.onerror = () => setFailed(true);
    image.src = 'data:image/png;base64,' + preview.imageBase64;
    return () => { image.onload = image.onerror = null; };
  }, [preview]);

  useEffect(() => {
    const ctx = canvas.current?.getContext('2d');
    if (!ctx) return;
    const size = ctx.canvas.width;
    ctx.clearRect(0, 0, size, size);
    if (!map) return;
    const id = requestAnimationFrame(() => {
      const frame = ctx.createImageData(size, size);
      frame.data.set(panelPixels(map, preview, angle, lit, size));
      ctx.putImageData(frame, 0, 0);
    });
    return () => cancelAnimationFrame(id);
  }, [map, preview, angle, lit, expanded]);

  const size = expanded ? 900 : 480;
  return <figure className={'lithophane-sphere' + (expanded ? ' lithophane-sphere-expanded' : '')}>
    <button type="button" className="btn btn-secondary" aria-expanded={expanded} onClick={() => setExpanded(!expanded)}>
      {t(expanded ? 'lithophane.previewShrink' : 'lithophane.previewExpand')}
    </button>
    <canvas ref={canvas} width={size} height={size} role="img" aria-label={t('lithophane.panel')}
      onPointerDown={e => {
        drag.current = { id: e.pointerId, x: e.clientX, angle };
        e.currentTarget.setPointerCapture(e.pointerId);
      }}
      onPointerMove={e => {
        const d = drag.current;
        if (d?.id === e.pointerId) {
          const a = d.angle + 360 * (e.clientX - d.x) / Math.max(1, e.currentTarget.clientWidth);
          setAngle(Math.round(((a + 180) % 360 + 360) % 360 - 180));
        }
      }}
      onLostPointerCapture={() => { drag.current = null; }} />
    {failed && <p role="alert">{t('lithophane.previewUnavailable')}</p>}
    <div className="lithophane-views">
      <button className="btn btn-secondary" type="button" aria-pressed={lit} onClick={() => { setLit(true); setAngle(0); }}>{t('lithophane.illuminated')}</button>
      <button className="btn btn-secondary" type="button" aria-pressed={!lit} onClick={() => { setLit(false); setAngle(-25); }}>{t('lithophane.panel3d')}</button>
    </div>
    <label>{t('lithophane.panelAngle')}
      <input type="range" min={-180} max={180} value={angle} onChange={e => setAngle(Number(e.target.value))} />
    </label>
    <figcaption>{t('lithophane.previewHint')}</figcaption>
  </figure>;
}
