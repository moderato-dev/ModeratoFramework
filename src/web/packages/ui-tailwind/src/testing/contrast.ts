/** The light and dark value of a colour token: the first one in `theme`, so put a style before `theme.css`. */
export function valuesOf(theme: string, name: string): [light: string, dark: string] {
  const match = new RegExp(`--color-${name}: light-dark\\((#[0-9a-f]{6}), (#[0-9a-f]{6})\\)`).exec(
    theme,
  );
  if (!match?.[1] || !match[2]) {
    throw new Error(`No light and dark hex value for --color-${name}`);
  }
  return [match[1], match[2]];
}

// WCAG 2.x relative luminance (sRGB) and contrast ratio.
// Offsets of the red, green and blue pairs in `#rrggbb`.
const redStart = 1;
const greenStart = 3;
const blueStart = 5;
const channelStarts = [redStart, greenStart, blueStart];
const hexRadix = 16;
const maxChannel = 255;
const linearThreshold = 0.04045;
const linearDivisor = 12.92;
const gammaOffset = 0.055;
const gammaScale = 1.055;
const gammaExponent = 2.4;
const redWeight = 0.2126;
const greenWeight = 0.7152;
const blueWeight = 0.0722;
const flare = 0.05;

const luminance = (hex: string): number => {
  const [red = 0, green = 0, blue = 0] = channelStarts.map((start) => {
    const channel = parseInt(hex.slice(start, start + 2), hexRadix) / maxChannel;
    return channel <= linearThreshold
      ? channel / linearDivisor
      : ((channel + gammaOffset) / gammaScale) ** gammaExponent;
  });
  return redWeight * red + greenWeight * green + blueWeight * blue;
};

/** WCAG contrast ratio of two hex colours, 1 to 21. */
export function contrast(a: string, b: string): number {
  const [dark = 0, light = 0] = [luminance(a), luminance(b)].sort((x, y) => x - y);
  return (light + flare) / (dark + flare);
}
