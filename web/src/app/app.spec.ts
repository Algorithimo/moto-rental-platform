import { TestBed } from '@angular/core/testing';
import { App } from './app';

describe('App', () => {
  it('has a main region for the page', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('main')).not.toBeNull();
  });
});
