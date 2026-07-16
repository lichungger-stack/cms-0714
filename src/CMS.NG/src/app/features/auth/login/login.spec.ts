import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute, convertToParamMap } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Login } from './login';
import { AUTH_PROFILE_KEY, LOGIN_URL } from '@core/services/auth.service';
import { fakeJwtWithRoles } from '@core/testing/fake-jwt';

describe('Login', () => {
  let httpMock: HttpTestingController;
  let router: Router;

  const profile = {
    userId: 'helen',
    userName: '王小明',
    accessToken: fakeJwtWithRoles(['Admin']),
  };

  /** Builds the component with `returnUrl` present or absent in the query string. */
  function configure(returnUrl?: string): void {
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              queryParamMap: convertToParamMap(returnUrl ? { returnUrl } : {}),
            },
          },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  }

  /** Fills in the form and submits, returning the rendered element. */
  function submit(fixture: ReturnType<typeof TestBed.createComponent<Login>>, userId = 'helen', password = 'pw'): void {
    const form = (fixture.componentInstance as unknown as { form: { setValue: (v: unknown) => void } }).form;
    form.setValue({ userId, password });
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector('form')!.dispatchEvent(new Event('submit'));
  }

  beforeEach(() => sessionStorage.clear());

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('posts the credentials and stores the profile in session storage', () => {
    configure();
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();

    submit(fixture);

    const req = httpMock.expectOne(LOGIN_URL);
    expect(req.request.body).toEqual({ userId: 'helen', password: 'pw' });
    req.flush(profile);

    expect(JSON.parse(sessionStorage.getItem(AUTH_PROFILE_KEY)!)).toEqual(profile);
  });

  it('lands on the default route after a cold login', () => {
    configure();
    const navigate = spyOn(router, 'navigateByUrl');
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();

    submit(fixture);
    httpMock.expectOne(LOGIN_URL).flush(profile);

    expect(navigate).toHaveBeenCalledWith('/app-roles');
  });

  it('replays the returnUrl the guard recorded', () => {
    configure('/courses/42/edit');
    const navigate = spyOn(router, 'navigateByUrl');
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();

    submit(fixture);
    httpMock.expectOne(LOGIN_URL).flush(profile);

    expect(navigate).toHaveBeenCalledWith('/courses/42/edit');
  });

  it('ignores an absolute returnUrl rather than redirecting off-site', () => {
    configure('https://evil.example.com/phish');
    const navigate = spyOn(router, 'navigateByUrl');
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();

    submit(fixture);
    httpMock.expectOne(LOGIN_URL).flush(profile);

    expect(navigate).toHaveBeenCalledWith('/app-roles');
  });

  it('shows a generic message on a 401 and stays put', () => {
    configure();
    const navigate = spyOn(router, 'navigateByUrl');
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();

    submit(fixture, 'helen', 'wrong');
    httpMock.expectOne(LOGIN_URL).flush('Invalid credentials.', {
      status: 401,
      statusText: 'Unauthorized',
    });
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('帳號或密碼錯誤');
    expect(navigate).not.toHaveBeenCalled();
    expect(sessionStorage.getItem(AUTH_PROFILE_KEY)).toBeNull();
  });

  it('does not post an empty form', () => {
    configure();
    const fixture = TestBed.createComponent(Login);
    fixture.detectChanges();

    (fixture.nativeElement as HTMLElement).querySelector('form')!.dispatchEvent(new Event('submit'));

    // httpMock.verify() in afterEach asserts nothing went out.
    httpMock.expectNone(LOGIN_URL);
  });
});
