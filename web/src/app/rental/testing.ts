import { Motorcycle, Plan, Rental, Simulation } from '../api/api-client';
import { ACTIVE } from '../api/testing';

export const PLANS_URL = 'http://api.test/api/rentals/plans';
export const AVAILABLE_URL = 'http://api.test/api/motorcycles/available';

/**
 * What the API answered in "data", copied from a running copy of it (1 January 2027). The dates of the plans are the
 * ones of the functional cases, where today is 10 June 2030.
 */
export const PLANS: Plan[] = [
  { plan: 'Days7', days: 7, dailyRate: 30, totalAmount: 210, earlyReturnPenaltyPercent: 20, extraDayCharge: 50, startDate: '2030-06-11T00:00:00', expectedEndDate: '2030-06-18T00:00:00' },
  { plan: 'Days15', days: 15, dailyRate: 28, totalAmount: 420, earlyReturnPenaltyPercent: 40, extraDayCharge: 50, startDate: '2030-06-11T00:00:00', expectedEndDate: '2030-06-26T00:00:00' },
  { plan: 'Days30', days: 30, dailyRate: 22, totalAmount: 660, earlyReturnPenaltyPercent: 0, extraDayCharge: 50, startDate: '2030-06-11T00:00:00', expectedEndDate: '2030-07-11T00:00:00' },
  { plan: 'Days45', days: 45, dailyRate: 20, totalAmount: 900, earlyReturnPenaltyPercent: 0, extraDayCharge: 50, startDate: '2030-06-11T00:00:00', expectedEndDate: '2030-07-26T00:00:00' },
  { plan: 'Days50', days: 50, dailyRate: 18, totalAmount: 900, earlyReturnPenaltyPercent: 0, extraDayCharge: 50, startDate: '2030-06-11T00:00:00', expectedEndDate: '2030-07-31T00:00:00' },
];

/** The six free motorcycles of the prototype, in the order of the list: by model, then by plate. */
export const BIKES: (Motorcycle & { createdAt: string; updatedAt: string })[] = [
  { id: '9ad4d725-38ad-47e4-82aa-67b4f4dcbe4d', identifier: 'MOTO-001', year: 2027, model: 'Model A', plate: 'ABC1D23', createdAt: '2027-01-01T22:34:42.963089Z', updatedAt: '2027-01-01T22:34:42.96309Z' },
  { id: '3e7f2963-ac1f-4901-acc4-9789fa1ede54', identifier: 'MOTO-002', year: 2026, model: 'Model A', plate: 'DEF4G56', createdAt: '2027-01-01T22:34:43.213174Z', updatedAt: '2027-01-01T22:34:43.213174Z' },
  { id: '2f85da76-c437-466d-b99d-844d06acf750', identifier: 'MOTO-003', year: 2027, model: 'Model A', plate: 'XYZ9K87', createdAt: '2027-01-01T22:34:43.284661Z', updatedAt: '2027-01-01T22:34:43.284661Z' },
  { id: '9c76cdcc-2ae8-4cef-94bf-aa75660cec3b', identifier: 'MOTO-004', year: 2025, model: 'Model B', plate: 'BRA2E19', createdAt: '2027-01-01T22:34:43.338157Z', updatedAt: '2027-01-01T22:34:43.338158Z' },
  { id: '82dd128f-8c12-4109-9439-f6844392cc5a', identifier: 'MOTO-005', year: 2024, model: 'Model C', plate: 'JKL1234', createdAt: '2027-01-01T22:34:43.420372Z', updatedAt: '2027-01-01T22:34:43.420372Z' },
  { id: '8c1a7aa0-0277-48aa-9a0b-e15a7315d64d', identifier: 'MOTO-006', year: 2024, model: 'Model C', plate: 'MNO5P67', createdAt: '2027-01-01T22:34:43.476981Z', updatedAt: '2027-01-01T22:34:43.476982Z' },
];

/** What the API answered to return ACTIVE on 14 June 2030, with the days moved on the copy (1 January 2027). */
export const RETURNED = {
  ...ACTIVE,
  status: 'Completed',
  endDate: '2030-06-14T00:00:00',
  returnDate: '2030-06-14T00:00:00',
  penaltyAmount: 24,
  additionalAmount: 0,
  finalAmount: 114,
  paymentStatus: 'Waiting',
} satisfies Rental & Record<string, unknown>;

const simulated = (day: string, totalDays: number, baseAmount: number, penaltyAmount: number, additionalAmount: number, finalAmount: number, message: string, dailyRate = 30): Simulation => ({
  returnDate: `${day}T00:00:00`,
  totalDays,
  dailyRate,
  baseAmount,
  penaltyAmount,
  additionalAmount,
  finalAmount,
  message,
});

/** What the API answered when each day was asked, for the same rental and, the last one, for one of 30 days. */
export const EARLY = simulated('2030-06-14', 3, 90, 24, 0, 114, 'Early return detected. A penalty of R$ 24.00 will be applied.');
export const ON_DAY = simulated('2030-06-18', 7, 210, 0, 0, 210, 'Return on expected date. No additional charges.');
export const LATE = simulated('2030-06-20', 9, 210, 0, 100, 310, 'Late return detected. An additional fee of R$ 100.00 will be applied.');
export const START_DAY = simulated('2030-06-11', 1, 30, 36, 0, 66, 'Early return detected. A penalty of R$ 36.00 will be applied.');
export const NO_PENALTY = simulated('2030-06-21', 10, 220, 0, 0, 220, 'Early return detected. No penalty will be applied; the days used are charged.', 22);
