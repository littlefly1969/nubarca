import { useEffect, useState } from 'react';
import { Text, View } from 'react-native';
import type { PhotoTextLayout } from '../../../packages/contracts/src/photoText';
import { cloudPuffs, photoTextWordsInset } from '../lib/photoTextBubble';

/** The same normalized frame as the web card, with measured, complete text. */
export function PhotoTextOverlay({ layout, text, author, width, height }: {
  layout: PhotoTextLayout; text: string; author: string; width: number; height: number;
}) {
  const w = width * layout.width; const h = height * layout.height;
  const bubble = layout.mode === 'bubble';
  const cloud = bubble && layout.shape === 'cloud';
  const fill = `rgba(255,255,255,${layout.opacity ?? 1})`;
  const inset = photoTextWordsInset(layout);
  const [size, setSize] = useState(w * .075);
  const room = h * (1 - inset.top - inset.bottom);
  useEffect(() => setSize(w * .075), [w, h, text, author, bubble, cloud]);
  return <View style={{ position: 'absolute', left: (width - w) * layout.x, top: (height - h) * layout.y,
    width: w, height: h }} testID="guestbook-photo-text">
    {cloud && <CloudShape layout={layout} w={w} h={h} />}
    {bubble && !cloud && <>
      <View style={{ position: 'absolute', left: w * .01, top: h * .01, width: w * .98, height: h * .83,
        backgroundColor: fill, borderWidth: 1.5, borderColor: '#171717' }} />
      <View style={{ position: 'absolute', top: h * .83,
        left: layout.tail === 'left' ? w * .16 : w * .68,
        width: 0, height: 0, borderLeftWidth: w * .08, borderRightWidth: w * .08,
        borderTopWidth: h * .15, borderLeftColor: 'transparent', borderRightColor: 'transparent', borderTopColor: fill }} />
    </>}
    <View style={{ position: 'absolute', left: w * inset.left, top: h * inset.top, width: w * (1 - inset.left - inset.right), height: room,
      justifyContent: 'center' }}>
      <Text onLayout={(e) => {
        if (e.nativeEvent.layout.height > room + 1 && size > 1) setSize((n) => n * .9);
      }} style={{ color: bubble ? '#171717' : 'white', textAlign: 'center', fontSize: size, lineHeight: size * 1.2,
        ...(bubble ? {} : { textShadowColor: 'black', textShadowRadius: 3, textShadowOffset: { width: 0, height: 1 } }) }}>
        {text}{'\n'}<Text style={{ fontSize: size * .75 }}>— {author}</Text>
      </Text>
    </View>
  </View>;
}

/** Without SVG on the TV, the cloud is drawn as overlapping round puffs
 * (an outlined layer under a white one), composited as one group so the
 * chosen transparency applies once to the whole cloud. */
function CloudShape({ layout, w, h }: { layout: PhotoTextLayout; w: number; h: number }) {
  const puffs = cloudPuffs(layout.tail);
  const n = 11; const blobs: { cx: number; cy: number; rx: number; ry: number }[] = [
    { cx: 50, cy: 41, rx: 42, ry: 34 },
    ...Array.from({ length: n }, (_, i) => {
      const a = ((i + 0.5) / n) * 2 * Math.PI;
      return { cx: 50 + 40 * Math.cos(a), cy: 41 + 32 * Math.sin(a), rx: 9, ry: 8 };
    }),
    ...puffs,
  ];
  // A circle stretched horizontally: RN has no elliptical border radius.
  const ellipse = (b: typeof blobs[number], grow: number, color: string, key: string) => {
    const rx = b.rx / 100 * w + grow; const ry = b.ry / 100 * h + grow;
    return <View key={key} style={{ position: 'absolute', left: b.cx / 100 * w - ry, top: b.cy / 100 * h - ry,
      width: 2 * ry, height: 2 * ry, borderRadius: ry, backgroundColor: color, transform: [{ scaleX: rx / ry }] }} />;
  };
  return <View needsOffscreenAlphaCompositing style={{ position: 'absolute', left: 0, top: 0, width: w, height: h, opacity: layout.opacity ?? 1 }}>
    {blobs.map((b, i) => ellipse(b, 1.5, '#171717', `o${i}`))}
    {blobs.map((b, i) => ellipse(b, 0, 'white', `f${i}`))}
  </View>;
}
