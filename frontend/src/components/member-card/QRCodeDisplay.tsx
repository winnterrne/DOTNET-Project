import { QRCodeSVG } from 'qrcode.react';
import { Lock, ShieldAlert } from 'lucide-react';
import type { CardStatus } from '../../types';

export interface QRCodeDisplayProps {
  value: string;
  size?: number;
  status?: CardStatus;
  showCaption?: boolean;
}

// Chuẩn mã vạch Code 39 (hỗ trợ 0-9, A-Z, -, ., space, $, /, +, %) — tương thích máy quét 1D tại quầy
const CODE39_TABLE: Record<string, string> = {
  '0': 'nnnwwnwnn', '1': 'wnnwnnnnw', '2': 'nnwwnnnnw', '3': 'wnwwnnnnn',
  '4': 'nnnwwnnnw', '5': 'wnnwwnnnn', '6': 'nnwwwnnnn', '7': 'nnnwnnwnw',
  '8': 'wnnwnnwnn', '9': 'nnwwnnwnn', 'A': 'wnnnnwnnw', 'B': 'nnwnnwnnw',
  'C': 'wnwnnwnnn', 'D': 'nnnnwwnnw', 'E': 'wnnnwwnnn', 'F': 'nnwnwwnnn',
  'G': 'nnnnnwwnw', 'H': 'wnnnnwwnn', 'I': 'nnwnnwwnn', 'J': 'nnnnwwwnn',
  'K': 'wnnnnnnww', 'L': 'nnwnnnnww', 'M': 'wnwnnnnwn', 'N': 'nnnnwnnww',
  'O': 'wnnnwnnwn', 'P': 'nnwnwnnwn', 'Q': 'nnnnnnwww', 'R': 'wnnnnnwwn',
  'S': 'nnwnnnwwn', 'T': 'nnnnwnwwn', 'U': 'wwnnnnnnw', 'V': 'nwwnnnnnw',
  'W': 'wwwnnnnnn', 'X': 'nwnnwnnnw', 'Y': 'wwnnwnnnn', 'Z': 'nwwnwnnnn',
  '-': 'nwnnnnwnw', '.': 'wwnnnnwnn', ' ': 'nwwnnnwnn', '$': 'nwnwnwnnn',
  '/': 'nwnwnnnwn', '+': 'nwnnnwnwn', '%': 'nnnwnwnwn', '*': 'nwnnwnwnn',
};

function buildCode39Bars(rawValue: string): { width: number; bars: Array<{ x: number; w: number }> } {
  const sanitized = (rawValue || 'DF-INVALID')
    .toUpperCase()
    .replace(/[^0-9A-Z\-. $/+%]/g, '');
  const full = `*${sanitized || 'DF-INVALID'}*`;

  const narrow = 1.4;
  const wide = 3.5;
  const interCharGap = 1.4;
  let x = 6; // quiet zone trái
  const bars: Array<{ x: number; w: number }> = [];

  for (let c = 0; c < full.length; c++) {
    const pattern = CODE39_TABLE[full[c]] ?? CODE39_TABLE['-'];
    for (let i = 0; i < pattern.length; i++) {
      const w = pattern[i] === 'w' ? wide : narrow;
      if (i % 2 === 0) {
        bars.push({ x, w });
      }
      x += w;
    }
    x += interCharGap;
  }

  return { width: x + 6, bars };
}

export interface BarcodeDisplayProps {
  value: string;
  width?: number;
  height?: number;
  status?: CardStatus;
}

export function BarcodeDisplay({
  value,
  width = 188,
  height = 30,
  status = 'ACTIVE',
}: BarcodeDisplayProps) {
  const isInactive = status === 'LOCKED' || status === 'LOST';
  const barcode = buildCode39Bars(value);

  return (
    <div
      className="col"
      style={{
        alignItems: 'center',
        gap: 3,
        background: '#ffffff',
        borderRadius: 10,
        padding: '6px 10px',
        boxShadow: '0 4px 12px rgba(0, 0, 0, 0.14)',
        opacity: isInactive ? 0.45 : 1,
        maxWidth: '100%',
      }}
    >
      <svg
        width={width}
        height={height}
        style={{ maxWidth: '100%', display: 'block' }}
        viewBox={`0 0 ${barcode.width} 30`}
        preserveAspectRatio="none"
        aria-label={`Mã vạch Barcode 1D ${value}`}
      >
        {barcode.bars.map((b, idx) => (
          <rect key={idx} x={b.x} y={2} width={b.w} height={26} fill="#0b0d17" />
        ))}
      </svg>
      <span style={{ fontFamily: 'monospace', fontSize: 11, fontWeight: 700, letterSpacing: 1.4, color: '#0b0d17' }}>
        {value}
      </span>
    </div>
  );
}

export function QRCodeDisplay({
  value,
  size = 132,
  status = 'ACTIVE',
  showCaption = true,
}: QRCodeDisplayProps) {
  const isInactive = status === 'LOCKED' || status === 'LOST';

  return (
    <div style={{ display: 'inline-flex', flexDirection: 'column', alignItems: 'center', gap: 8 }}>
      <div
        className="qr"
        style={{
          position: 'relative',
          padding: 10,
          background: '#ffffff',
          borderRadius: 14,
          boxShadow: '0 8px 24px rgba(0, 0, 0, 0.18)',
          display: 'inline-flex',
          alignItems: 'center',
          justifyContent: 'center',
          overflow: 'hidden',
        }}
      >
        <div style={{ opacity: isInactive ? 0.22 : 1, filter: isInactive ? 'blur(1.5px)' : 'none', display: 'flex' }}>
          <QRCodeSVG
            value={value || 'DF-INVALID'}
            size={size}
            level="M"
            bgColor="#ffffff"
            fgColor="#0b0d17"
          />
        </div>

        {isInactive && (
          <div
            style={{
              position: 'absolute',
              inset: 0,
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              justifyContent: 'center',
              background: status === 'LOST' ? 'rgba(220, 38, 38, 0.14)' : 'rgba(217, 119, 6, 0.14)',
              color: status === 'LOST' ? '#dc2626' : '#d97706',
              padding: 8,
              textAlign: 'center',
              fontWeight: 800,
              fontSize: 12,
            }}
          >
            {status === 'LOST' ? <ShieldAlert size={28} /> : <Lock size={28} />}
            <span style={{ marginTop: 4 }}>
              {status === 'LOST' ? 'THẺ ĐÃ BÁO MẤT' : 'THẺ TẠM KHÓA'}
            </span>
          </div>
        )}
      </div>

      {showCaption && (
        <BarcodeDisplay
          value={value}
          width={Math.max(size + 28, 168)}
          status={status}
        />
      )}
    </div>
  );
}

export default QRCodeDisplay;
