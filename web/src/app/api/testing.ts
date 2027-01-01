import { Rental } from './api-client';

/**
 * Rentals as the API answers them in "data", copied from a running copy of it (1 January 2027), with the days of the
 * functional cases: an active one of the driver, and one returned on the expected end.
 */
export const ACTIVE = {
  id: '8a820e54-608f-4a22-bf88-d4fa97cdcdfd',
  motorcycleId: '9c1a3562-3cce-4b3a-b63c-d7238dbc41dd',
  motorcycleModel: 'Model A',
  motorcyclePlate: 'ABC1D23',
  driverId: '0c10cb5d-f6f8-416b-95b3-3286a90986ea',
  plan: 'Days7',
  startDate: '2030-06-11T00:00:00',
  expectedEndDate: '2030-06-18T00:00:00',
  endDate: null,
  dailyRate: 30,
  totalAmount: 210,
  status: 'Active',
  returnDate: null,
  penaltyAmount: null,
  additionalAmount: null,
  finalAmount: null,
  paymentStatus: null,
  createdAt: '2027-01-01T22:46:10.6042005Z',
  updatedAt: '2027-01-01T22:46:10.6042007Z',
} satisfies Rental & Record<string, unknown>;

export const COMPLETED = {
  ...ACTIVE,
  id: '2d4d3c59-23a1-4d7e-9a43-7c2f3f0f2b11',
  motorcycleId: '7a4f2f10-3b11-4f55-9d2a-0a4f0f3b7c22',
  motorcyclePlate: 'XYZ9K87',
  startDate: '2030-05-01T00:00:00',
  expectedEndDate: '2030-05-08T00:00:00',
  endDate: '2030-05-08T00:00:00',
  status: 'Completed',
  returnDate: '2030-05-08T00:00:00',
  penaltyAmount: 0,
  additionalAmount: 0,
  finalAmount: 210,
  paymentStatus: 'Waiting',
} satisfies Rental & Record<string, unknown>;
