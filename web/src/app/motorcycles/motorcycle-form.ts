import { afterNextRender, Component, DestroyRef, ElementRef, inject, Injector, signal } from '@angular/core';

import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { Router, RouterLink } from '@angular/router';


import { ApiClient } from '../api/api-client';
import { refusalOf } from '../api/refusal';


import { check, Typed } from './motorcycle-rules';


interface Field {
  name: keyof Typed;
  label: string;
  hint?: string;
  numeric?: boolean;
}

/** The registration of a motorcycle (the prototype, screen "new"). */
@Component({
  selector: 'app-motorcycle-form',
  imports: [RouterLink],
  template: `
    <h1 tabindex="-1">Register a motorcycle</h1>
    @if (sending()) {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Registering</p>
      </div>
    }
    @if (refused(); as sentence) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ sentence }}</p>
      </div>
    }
    @if (lost()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>
          No answer arrived. The motorcycle may have been registered: look for its plate before sending again.
          <a routerLink="/motorcycles">Open the list</a>
        </p>
      </div>
    }
    <form class="narrow" (submit)="register($event)">
      @for (field of fields; track field.name) {
        <div class="field" [class.wrong]="errors()[field.name]">
          <label [for]="field.name">{{ field.label }}</label>
          @if (field.hint) {
            <p class="hint" [id]="field.name + '-hint'">{{ field.hint }}</p>
          }
          <input
            type="text"
            autocomplete="off"
            [id]="field.name"
            [name]="field.name"
            [attr.inputmode]="field.numeric ? 'numeric' : null"
            [attr.aria-describedby]="about(field)"
            [attr.aria-invalid]="errors()[field.name] ? 'true' : null"
            [disabled]="sending()"
          />
          @if (errors()[field.name]; as sentence) {
            <p class="error" [id]="field.name + '-error'"><span aria-hidden="true">! </span>{{ sentence }}</p>
          }
        </div>
      }
      <div class="actions">
        <button type="submit" class="main" [disabled]="sending()">Register</button>
        @if (!sending()) {
          <a class="button second" routerLink="/motorcycles">Cancel</a>
        }
      </div>
    </form>
  `,
})
export class MotorcycleForm {
  protected readonly fields: Field[] = [
    { name: 'identifier', label: 'Identifier' },
    { name: 'year', label: 'Year', numeric: true },
    { name: 'model', label: 'Model' },
    { name: 'plate', label: 'Plate', hint: 'ABC1234 or ABC1D23; kept in capitals' },
  ];
  protected readonly sending = signal(false);

  /** The mistake of each field, told under it. */
  protected readonly errors = signal<Partial<Typed>>({});
  /** What is told on top of the form. */
  protected readonly refused = signal<string | undefined>(undefined);

  /** No answer arrived, so the motorcycle may have been registered. */
  protected readonly lost = signal(false);

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly injector = inject(Injector);

  protected about({ name, hint }: Field): string | null {
    return [hint && `${name}-hint`, this.errors()[name] && `${name}-error`].filter(Boolean).join(' ') || null;
  }

  protected register(event: Event): void {
    event.preventDefault();
    // one registration for each press: a second one may come before the button is closed
    if (this.sending()) {
      return;
    }

    const typed = Object.fromEntries(new FormData(event.target as HTMLFormElement)) as unknown as Typed;
    this.lost.set(false);
    this.tell(check(typed, new Date()));
    if (this.refused()) {
      return;
    }
    this.sending.set(true);
    this.api
      .registerMotorcycle({ ...typed, year: Number(typed.year) })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        // the plate goes in the state of the navigation and not in the address, which would say it to whoever opens it (D250)
        next: ({ plate }) => void this.router.navigateByUrl('/motorcycles', { state: { registered: plate } }),
        error: (error: unknown) => this.failed(error),
      });
  }

  private failed(error: unknown): void {
    this.sending.set(false);
    const refusal = refusalOf(error);
    if (refusal.answered) {
      this.tell(refusal.fields);
      this.refused.set(refusal.sentence ?? this.refused());
    } else {
      this.lost.set(true);
    }
    // the closed fields took the focus from the button: it goes where the correction is, once they are open again
    afterNextRender(() => (this.host.querySelector<HTMLElement>('[aria-invalid]') ?? this.host.querySelector('h1'))?.focus(), {
      injector: this.injector,
    });

  }

  private tell(mistakes: Partial<Typed>): void {
    const count = Object.keys(mistakes).length;
    this.errors.set(mistakes);
    this.refused.set(
      count ? `Correct the ${count === 1 ? 'field' : `${count} fields`} below. Nothing was registered` : undefined,
    );
  }
}
