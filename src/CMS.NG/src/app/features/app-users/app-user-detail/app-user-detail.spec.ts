import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';

import { AppUserDetail } from './app-user-detail';
import { AppUserService } from '@core/services/app-user.service';
import { AUTH_PROFILE_KEY } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';
import { AppUser, AppRoleLookup } from '@core/models/app-user.model';

const user: AppUser = {
  pkid: 1,
  userId: 'helen',
  userName: 'Helen Wang',
  isActive: true,
  passwordUpdatedTime: null,
  roleCount: 2,
  roleIds: ['Admin', 'Editor'],
};

const roles: AppRoleLookup[] = [
  { roleId: 'Admin', roleName: 'Administrator', label: 'Administrator (Admin)' },
  { roleId: 'Editor', roleName: 'Editor', label: 'Editor (Editor)' },
];

/**
 * Signs a *viewer* in with the given roles — not to be confused with the user being viewed, whose
 * own roleIds are irrelevant to the button. Must run before the component is created: AuthService
 * seeds its state from session storage on construction.
 */
function signIn(viewerRoles: string[]): void {
  sessionStorage.setItem(
    AUTH_PROFILE_KEY,
    JSON.stringify({
      userId: 'viewer',
      userName: '王小明',
      accessToken: fakeJwtWithRoles(viewerRoles, 'viewer'),
    }),
  );
}

function setup() {
  const serviceSpy = jasmine.createSpyObj<AppUserService>('AppUserService', [
    'getById',
    'getAppRoles',
    'resetPassword',
  ]);
  serviceSpy.getById.and.returnValue(of(user));
  serviceSpy.getAppRoles.and.returnValue(of(roles));
  serviceSpy.resetPassword.and.returnValue(of(void 0));

  TestBed.configureTestingModule({
    imports: [AppUserDetail],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      // AuthService is left real so these specs exercise the actual token-to-roles path; it only
      // needs an HttpClient to construct. See the note in app-user-form.spec.ts.
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AppUserService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => 'helen' } } },
      },
    ],
  });

  const fixture: ComponentFixture<AppUserDetail> = TestBed.createComponent(AppUserDetail);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

/** The toolbar's 重設密碼 button, or null when it is not rendered. */
function resetButton(fixture: ComponentFixture<AppUserDetail>): HTMLElement | null {
  const buttons = Array.from(
    (fixture.nativeElement as HTMLElement).querySelectorAll('button'),
  ) as HTMLElement[];
  return buttons.find((b) => (b.textContent ?? '').includes('重設密碼')) ?? null;
}

describe('AppUserDetail', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
  });
  afterEach(() => sessionStorage.clear());

  it('loads the user by id', () => {
    const { component, serviceSpy } = setup();
    expect(serviceSpy.getById).toHaveBeenCalledWith('helen');
    expect(component['user']()?.userName).toBe('Helen Wang');
  });

  it('resolves role ids to display labels', () => {
    const { component } = setup();
    expect(component['roleLabels']()).toEqual(['Administrator (Admin)', 'Editor (Editor)']);
  });

  it('renders the user details', () => {
    const { fixture } = setup();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Helen Wang');
    expect(text).toContain('Administrator (Admin)');
  });
});

describe('AppUserDetail reset-password button visibility', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
  });
  afterEach(() => sessionStorage.clear());

  it('shows the button to an Admin', () => {
    signIn(['Admin']);
    const { fixture, component } = setup();

    expect(component['canResetPassword']()).toBeTrue();
    expect(resetButton(fixture)).not.toBeNull();
  });

  it('hides the button from a signed-in non-Admin', () => {
    signIn(['Editor']);
    const { fixture, component } = setup();

    expect(component['canResetPassword']()).toBeFalse();
    expect(resetButton(fixture)).toBeNull();
  });

  it('gates on the viewer’s roles, not the viewed user’s', () => {
    // The user on screen holds Admin; the person looking at them does not. Reading the wrong one
    // would hand a non-Admin the button on exactly the accounts that matter most.
    signIn(['Editor']);
    const { fixture, component } = setup();

    expect(component['user']()?.roleIds).toContain('Admin');
    expect(component['canResetPassword']()).toBeFalse();
    expect(resetButton(fixture)).toBeNull();
  });

  it('does not reset when a non-Admin calls the method directly', () => {
    signIn(['Editor']);
    const { component, serviceSpy } = setup();

    component.resetPassword();

    expect(serviceSpy.resetPassword).not.toHaveBeenCalled();
  });
});
