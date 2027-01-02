import { Component, input, output } from '@angular/core';

/** A read that brought nothing: why, and the way to ask again. */
@Component({
  selector: 'app-failed-read',
  template: `
    <div class="message bad" role="alert">
      <span class="mark" aria-hidden="true">!</span>
      <p>{{ sentence() }}</p>
    </div>
    <div class="actions"><button type="button" class="main" (click)="again.emit()">Try again</button></div>
  `,
})
export class FailedRead {
  readonly sentence = input.required<string>();
  readonly again = output<void>();
}
