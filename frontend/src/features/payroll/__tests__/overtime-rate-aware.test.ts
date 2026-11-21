import { describe, it, expect } from '@jest/globals';
import {
  OvertimeMode,
  OvertimeRoundingMethod,
  AdjustmentType,
  type OvertimeMonthlySummaryBreakdown,
} from '@/types/overtime.types';

/**
 * Computes multi-rate overtime amount without flattening to a single monthly multiplier.
 */
export function computeMultiRateOvertimeTotal(breakdown: OvertimeMonthlySummaryBreakdown): number {
  return breakdown.categories.reduce((acc, cat) => acc + cat.totalAmount, 0);
}

/**
 * Calculates hourly rate based on standard 30-day shift hours.
 */
export function computeHourlyRate(basicSalary: number, dailyShiftHours: number = 9): number {
  const monthlyHours = 30 * dailyShiftHours;
  return monthlyHours > 0 ? basicSalary / monthlyHours : 0;
}

/**
 * Calculates audited adjustment financial amount.
 */
export function computeAdjustmentAmount(
  minutes: number,
  hourlyRate: number,
  multiplier: number,
  type: AdjustmentType
): number {
  const hours = minutes / 60;
  const baseAmount = hours * hourlyRate * multiplier;
  const rounded = Math.round(baseAmount * 100) / 100;
  return type === AdjustmentType.Addition ? rounded : -rounded;
}

/**
 * Dynamic interval rounding method.
 */
export function applyOvertimeRounding(
  minutes: number,
  method: OvertimeRoundingMethod,
  intervalMinutes: number = 15
): number {
  if (method === OvertimeRoundingMethod.None || intervalMinutes <= 0) return minutes;

  switch (method) {
    case OvertimeRoundingMethod.RoundDown:
      return Math.floor(minutes / intervalMinutes) * intervalMinutes;
    case OvertimeRoundingMethod.RoundUp:
      return Math.ceil(minutes / intervalMinutes) * intervalMinutes;
    case OvertimeRoundingMethod.Nearest:
      return Math.round(minutes / intervalMinutes) * intervalMinutes;
    default:
      return minutes;
  }
}

describe('Rate-Aware Overtime Management Engine', () => {
  describe('Multi-Rate Overtime Categorization & Breakdown Preservation', () => {
    it('calculates total overtime by summing distinct category rates rather than flat monthly multiplier', () => {
      // Example scenario from requirements:
      // Normal overtime: 10h @ 1.0x (PKR 111.11/hr) = PKR 1,111.11
      // Special overtime: 5h @ 1.5x (PKR 111.11/hr) = PKR 833.33
      // Sunday/holiday overtime: 4h @ 2.0x (PKR 111.11/hr) = PKR 888.89
      const breakdown: OvertimeMonthlySummaryBreakdown = {
        totalApprovedMinutes: 1140, // 19 hours
        totalApprovedHours: 19,
        totalDailyOvertimeAmount: 2833.33,
        netAdjustmentMinutes: 0,
        netAdjustmentHours: 0,
        netAdjustmentAmount: 0,
        grandTotalOvertimeAmount: 2833.33,
        categories: [
          {
            categoryKey: 'Normal',
            label: 'Normal Overtime',
            rateType: 'Normal',
            multiplier: 1.0,
            totalMinutes: 600, // 10h
            totalHours: 10,
            effectiveHourlyRate: 111.11,
            totalAmount: 1111.11,
          },
          {
            categoryKey: 'Special',
            label: 'Special Overtime',
            rateType: 'Special',
            multiplier: 1.5,
            totalMinutes: 300, // 5h
            totalHours: 5,
            effectiveHourlyRate: 111.11,
            totalAmount: 833.33,
          },
          {
            categoryKey: 'Holiday',
            label: 'Holiday Overtime',
            rateType: 'Holiday',
            multiplier: 2.0,
            totalMinutes: 240, // 4h
            totalHours: 4,
            effectiveHourlyRate: 111.11,
            totalAmount: 888.89,
          },
        ],
      };

      const sum = computeMultiRateOvertimeTotal(breakdown);
      expect(sum).toBeCloseTo(2833.33, 2);

      // Contrast with incorrect flat monthly approach (19h @ 1.0x = 2111 or 19h @ 1.5x = 3166)
      const flatNormal = 19 * 111.11 * 1.0;
      expect(sum).not.toBe(flatNormal);
    });

    it('preserves rate snapshot integrity when serialized and deserialized via JSON', () => {
      const breakdown: OvertimeMonthlySummaryBreakdown = {
        totalApprovedMinutes: 120,
        totalApprovedHours: 2,
        totalDailyOvertimeAmount: 400,
        netAdjustmentMinutes: 0,
        netAdjustmentHours: 0,
        netAdjustmentAmount: 0,
        grandTotalOvertimeAmount: 400,
        categories: [
          {
            categoryKey: 'Weekend',
            label: 'Weekend Overtime',
            rateType: 'Weekend',
            multiplier: 2.0,
            totalMinutes: 120,
            totalHours: 2,
            effectiveHourlyRate: 100,
            totalAmount: 400,
          },
        ],
      };

      const serialized = JSON.stringify(breakdown);
      const parsed: OvertimeMonthlySummaryBreakdown = JSON.parse(serialized);

      expect(parsed.categories).toHaveLength(1);
      expect(parsed.categories[0].multiplier).toBe(2.0);
      expect(parsed.categories[0].totalAmount).toBe(400);
    });
  });

  describe('Audited Monthly Overtime Adjustments', () => {
    const hourlyRate = computeHourlyRate(30000, 9); // 30,000 / 270 = 111.11

    it('computes positive adjustment amount for authorized addition', () => {
      // 60 minutes @ 1.5x multiplier
      const addition = computeAdjustmentAmount(60, hourlyRate, 1.5, AdjustmentType.Addition);
      expect(addition).toBe(166.67);
    });

    it('computes negative adjustment amount for authorized deduction', () => {
      // 30 minutes @ 1.0x multiplier
      const deduction = computeAdjustmentAmount(30, hourlyRate, 1.0, AdjustmentType.Deduction);
      expect(deduction).toBe(-55.56);
    });

    it('integrates adjustments cleanly into final payable amount', () => {
      const biometricTotal = 2500;
      const addition = computeAdjustmentAmount(60, hourlyRate, 1.5, AdjustmentType.Addition); // +166.67
      const deduction = computeAdjustmentAmount(30, hourlyRate, 1.0, AdjustmentType.Deduction); // -55.56

      const finalPayable = biometricTotal + addition + deduction;
      expect(finalPayable).toBeCloseTo(2611.11, 2);
    });
  });

  describe('Configurable Overtime Rounding Methods', () => {
    it('rounds 38 minutes to nearest 15-minute interval (45m)', () => {
      expect(applyOvertimeRounding(38, OvertimeRoundingMethod.Nearest, 15)).toBe(45);
    });

    it('rounds 36 minutes down with floor method (30m)', () => {
      expect(applyOvertimeRounding(36, OvertimeRoundingMethod.RoundDown, 15)).toBe(30);
    });

    it('rounds 31 minutes up with ceiling method (45m)', () => {
      expect(applyOvertimeRounding(31, OvertimeRoundingMethod.RoundUp, 15)).toBe(45);
    });

    it('preserves exact minutes when rounding method is None', () => {
      expect(applyOvertimeRounding(37, OvertimeRoundingMethod.None, 15)).toBe(37);
    });
  });

  describe('Overtime Mode Integrity', () => {
    it('ensures OvertimeMode enums have correct numeric representations matching backend domain', () => {
      expect(OvertimeMode.None).toBe(0);
      expect(OvertimeMode.Auto).toBe(1);
      expect(OvertimeMode.PostApproval).toBe(2);
      expect(OvertimeMode.PreApprovalOnly).toBe(3);
    });
  });

  describe('Safe Parsing of Overtime Rate Breakdown JSON', () => {
    function parseBreakdownSafely(
      breakdownJson?: string | null,
      fallbackMinutes: number = 0,
      fallbackHours: number = 0,
      fallbackAmount: number = 0
    ) {
      let breakdown: OvertimeMonthlySummaryBreakdown | null = null;
      if (breakdownJson) {
        try {
          const parsed = JSON.parse(breakdownJson);
          if (parsed && typeof parsed === 'object') {
            if (!Array.isArray(parsed) && Array.isArray(parsed.categories)) {
              breakdown = parsed;
            } else if (Array.isArray(parsed) && parsed.length > 0 && typeof parsed[0] === 'object') {
              breakdown = {
                categories: parsed,
                totalApprovedMinutes: fallbackMinutes,
                totalApprovedHours: fallbackHours,
                totalDailyOvertimeAmount: fallbackAmount,
                netAdjustmentMinutes: 0,
                netAdjustmentHours: 0,
                netAdjustmentAmount: 0,
                grandTotalOvertimeAmount: fallbackAmount,
              };
            }
          }
        } catch {
          // Safe fallback
        }
      }

      const categories = Array.isArray(breakdown?.categories) ? breakdown.categories : [];
      return {
        breakdown,
        categories,
        hasCategories: categories.length > 0,
      };
    }

    it('gracefully handles default database empty array "[]" without throwing', () => {
      const result = parseBreakdownSafely('[]');
      expect(result.hasCategories).toBe(false);
      expect(result.categories).toEqual([]);
      expect(result.breakdown).toBeNull();
    });

    it('gracefully handles null or empty string', () => {
      expect(parseBreakdownSafely(null).hasCategories).toBe(false);
      expect(parseBreakdownSafely('').hasCategories).toBe(false);
    });

    it('gracefully handles malformed JSON string', () => {
      expect(parseBreakdownSafely('not-json').hasCategories).toBe(false);
    });

    it('successfully extracts categories when valid breakdown object is provided', () => {
      const valid = JSON.stringify({
        categories: [
          { categoryKey: 'Normal', multiplier: 1.5, totalHours: 2, effectiveHourlyRate: 100, totalAmount: 300 }
        ]
      });
      const result = parseBreakdownSafely(valid);
      expect(result.hasCategories).toBe(true);
      expect(result.categories.length).toBe(1);
    });
  });
});
