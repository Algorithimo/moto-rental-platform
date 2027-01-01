import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { ApiClient, Notification, Page } from '../api/api-client';
import { sentenceOf } from '../api/refusal';
import { Pages } from '../list/pages';

/** What was stored about the motorcycles of the cutoff year, for the administrator (the prototype, screen "notifications"). */
@Component({
  selector: 'app-notification-list',
  imports: [DatePipe, Pages, RouterLink],
  template: `
    <h1>Notifications</h1>
    <!-- the sentence of the empty list says it -->
    @if (page()?.total !== 0) {
      <p>One is stored when a motorcycle of 2024 is registered.</p>
    }
    @if (page(); as page) {
      @if (page.total === 0) {
        <div class="nothing">
          <p>No notification yet. One is stored when a motorcycle of 2024 is registered</p>
          <a class="button second" routerLink="/motorcycles/new">Register a motorcycle</a>
        </div>
      } @else {
      <table role="table">
        <caption>Newest first</caption>
        <thead role="rowgroup">
          <tr role="row">
            <th role="columnheader" scope="col">Stored at</th>
            <th role="columnheader" scope="col">Plate</th>
            <th role="columnheader" scope="col">Identifier</th>
            <th role="columnheader" scope="col">Model</th>
            <th role="columnheader" scope="col">Year</th>
          </tr>
        </thead>
        <tbody role="rowgroup">
          @for (notification of page.items; track notification.id) {
            <tr role="row">
              <td role="cell" data-head="Stored at">{{ notification.storedAt | date: 'd MMMM y, HH:mm' }}</td>
              <td role="cell" data-head="Plate">
                @if (notification.plate) {
                  <span class="plate">{{ notification.plate }}</span>
                } @else {
                  Not available
                }
              </td>
              <td role="cell" data-head="Identifier">{{ notification.identifier ?? 'Not available' }}</td>
              <td role="cell" data-head="Model">{{ notification.model ?? 'Not available' }}</td>
              <td role="cell" data-head="Year">{{ notification.year }}</td>
            </tr>
          }
        </tbody>
      </table>
      <div class="pager">
        <app-pages [page]="page" [counted]="counted()" (turn)="read($event)" />
      </div>
      }
    } @else if (failure()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>{{ failure() }}</p>
      </div>
      <div class="actions"><button type="button" class="main" (click)="read(asked)">Try again</button></div>
    } @else {
      <div class="message busy" role="status">
        <span class="mark" aria-hidden="true"></span>
        <p>Loading the notifications</p>
      </div>
    }
  `,
})
export class NotificationList {
  protected readonly page = signal<Page<Notification> | undefined>(undefined);
  protected readonly counted = computed(() => {
    const total = this.page()?.total ?? 0;
    return `${total} ${total === 1 ? 'notification' : 'notifications'}`;
  });

  /** Why the last read brought nothing: the sentence of the API, or the general one when no answer arrived. */
  protected readonly failure = signal<string | undefined>(undefined);
  /** The page of the last read, for "Try again". */
  protected asked = 1;

  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  protected read(page: number): void {
    this.asked = page;
    this.page.set(undefined);
    this.failure.set(undefined);
    this.api
      .notifications(page)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => this.page.set(answer),
        error: (error: unknown) => this.failure.set(sentenceOf(error)),
      });
  }
}
