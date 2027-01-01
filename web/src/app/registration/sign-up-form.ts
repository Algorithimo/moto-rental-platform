import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { ApiClient, NewDriver } from '../api/api-client';
import { sentenceOf } from '../api/refusal';
import { Typed } from './driver-rules';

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
      } @else {
        <p>Two steps: your data, and then a photo of your licence.</p>
      }
      <form class="narrow" (submit)="send($event)">
        @for (field of fields; track field.name) {
          <div class="field">
            <label [for]="field.name">{{ field.label }}</label>
            <input
              autocomplete="off"
              [type]="field.type ?? 'text'"
              [id]="field.name"
              [name]="field.name"
              [attr.inputmode]="field.numeric ? 'numeric' : null"
              [disabled]="sending()"
            />
          </div>
        }
        <div class="field">
          <label for="cnhType">Licence category</label>
          <p class="hint" id="cnhType-hint">Only A or AB can rent</p>
          <select id="cnhType" name="cnhType" aria-describedby="cnhType-hint" [disabled]="sending()">
            <option value="">Choose</option>
            <option>A</option>
            <option>B</option>
            <option>AB</option>
          </select>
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
  protected readonly unregistered = signal(false);

  protected readonly sending = signal(false);
  protected readonly registered = signal(false);
  protected readonly already = ALREADY;

  /** Why the read brought nothing. */
  protected readonly failure = signal<string | undefined>(undefined);

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read();
  }

  protected send(event: Event): void {
    event.preventDefault();
    const typed = Object.fromEntries(new FormData(event.target as HTMLFormElement)) as unknown as NewDriver;
    this.sending.set(true);
    this.api.signUp(typed).pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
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
