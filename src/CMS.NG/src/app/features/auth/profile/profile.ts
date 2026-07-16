import { Component, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';

import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { PasswordModule } from 'primeng/password';
import { TagModule } from 'primeng/tag';
import { ToastModule } from 'primeng/toast';
import { MessageService } from 'primeng/api';

import { AuthService } from '@core/services/auth.service';
import { PASSWORD_POLICY_MESSAGE, isPasswordCompliant } from '@core/utils/password-policy.util';

/**
 * A new password must satisfy the shared complexity rule. Empty is left to `Validators.required`,
 * so an untouched box reports "required" rather than lecturing the user about character classes
 * before they have typed anything.
 */
function passwordPolicyValidator(control: AbstractControl): ValidationErrors | null {
  const value: string = control.value ?? '';
  if (!value) return null;

  return isPasswordCompliant(value) ? null : { passwordPolicy: true };
}

/**
 * The two new-password boxes must match. This is a **group**-level validator: a validator on the
 * confirm control alone would only re-run when that control changed, so editing the new-password
 * box after confirming it would leave a stale "matches" verdict behind.
 */
function passwordsMatchValidator(group: AbstractControl): ValidationErrors | null {
  const newPassword: string = group.get('newPassword')?.value ?? '';
  const confirmNewPassword: string = group.get('confirmNewPassword')?.value ?? '';

  // Nothing to compare until both are filled in — otherwise a mismatch is reported while the user
  // is still mid-way through typing the confirmation.
  if (!newPassword || !confirmNewPassword) return null;

  // Exact comparison, matching the server's ordinal one: two passwords that differ only in case or
  // trailing whitespace hash differently, so treating them as equal would set a password the user
  // cannot then log in with.
  return newPassword === confirmNewPassword ? null : { passwordMismatch: true };
}

/**
 * The signed-in user's own profile — UserId and roles to read, UserName to edit, and their password
 * to change.
 *
 * There is no GET behind this page and there does not need to be: the whole of what it displays is
 * already on the client. UserId and UserName come from the stored profile, and roles are decoded
 * from the token's claims (`AuthService.roles`) rather than fetched — the same rule the shell's
 * Admin nav group follows, and the reason `LoginResponse` has no `roles` property.
 *
 * UserId and roles are display-only here *and* on the server: `PUT /api/Auth/profile` takes the
 * user from the JWT and accepts nothing but a name, so the read-only rendering below is a
 * reflection of the endpoint's shape, not the thing enforcing it. The same is true of the password
 * form — `POST /api/Auth/change-password` changes the token's user and no other.
 *
 * The page holds **two independent forms**, not one. They submit to different endpoints and must
 * fail independently: a half-typed password must not block a rename, and nesting them in one
 * `<form>` is invalid HTML besides.
 */
@Component({
  selector: 'app-profile',
  imports: [
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    PasswordModule,
    TagModule,
    ToastModule,
  ],
  providers: [MessageService],
  templateUrl: './profile.html',
  styleUrl: './profile.scss',
})
export class Profile {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly messages = inject(MessageService);

  protected readonly saving = signal(false);
  protected readonly changingPassword = signal(false);

  /** The server's rejection, shown above the password form. Cleared on every new attempt. */
  protected readonly passwordError = signal<string | null>(null);

  protected readonly userId = this.auth.userId;
  protected readonly roles = this.auth.roles;

  /** The rule text, for the hint under the New Password box as well as the failure message. */
  protected readonly policyMessage = PASSWORD_POLICY_MESSAGE;

  protected readonly form = this.fb.group({
    userName: [this.auth.userName(), [Validators.required, Validators.maxLength(200)]],
  });

  protected readonly passwordForm = this.fb.group(
    {
      currentPassword: ['', [Validators.required]],
      // No maxLength: the stored column is a fixed-width SHA-256 hash, so a long password costs
      // nothing, and capping length is the one password rule that only ever weakens passwords.
      newPassword: ['', [Validators.required, passwordPolicyValidator]],
      confirmNewPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatchValidator },
  );

  save(): void {
    // Trimmed before the required check, so a name of only spaces is caught here rather than
    // making a round trip to be refused by the server's identical check.
    const userName = (this.form.controls.userName.value ?? '').trim();
    this.form.controls.userName.setValue(userName);

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.auth.updateProfile({ userName }).subscribe({
      next: (profile) => {
        this.saving.set(false);
        // The service has already re-stored the profile, so the shell header has updated by now.
        this.messages.add({ severity: 'success', summary: '已儲存', detail: profile.userName });
      },
      error: () => {
        this.saving.set(false);
        // A 401 is already handled globally by unauthorizedInterceptor (session cleared, bounced
        // to /login); it rethrows, so this only ever adds a toast on the way out.
        this.messages.add({ severity: 'error', summary: '錯誤', detail: '儲存失敗，請稍後再試' });
      },
    });
  }

  changePassword(): void {
    this.passwordError.set(null);

    if (this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    // Not trimmed, deliberately, unlike userName above: the spaces a user types are part of their
    // password, and the server hashes exactly what arrives.
    const { currentPassword, newPassword, confirmNewPassword } = this.passwordForm.getRawValue();

    this.changingPassword.set(true);
    this.auth
      .changePassword({
        currentPassword: currentPassword!,
        newPassword: newPassword!,
        confirmNewPassword: confirmNewPassword!,
      })
      .subscribe({
        next: () => {
          this.changingPassword.set(false);
          // Clear the boxes: leaving a password sitting in the DOM after a successful change is
          // just an old secret on screen. The session is untouched — the token still works.
          this.passwordForm.reset();
          this.messages.add({
            severity: 'success',
            summary: '密碼已變更',
            detail: '下次登入請使用新密碼',
          });
        },
        error: (error: HttpErrorResponse) => {
          this.changingPassword.set(false);
          // Show what the server said. A wrong current password is a 400 whose body is the reason;
          // it is not a 401, so the session survives a typo (see AuthService.changePassword).
          this.passwordError.set(serverMessage(error) ?? '變更密碼失敗，請稍後再試');
        },
      });
  }

  protected invalid(): boolean {
    const control = this.form.controls.userName;
    return control.invalid && (control.dirty || control.touched);
  }

  /** True once the user has engaged with `name` and it is individually invalid. */
  protected passwordFieldInvalid(name: 'currentPassword' | 'newPassword' | 'confirmNewPassword'): boolean {
    const control = this.passwordForm.controls[name];
    return control.invalid && (control.dirty || control.touched);
  }

  /** The mismatch lives on the group, so it is reported once both boxes have been touched. */
  protected passwordsMismatch(): boolean {
    const { newPassword, confirmNewPassword } = this.passwordForm.controls;
    return (
      this.passwordForm.hasError('passwordMismatch') &&
      (confirmNewPassword.dirty || confirmNewPassword.touched) &&
      newPassword.valid
    );
  }
}

/**
 * The API returns its rejections as a plain-text body. Angular hands that back as a string on
 * `HttpErrorResponse.error` even though the request asked for JSON — it deliberately falls back to
 * raw text when a non-2xx body will not parse — but a network failure puts a `ProgressEvent` there
 * instead, so check before trusting it. Anything else gets the caller's generic fallback rather
 * than `[object Object]` on screen.
 */
function serverMessage(error: HttpErrorResponse): string | null {
  const body: unknown = error?.error;
  return typeof body === 'string' && body.trim() ? body : null;
}
