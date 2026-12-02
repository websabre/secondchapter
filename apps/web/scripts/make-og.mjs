// Renders public/og.png (1200x630), the WhatsApp/Open Graph share card. Run: node scripts/make-og.mjs
// Uses system fonts for Telugu (macOS: Telugu Sangam MN). The PNG is committed; CI does not re-render it.
import sharp from 'sharp';
import { fileURLToPath } from 'node:url';

const svg = `
<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630">
  <rect width="1200" height="630" fill="#fffaf5"/>
  <rect x="0" y="0" width="24" height="630" fill="#8a3b12"/>
  <text x="90" y="150" font-family="Helvetica, Arial, sans-serif" font-size="44" font-weight="700" fill="#8a3b12">Second Chapter</text>
  <text x="90" y="270" font-family="Helvetica, Arial, sans-serif" font-size="68" font-weight="700" fill="#1b1b1f">Matchmaking for your</text>
  <text x="90" y="355" font-family="Helvetica, Arial, sans-serif" font-size="68" font-weight="700" fill="#1b1b1f">second marriage</text>
  <text x="90" y="445" font-family="Telugu Sangam MN, Telugu MN, Noto Sans Telugu, sans-serif" font-size="44" fill="#1b1b1f">మీ రెండో వివాహం కోసం సంబంధాలు</text>
  <text x="90" y="545" font-family="Helvetica, Arial, sans-serif" font-size="32" fill="#45464f">Every member verified free to marry · Hyderabad · Visakhapatnam</text>
</svg>`;

await sharp(Buffer.from(svg)).png({ compressionLevel: 9 }).toFile(fileURLToPath(new URL('../public/og.png', import.meta.url)));
console.log('wrote public/og.png');
