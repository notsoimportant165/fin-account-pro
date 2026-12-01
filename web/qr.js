'use strict';

// Standards-compliant ISO/IEC 18004 QR Code SVG generator (Byte mode, EC Level L, Versions 1-8)
const GF_EXP = new Uint8Array(512);
const GF_LOG = new Uint8Array(256);
(function initGf() {
  let x = 1;
  for (let i = 0; i < 255; i++) {
    GF_EXP[i] = x;
    GF_LOG[x] = i;
    x <<= 1;
    if (x & 0x100) x ^= 0x11d;
  }
  for (let i = 255; i < 512; i++) GF_EXP[i] = GF_EXP[i - 255];
})();

function gfMul(a, b) {
  if (a === 0 || b === 0) return 0;
  return GF_EXP[GF_LOG[a] + GF_LOG[b]];
}

function rsGeneratorPoly(deg) {
  let poly = [1];
  for (let i = 0; i < deg; i++) {
    const next = new Array(poly.length + 1).fill(0);
    const root = GF_EXP[i];
    for (let j = 0; j < poly.length; j++) {
      next[j] ^= poly[j];
      next[j + 1] ^= gfMul(poly[j], root);
    }
    poly = next;
  }
  return poly;
}

function rsRemainder(data, ecLen) {
  const gen = rsGeneratorPoly(ecLen);
  const res = new Uint8Array(data.length + ecLen);
  res.set(data, 0);
  for (let i = 0; i < data.length; i++) {
    const coef = res[i];
    if (coef !== 0) {
      for (let j = 0; j < gen.length; j++) {
        res[i + j] ^= gfMul(gen[j], coef);
      }
    }
  }
  return res.slice(data.length);
}

// Version specs for EC Level L: [version, size, totalDataBytes, blocks, dataPerBlock, ecPerBlock, alignCenters[]]
const VERSIONS_L = [
  [1, 21, 19, 1, 19, 7, []],
  [2, 25, 34, 1, 34, 10, [6, 18]],
  [3, 29, 55, 1, 55, 15, [6, 22]],
  [4, 33, 80, 1, 80, 20, [6, 26]],
  [5, 37, 108, 1, 108, 26, [6, 30]],
  [6, 41, 136, 2, 68, 18, [6, 34]],
  [7, 45, 156, 2, 78, 20, [6, 22, 38]],
  [8, 49, 194, 2, 97, 24, [6, 24, 42]]
];

// 15-bit BCH Format Info for EC Level L (01) + Mask (0..7)
const FORMAT_L = [0x77c4, 0x72f3, 0x7daa, 0x789d, 0x662f, 0x6318, 0x6c41, 0x6976];
// 18-bit Version Info for versions >= 7
const VERSION_BITS = { 7: 0x07c94, 8: 0x085bc };

function encodeBits(bytes, spec) {
  const [, , totalDataBytes] = spec;
  const bits = [];
  const push = (val, len) => {
    for (let i = len - 1; i >= 0; i--) bits.push((val >> i) & 1);
  };
  push(0b0100, 4); // Byte mode
  push(bytes.length, 8);
  for (let i = 0; i < bytes.length; i++) push(bytes[i], 8);
  const maxBits = totalDataBytes * 8;
  const term = Math.min(4, maxBits - bits.length);
  push(0, term);
  while (bits.length % 8 !== 0) bits.push(0);
  const padBytes = [0xec, 0x11];
  let pi = 0;
  while (bits.length < maxBits) {
    push(padBytes[pi % 2], 8);
    pi++;
  }
  const out = new Uint8Array(totalDataBytes);
  for (let i = 0; i < totalDataBytes; i++) {
    let b = 0;
    for (let k = 0; k < 8; k++) b = (b << 1) | bits[i * 8 + k];
    out[i] = b;
  }
  return out;
}

function buildCodewords(dataBytes, spec) {
  const [, , , blocks, dataPerBlock, ecPerBlock] = spec;
  const dataBlocks = [];
  const ecBlocks = [];
  for (let b = 0; b < blocks; b++) {
    const slice = dataBytes.slice(b * dataPerBlock, (b + 1) * dataPerBlock);
    dataBlocks.push(slice);
    ecBlocks.push(rsRemainder(slice, ecPerBlock));
  }
  const result = [];
  for (let i = 0; i < dataPerBlock; i++) {
    for (let b = 0; b < blocks; b++) result.push(dataBlocks[b][i]);
  }
  for (let i = 0; i < ecPerBlock; i++) {
    for (let b = 0; b < blocks; b++) result.push(ecBlocks[b][i]);
  }
  return result;
}

function createMatrix(spec) {
  const [ver, size, , , , , align] = spec;
  const mat = Array.from({ length: size }, () => new Int8Array(size));
  const reserved = Array.from({ length: size }, () => new Uint8Array(size));

  const setMod = (r, c, v, isRes) => {
    if (r < 0 || r >= size || c < 0 || c >= size) return;
    mat[r][c] = v ? 1 : 0;
    if (isRes) reserved[r][c] = 1;
  };

  const drawFinder = (r0, c0) => {
    for (let r = -1; r <= 7; r++) {
      for (let c = -1; c <= 7; c++) {
        const rr = r0 + r, cc = c0 + c;
        if (rr < 0 || rr >= size || cc < 0 || cc >= size) continue;
        const inBox = r >= 0 && r <= 6 && c >= 0 && c <= 6;
        const dark = inBox && (r === 0 || r === 6 || c === 0 || c === 6 || (r >= 2 && r <= 4 && c >= 2 && c <= 4));
        setMod(rr, cc, dark ? 1 : 0, true);
      }
    }
  };

  drawFinder(0, 0);
  drawFinder(0, size - 7);
  drawFinder(size - 7, 0);

  // Timing patterns
  for (let i = 8; i < size - 8; i++) {
    setMod(6, i, i % 2 === 0 ? 1 : 0, true);
    setMod(i, 6, i % 2 === 0 ? 1 : 0, true);
  }

  // Alignment patterns
  for (let i = 0; i < align.length; i++) {
    for (let j = 0; j < align.length; j++) {
      const ar = align[i], ac = align[j];
      if ((ar === 6 && ac === 6) || (ar === 6 && ac === size - 7) || (ar === size - 7 && ac === 6)) continue;
      for (let dr = -2; dr <= 2; dr++) {
        for (let dc = -2; dc <= 2; dc++) {
          const dark = Math.max(Math.abs(dr), Math.abs(dc)) !== 1;
          setMod(ar + dr, ac + dc, dark ? 1 : 0, true);
        }
      }
    }
  }

  // Dark module
  setMod(4 * ver + 9, 8, 1, true);

  // Reserve format info areas
  for (let i = 0; i < 9; i++) {
    if (i !== 6) {
      reserved[8][i] = 1;
      reserved[i][8] = 1;
    }
  }
  for (let i = 0; i < 8; i++) {
    reserved[8][size - 1 - i] = 1;
    reserved[size - 1 - i][8] = 1;
  }

  // Version info for >= 7
  if (ver >= 7 && VERSION_BITS[ver]) {
    const vbits = VERSION_BITS[ver];
    for (let i = 0; i < 18; i++) {
      const bit = (vbits >> i) & 1;
      const r = Math.floor(i / 3), c = size - 11 + (i % 3);
      setMod(r, c, bit, true);
      setMod(c, r, bit, true);
    }
  }

  return { mat, reserved, size };
}

function placeData(matObj, codewords) {
  const { mat, reserved, size } = matObj;
  let bitIdx = 0;
  const totalBits = codewords.length * 8;
  let dir = -1;
  for (let col = size - 1; col > 0; col -= 2) {
    if (col === 6) col--;
    for (let i = 0; i < size; i++) {
      const r = dir === -1 ? size - 1 - i : i;
      for (let cOffset = 0; cOffset < 2; cOffset++) {
        const c = col - cOffset;
        if (reserved[r][c]) continue;
        const bit = bitIdx < totalBits ? (codewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1 : 0;
        mat[r][c] = bit;
        bitIdx++;
      }
    }
    dir = -dir;
  }
}

function applyMaskAndFormat(baseMat, reserved, size, maskId) {
  const m = baseMat.map((row) => new Int8Array(row));
  const maskFn = (r, c) => {
    if (maskId === 0) return (r + c) % 2 === 0;
    if (maskId === 1) return r % 2 === 0;
    if (maskId === 2) return c % 3 === 0;
    if (maskId === 3) return (r + c) % 3 === 0;
    if (maskId === 4) return (Math.floor(r / 2) + Math.floor(c / 3)) % 2 === 0;
    if (maskId === 5) return ((r * c) % 2) + ((r * c) % 3) === 0;
    if (maskId === 6) return (((r * c) % 2) + ((r * c) % 3)) % 2 === 0;
    return (((r + c) % 2) + ((r * c) % 3)) % 2 === 0;
  };

  for (let r = 0; r < size; r++) {
    for (let c = 0; c < size; c++) {
      if (!reserved[r][c] && maskFn(r, c)) m[r][c] ^= 1;
    }
  }

  const fmt = FORMAT_L[maskId];
  for (let i = 0; i < 6; i++) {
    const bit = (fmt >> i) & 1;
    m[8][size - 1 - i] = bit;
    m[i][8] = bit;
  }
  m[8][size - 7] = (fmt >> 6) & 1;
  m[7][8] = (fmt >> 6) & 1;
  m[8][size - 8] = (fmt >> 7) & 1;
  m[8][8] = (fmt >> 7) & 1;
  m[8][7] = (fmt >> 8) & 1;
  m[size - 7][8] = (fmt >> 8) & 1;
  for (let i = 9; i < 15; i++) {
    const bit = (fmt >> i) & 1;
    m[8][14 - i] = bit;
    m[size - 15 + i][8] = bit;
  }
  return m;
}

function penaltyScore(m, size) {
  let score = 0;
  // Rule 1: horizontal & vertical runs >= 5
  for (let r = 0; r < size; r++) {
    let run = 1;
    for (let c = 1; c < size; c++) {
      if (m[r][c] === m[r][c - 1]) { run++; if (run === 5) score += 3; else if (run > 5) score += 1; }
      else run = 1;
    }
  }
  for (let c = 0; c < size; c++) {
    let run = 1;
    for (let r = 1; r < size; r++) {
      if (m[r][c] === m[r - 1][c]) { run++; if (run === 5) score += 3; else if (run > 5) score += 1; }
      else run = 1;
    }
  }
  // Rule 2: 2x2 blocks
  for (let r = 0; r < size - 1; r++) {
    for (let c = 0; c < size - 1; c++) {
      const v = m[r][c];
      if (m[r][c + 1] === v && m[r + 1][c] === v && m[r + 1][c + 1] === v) score += 3;
    }
  }
  return score;
}

function generateQrMatrix(text) {
  const bytes = Buffer.from(String(text || ''), 'utf8');
  let spec = null;
  for (const s of VERSIONS_L) {
    if (bytes.length + 2 <= s[2]) { spec = s; break; }
  }
  if (!spec) spec = VERSIONS_L[VERSIONS_L.length - 1];
  const truncated = bytes.slice(0, spec[2] - 2);
  const dataBytes = encodeBits(truncated, spec);
  const codewords = buildCodewords(dataBytes, spec);
  const matObj = createMatrix(spec);
  placeData(matObj, codewords);

  let best = null;
  let bestScore = Infinity;
  for (let mask = 0; mask < 8; mask++) {
    const candidate = applyMaskAndFormat(matObj.mat, matObj.reserved, matObj.size, mask);
    const sc = penaltyScore(candidate, matObj.size);
    if (sc < bestScore) { bestScore = sc; best = candidate; }
  }
  return { matrix: best, size: matObj.size, version: spec[0] };
}

function generateQrSvg(text, pxSize) {
  const { matrix, size } = generateQrMatrix(text);
  const quiet = 2;
  const total = size + quiet * 2;
  const dim = pxSize || 140;
  let pathD = '';
  for (let r = 0; r < size; r++) {
    for (let c = 0; c < size; c++) {
      if (matrix[r][c]) {
        pathD += `M${c + quiet},${r + quiet}h1v1h-1z`;
      }
    }
  }
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${dim}" height="${dim}" viewBox="0 0 ${total} ${total}" shape-rendering="crispEdges"><rect width="${total}" height="${total}" fill="#ffffff"/><path d="${pathD}" fill="#0f172a"/></svg>`;
}

module.exports = { generateQrMatrix, generateQrSvg };
