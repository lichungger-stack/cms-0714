import { QR_PNG_OPTIONS, courseShowUrl, toQrPngDataUrl } from './qr.util';

describe('qr.util', () => {
  describe('courseShowUrl', () => {
    it('builds the public course URL from the pkid and CourseId', () => {
      expect(courseShowUrl(1, 'AZ-104')).toBe('https://www.uuu.com.tw/Course/Show/1/AZ-104');
    });

    it('leaves a normal CourseId untouched', () => {
      // CourseId is varchar(50); every real code is path-safe already.
      expect(courseShowUrl(4321, 'CLD-SEC-01')).toBe(
        'https://www.uuu.com.tw/Course/Show/4321/CLD-SEC-01',
      );
    });

    it('percent-encodes a CourseId that would otherwise break the path segment', () => {
      expect(courseShowUrl(7, 'A/B 1')).toBe('https://www.uuu.com.tw/Course/Show/7/A%2FB%201');
    });
  });

  describe('toQrPngDataUrl', () => {
    const url = 'https://www.uuu.com.tw/Course/Show/1/AZ-104';

    it('renders a PNG data URL', async () => {
      expect(await toQrPngDataUrl(url)).toMatch(/^data:image\/png;base64,/);
    });

    it('decodes back to a square image', async () => {
      const img = new Image();
      const loaded = new Promise<void>((resolve, reject) => {
        img.onload = () => resolve();
        img.onerror = () => reject(new Error('the data URL did not decode as an image'));
      });
      img.src = await toQrPngDataUrl(url);
      await loaded;

      expect(img.naturalWidth).toBeGreaterThan(0);
      expect(img.naturalWidth).toBe(img.naturalHeight);
    });

    it('is deterministic for the same payload', async () => {
      // The component spec compares against a re-encode, which relies on this.
      expect(await toQrPngDataUrl(url)).toBe(await toQrPngDataUrl(url));
    });

    it('encodes the payload rather than a fixed image', async () => {
      const other = 'https://www.uuu.com.tw/Course/Show/2/AZ-900';
      expect(await toQrPngDataUrl(url)).not.toBe(await toQrPngDataUrl(other));
    });

    it('renders at the shared QR_PNG_OPTIONS width', () => {
      expect(QR_PNG_OPTIONS.width).toBe(200);
    });
  });
});
