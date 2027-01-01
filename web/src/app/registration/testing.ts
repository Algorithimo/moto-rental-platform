import { Driver } from '../api/api-client';
import { DRIVER, FakeProvider } from '../auth/testing';
import { openedAt } from '../motorcycles/testing';

/** What the API answered about the driver of the functional cases, copied from a running copy of it. */
export const D1: Driver = {
  id: '729191da-6d2d-4ce1-ade3-13dfff62a272',
  identifier: '729191da-6d2d-4ce1-ade3-13dfff62a272',
  name: 'Driver One',
  cnpj: '12345678000195',
  birthDate: '1990-05-15T00:00:00',
  cnhNumber: '12345678901',
  cnhType: 'A',
  cnhImageUrl: '/api/drivers/729191da-6d2d-4ce1-ade3-13dfff62a272/cnh-image',
  cnhImageReceived: true,
  createdAt: '2027-01-01T14:29:30.11875Z',
  updatedAt: '2027-01-01T14:29:49.0794004Z',
};

export const ME = 'http://api.test/api/drivers/me';

/** The application with a driver signed in, on this address. */
export function openedAsDriver(url: string) {
  const provider = new FakeProvider();
  provider.completion = DRIVER;
  return openedAt(url, provider);
}

export const NO_PHOTO: Driver = { ...D1, cnhImageUrl: null, cnhImageReceived: false };
