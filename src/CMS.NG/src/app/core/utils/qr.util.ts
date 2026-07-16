/**
 * QR code helpers, built on the `qrcode` package's browser build (canvas-backed).
 *
 * `toDataURL` is the only renderer used: an `<img [src]>` and the download anchor's `href`
 * both take the same data URL, so what the user sees is byte-for-byte what they download.
 */
import { toDataURL, type QRCodeToDataURLOptions } from 'qrcode';

/**
 * Render options. Exported so tests can reproduce the exact bytes for a given payload —
 * `qrcode` is deterministic, so same text + same options => same data URL.
 */
export const QR_PNG_OPTIONS: QRCodeToDataURLOptions = {
  width: 200,
  margin: 1,
  errorCorrectionLevel: 'M',
};

/** The public course page on uuu.com.tw that a Course QR code points at. */
export function courseShowUrl(pkid: number, courseId: string): string {
  // CourseId is varchar(50), so encoding is a no-op for real codes ('AZ-104'); it is here so a
  // stray space or slash still yields a valid path segment rather than a broken link.
  return `https://www.uuu.com.tw/Course/Show/${pkid}/${encodeURIComponent(courseId)}`;
}

/** Encodes `text` as a PNG data URL (`data:image/png;base64,…`). */
export function toQrPngDataUrl(text: string): Promise<string> {
  return toDataURL(text, QR_PNG_OPTIONS);
}
