import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';

import { Shell } from './shell';
import { AUTH_PROFILE_KEY } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';

describe('Shell', () => {
  const ADMIN_GROUP = '系統管理 Admin';

  function signIn(roles: string[], userName = '王小明'): void {
    sessionStorage.setItem(
      AUTH_PROFILE_KEY,
      JSON.stringify({ userId: 'helen', userName, accessToken: fakeJwtWithRoles(roles, 'helen', userName) }),
    );
  }

  /** Renders the shell against whatever is currently in session storage. */
  function render(): HTMLElement {
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [Shell],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => sessionStorage.clear());

  it('shows the Admin group when the roles include Admin', () => {
    signIn(['Admin', 'User']);

    const text = render().textContent ?? '';

    expect(text).toContain(ADMIN_GROUP);
    expect(text).toContain('角色 AppRole');
  });

  it('shows the Admin group for a user whose only role is Admin', () => {
    // Single-role tokens carry `role` as a bare string rather than an array — the case a naive
    // roles check gets wrong.
    signIn(['Admin']);

    expect(render().textContent).toContain(ADMIN_GROUP);
  });

  it('hides the Admin group from a signed-in non-Admin', () => {
    signIn(['User', 'Editor']);

    const text = render().textContent ?? '';

    expect(text).not.toContain(ADMIN_GROUP);
    expect(text).not.toContain('角色 AppRole');
    expect(text).not.toContain('使用者 AppUser');
    expect(text).not.toContain('發布狀態 PublishStatus');
  });

  it('hides the Admin group from a user with no roles at all', () => {
    signIn([]);

    expect(render().textContent).not.toContain(ADMIN_GROUP);
  });

  it('keeps the non-admin groups visible to everyone', () => {
    signIn(['User']);

    const text = render().textContent ?? '';

    expect(text).toContain('首頁管理 Home');
    expect(text).toContain('課程管理 Course');
    expect(text).toContain('UWA');
  });

  it('shows the signed-in user name in the header', () => {
    signIn(['User'], '陳大文');

    expect(render().textContent).toContain('陳大文');
  });

  it('links the header user to My Profile', () => {
    signIn(['User'], '王小明');

    const link = render().querySelector<HTMLAnchorElement>('a.topbar-user')!;

    expect(link.getAttribute('href')).toBe('/profile');
    expect(link.textContent).toContain('王小明');
  });

  it('shows My Profile to every user, whatever their roles', () => {
    // Unlike the Admin nav group, this is your own page — there is nothing to gate it on.
    signIn([]);

    expect(render().querySelector('a.topbar-user')?.getAttribute('href')).toBe('/profile');
  });

  it('reflects a renamed user in the header', () => {
    // What the profile page's save depends on: the header reads the stored name, so re-storing it
    // is all it takes for the shell to catch up.
    signIn(['User'], '王小明');
    const stored = JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!);
    sessionStorage.setItem(AUTH_PROFILE_KEY, JSON.stringify({ ...stored, userName: '陳大文' }));

    expect(render().querySelector('.topbar-user__name')!.textContent).toContain('陳大文');
  });

  it('logout clears session storage and returns to the login page', () => {
    signIn(['Admin']);
    sessionStorage.setItem('app-role-list-filters', '{"keyword":"x"}');
    const router = TestBed.inject(Router);
    const navigate = spyOn(router, 'navigate');

    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.topbar-logout')!.click();

    expect(sessionStorage.length).toBe(0);
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });
});
