import type { LithophaneSettings } from '@nubarca/api-client';

export const DEFAULT_LITHOPHANE_SETTINGS: LithophaneSettings = {
  textLatitudeDegrees: 0, textLongitudeDegrees: 0, useSourceAlpha: true,
  diameterMm: 80, minThicknessMm: 0.8, maxThicknessMm: 2.8, openingMm: 20,
  baseCollar: true,
  externalRelief: true, hanging: false, printAnchor: false, frameAspect: 4 / 3, pictureScale: 0.8,
  photoLatitudeDegrees: 0,
  resolutionMm: 0.3, pictureWidthDegrees: 160, pictureHeightDegrees: 110,
  centerX: 0.5, centerY: 0.5, zoom: 1, brightness: 0, contrast: 1, gamma: 1, backgroundThicknessMm: 0.8,
};

export const DEFAULT_PANEL_SETTINGS: LithophaneSettings = {
  panel: { widthMm: 150, heightMm: 100, borderMm: 0, rotationDegrees: 0, invert: false },
  minThicknessMm: 0.8, maxThicknessMm: 3.2, resolutionMm: 0.2, useSourceAlpha: true,
  centerX: 0.5, centerY: 0.5, zoom: 1, brightness: 0, contrast: 1, gamma: 1,
  // Shared API contract, ignored for a panel.
  diameterMm: 80, openingMm: 20, pictureWidthDegrees: 160, pictureHeightDegrees: 110,
};

/** Preserve the photo's aspect inside the border, to the precision of DecimalInput. */
export function panelHeight(widthMm: number, borderMm: number, rotationDegrees: number, aspect: number) {
  const ratio = rotationDegrees % 180 ? 1 / aspect : aspect;
  return Math.round((2 * borderMm + (widthMm - 2 * borderMm) / ratio) * 1000) / 1000;
}

const MAX_TRIANGLES = 2_000_000;

export const LITHOPHANE_TEXT_MAX_LENGTH = 60;
export const LITHOPHANE_TEXT_MAX_LINES = 2;
export const DEFAULT_LITHOPHANE_TEXT_HEIGHT = 8;

/** Mirrors the server: one or two lines, no other control characters, no emoji. */
export function validLithophaneText(text: string | null | undefined): boolean {
  if (!text) return true;
  if (text.length > LITHOPHANE_TEXT_MAX_LENGTH) return false;
  if (/[\uD800-\uDFFF]/.test(text)) return false;
  if (/[\u0000-\u0009\u000B-\u001F\u007F-\u009F]/.test(text)) return false;
  return text.split('\n').length <= LITHOPHANE_TEXT_MAX_LINES;
}

export const hasLithophaneText = (s: LithophaneSettings) => (s.text ?? '').trim().length > 0;

/**
 * What is sent: without words, no text fields at all, so a project without
 * text is stored exactly as before text existed; the default face and
 * position are sent as absent for the same reason.
 */
export function lithophaneRequestSettings(s: LithophaneSettings): LithophaneSettings {
  const { text, textFont, textHeightMm, textPosition, textLatitudeDegrees, textLongitudeDegrees,
    baseFitLengthMm, baseFitWallMm, ...others } = s;
  const rest: LithophaneSettings = baseFitLengthMm != null || baseFitWallMm != null
    ? { ...others, baseFitLengthMm, baseFitWallMm } : others;
  if (!hasLithophaneText(s)) return rest;
  return {
    ...rest, text: text!.replace(/\r/g, ''),
    ...(textFont && textFont !== 'nubarca' ? { textFont } : {}),
    textHeightMm: textHeightMm ?? DEFAULT_LITHOPHANE_TEXT_HEIGHT,
    ...(textLatitudeDegrees != null ? { textLatitudeDegrees } : {}),
    ...(textLongitudeDegrees != null ? { textLongitudeDegrees } : {}),
    ...(textPosition && textPosition !== 'below' ? { textPosition } : {}),
  };
}

// Immediate form feedback only. The server validates independently and decides
// the exact mesh. No geometry is generated in the browser.
function withinBounds(s: LithophaneSettings): boolean {
  const between = (v: number, min: number, max: number) => Number.isFinite(v) && v >= min && v <= max;
  if (s.panel) {
    const { widthMm, heightMm, borderMm, rotationDegrees } = s.panel;
    if (!between(widthMm, 10, 300) || !between(heightMm, 10, 300) || !between(borderMm, 0, 20)
        || Math.min(widthMm, heightMm) - 2 * borderMm < 5
        || ![0, 90, 180, 270].includes(rotationDegrees) || hasLithophaneText(s)
        || s.hanging || s.baseCollar || s.printAnchor || s.externalRelief || s.internalFit || s.printBrim
        || s.baseFitLengthMm != null || s.baseFitWallMm != null || s.photoLatitudeDegrees != null
        || s.frameAspect != null || s.pictureScale != null || s.backgroundThicknessMm != null
        || s.backgroundTextureHeightMm != null || s.backgroundTextureGrainMm != null) return false;
  }
  return between(s.diameterMm, 40, 200) && between(s.minThicknessMm, 0.4, 2)
    && (s.backgroundThicknessMm == null || between(s.backgroundThicknessMm, 0.4, 2))
    && between(s.maxThicknessMm, s.minThicknessMm + 0.1, 5) && between(s.openingMm, 4, s.diameterMm * 0.65)
    && (!s.hanging || (!!s.externalRelief && between(s.openingMm, 16, s.diameterMm * 0.65)
      && ((s.backgroundThicknessMm ?? s.minThicknessMm) >= 0.8 || !!s.internalFit)))
    && (!s.internalFit || (!!s.hanging && !s.printAnchor))
    && (!s.printBrim || !!s.internalFit || (hasBaseFit(s) && !s.hanging))
    && validBaseFit(s)
    && (s.frameAspect == null || between(s.frameAspect, 0.2, 5))
    && (s.pictureScale == null || (s.frameAspect != null && between(s.pictureScale, 0.2, 1)))
    && between(s.resolutionMm, 0.15, 1) && between(s.pictureWidthDegrees, 40, 300)
    && between(s.pictureHeightDegrees, 30, 140) && between(s.centerX, 0, 1) && between(s.centerY, 0, 1)
    && between(s.zoom, 0.01, 4) && between(s.brightness, -0.5, 0.5)
    && between(s.contrast, 0.25, 3) && between(s.gamma, 0.3, 3)
    && (s.textLatitudeDegrees == null || between(s.textLatitudeDegrees, -60, 60))
    && (s.photoLatitudeDegrees == null || (between(s.photoLatitudeDegrees, -60, 60) && photoClearOfOpening(s)))
    && (s.textLongitudeDegrees == null || between(s.textLongitudeDegrees, -180, 180))
    && between(s.backgroundTextureHeightMm ?? 0, 0, 0.4)
    && between(s.backgroundTextureGrainMm ?? 1.5, 0.8, 3)
    && (!(s.backgroundTextureHeightMm ?? 0) || !!s.externalRelief)
    && validLithophaneText(s.text) && (s.textHeightMm == null || between(s.textHeightMm, 3, 30));
}

export const DEFAULT_BASE_FIT_LENGTH = 10;
export const DEFAULT_BASE_FIT_WALL = 1.6;
export const hasBaseFit = (s: LithophaneSettings) => s.baseFitLengthMm != null;
/** Largest plug wall the opening allows (server: min(5, opening/2 − 1)). */
export const maxBaseFitWall = (s: LithophaneSettings) => Math.min(5, s.openingMm / 2 - 1);

/** Mirrors the server: both values or neither, standing only (with or without the collar). */
function validBaseFit(s: LithophaneSettings): boolean {
  if (s.baseFitLengthMm == null && s.baseFitWallMm == null) return true;
  if (s.baseFitLengthMm == null || s.baseFitWallMm == null) return false;
  const between = (v: number, min: number, max: number) => Number.isFinite(v) && v >= min && v <= max;
  return !s.hanging && between(s.baseFitLengthMm, 1, 50)
    && between(s.baseFitWallMm, 0.8, maxBaseFitWall(s));
}

/** Same triangle count as the server's LithophaneGrid (parity-tested on both sides). */
export function lithophaneGrid(s: LithophaneSettings) {
  if (s.panel) {
    const across = Math.ceil(s.panel.widthMm / s.resolutionMm);
    const rows = Math.ceil(s.panel.heightMm / s.resolutionMm);
    return { columns: across + 1, rows, triangles: 4 * (across * rows + across + rows),
      radius: 0, top: 0, bottom: 0 };
  }
  const radius = s.diameterMm / 2;
  const columns = 4 * Math.ceil(Math.PI * s.diameterMm / s.resolutionMm / 4);
  const top = Math.ceil(Math.PI * radius / 2 / s.resolutionMm);
  let innerRadius = radius - (s.externalRelief ? (s.backgroundThicknessMm ?? s.minThicknessMm) : s.minThicknessMm);
  const opening = s.openingMm / 2;
  let bottomZ = -Math.sqrt(innerRadius ** 2 - opening ** 2);
  if (hasBaseFit(s) && !s.hanging && !s.baseCollar) {
    innerRadius = radius - (s.backgroundThicknessMm ?? s.minThicknessMm);
    // Collar-free plug tube: cut where the inner surface reaches the bore, so
    // the shell fuses onto the tube's wall, keeping a 0.2 mm ledge outside the tube.
    const bore = opening - (s.baseFitWallMm ?? 0);
    bottomZ = Math.max(-Math.sqrt(innerRadius ** 2 - bore ** 2), -Math.sqrt(radius ** 2 - (opening + 0.2) ** 2));
  }
  if (s.baseCollar && !s.hanging) {
    const baseRadius = Math.max(Math.sqrt(radius ** 2 - bottomZ ** 2),
      s.openingMm / 2 + Math.min(5, Math.max(1.2, s.openingMm * 0.2)));
    bottomZ = -Math.sqrt(radius ** 2 - baseRadius ** 2);
  }
  const bottom = Math.acos(bottomZ / radius);
  const rows = top + Math.ceil((bottom - Math.PI / 2) * radius / s.resolutionMm);
  const rimSegments = s.internalFit ? (s.printBrim ? 6 : 4)
    : s.hanging ? (s.printAnchor ? 6 : 1)
    : hasBaseFit(s) ? (s.baseCollar ? 6 : 5) + (s.printBrim ? 2 : 0) : s.baseCollar ? 3 : 1;
  return { radius, columns, top, bottom, rows, triangles: 4 * columns * rows + 2 * columns * (rimSegments - 1) };
}

export const lithophaneTriangleCount = (s: LithophaneSettings) => lithophaneGrid(s).triangles;

/** The same aspect-preserving crop area as the server; zoom never crops it again. */
export function lithophanePhotoArea(s: LithophaneSettings) {
  if (s.frameAspect == null) return { width: s.pictureWidthDegrees, height: s.pictureHeightDegrees };
  const grid = lithophaneGrid(s);
  const available = 2 * (grid.bottom * 180 / Math.PI - 90) - 4 / grid.radius * 180 / Math.PI - 4;
  const height = Math.min(140, 280 / s.frameAspect, available) * (s.pictureScale ?? 0.8);
  return { width: height * s.frameAspect, height };
}

/** Mirrors LithophaneProjection.ThetaOf: angle from the north pole of a point of the photo's plane. */
function planeTheta(x: number, y: number, centre: number): number {
  const rho = Math.hypot(x, y);
  if (rho < 1e-12) return centre;
  const c = centre * Math.PI / 180;
  const r = rho * Math.PI / 180;
  const z = Math.cos(r) * Math.cos(c) - Math.sin(r) * (y / rho) * Math.sin(c);
  return Math.acos(Math.max(-1, Math.min(1, z))) * 180 / Math.PI;
}

/** Mirrors LithophaneSettings.PhotoClearOfOpening: the raised/lowered frame, corners included, stays off the opening. */
export function photoClearOfOpening(s: LithophaneSettings): boolean {
  if (s.photoLatitudeDegrees == null) return true;
  const grid = lithophaneGrid(s);
  const { width, height } = lithophanePhotoArea(s);
  const limit = grid.bottom * 180 / Math.PI - 2 / grid.radius * 180 / Math.PI - 2;
  const centre = 90 - s.photoLatitudeDegrees;
  const steps = 64;
  let reach = s.hanging ? Infinity : -Infinity;
  for (let i = 0; i <= steps; i++) {
    const t = i / steps - 0.5;
    for (const [x, y] of [[t * width, -height / 2], [t * width, height / 2], [-width / 2, t * height], [width / 2, t * height]]) {
      const theta = planeTheta(x, y, centre);
      reach = s.hanging ? Math.min(reach, theta) : Math.max(reach, theta);
    }
  }
  return s.hanging ? reach >= 180 - limit - 1e-6 : reach <= limit + 1e-6;
}

/** Whole degrees the photo can be moved to (0 included whenever the frame itself fits). */
export function photoLatitudeRange(s: LithophaneSettings): [number, number] {
  let min = 0; let max = 0;
  while (min > -60 && photoClearOfOpening({ ...s, photoLatitudeDegrees: min - 1 })) min--;
  while (max < 60 && photoClearOfOpening({ ...s, photoLatitudeDegrees: max + 1 })) max++;
  return [min, max];
}

/** After a size or shape change: moves a raised/lowered photo back towards the equator until it fits. */
export function fitPhotoLatitude(s: LithophaneSettings): LithophaneSettings {
  if (s.photoLatitudeDegrees == null || photoClearOfOpening(s)) return s;
  const [min, max] = photoLatitudeRange(s);
  return { ...s, photoLatitudeDegrees: Math.max(min, Math.min(max, s.photoLatitudeDegrees)) };
}

export function validLithophaneSettings(s: LithophaneSettings): boolean {
  return withinBounds(s) && lithophaneTriangleCount(s) <= MAX_TRIANGLES;
}

/**
 * When every value is within its limits but the surface is too detailed for
 * the triangle budget (a large sphere at a fine step), the finest step in the
 * form's 0.05 mm increments that fits. Null when that is not the problem.
 */
export function suggestedLithophaneResolution(s: LithophaneSettings): number | null {
  if (!withinBounds(s) || lithophaneTriangleCount(s) <= MAX_TRIANGLES) return null;
  for (let hundredths = Math.max(15, Math.ceil(s.resolutionMm * 20) * 5); hundredths <= 100; hundredths += 5) {
    const resolutionMm = hundredths / 100;
    if (lithophaneTriangleCount({ ...s, resolutionMm }) <= MAX_TRIANGLES) return resolutionMm;
  }
  return null;
}

export const activeLithophane = (status: string) => status === 'queued' || status === 'running' || status === 'cancelling';

/** Inverse of the server's latitude grid, including its exact equator. */
export function latitudeRow(theta: number, topRows: number, rows: number, bottomAngle: number): number {
  return theta <= Math.PI / 2 ? theta / (Math.PI / 2) * topRows
    : topRows + (theta - Math.PI / 2) / (bottomAngle - Math.PI / 2) * (rows - topRows);
}
