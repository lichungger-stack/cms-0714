import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';

import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { PasswordModule } from 'primeng/password';

import { AuthService } from '@core/services/auth.service';

/** Where a user lands after signing in with no particular page in mind. */
const DEFAULT_LANDING = '/app-roles';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule, PasswordModule],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.group({
    userId: ['', [Validators.required]],
    password: ['', [Validators.required]],
  });

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { userId, password } = this.form.getRawValue();
    this.submitting.set(true);
    this.error.set(null);

    this.auth.login({ userId: userId!, password: password! }).subscribe({
      next: () => this.router.navigateByUrl(this.returnUrl()),
      error: (err: unknown) => {
        this.submitting.set(false);
        // The API answers one generic 401 for wrong password / unknown user / deactivated account,
        // by design — so there is nothing more specific to say here.
        this.error.set(
          (err as { status?: number })?.status === 401
            ? '登入失敗：帳號或密碼錯誤'
            : '登入失敗，請稍後再試',
        );
      },
    });
  }

  /** The page the guard bounced the user off, or the default landing route. */
  private returnUrl(): string {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    // Only same-app paths: an absolute URL here would turn the login page into an open redirect.
    return returnUrl?.startsWith('/') && !returnUrl.startsWith('//') ? returnUrl : DEFAULT_LANDING;
  }
}
