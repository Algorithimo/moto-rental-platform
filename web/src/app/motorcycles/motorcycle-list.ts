import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { ApiClient, Motorcycle, Page } from '../api/api-client';

/** The fleet, for the administrator (the prototype, screen "fleet"). */
@Component({
  selector: 'app-motorcycle-list',
  imports: [RouterLink],
  template: `
    <div class="head">
      <h1>Motorcycles</h1>
      <a class="button main" routerLink="/motorcycles/new">Register a motorcycle</a>
    </div>
    @if (page(); as page) {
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
      <nav class="pager" aria-label="Pages">
        <button type="button" class="second" [disabled]="page.page === 1" (click)="read(page.page - 1)">Previous</button>
        <p>Page {{ page.page }} of {{ pages() }}, {{ page.total }} motorcycles</p>
        <button type="button" class="second" [disabled]="page.page === pages()" (click)="read(page.page + 1)">Next</button>
      </nav>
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

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  protected read(page: number): void {
    this.page.set(undefined);
    this.api
      .motorcycles(page)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer) => this.page.set(answer));
  }
}
