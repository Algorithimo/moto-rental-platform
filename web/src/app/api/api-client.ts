import { HttpClient, HttpEventType } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, mergeMap, Observable, of, switchMap, timeout } from 'rxjs';

import { APP_CONFIG } from '../config/app-config';

export type ApiStatus = 'available' | 'unavailable';

export interface NewMotorcycle {
  identifier: string;
  year: number;
  model: string;
  plate: string;
}

export interface Motorcycle extends NewMotorcycle {
  id: string;
}

/** A plan of rental, with the dates of a rental of it made today. Amounts are in reais. */
export interface Plan {
  plan: string;
  days: number;
  dailyRate: number;
  totalAmount: number;
  /** Of the value of the unused days; 0 with no penalty. */
  earlyReturnPenaltyPercent: number;
  extraDayCharge: number;
  /** Days with a time of midnight and no zone. */
  startDate: string;
  expectedEndDate: string;
}

/** What the driver is about to rent. */
export interface Choice {
  motorcycle: Motorcycle;
  plan: Plan;
}

/** A rental as stored: the part of it that the screens show. */
export interface Rental {
  id: string;
  motorcycleId: string;
  motorcycleModel: string;
  /** The one the motorcycle has now. */
  motorcyclePlate: string;
  plan: string;
  /** Days with a time of midnight and no zone. */
  startDate: string;
  expectedEndDate: string;
  dailyRate: number;
  totalAmount: number;
  status: 'Active' | 'Completed' | 'Cancelled';
  /** These four are null while the rental is active. */
  returnDate: string | null;
  penaltyAmount: number | null;
  additionalAmount: number | null;
  finalAmount: number | null;
  /** Of the charge of the return: null when none was asked for, as for a rental returned before it existed. */
  paymentStatus: 'Waiting' | 'Paid' | 'Refused' | null;
}

/** What a return on this day would cost: nothing of it is stored. */
export interface Simulation {
  /** A day with a time of midnight and no zone. */
  returnDate: string;
  /** The days used: from the start to the return, both counted. */
  totalDays: number;
  dailyRate: number;
  /** Of the days charged. */
  baseAmount: number;
  penaltyAmount: number;
  /** Of the extra days. */
  additionalAmount: number;
  finalAmount: number;
  message: string;
}

/** What was stored about a registration. The last three are null when the event kept with it cannot be read. */
export interface Notification {
  id: string;
  motorcycleId: string;
  year: number;
  /** An instant, in UTC. */
  storedAt: string;
  identifier: string | null;
  model: string | null;
  plate: string | null;
}

export interface NewDriver {
  name: string;
  cnpj: string;
  birthDate: string;
  cnhNumber: string;
  cnhType: 'A' | 'B' | 'AB';
}

export interface Driver {
  id: string;
  identifier: string;
  name: string;
  /** 14 digits. */
  cnpj: string;
  /** A day with a time of midnight and no zone. */
  birthDate: string;
  cnhNumber: string;
  cnhType: 'A' | 'B' | 'AB';
  cnhImageUrl: string | null;
  cnhImageReceived: boolean;
  createdAt: string;
  updatedAt: string;
}

/** A page of a list: "total" counts the whole list, and "pageSize" is how many a page holds. */
export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

/** For a whole call of a screen, the renewal of the token included: with none it would wait as long as the browser does. */
const LIMIT = 30_000;

/** An empty field sends no date: that the date is required is said by the API. */
const dayOf = (returnDate: string) => (returnDate ? { returnDate } : {});

/** What every success of the API answers: the result is in "data" (ADR 0007). */
interface Success<T> {
  data: T;
}

/** The operations of the API, one added by each issue that uses it, with its types written by hand (D233). */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  health(): Observable<ApiStatus> {
    return this.http
      .get(`${this.config.apiUrl}/health`, { observe: 'response', responseType: 'text' })
      .pipe(
        map(({ status, body }): ApiStatus =>
          status === 200 && body === 'Healthy' ? 'available' : 'unavailable',
        ),
        timeout(5000),
        catchError(() => of('unavailable' as const)),
      );
  }

  /** In the order of the plates. */
  motorcycles(page: number, plate?: string): Observable<Page<Motorcycle>> {
    return this.http
      .get<Success<Page<Motorcycle>>>(`${this.config.apiUrl}/api/admin/motorcycles`, { params: plate ? { page, plate } : { page } })
      .pipe(
        map(({ data }) => data),
        timeout(LIMIT),
      );
  }

  /** Newest first. */
  notifications(page: number): Observable<Page<Notification>> {
    return this.http.get<Success<Page<Notification>>>(`${this.config.apiUrl}/api/admin/notifications`, { params: { page } }).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  /** From the shortest to the longest. */
  plans(): Observable<Plan[]> {
    return this.http.get<Success<Plan[]>>(`${this.config.apiUrl}/api/rentals/plans`).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  /** The ones with no active rental, by model and then by plate. */
  availableMotorcycles(page: number): Observable<Page<Motorcycle>> {
    return this.http.get<Success<Page<Motorcycle>>>(`${this.config.apiUrl}/api/motorcycles/available`, { params: { page } }).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  /** The key is what lets a repeat be answered and not rented again (ADR 0009). */
  rent({ motorcycle, plan }: Choice, key: string): Observable<Rental> {
    return this.http
      .post<Success<Rental>>(
        `${this.config.apiUrl}/api/rentals`,
        { motorcycleId: motorcycle.id, plan: plan.plan },
        { headers: { 'Idempotency-Key': key } },
      )
      .pipe(
        map(({ data }) => data),
        timeout(LIMIT),
      );
  }

  /** Newest first. */
  rentalsOf(driver: string, page: number): Observable<Page<Rental>> {
    return this.http.get<Success<Page<Rental>>>(`${this.config.apiUrl}/api/rentals/driver/${driver}`, { params: { page } }).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  /** The id is what the address of the screen says: anything may be written there. */
  rental(id: string): Observable<Rental> {
    return this.http.get<Success<Rental>>(`${this.config.apiUrl}/api/rentals/${encodeURIComponent(id)}`).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  simulateReturn(id: string, returnDate: string): Observable<Simulation> {
    return this.http.post<Success<Simulation>>(`${this.config.apiUrl}/api/rentals/${encodeURIComponent(id)}/simulate-return`, dayOf(returnDate)).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  /** The key is what lets a repeat be answered and not returned again (ADR 0009). */
  returnMotorcycle(id: string, returnDate: string, key: string): Observable<Rental> {
    return this.http
      .post<Success<Rental>>(`${this.config.apiUrl}/api/rentals/${encodeURIComponent(id)}/return`, dayOf(returnDate), {
        headers: { 'Idempotency-Key': key },
      })
      .pipe(
        map(({ data }) => data),
        timeout(LIMIT),
      );
  }

  /** The driver of who is signed in: 404 when they are not registered. */
  myRegistration(): Observable<Driver> {
    return this.http.get<Success<Driver>>(`${this.config.apiUrl}/api/drivers/me`).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  registerMotorcycle(motorcycle: NewMotorcycle): Observable<Motorcycle> {
    return this.http.post<Success<Motorcycle>>(`${this.config.apiUrl}/api/admin/motorcycles`, motorcycle).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  signUp(driver: NewDriver): Observable<Driver> {
    return this.http.post<Success<Driver>>(`${this.config.apiUrl}/api/drivers`, driver).pipe(
      map(({ data }) => data),
      timeout(LIMIT),
    );
  }

  /**
   * The part already sent, from 0 to 100, and then the driver. It reads who is registered first: a 401 of that read renews
   * the token, which the photo may not get to see (D273).
   */
  sendLicencePhoto(file: File): Observable<number | Driver> {
    return this.myRegistration().pipe(
      switchMap(({ id }) => {
        const form = new FormData();
        form.append('file', file);
        return this.http
          .post<Success<Driver>>(`${this.config.apiUrl}/api/drivers/${id}/cnh-image`, form, { reportProgress: true, observe: 'events' })
          .pipe(
            // before anything is left out, so each event starts the count again: 30 seconds with no progress (D267)
            timeout(LIMIT),
            mergeMap((event): (number | Driver)[] => {
              if (event.type === HttpEventType.UploadProgress) {
                // "total" may be missing, and "loaded" counts the envelope of the file too
                return [Math.min(100, Math.round((event.loaded / file.size) * 100))];
              }
              return event.type === HttpEventType.Response ? [event.body!.data] : [];
            }),
          );
      }),
    );
  }
}
