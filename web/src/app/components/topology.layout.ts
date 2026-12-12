import { MarketplaceKey } from '../model/run';

export interface Point {
  x: number;
  y: number;
}

export interface Box {
  x: number;
  y: number;
  w: number;
  h: number;
}

/** A quadratic Bézier edge: messages travel along it. */
export interface Edge {
  from: Point;
  via: Point;
  to: Point;
}

export interface Layout {
  width: number;
  height: number;
  marketplaces: Record<MarketplaceKey, Box>;
  merkez: Box;
  broker: Box;
  webhook: Record<MarketplaceKey, Edge>;
  publish: Edge;
  deliver: Record<MarketplaceKey, Edge>;
}

const mid = (a: Point, b: Point): Point => ({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 });
const line = (from: Point, to: Point): Edge => ({ from, via: mid(from, to), to });

/** Wide screens: marketplaces left, Merkez right, the broker low in the middle. */
export function wideLayout(): Layout {
  const mp = (y: number): Box => ({ x: 16, y, w: 214, h: 104 });
  const marketplaces = { carsi: mp(16), bedesten: mp(148), pasaj: mp(280) };
  const merkez: Box = { x: 690, y: 92, w: 214, h: 216 };
  const broker: Box = { x: 382, y: 290, w: 156, h: 94 };
  const right = (b: Box, dy: number): Point => ({ x: b.x + b.w, y: b.y + b.h / 2 + dy });
  return {
    width: 920,
    height: 400,
    marketplaces,
    merkez,
    broker,
    webhook: {
      carsi: line(right(marketplaces.carsi, -12), { x: merkez.x, y: 150 }),
      bedesten: line(right(marketplaces.bedesten, -12), { x: merkez.x, y: 186 }),
      pasaj: line(right(marketplaces.pasaj, -24), { x: merkez.x, y: 222 }),
    },
    publish: { from: { x: merkez.x, y: 286 }, via: { x: 600, y: 330 }, to: { x: broker.x + broker.w, y: 330 } },
    deliver: {
      carsi: { from: { x: broker.x, y: 312 }, via: { x: 300, y: 150 }, to: right(marketplaces.carsi, 22) },
      bedesten: { from: { x: broker.x, y: 330 }, via: { x: 300, y: 260 }, to: right(marketplaces.bedesten, 24) },
      pasaj: line({ x: broker.x, y: 350 }, right(marketplaces.pasaj, 18)),
    },
  };
}

/** Narrow screens: marketplaces in a row on top, Merkez at the bottom, the broker on the right. */
export function narrowLayout(): Layout {
  const mp = (x: number): Box => ({ x, y: 8, w: 112, h: 118 });
  const marketplaces = { carsi: mp(4), bedesten: mp(124), pasaj: mp(244) };
  const merkez: Box = { x: 24, y: 420, w: 312, h: 198 };
  const broker: Box = { x: 238, y: 262, w: 118, h: 86 };
  const bottom = (b: Box, dx: number): Point => ({ x: b.x + b.w / 2 + dx, y: b.y + b.h });
  return {
    width: 360,
    height: 626,
    marketplaces,
    merkez,
    broker,
    webhook: {
      carsi: line(bottom(marketplaces.carsi, -14), { x: 96, y: merkez.y }),
      bedesten: line(bottom(marketplaces.bedesten, -14), { x: 160, y: merkez.y }),
      pasaj: { from: bottom(marketplaces.pasaj, -22), via: { x: 214, y: 300 }, to: { x: 222, y: merkez.y } },
    },
    publish: { from: { x: 300, y: merkez.y }, via: { x: 300, y: 384 }, to: { x: 297, y: broker.y + broker.h } },
    deliver: {
      carsi: { from: { x: broker.x, y: 280 }, via: { x: 90, y: 230 }, to: bottom(marketplaces.carsi, 26) },
      bedesten: { from: { x: broker.x, y: 296 }, via: { x: 200, y: 220 }, to: bottom(marketplaces.bedesten, 30) },
      pasaj: line({ x: broker.x + broker.w / 2, y: broker.y }, bottom(marketplaces.pasaj, 26)),
    },
  };
}

export function pointOn(edge: Edge, p: number): Point {
  const q = 1 - p;
  return {
    x: q * q * edge.from.x + 2 * q * p * edge.via.x + p * p * edge.to.x,
    y: q * q * edge.from.y + 2 * q * p * edge.via.y + p * p * edge.to.y,
  };
}

export function pathOf(edge: Edge): string {
  return `M ${edge.from.x} ${edge.from.y} Q ${edge.via.x} ${edge.via.y} ${edge.to.x} ${edge.to.y}`;
}

export function reverse(edge: Edge): Edge {
  return { from: edge.to, via: edge.via, to: edge.from };
}
