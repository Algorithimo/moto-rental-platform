import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Navigation, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { ApiClient, Motorcycle, Page } from '../api/api-client';
import { refusalOf, UNEXPECTED } from '../api/refusal';

/** The fleet, for the administrator (the prototype, screen "fleet"). */
@Component({
  selector: 'app-motorcycle-list',
  imports: [RouterLink],
  template: `
    <div class="head">
      <h1>Motorcycles</h1>
      <a class="button main" routerLink="/motorcycles/new">Register a motorcycle</a>
    </div>
    @if (registered(); as plate) {
      <div class="message good" role="status">
        <span class="mark" aria-hidden="true">✓</span>
        <p>Motorcycle {{ plate }} registered. <a routerLink="/notifications">See the notifications</a></p>
      </div>
    }
    <form class="search" (submit)="$event.preventDefault(); search(box.value)">
      <div class="field">
        <label for="plate-search">Part of the plate</label>
        <input #box id="plate-search" type="search" autocomplete="off" />
      </div>
      <button type="submit" class="second">Search</button>
    </form>
    @if (page(); as page) {
      @if (page.total === 0) {
        <div class="nothing">
          @if (filter()) {
            <p>No plate has “{{ filter() }}”</p>
            <button type="button" class="second" (click)="box.value = ''; search('')">Clear the search</button>
          } @else {
            <p>No motorcycle registered yet</p>
          }
        </div>
      } @else {
        <table role="table">
          <caption>Motorcycles in the order of the plates</caption>
          <thead role="rowgroup">
            <tr role="row">
              <th role="columnheader" scope="col">Plate</th>
              <th role="columnheader" scope="col">Identifier</th>
              <th role="columnheader" scope="col">Year</th>
              <th role="columnheader" scope="col">Model</th>
            </tr>
          </thead>
          <tbody role="rowgroup">
            @for (motorcycle of page.items; track motorcycle.id) {
              <tr role="row" [class.new]="motorcycle.plate === registered()">
                <td role="cell" data-head="Plate"><span class="plate">{{ motorcycle.plate }}</span></td>
                <td role="cell" data-head="Identifier">{{ motorcycle.identifier }}</td>
                <td role="cell" data-head="Year">{{ motorcycle.year }}</td>
                <td role="cell" data-head="Model">{{ motorcycle.model }}</td>
              </tr>
            }
          </tbody>
        </table>
        <div class="pager">
          @if (filter() && pages() === 1) {
            <p>{{ counted() }}</p>
          } @else {
            <nav class="pager" aria-label="Pages">
              <button type="button" class="second" [disabled]="page.page === 1" (click)="turn(page.page - 1)">Previous</button>
              <p>Page {{ page.page }} of {{ pages() }}, {{ counted() }}</p>
              <button type="button" class="second" [disabled]="page.page === pages()" (click)="turn(page.page + 1)">Next</button>
            </nav>
          }
          @if (filter()) {
            <button type="button" class="second" (click)="box.value = ''; search('')">Clear the search</button>
          }
        </div>
      }
    } @else if (failure()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ failure() }}</p>
      </div>
      <div class="actions"><button type="button" class="main" (click)="again()">Try again</button></div>
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading the motorcycles</p>
      </div>
    }
  `,
})
export class MotorcycleList {
  protected readonly page = signal<Page<Motorcycle> | undefined>(undefined);
  protected readonly pages = computed(() => Math.ceil((this.page()?.total ?? 0) / (this.page()?.pageSize ?? 1)));

  protected readonly counted = computed(() => {
    const total = this.page()?.total ?? 0;
    return `${total} ${total === 1 ? 'motorcycle' : 'motorcycles'}`;
  });

  /** The part of the plate of the last search. */
  protected readonly filter = signal('');

  /** Why the last read brought nothing: the sentence of the API, or the general one when no answer arrived. */
  protected readonly failure = signal<string | undefined>(undefined);

  /**
   * The plate just registered, until the person searches or turns the page. It comes in the state of the navigation, which
   * Back brings again ("popstate") and then says nothing: the sentence is said once.
   */
  protected readonly registered = signal(registeredBy(inject(Router).currentNavigation()));

  private running?: Subscription;
  /** The read that runs or ran last, for "Try again" to repeat: the page, and the range while a plate is looked for. */
  private asked: Parameters<MotorcycleList['read']> = [1];

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  protected search(typed: string): void {
    this.filter.set(typed.trim());
    this.turn(1);
  }

  protected turn(page: number): void {
    this.registered.set(undefined);
    this.read(page);
  }

  protected again(): void {
    this.read(...this.asked);
  }

  /** While a plate is just registered, the page shown is the one that has it, looked for between "from" and "to". */
  protected read(page: number, from = 1, to = Infinity): void {
    this.asked = [page, from, to];
    this.page.set(undefined);
    this.failure.set(undefined);

    // only the last thing asked for is shown
    this.running?.unsubscribe();
    this.running = this.api
      .motorcycles(page, this.filter())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          const last = Math.ceil(answer.total / answer.pageSize);
          const plate = this.registered();
          if (plate && !answer.items.some((motorcycle) => motorcycle.plate === plate)) {
            [from, to] = whereElse(plate, answer.items, page, from, Math.min(to, last));
            if (from <= to) {
              this.read(Math.floor((from + to) / 2), from, to);
              return;
            }
          }
          // others removed motorcycles since the page was offered: the last one that exists is read
          if (last > 0 && page > last) {
            this.read(last);
          } else {
            this.page.set(answer);
          }
        },
        error: (error: unknown) => this.failure.set(sentenceOf(error)),
      });
  }
}

/**
 * The pages where the plate may still be, after one that does not have it: they are in the order of the plates, so what is
 * left is cut in half at each read. None ("from" after "to") when its place is in this page: somebody removed it.
 */
function whereElse(plate: string, items: Motorcycle[], page: number, from: number, to: number): [number, number] {
  if (items.length && plate > items[items.length - 1].plate) {
    return [page + 1, to];
  }
  return !items.length || plate < items[0].plate ? [from, Math.min(to, page - 1)] : [from, from - 1];
}

/** Back and Forward bring the state of a navigation again, and then it is not news. */
function registeredBy(navigation: Navigation | null): string | undefined {
  return navigation?.trigger === 'popstate' ? undefined : (navigation?.extras.state?.['registered'] as string | undefined);
}

function sentenceOf(error: unknown): string {
  const refusal = refusalOf(error);
  return (refusal.answered && (refusal.sentence ?? Object.values(refusal.fields)[0])) || UNEXPECTED;
}
