import { HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, Component, DestroyRef, ElementRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';

import { ApiClient, NewDriver } from '../api/api-client';
import { refusalOf, sentenceOf } from '../api/refusal';
import { check, Typed } from './driver-rules';

interface Field {
  name: keyof Typed;
  label: string;
  type?: 'date';
  numeric?: boolean;
}

/** The sentence of the API for a second sign-up, by which its 409 is known (D270). */
const ALREADY = 'You are already registered as a driver';

/** The sign-up of a driver (the prototype, screen "signup"). */
@Component({
  selector: 'app-sign-up-form',
  imports: [RouterLink],
  template: `
    <h1 tabindex="-1">Sign up as a driver</h1>
    @if (registered()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ already }}</p>
      </div>
      <div class="actions"><a class="button main" routerLink="/registration">Open my registration</a></div>
    } @else if (unregistered()) {
      @if (sending()) {
        <div class="message busy" role="status">
          <span class="mark" aria-hidden="true"></span>
          <p>Signing you up</p>
        </div>
      }
      @if (refused(); as sentence) {
        <div class="message bad" role="alert">
          <span class="mark" aria-hidden="true">!</span>
          <p>{{ sentence }}</p>
        </div>
      } @else if (lost()) {
        <div class="message bad" role="alert">
          <span class="mark" aria-hidden="true">!</span>
          <p>
            No answer arrived. You may be registered already: open My registration before sending again.
            <a routerLink="/registration">My registration</a>
          </p>
        </div>
      } @else if (!sending()) {
        <p>Two steps: your data, and then a photo of your licence.</p>
      }
      <form class="narrow" (submit)="send($event)">
        @for (field of fields; track field.name) {
          <div class="field" [class.wrong]="errors()[field.name]">
            <label [for]="field.name">{{ field.label }}</label>
            <input
              autocomplete="off"
              [type]="field.type ?? 'text'"
              [id]="field.name"
              [name]="field.name"
              [attr.inputmode]="field.numeric ? 'numeric' : null"
              [attr.aria-describedby]="errors()[field.name] ? field.name + '-error' : null"
              [attr.aria-invalid]="errors()[field.name] ? 'true' : null"
              [disabled]="sending()"
            />
            @if (errors()[field.name]; as sentence) {
              <p class="error" [id]="field.name + '-error'"><span aria-hidden="true">! </span>{{ sentence }}</p>
            }
          </div>
        }
        <div class="field" [class.wrong]="errors().cnhType">
          <label for="cnhType">Licence category</label>
          <p class="hint" id="cnhType-hint">Only A or AB can rent</p>
          <select id="cnhType" name="cnhType" [attr.aria-describedby]="errors().cnhType ? 'cnhType-hint cnhType-error' : 'cnhType-hint'" [attr.aria-invalid]="errors().cnhType ? 'true' : null" [disabled]="sending()">
            <option value="">Choose</option>
            <option>A</option>
            <option>B</option>
            <option>AB</option>
          </select>
          @if (errors().cnhType; as sentence) {
            <p class="error" id="cnhType-error"><span aria-hidden="true">! </span>{{ sentence }}</p>
          }
        </div>
        <div class="actions">
          <button type="submit" class="main" [disabled]="sending()">Sign up</button>
        </div>
      </form>
    } @else if (failure()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ failure() }}</p>
      </div>
      <div class="actions"><button type="button" class="main" (click)="read()">Try again</button></div>
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading your registration</p>
      </div>
    }
  `,
})
export class SignUpForm {
  protected readonly fields: Field[] = [
    { name: 'name', label: 'Full name' },
    { name: 'cnpj', label: 'Company number (CNPJ)', numeric: true },
    { name: 'birthDate', label: 'Birth date', type: 'date' },
    { name: 'cnhNumber', label: 'Licence number (CNH)', numeric: true },
  ];
  protected readonly already = ALREADY;
  /** What the read of the registration brought: neither yet while it runs. */
  protected readonly registered = signal(false);
  protected readonly unregistered = signal(false);
  /** Why the read brought nothing. */
  protected readonly failure = signal<string | undefined>(undefined);
  protected readonly sending = signal(false);
  /** The mistake of each field, told under it. */
  protected readonly errors = signal<Partial<Typed>>({});
  /** What is told on top of the form. */
  protected readonly refused = signal<string | undefined>(undefined);
  /** No answer arrived, so the person may be registered. */
  protected readonly lost = signal(false);

  private readonly api = inject(ApiClient);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly injector = inject(Injector);

  constructor() {
    this.read();
  }

  protected send(event: Event): void {
    event.preventDefault();
    // one sign-up for each press: a second one may come before the button is closed
    if (this.sending()) {
      return;
    }
    const typed = Object.fromEntries(new FormData(event.target as HTMLFormElement)) as unknown as Typed;
    this.tell(check(typed, new Date()));
    if (this.refused()) {
      this.focusWhereTheCorrectionIs();
      return;
    }
    this.sending.set(true);
    this.lost.set(false);
    // the rules took what is not a category
    this.api
      .signUp(typed as NewDriver)
      .pipe(takeUntilDestroyed(this.destroyRef))
      // in place of the form, so that Back does not show it again
      .subscribe({
        next: () => void this.router.navigateByUrl('/registration/photo', { replaceUrl: true }),
        error: (error: unknown) => this.failed(error),
      });
  }

  private failed(error: unknown): void {
    this.sending.set(false);
    const refusal = refusalOf(error);
    if (refusal.answered && refusal.sentence === ALREADY) {
      this.registered.set(true);
    } else if (refusal.answered) {
      this.tell(refusal.fields);
      this.refused.set(refusal.sentence ?? this.refused());
    } else {
      this.lost.set(true);
    }
    this.focusWhereTheCorrectionIs();
  }

  private tell(mistakes: Partial<Typed>): void {
    const count = Object.keys(mistakes).length;
    this.errors.set(mistakes);
    this.refused.set(count ? `Correct the ${count === 1 ? 'field' : `${count} fields`} below. Nothing was stored` : undefined);
  }

  private focusWhereTheCorrectionIs(): void {
    afterNextRender(() => (this.host.querySelector<HTMLElement>('[aria-invalid]') ?? this.host.querySelector('h1'))?.focus(), {
      injector: this.injector,
    });
  }

  protected read(): void {
    this.failure.set(undefined);
    this.api
      .myRegistration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.registered.set(true),
        error: (error: unknown) => {
          if (error instanceof HttpErrorResponse && error.status === 404) {
            this.unregistered.set(true);
          } else {
            this.failure.set(sentenceOf(error));
          }
        },
      });
  }
}
