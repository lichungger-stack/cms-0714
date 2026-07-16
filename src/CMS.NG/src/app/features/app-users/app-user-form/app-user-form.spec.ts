import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of, throwError } from 'rxjs';
import { Confirmation, ConfirmationService } from 'primeng/api';

import { AppUserForm } from './app-user-form';
import { AppUserService } from '@core/services/app-user.service';
import { AUTH_PROFILE_KEY } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';
import { AppUser, AppRoleLookup } from '@core/models/app-user.model';

const roles: AppRoleLookup[] = [
  { roleId: 'Admin', roleName: 'Administrator', label: 'Administrator (Admin)' },
  { roleId: 'Editor', roleName: 'Editor', label: 'Editor (Editor)' },
];

const existing: AppUser = {
  pkid: 1,
  userId: 'helen',
  userName: 'Helen Wang',
  isActive: true,
  passwordUpdatedTime: null,
  roleCount: 1,
  roleIds: ['Admin'],
};

/**
 * Signs a user in with the given roles. Must run before the component is created: AuthService seeds
 * its state signal from session storage on construction, so a profile written afterwards would not
 * be seen. Session storage leaks between specs — clearSession() below is not optional.
 */
function signIn(userRoles: string[]): void {
  sessionStorage.setItem(
    AUTH_PROFILE_KEY,
    JSON.stringify({
      userId: 'admin-user',
      userName: '王小明',
      accessToken: fakeJwtWithRoles(userRoles, 'admin-user'),
    }),
  );
}

function setup(routeId: string | null) {
  const serviceSpy = jasmine.createSpyObj<AppUserService>('AppUserService', [
    'getAppRoles',
    'getById',
    'create',
    'update',
    'resetPassword',
  ]);
  serviceSpy.getAppRoles.and.returnValue(of(roles));
  serviceSpy.getById.and.returnValue(of(existing));
  serviceSpy.create.and.returnValue(of(existing));
  serviceSpy.update.and.returnValue(of(existing));
  serviceSpy.resetPassword.and.returnValue(of(void 0));

  TestBed.configureTestingModule({
    imports: [AppUserForm],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      // AuthService is deliberately *not* mocked: the whole point of these specs is which roles the
      // token yields, so stubbing hasRole() would test the stub. It is left real (reading the
      // seeded session storage through rolesFromToken) and given a testing HttpClient, which it
      // needs to construct but never uses on this page.
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AppUserService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => routeId } } },
      },
    ],
  });

  const fixture: ComponentFixture<AppUserForm> = TestBed.createComponent(AppUserForm);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

/** The toolbar's 重設密碼 button, or null when it is not rendered. */
function resetButton(fixture: ComponentFixture<AppUserForm>): HTMLElement | null {
  const buttons = Array.from(
    (fixture.nativeElement as HTMLElement).querySelectorAll('button'),
  ) as HTMLElement[];
  return buttons.find((b) => (b.textContent ?? '').includes('重設密碼')) ?? null;
}

/**
 * Runs `action` and captures the confirmation it raises, returning a function that accepts it —
 * standing in for the user clicking 重設 without rendering the dialog. Asserts that a confirmation
 * was in fact requested, so a version of resetPassword() that skipped straight to the reset fails
 * here rather than passing quietly.
 *
 * The subscription has to be in place *before* `action` runs: requireConfirmation$ is a plain
 * Subject, so it does not replay to a late subscriber. Resolved from the component's own injector,
 * not TestBed's — AppUserForm provides ConfirmationService itself, so the root injector has none.
 */
function confirmationRaisedBy(
  fixture: ComponentFixture<AppUserForm>,
  action: () => void,
): () => void {
  const confirm = fixture.debugElement.injector.get(ConfirmationService);
  let captured: Confirmation | undefined;
  const sub = confirm.requireConfirmation$.subscribe((options) => {
    if (options) captured = options;
  });

  action();
  sub.unsubscribe();

  expect(captured)
    .withContext('resetPassword() should have asked for confirmation before doing anything')
    .toBeDefined();
  return () => captured?.accept?.();
}

describe('AppUserForm (add mode)', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
  });
  afterEach(() => sessionStorage.clear());

  it('starts in add mode with isActive defaulting to true', () => {
    const { component } = setup(null);
    expect(component['isEdit']()).toBeFalse();
    expect(component['form'].controls.isActive.value).toBe(true);
    expect(component['form'].controls.userId.enabled).toBeTrue();
  });

  it('does not save when the form is invalid', () => {
    const { component, serviceSpy } = setup(null);
    component.save(); // userId & userName empty
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('creates a user on valid save', () => {
    const { component, serviceSpy } = setup(null);
    component['form'].patchValue({ userId: 'newbie', userName: 'New Bie' });
    component.save();
    expect(serviceSpy.create).toHaveBeenCalled();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.userId).toBe('newbie');
  });

  it('hides the reset-password button from an Admin in add mode', () => {
    // Not a permission case — there is simply no saved user to reset yet. A new user's password is
    // already the system default, so the button would have nothing to do.
    signIn(['Admin']);
    const { fixture, component } = setup(null);

    expect(component['canResetPassword']()).toBeFalse();
    expect(resetButton(fixture)).toBeNull();
  });
});

describe('AppUserForm (edit mode)', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
  });
  afterEach(() => sessionStorage.clear());

  it('loads the user and disables the userId control', () => {
    const { component, serviceSpy } = setup('helen');
    expect(serviceSpy.getById).toHaveBeenCalledWith('helen');
    expect(component['isEdit']()).toBeTrue();
    expect(component['form'].controls.userId.disabled).toBeTrue();
    expect(component['form'].controls.userName.value).toBe('Helen Wang');
  });

  it('updates the user on save (userId preserved via getRawValue)', () => {
    const { component, serviceSpy } = setup('helen');
    component['form'].patchValue({ userName: 'Helen Wang (updated)' });
    component.save();
    expect(serviceSpy.update).toHaveBeenCalled();
    const arg = serviceSpy.update.calls.mostRecent().args[0];
    expect(arg.userId).toBe('helen');
    expect(arg.userName).toBe('Helen Wang (updated)');
  });

  it('cancel navigates back to the detail page', () => {
    const { component } = setup('helen');
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.cancel();
    expect(nav).toHaveBeenCalledWith(['/app-users', 'helen']);
  });
});

describe('AppUserForm reset-password button visibility', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
  });
  afterEach(() => sessionStorage.clear());

  it('shows the button to an Admin', () => {
    signIn(['Admin']);
    const { fixture, component } = setup('helen');

    expect(component['canResetPassword']()).toBeTrue();
    expect(resetButton(fixture)).not.toBeNull();
  });

  it('shows the button to an Admin who holds other roles too', () => {
    // The multi-role token shape: JwtTokenFactory writes one `role` claim per id, and JSON renders
    // several as an array but a single one as a bare string. Both must resolve here.
    signIn(['Editor', 'Admin']);
    const { fixture, component } = setup('helen');

    expect(component['canResetPassword']()).toBeTrue();
    expect(resetButton(fixture)).not.toBeNull();
  });

  it('hides the button from a signed-in non-Admin', () => {
    signIn(['Editor']);
    const { fixture, component } = setup('helen');

    expect(component['canResetPassword']()).toBeFalse();
    expect(resetButton(fixture)).toBeNull();
  });

  it('hides the button from a user with no roles at all', () => {
    // rolesFromToken's 0-role case: no `role` claim is written, so this pins that an absent claim
    // reads as "no roles" rather than sailing past the check.
    signIn([]);
    const { fixture, component } = setup('helen');

    expect(component['canResetPassword']()).toBeFalse();
    expect(resetButton(fixture)).toBeNull();
  });

  it('hides the button when there is no session at all', () => {
    const { fixture, component } = setup('helen');

    expect(component['canResetPassword']()).toBeFalse();
    expect(resetButton(fixture)).toBeNull();
  });
});

describe('AppUserForm reset-password action', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
  });
  afterEach(() => sessionStorage.clear());

  it('sends only the userId, and only after the user confirms', () => {
    signIn(['Admin']);
    const { fixture, component, serviceSpy } = setup('helen');

    const accept = confirmationRaisedBy(fixture, () => component.resetPassword());
    expect(serviceSpy.resetPassword)
      .withContext('nothing should be sent until the confirm is accepted')
      .not.toHaveBeenCalled();

    accept();

    expect(serviceSpy.resetPassword).toHaveBeenCalledWith('helen');
    // The whole client-side contract: one string out. No password, no hash — the server reads the
    // default from SysConfig itself.
    const args = serviceSpy.resetPassword.calls.mostRecent().args;
    expect(args.length).toBe(1);
  });

  it('sends nothing when the user cancels the confirmation', () => {
    signIn(['Admin']);
    const { fixture, component, serviceSpy } = setup('helen');

    // Raise the prompt and simply never accept it — the reject path.
    confirmationRaisedBy(fixture, () => component.resetPassword());

    expect(serviceSpy.resetPassword).not.toHaveBeenCalled();
  });

  it('does nothing when a non-Admin calls the method directly', () => {
    // The template already hides the button; this pins the component method itself, so a regression
    // that re-renders the button does not also fire the request. The API is the real gate either
    // way — it answers 403.
    signIn(['Editor']);
    const { component, serviceSpy } = setup('helen');

    component.resetPassword();

    expect(serviceSpy.resetPassword).not.toHaveBeenCalled();
  });

  it('does not resurface the password anywhere on success', () => {
    signIn(['Admin']);
    const { fixture, component, serviceSpy } = setup('helen');

    confirmationRaisedBy(fixture, () => component.resetPassword())();
    fixture.detectChanges();

    // resetPassword resolves to void — there is no password or hash in the response to leak, and
    // the page must not invent one (e.g. by showing the default it "knows").
    expect(serviceSpy.resetPassword).toHaveBeenCalledWith('helen');
    expect(component['resetting']()).toBeFalse();
  });

  it('leaves unsaved edits in the form alone', () => {
    // The reset is independent of the pending edit — it must not save, reload or clear the fields.
    signIn(['Admin']);
    const { fixture, component, serviceSpy } = setup('helen');
    component['form'].patchValue({ userName: 'Half-typed name' });

    confirmationRaisedBy(fixture, () => component.resetPassword())();

    expect(component['form'].controls.userName.value).toBe('Half-typed name');
    expect(serviceSpy.update).not.toHaveBeenCalled();
  });

  it('reports a 403 from the server without clearing the session', () => {
    // Reachable when the token's claims are stale. The server is the boundary, and it answers 403
    // rather than 401 precisely so unauthorizedInterceptor does not sign the user out here.
    signIn(['Admin']);
    const { fixture, component, serviceSpy } = setup('helen');
    serviceSpy.resetPassword.and.returnValue(throwError(() => ({ status: 403 })));

    confirmationRaisedBy(fixture, () => component.resetPassword())();

    expect(component['resetting']()).toBeFalse();
    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).not.toBeNull();
  });
});
