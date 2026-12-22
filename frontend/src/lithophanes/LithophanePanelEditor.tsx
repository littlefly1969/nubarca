import type { CSSProperties } from 'react';
import type { LithophaneSettings } from '@nubarca/api-client';
import { mediumPreviewUrl } from '../components/files/types';
import { useI18n } from '../i18n';
import { PhotoCropFrame } from '../party/PhotoCropFrame';
import { DecimalInput } from './DecimalInput';

type Panel = NonNullable<LithophaneSettings['panel']>;

export function LithophanePanelEditor({ settings, fileId, aspect, auto, disabled, onChange, onAspect, onAuto }: {
  settings: LithophaneSettings;
  fileId: string | null;
  aspect: number | null;
  auto: boolean;
  disabled: boolean;
  onChange: (value: LithophaneSettings) => void;
  onAspect: (value: number) => void;
  onAuto: (value: boolean) => void;
}) {
  const { t, formatNumber } = useI18n();
  const panel = settings.panel!;
  const { widthMm, heightMm, borderMm, rotationDegrees } = panel;
  const change = (patch: Partial<Panel>) => onChange({ ...settings, panel: { ...panel, ...patch } });
  // Keep the frame usable while typing incomplete dimensions.
  const frame = Math.min(60, Math.max(1 / 60,
    Math.max(5, widthMm - 2 * borderMm) / Math.max(5, heightMm - 2 * borderMm)));
  const rotated = rotationDegrees % 180 !== 0;
  const ratio = aspect || 1;
  // PhotoCropFrame lays out an already-rotated photo. Swap the displayed
  // image's axes about its centre before turning it, leaving the pan axes intact.
  const style = {
    maxWidth: Math.min(440, 440 * frame),
    '--panel-turn': `rotate(${rotationDegrees}deg)${rotated ? ` scale(${ratio}, ${1 / ratio})` : ''}`,
  } as CSSProperties;
  return <>
    <details open className="lithophane-section">
      <summary>{t('lithophane.panelDimensions')} · {formatNumber(widthMm)} × {auto && !aspect ? '…' : formatNumber(heightMm)} mm</summary>
      <fieldset disabled={disabled}>
        <div className="lithophane-fields">
          <label>{t('lithophane.panelWidth')}
            <DecimalInput data-testid="lithophane-panel-width" min={10} max={300} value={widthMm}
              required onChange={(value) => change({ widthMm: value })} />
          </label>
          <label>{t('lithophane.panelHeight')}
            <DecimalInput key={auto ? 'auto' : 'manual'} data-testid="lithophane-panel-height"
              min={10} max={300} value={auto && !aspect ? null : heightMm} readOnly={auto}
              required={!auto} onChange={(value) => change({ heightMm: value })} />
          </label>
        </div>
        <label className="lithophane-check">
          <input type="checkbox" data-testid="lithophane-panel-auto" checked={auto}
            onChange={(e) => onAuto(e.target.checked)} />{t('lithophane.panelAuto')}
        </label>
        <label>{t('lithophane.panelBorder')}
          <DecimalInput data-testid="lithophane-panel-border" min={0} max={20} value={borderMm}
            required onChange={(value) => change({ borderMm: value })} />
        </label>
        <p className="lithophane-hint">{t('lithophane.panelHelp')}</p>
      </fieldset>
    </details>
    {fileId && <details open className="lithophane-section">
      <summary>{t('lithophane.cropTitle')} · {rotationDegrees}°</summary>
      <fieldset className="lithophane-crop-editor" disabled={disabled}>
        <div className="lithophane-crop-stage lithophane-panel-crop" style={style}
          onErrorCapture={() => onAspect(0)}>
          <PhotoCropFrame key={fileId} src={mediumPreviewUrl(fileId)}
            aspect={aspect ? (rotated ? 1 / aspect : aspect) : frame} slotAspect={frame}
            view={{ centerX: settings.centerX, centerY: settings.centerY, zoom: settings.zoom }}
            onChange={(view) => { if (!disabled) onChange({ ...settings, ...view }); }}
            onAspect={(w, h) => onAspect(w > 0 && h > 0 ? w / h : 0)}
            label={t('lithophane.cropMove')} testId="lithophane-crop">
            <span className="lithophane-crop-guide" aria-hidden="true" />
          </PhotoCropFrame>
        </div>
        {aspect === 0 && <p role="alert">{t('lithophane.panelLoadError')}</p>}
        <label>{t('lithophane.cropZoom')}
          <input type="range" min={1} max={4} step={0.05} value={settings.zoom}
            onChange={(e) => onChange({ ...settings, zoom: Number(e.target.value) })} />
          <output>{formatNumber(settings.zoom, { maximumFractionDigits: 2 })}×</output>
        </label>
        <div className="lithophane-actions">
          <button type="button" className="btn btn-secondary" data-testid="lithophane-panel-rotate"
            onClick={() => onChange({ ...settings, centerX: 1 - settings.centerY, centerY: settings.centerX,
              panel: { ...panel, rotationDegrees: (rotationDegrees + 90) % 360 } })}>
            {t('lithophane.panelRotate')}
          </button>
          <button type="button" className="btn btn-secondary"
            onClick={() => onChange({ ...settings, centerX: 0.5, centerY: 0.5, zoom: 1,
              panel: { ...panel, rotationDegrees: 0 } })}>
            {t('lithophane.resetCrop')}
          </button>
        </div>
      </fieldset>
    </details>}
  </>;
}
