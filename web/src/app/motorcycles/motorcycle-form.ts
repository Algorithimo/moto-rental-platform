import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { ApiClient } from '../api/api-client';

import { Typed } from './motorcycle-rules';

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
    <h1>Register a motorcycle</h1>
    @if (sending()) {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Registering</p>
      </div>
    }
    <form class="narrow" (submit)="register($event)">
      @for (field of fields; track field.name) {
        <div class="field">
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
            [attr.aria-describedby]="field.hint ? field.name + '-hint' : null"
            [disabled]="sending()"
          />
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

  private readonly api = inject(ApiClient);

  protected register(event: Event): void {
    event.preventDefault();
    const typed = Object.fromEntries(new FormData(event.target as HTMLFormElement)) as unknown as Typed;
    this.sending.set(true);
    this.api.registerMotorcycle({ ...typed, year: Number(typed.year) }).subscribe();
  }
}
