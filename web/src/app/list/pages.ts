import { Component, computed, input, output } from '@angular/core';

import { Page } from '../api/api-client';

/** The pages of a list: where the person is, how many there are, and the way to the next and the one before. */
@Component({
  selector: 'app-pages',
  template: `
    <nav class="pager" aria-label="Pages">
      <button type="button" class="second" [disabled]="page().page === 1" (click)="turn.emit(page().page - 1)">Previous</button>
      <p>Page {{ page().page }} of {{ pages() }}, {{ counted() }}</p>
      <button type="button" class="second" [disabled]="page().page === pages()" (click)="turn.emit(page().page + 1)">Next</button>
    </nav>
  `,
})
export class Pages {
  readonly page = input.required<Page<unknown>>();
  /** What the list counts, as "3 motorcycles". */
  readonly counted = input.required<string>();
  readonly turn = output<number>();

  protected readonly pages = computed(() => Math.ceil(this.page().total / this.page().pageSize));
}
