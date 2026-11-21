import { describe, it, expect } from '@jest/globals';

// Helper replicating calendar date matrix calculation
export function computeCalendarGrid(monthYear: string) {
  const [yearStr, monthStr] = monthYear.split('-');
  const year = parseInt(yearStr, 10);
  const month = parseInt(monthStr, 10);

  const daysInMonth = new Date(year, month, 0).getDate();
  const firstDay = new Date(year, month - 1, 1);
  const startOffset = (firstDay.getDay() + 6) % 7; // Monday = 0, Sunday = 6

  const days: { day: number; dateStr: string; isSunday: boolean }[] = [];
  for (let d = 1; d <= daysInMonth; d++) {
    const dateObj = new Date(year, month - 1, d);
    const dateStr = `${year}-${String(month).padStart(2, '0')}-${String(d).padStart(2, '0')}`;
    days.push({
      day: d,
      dateStr,
      isSunday: dateObj.getDay() === 0,
    });
  }

  return {
    year,
    month,
    daysInMonth,
    startOffset,
    days,
  };
}

export interface DayStatusEvaluationInput {
  date: string;
  isSunday: boolean;
  isHoliday: boolean;
  holidayTitle?: string;
  workedMinutes: number;
  isAbsent: boolean;
  isNightShift: boolean;
  hasException: boolean;
  isSinglePunchMissing: boolean;
}

export type CalendarStatusType =
  | 'Exception'
  | 'Holiday'
  | 'WeeklyOff'
  | 'NightShift'
  | 'Present'
  | 'Absent';

export function evaluateCalendarTileStatus(
  input: DayStatusEvaluationInput
): { status: CalendarStatusType; label: string; isExemptFromSalaryDeduction: boolean } {
  // 1. Unresolved exceptions take first priority so supervisors can act immediately
  if (input.hasException) {
    return {
      status: 'Exception',
      label: input.isSinglePunchMissing ? 'Single Punch Missing' : 'Exception',
      isExemptFromSalaryDeduction: false,
    };
  }

  // 2. Official company holiday (exempts employee from absence deduction)
  if (input.isHoliday) {
    return {
      status: 'Holiday',
      label: `🎉 ${input.holidayTitle || 'Holiday'}`,
      isExemptFromSalaryDeduction: true,
    };
  }

  // 3. Weekly rest day (Sunday)
  if (input.isSunday) {
    return {
      status: 'WeeklyOff',
      label: 'Weekly Off',
      isExemptFromSalaryDeduction: true,
    };
  }

  // 4. Night shift present
  if (input.isNightShift && input.workedMinutes > 0) {
    return {
      status: 'NightShift',
      label: '🌙 Night Shift',
      isExemptFromSalaryDeduction: false,
    };
  }

  // 5. Normal day shift present
  if (input.workedMinutes > 0 || !input.isAbsent) {
    return {
      status: 'Present',
      label: 'Present',
      isExemptFromSalaryDeduction: false,
    };
  }

  // 6. Scheduled working day with 0 punches = True Absent
  return {
    status: 'Absent',
    label: 'Absent',
    isExemptFromSalaryDeduction: false,
  };
}

// Checks recurring yearly holiday matching logic
export function isHolidayMatchingDate(
  holiday: { date: string; isRecurringYearly: boolean },
  targetDate: string
): boolean {
  if (holiday.date === targetDate) return true;
  if (!holiday.isRecurringYearly) return false;

  const [hYear, hMonth, hDay] = holiday.date.split('-');
  const [tYear, tMonth, tDay] = targetDate.split('-');

  return hMonth === tMonth && hDay === tDay;
}

describe('Attendance Calendar Drawer & Holiday Exemption Tests', () => {
  describe('Calendar Grid Matrix Computations', () => {
    it('computes correct offset and day count for August 2026 (31 days, starts on Saturday)', () => {
      const grid = computeCalendarGrid('2026-08');
      expect(grid.daysInMonth).toBe(31);
      // Aug 1, 2026 was Saturday -> offset in Mon-based grid is 5 (Mon=0, Tue=1, Wed=2, Thu=3, Fri=4, Sat=5)
      expect(grid.startOffset).toBe(5);
      expect(grid.days[0].dateStr).toBe('2026-08-01');
      expect(grid.days[30].dateStr).toBe('2026-08-31');

      // Sundays in August 2026: Aug 2, 9, 16, 23, 30
      const sundays = grid.days.filter((d) => d.isSunday);
      expect(sundays).toHaveLength(5);
      expect(sundays.map((s) => s.day)).toEqual([2, 9, 16, 23, 30]);
    });

    it('correctly handles leap year February 2028 (29 days, starts on Tuesday)', () => {
      const grid = computeCalendarGrid('2028-02');
      expect(grid.daysInMonth).toBe(29);
      // Feb 1, 2028 was Tuesday -> offset is 1
      expect(grid.startOffset).toBe(1);
    });

    it('correctly handles non-leap year February 2026 (28 days, starts on Sunday)', () => {
      const grid = computeCalendarGrid('2026-02');
      expect(grid.daysInMonth).toBe(28);
      // Feb 1, 2026 was Sunday -> offset is 6
      expect(grid.startOffset).toBe(6);
    });
  });

  describe('Company Holiday Exemption & Absence Protection', () => {
    it('exempts worker from absence deduction when date is a registered company holiday even with 0 punches', () => {
      const evaluation = evaluateCalendarTileStatus({
        date: '2026-08-14',
        isSunday: false,
        isHoliday: true,
        holidayTitle: 'Independence Day',
        workedMinutes: 0,
        isAbsent: true, // Biometric raw would be empty
        isNightShift: false,
        hasException: false,
        isSinglePunchMissing: false,
      });

      expect(evaluation.status).toBe('Holiday');
      expect(evaluation.label).toContain('Independence Day');
      expect(evaluation.isExemptFromSalaryDeduction).toBe(true);
    });

    it('marks worker as Absent on ordinary scheduled working day with zero punches', () => {
      const evaluation = evaluateCalendarTileStatus({
        date: '2026-08-17',
        isSunday: false,
        isHoliday: false,
        workedMinutes: 0,
        isAbsent: true,
        isNightShift: false,
        hasException: false,
        isSinglePunchMissing: false,
      });

      expect(evaluation.status).toBe('Absent');
      expect(evaluation.isExemptFromSalaryDeduction).toBe(false);
    });

    it('flags Single Punch Missing with highest priority so supervisor can resolve it immediately', () => {
      const evaluation = evaluateCalendarTileStatus({
        date: '2026-08-10',
        isSunday: false,
        isHoliday: false,
        workedMinutes: 480,
        isAbsent: false,
        isNightShift: false,
        hasException: true,
        isSinglePunchMissing: true,
      });

      expect(evaluation.status).toBe('Exception');
      expect(evaluation.label).toBe('Single Punch Missing');
    });

    it('identifies Night Shift and displays night shift badge', () => {
      const evaluation = evaluateCalendarTileStatus({
        date: '2026-08-18',
        isSunday: false,
        isHoliday: false,
        workedMinutes: 510,
        isAbsent: false,
        isNightShift: true,
        hasException: false,
        isSinglePunchMissing: false,
      });

      expect(evaluation.status).toBe('NightShift');
      expect(evaluation.label).toBe('🌙 Night Shift');
    });
  });

  describe('Recurring Yearly Holiday Evaluation', () => {
    it('matches August 14 holiday created in 2024 to August 14, 2026 when recurring yearly', () => {
      const yearlyHoliday = {
        date: '2024-08-14',
        isRecurringYearly: true,
      };

      const match2026 = isHolidayMatchingDate(yearlyHoliday, '2026-08-14');
      const match2027 = isHolidayMatchingDate(yearlyHoliday, '2027-08-14');
      const nonMatchOtherDay = isHolidayMatchingDate(yearlyHoliday, '2026-08-15');

      expect(match2026).toBe(true);
      expect(match2027).toBe(true);
      expect(nonMatchOtherDay).toBe(false);
    });

    it('does NOT match across years if holiday is a one-off (non-recurring)', () => {
      const oneOffHoliday = {
        date: '2025-08-14',
        isRecurringYearly: false,
      };

      const matchSameDate = isHolidayMatchingDate(oneOffHoliday, '2025-08-14');
      const matchNextYear = isHolidayMatchingDate(oneOffHoliday, '2026-08-14');

      expect(matchSameDate).toBe(true);
      expect(matchNextYear).toBe(false);
    });
  });
});
