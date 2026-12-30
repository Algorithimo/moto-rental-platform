import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';

import { Motorcycle, Page } from '../api/api-client';
import { Session } from '../auth/session';
import { FakeProvider, provideApp } from '../auth/testing';

export const API = 'http://api.test/api/admin/motorcycles';

const motorcycle = (plate: string, identifier: string, year: number, model: string): Motorcycle => ({ id: identifier, plate, identifier, year, model });

/** The seven motorcycles of the prototype, in the order of the plates. */
export const FLEET = [
  motorcycle('ABC1D23', 'MOTO-001', 2030, 'Model A'),
  motorcycle('BRA2E19', 'MOTO-003', 2029, 'Model B'),
  motorcycle('DEF4G56', 'MOTO-004', 2028, 'Model A'),
  motorcycle('GHI7J89', 'MOTO-005', 2029, 'Model B'),
  motorcycle('JKL1234', 'MOTO-006', 2024, 'Model C'),
  motorcycle('MNO5P67', 'MOTO-007', 2024, 'Model C'),
  motorcycle('XYZ9K87', 'MOTO-002', 2030, 'Model A'),
];
/** The one that the prototype registers. */
export const REGISTERED = motorcycle('PQR2S34', 'MOTO-2024', 2024, 'Model A');

/** A page as the API answers it, with 5 in a page as the prototype draws. */
export const pageOf = (items: Motorcycle[], page = 1, total = items.length): Page<Motorcycle> => ({ items, page, pageSize: 5, total });

/** A success as the API answers it (ADR 0007). */
export const ok = <T>(data: T) => ({ success: true, data, message: null, errors: [] });

/** The application with the administrator signed in, on this address, and what a person does there. */
export async function openedAt(url: string, provider = new FakeProvider()) {
  sessionStorage.clear();
  TestBed.configureTestingModule({ providers: provideApp(provider) });
  await TestBed.inject(Session).complete('/signin/callback');
  const harness = await RouterTestingHarness.create();
  await harness.navigateByUrl(url);
  harness.detectChanges();
  const page = () => harness.fixture.nativeElement as HTMLElement;
  const all = (selector: string) => [...page().querySelectorAll<HTMLElement>(selector)];
  const named = (selector: string, name: string) => {
    const found = all(selector).find((element) => element.textContent?.trim() === name);
    if (!found) {
      throw new Error(`No ${selector} "${name}" on the screen`);
    }
    return found;
  };

  return {
    harness,
    http: TestBed.inject(HttpTestingController),
    page,
    all,
    /** What a region says, with its spaces joined. */
    said: (selector: string) => all(selector).map((element) => element.textContent!.replace(/\s+/g, ' ').trim()),
    button: (name: string) => named('button', name) as HTMLButtonElement,
    link: (name: string) => named('a', name) as HTMLAnchorElement,
    /** Presses, and waits for what follows. */
    async press(name: string, selector = 'button') {
      named(selector, name).click();
      await harness.fixture.whenStable();
      harness.detectChanges();
    },
    input: (label: string) => (named('label', label) as HTMLLabelElement).control as HTMLInputElement,
  };
}
