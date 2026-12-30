import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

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
    <form class="narrow">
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
          />
        </div>
      }
      <div class="actions">
        <button type="submit" class="main">Register</button>
        <a class="button second" routerLink="/motorcycles">Cancel</a>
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
}
