import { useEffect, useMemo, useState } from 'react';
import { Text, View } from 'react-native';
import type { PhotoTextLayout } from '../../../packages/contracts/src/photoText';
import { bubbleLayers, photoTextWordsInset } from '../lib/photoTextBubble';

/** The same normalized frame as the web card, with measured, complete text. */
export function PhotoTextOverlay({ layout, text, author, width, height }: {
  layout: PhotoTextLayout; text: string; author: string; width: number; height: number;
}) {
  const w = width * layout.width; const h = height * layout.height;
  const bubble = layout.mode === 'bubble';
  const cloud = bubble && layout.shape === 'cloud';
  const inset = photoTextWordsInset(layout);
  const [size, setSize] = useState(w * .075);
  const room = h * (1 - inset.top - inset.bottom);
  useEffect(() => setSize(w * .075), [w, h, text, author, bubble, cloud]);
  return <View style={{ position: 'absolute', left: (width - w) * layout.x, top: (height - h) * layout.y,
    width: w, height: h }} testID="guestbook-photo-text">
    {bubble && <BubbleShape layout={layout} w={w} h={h} />}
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

/** The web/print bubble geometry out of plain Views (the TV has no SVG):
 * translucent fill spans first, the opaque outline on top. No group-level
 * transparency:
 * the chosen transparency belongs to the fill alone. */
function BubbleShape({ layout, w, h }: { layout: PhotoTextLayout; w: number; h: number }) {
  const { fills, strokes } = useMemo(() => bubbleLayers(layout, w, h),
    [layout.shape, layout.tail, layout.opacity, w, h]);
  return <View pointerEvents="none" style={{ position: 'absolute', left: 0, top: 0, width: w, height: h }}>
    {fills.map((f, i) => <View key={`f${i}`} style={{ position: 'absolute', left: f.left, top: f.top,
      width: f.width, height: f.height, backgroundColor: f.color }} />)}
    {strokes.map((s, i) => <View key={`s${i}`} style={{ position: 'absolute', left: s.left, top: s.top,
      width: s.width, height: s.height, backgroundColor: s.color, transform: [{ rotate: `${s.angle}rad` }] }} />)}
  </View>;
}
