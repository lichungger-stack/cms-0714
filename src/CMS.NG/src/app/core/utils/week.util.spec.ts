import { addDays, endOfWeek, formatDayHeader, formatMonthDay, startOfWeek, weekDays } from './week.util';

describe('week.util', () => {
  // 2026-03-16 is a Monday; its week runs to Sunday 2026-03-22.
  const monday = new Date(2026, 2, 16);
  const wednesday = new Date(2026, 2, 18);
  const sunday = new Date(2026, 2, 22);

  describe('startOfWeek', () => {
    it('returns a Monday unchanged', () => {
      expect(startOfWeek(monday).getDate()).toBe(16);
    });

    it('snaps a midweek day back to its Monday', () => {
      expect(startOfWeek(wednesday).getDate()).toBe(16);
    });

    it('snaps Sunday back, not forward', () => {
      // getDay() counts Sunday = 0, so a naive shift would jump to the next week.
      expect(startOfWeek(sunday).getDate()).toBe(16);
    });

    it('crosses a month boundary', () => {
      const wed = new Date(2026, 3, 1); // Wednesday 2026-04-01
      const result = startOfWeek(wed);
      expect(result.getMonth()).toBe(2); // March
      expect(result.getDate()).toBe(30);
    });

    it('does not mutate its input', () => {
      const input = new Date(2026, 2, 18);
      startOfWeek(input);
      expect(input.getDate()).toBe(18);
    });
  });

  describe('endOfWeek', () => {
    it('returns the Sunday of the same week from any day in it', () => {
      expect(endOfWeek(monday).getDate()).toBe(22);
      expect(endOfWeek(wednesday).getDate()).toBe(22);
      expect(endOfWeek(sunday).getDate()).toBe(22);
    });
  });

  describe('addDays', () => {
    it('adds and subtracts across a month boundary', () => {
      expect(addDays(new Date(2026, 2, 30), 7).getMonth()).toBe(3);
      expect(addDays(new Date(2026, 2, 30), 7).getDate()).toBe(6);
      expect(addDays(new Date(2026, 2, 2), -7).getMonth()).toBe(1);
    });

    it('keeps the time at local midnight', () => {
      const result = addDays(new Date(2026, 2, 16, 23, 30), 1);
      expect(result.getHours()).toBe(0);
      expect(result.getMinutes()).toBe(0);
    });
  });

  describe('weekDays', () => {
    it('returns seven consecutive days starting on Monday', () => {
      const days = weekDays(wednesday);
      expect(days.length).toBe(7);
      expect(days.map((d) => d.getDate())).toEqual([16, 17, 18, 19, 20, 21, 22]);
      expect(days[0].getDay()).toBe(1); // Monday
      expect(days[6].getDay()).toBe(0); // Sunday
    });
  });

  describe('formatting', () => {
    it('formats M/D without zero padding', () => {
      expect(formatMonthDay(monday)).toBe('3/16');
      expect(formatMonthDay(new Date(2026, 0, 5))).toBe('1/5');
    });

    it('labels the day header with the Chinese weekday', () => {
      expect(formatDayHeader(monday)).toBe('3/16 (一)');
      expect(formatDayHeader(sunday)).toBe('3/22 (日)');
    });
  });
});
