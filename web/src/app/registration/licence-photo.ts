import { HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, Component, DestroyRef, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { ApiClient, Driver } from '../api/api-client';
import { refusalOf, sentenceOf } from '../api/refusal';

/** The refusals that can be told before the file leaves, with the sentences of the API. */
function wrongWith({ name, size }: File): string | undefined {
  if (!/\.(png|bmp|jpe?g)$/i.test(name)) {
    return 'Invalid image format. Only PNG, BMP and JPEG are allowed';
  }
  return size > 5 * 1024 * 1024 ? 'The photo is larger than 5 MB' : undefined;
}

/** The photo of the licence (the prototype, screen "photo"). */
@Component({
  selector: 'app-licence-photo',
  imports: [RouterLink],
  template: `
    <h1 tabindex="-1">Photo of your licence</h1>
    @if (received(); as stored) {
      <div class="message good" role="status">
        <span class="mark" aria-hidden="true">✓</span>
        <p>Photo received</p>
      </div>
      <p>{{ stored.cnhType === 'B' ? 'Only A or AB can rent' : 'You can rent now.' }}</p>
      <div class="actions">
        @if (stored.cnhType !== 'B') {
          <a class="button main" routerLink="/rent">Choose a motorcycle</a>
        }
        <a class="button second" routerLink="/registration">See my registration</a>
      </div>
    } @else if (driver(); as driver) {
      @if (file(); as file) {
        @if (ofTheFile(); as sentence) {
          <div class="message bad" role="alert">
            <span class="mark" aria-hidden="true">!</span>
            <p>{{ sentence }}</p>
          </div>
        }
        @if (sent() !== undefined) {
          <div class="message busy" role="status">
            <span class="mark" aria-hidden="true"></span>
            <p>Sending the photo</p>
          </div>
          <p class="sent">
            <progress max="100" [value]="sent()" aria-label="Part of the photo already sent"></progress> <span>{{ sent() }}%</span>
          </p>
        }
        @if (unsent(); as sentence) {
          <div class="message bad" role="alert">
            <span class="mark" aria-hidden="true">!</span>
            <p>{{ sentence }}</p>
          </div>
        }
        <p class="file"><strong>{{ file.name }}</strong> <span>{{ sizeOf(file) }}</span></p>
        <p class="hint">PNG, BMP or JPEG, up to 5 MB</p>
        <div class="actions">
          @if (ofTheFile()) {
            <button type="button" class="main" (click)="choose()">Choose another</button>
          } @else if (sent() !== undefined) {
            <button type="button" class="main" disabled>Send</button>
          } @else if (unsent()) {
            <button type="button" class="main" (click)="send()">Send again</button>
          } @else {
            <button type="button" class="main" (click)="send()">Send</button>
            <button type="button" class="second" (click)="choose()">Choose another</button>
          }
        </div>
      } @else {
        @if (driver.cnhImageReceived) {
          <p>We have a photo. A new one takes its place</p>
        } @else {
          <div class="message good" role="status">
            <span class="mark" aria-hidden="true">✓</span>
            <p>You are registered. Send the photo of your licence: without it you cannot rent</p>
          </div>
        }
        <div class="drop">
          <button type="button" class="main" (click)="choose()">Choose the photo</button>
          <p class="hint">PNG, BMP or JPEG, up to 5 MB</p>
        </div>
      }
      <input #picker type="file" accept=".png,.bmp,.jpg,.jpeg" hidden (change)="chosen(picker)" />
    } @else if (unregistered()) {
      <div class="nothing">
        <p>You are not registered as a driver yet</p>
        <a class="button main" routerLink="/registration/sign-up">Sign up</a>
      </div>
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
export class LicencePhoto {
  protected readonly driver = signal<Driver | undefined>(undefined);

  protected readonly unregistered = signal(false);
  /** Why the read brought nothing. */
  protected readonly failure = signal<string | undefined>(undefined);

  protected readonly file = signal<File | undefined>(undefined);

  /** What is wrong with the file itself, which only another one mends. */
  protected readonly ofTheFile = signal<string | undefined>(undefined);

  /** The part already sent, from 0 to 100; with none, nothing is on its way. */
  protected readonly sent = signal<number | undefined>(undefined);

  /** The driver as the API answered after the photo. */
  protected readonly received = signal<Driver | undefined>(undefined);

  /** Why the photo did not get there, when sending the same file again may work (D269). */
  protected readonly unsent = signal<string | undefined>(undefined);

  private readonly picker = viewChild<ElementRef<HTMLInputElement>>('picker');
  private readonly api = inject(ApiClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly injector = inject(Injector);

  constructor() {
    this.read();
  }

  protected choose(): void {
    this.picker()!.nativeElement.click();
  }

  protected chosen(input: HTMLInputElement): void {
    const file = input.files?.[0];
    // with the value left, choosing the same file again would tell nothing
    input.value = '';
    if (!file) {
      return;
    }
    this.file.set(file);
    this.unsent.set(undefined);
    // the sentence of the API, which has the last word: the first bytes are read only there (D268)
    this.ofTheFile.set(wrongWith(file));
    // the button that opened the window is gone
    this.focus('.actions button');
  }

  protected send(): void {
    // one photo for each press: a second one may come before the button is closed
    if (this.sent() !== undefined) {
      return;
    }
    this.unsent.set(undefined);
    this.sent.set(0);
    this.api
      .sendLicencePhoto(this.file()!)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => {
          if (typeof answer === 'number') {
            this.sent.set(answer);
          } else {
            this.received.set(answer);
            this.focus('h1');
          }
        },
        error: (error: unknown) => this.failed(error),
      });
  }

  private failed(error: unknown): void {
    this.sent.set(undefined);
    const refusal = refusalOf(error);
    if (!refusal.answered) {
      this.unsent.set('No answer arrived. Send the photo again: it takes the place of the one before');
    } else if (error instanceof HttpErrorResponse && (error.status === 400 || error.status === 413)) {
      this.ofTheFile.set(refusal.fields['file'] ?? refusal.sentence);
    } else {
      this.unsent.set(refusal.sentence ?? sentenceOf(error));
    }
    this.focus('h1');
  }

  protected sizeOf({ size }: File): string {
    return size < 1024 * 1024 ? `${Math.max(1, Math.round(size / 1024))} KB` : `${(size / 1024 / 1024).toFixed(1)} MB`;
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }

  protected read(): void {
    this.failure.set(undefined);
    this.api
      .myRegistration()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (driver) => this.driver.set(driver),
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
