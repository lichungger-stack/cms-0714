import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { MultiSelectModule } from 'primeng/multiselect';
import { ToastModule } from 'primeng/toast';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { MessageService, ConfirmationService } from 'primeng/api';

import { AppUserService } from '@core/services/app-user.service';
import { ADMIN_ROLE, AuthService } from '@core/services/auth.service';
import { AppUserRequest, AppRoleLookup } from '@core/models/app-user.model';

@Component({
  selector: 'app-app-user-form',
  imports: [
    CommonModule,
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    ToggleSwitchModule,
    MultiSelectModule,
    ToastModule,
    ConfirmDialogModule,
  ],
  providers: [MessageService, ConfirmationService],
  templateUrl: './app-user-form.html',
  styleUrl: './app-user-form.scss',
})
export class AppUserForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(AppUserService);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirm = inject(ConfirmationService);

  protected readonly isEdit = signal(false);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly resetting = signal(false);
  protected readonly roles = signal<AppRoleLookup[]>([]);

  /**
   * Whether to offer the reset-password button. Menu visibility only — the API carries
   * `[Authorize(Roles = "Admin")]` and answers 403 to anyone else regardless of what renders here,
   * so this hides a button rather than restricting anything.
   *
   * Add mode is excluded because there is no saved user to reset yet: a new user's password is
   * already set to the system default on create.
   */
  protected readonly canResetPassword = computed(
    () => this.isEdit() && this.auth.hasRole(ADMIN_ROLE),
  );

  private userId: string | null = null;

  protected readonly form = this.fb.group({
    userId: ['', [Validators.required, Validators.maxLength(200)]],
    userName: ['', [Validators.required, Validators.maxLength(200)]],
    isActive: [true],
    roleIds: [[] as string[]],
  });

  ngOnInit(): void {
    this.userId = this.route.snapshot.paramMap.get('id');
    this.isEdit.set(this.userId != null);

    forkJoin({
      roles: this.service.getAppRoles(),
      user: this.userId ? this.service.getById(this.userId) : of(null),
    }).subscribe({
      next: ({ roles, user }) => {
        this.roles.set(roles);
        if (user) {
          this.form.patchValue({
            userId: user.userId,
            userName: user.userName,
            isActive: user.isActive,
            roleIds: user.roleIds,
          });
          // UserId is the primary key — immutable in edit mode.
          this.form.controls.userId.disable();
        }
        this.loading.set(false);
      },
      error: () => {
        this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得資料' });
        this.loading.set(false);
      },
    });
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    // getRawValue() includes the disabled userId control (edit mode).
    const raw = this.form.getRawValue();
    const request: AppUserRequest = {
      userId: raw.userId!,
      userName: raw.userName!,
      isActive: raw.isActive ?? true,
      roleIds: raw.roleIds ?? [],
    };

    this.saving.set(true);
    const op$ = this.isEdit() ? this.service.update(request) : this.service.create(request);
    op$.subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '已儲存', detail: request.userId });
        this.router.navigate(['/app-users', request.userId]);
      },
      error: (err) => {
        this.saving.set(false);
        const detail = err?.status === 409 ? '使用者代碼已存在' : '儲存失敗，請稍後再試';
        this.messages.add({ severity: 'error', summary: '錯誤', detail });
      },
    });
  }

  /**
   * Resets the edited user's password back to the system default, after confirming.
   *
   * Only the UserId goes out and only a status comes back: the default password is read from
   * SysConfig server-side at reset time, and no password or hash crosses the wire in either
   * direction. Nothing about the form is saved or reloaded — the reset is independent of the
   * pending edits, so unsaved changes in the fields are left exactly as the user left them.
   */
  resetPassword(): void {
    // Belt-and-braces against a template regression re-showing the button: without a saved user
    // there is nothing to reset, and the server would refuse a non-Admin anyway.
    if (!this.canResetPassword() || !this.userId) return;

    const userId = this.userId;
    const userName = this.form.getRawValue().userName || userId;

    this.confirm.confirm({
      message: `確定要將「${userName}」的密碼重設為系統預設密碼？`,
      header: '重設密碼',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: '重設',
      rejectLabel: '取消',
      accept: () => {
        this.resetting.set(true);
        this.service.resetPassword(userId).subscribe({
          next: () => {
            this.resetting.set(false);
            this.messages.add({ severity: 'success', summary: '已重設密碼', detail: userId });
          },
          error: (err) => {
            this.resetting.set(false);
            // 403 is the server's role check refusing a non-Admin — reachable if the button was
            // rendered from a stale token, since the claim this component reads is not verified.
            const detail =
              err?.status === 403
                ? '權限不足，僅系統管理員可重設密碼'
                : err?.status === 404
                  ? '查無此使用者'
                  : '重設失敗，請稍後再試';
            this.messages.add({ severity: 'error', summary: '重設失敗', detail });
          },
        });
      },
    });
  }

  cancel(): void {
    if (this.isEdit() && this.userId) {
      this.router.navigate(['/app-users', this.userId]);
    } else {
      this.router.navigate(['/app-users']);
    }
  }

  protected invalid(control: string): boolean {
    const c = this.form.get(control);
    return !!c && c.invalid && (c.dirty || c.touched);
  }
}
