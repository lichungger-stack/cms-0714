import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

// The sidebar/brand assertions that used to live here moved to core/layout/shell/shell.spec.ts —
// App is only a router outlet now, so the chrome is no longer its to render.
describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([])],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('renders only an outlet, so an unauthenticated route draws no app chrome', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('router-outlet')).toBeTruthy();
    expect(host.querySelector('.layout-sidebar')).toBeNull();
    expect(host.textContent?.trim()).toBe('');
  });
});
