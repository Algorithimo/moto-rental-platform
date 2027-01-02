import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { ApiClient, Notification, Page } from '../api/api-client';
import { askAgain } from '../api/ask-again';
import { sentenceOf } from '../api/refusal';
import { Pages } from '../list/pages';
import { FailedRead } from '../tell/failed-read';

/** What was stored about the motorcycles of the cutoff year, for the administrator (the prototype, screen "notifications"). */
@Component({
  selector: 'app-notification-list',
  imports: [DatePipe, FailedRead, Pages, RouterLink],
  template: `
    <h1>Notifications</h1>
    <!-- the sentence of the empty list says it -->
    @if (page()?.total !== 0) {
      <p>One is stored when a motorcycle of 2024 is registered.</p>
    }
    @if (added(); as count) {
      <div class="message good" role="status">
        <span class="mark" aria-hidden="true">✓</span>
        <p>{{ count }} new {{ count === 1 ? 'notification' : 'notifications' }}</p>
      </div>
    }
    @if (stopped()) {
      <div class="message bad" role="alert">
        <span class="mark" aria-hidden="true">!</span>
        <p>Live updates stopped. Reconnecting</p>
      </div>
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
    } @else if (failure(); as sentence) {
      <app-failed-read [sentence]="sentence" (again)="read(asked)" />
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
  /** How many were stored when the person last read the list: what came after is counted from it. */
  private totalOnRead = 0;
  protected readonly added = signal<number | undefined>(undefined);
  protected readonly stopped = signal(false);

  private running?: Subscription;
  private asking?: Subscription;
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.read(1);
  }

  protected read(page: number): void {
    this.asked = page;
    this.page.set(undefined);
    this.failure.set(undefined);
    // a read of the person takes away the question under way and what it said
    this.running?.unsubscribe();
    this.asking?.unsubscribe();
    this.added.set(undefined);
    this.stopped.set(false);
    this.running = this.api
      .notifications(page)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          this.page.set(answer);
          this.totalOnRead = answer.total;
          this.ask(page);
        },
        error: (error: unknown) => this.failure.set(sentenceOf(error)),
      });
  }

  /** Asks again for the page shown, and counts what came since the read of the person. */
  private ask(page: number): void {
    this.asking = askAgain(() => this.api.notifications(page), this.stopped)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer) => {
        this.page.set(answer);
        const since = answer.total - this.totalOnRead;
        this.added.set(since > 0 ? since : undefined);
      });
  }
}
