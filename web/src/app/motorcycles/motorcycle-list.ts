import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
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
              <tr role="row">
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
            <p>{{ page.total }} {{ page.total === 1 ? 'motorcycle' : 'motorcycles' }}</p>
          } @else {
            <nav class="pager" aria-label="Pages">
              <button type="button" class="second" [disabled]="page.page === 1" (click)="read(page.page - 1)">Previous</button>
              <p>Page {{ page.page }} of {{ pages() }}, {{ page.total }} motorcycles</p>
              <button type="button" class="second" [disabled]="page.page === pages()" (click)="read(page.page + 1)">Next</button>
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
      <div class="actions"><button type="button" class="main" (click)="read(1)">Try again</button></div>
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

  /** The part of the plate of the last search. */
  protected readonly filter = signal('');

  /** Why the last read brought nothing: the sentence of the API, or the general one when no answer arrived. */
  protected readonly failure = signal<string | undefined>(undefined);

  private running?: Subscription;

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  protected search(typed: string): void {
    this.filter.set(typed.trim());
    this.read(1);
  }

  protected read(page: number): void {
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

function sentenceOf(error: unknown): string {
  const refusal = refusalOf(error);
  return (refusal.answered && (refusal.sentence ?? Object.values(refusal.fields)[0])) || UNEXPECTED;
}
