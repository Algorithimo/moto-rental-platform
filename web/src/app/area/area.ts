import { Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';

/** Stands in for a screen that is not built yet. */
@Component({
  selector: 'app-area',
  template: `
    <h1>{{ title }}</h1>
    <p>This screen is not built yet</p>
  `,
})
export class Area {
  protected readonly title: string = inject(ActivatedRoute).snapshot.data['title'];
}
