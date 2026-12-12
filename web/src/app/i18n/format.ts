const integer = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0 });
const oneDecimal = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 });
const twoDecimals = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 2 });

export const fmt = {
  int: (n: number) => integer.format(n),
  dec: (n: number) => oneDecimal.format(n),
  dec2: (n: number) => twoDecimals.format(n),
  /** Virtual milliseconds as "850 ms" or "8,2 sn". */
  ms: (n: number) => (n < 1000 ? `${integer.format(n)} ms` : `${oneDecimal.format(n / 1000)} sn`),
  /** A clock for the timeline: "1,25 sn". */
  clock: (n: number) => `${twoDecimals.format(n / 1000)} sn`,
  speed: (n: number) => `${twoDecimals.format(n)}×`,
};
