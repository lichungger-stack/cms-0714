import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { ToastModule } from 'primeng/toast';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { MessageService, ConfirmationService } from 'primeng/api';

import { AppUserService } from '@core/services/app-user.service';
import { ADMIN_ROLE, AuthService } from '@core/services/auth.service';
import { AppUser } from '@core/models/app-user.model';

@Component({
  selector: 'app-app-user-detail',
  imports: [CommonModule, ButtonModule, TagModule, ToastModule, ConfirmDialogModule],
  providers: [MessageService, ConfirmationService],
  templateUrl: './app-user-detail.html',
  styleUrl: './app-user-detail.scss',
})
export class AppUserDetail implements OnInit {
  private readonly service = inject(AppUserService);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirm = inject(ConfirmationService);

  protected readonly user = signal<AppUser | null>(null);
  protected readonly roleLabels = signal<string[]>([]);
  protected readonly loading = signal(true);

  /**
   * Whether to offer the reset-password button — the same Admin check the edit form makes, and for
   * the same reason: the API answers 403 to a non-Admin, so showing the button to one only promises
   * something the server will refuse. Menu visibility, not a boundary.
   */
  protected readonly canResetPassword = computed(() => this.auth.hasRole(ADMIN_ROLE));

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id')!;
    forkJoin({
      user: this.service.getById(id),
      roles: this.service.getAppRoles(),
    }).subscribe({
      next: ({ user, roles }) => {
        this.user.set(user);
        const byId = new Map(roles.map((r) => [r.roleId, r.label]));
        this.roleLabels.set(user.roleIds.map((rid) => byId.get(rid) ?? rid));
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  edit(): void {
    const user = this.user();
    if (user) this.router.navigate(['/app-users', user.userId, 'edit']);
  }

  resetPassword(): void {
    const user = this.user();
    // Belt-and-braces against a template regression re-showing the button to a non-Admin; the
    // server refuses them regardless.
    if (!user || !this.canResetPassword()) return;

    this.confirm.confirm({
      message: `確定要將「${user.userName}」的密碼重設為系統預設密碼？`,
      header: '重設密碼',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: '重設',
      rejectLabel: '取消',
      accept: () => {
        this.service.resetPassword(user.userId).subscribe({
          next: () =>
            this.messages.add({ severity: 'success', summary: '已重設密碼', detail: user.userId }),
          error: (err) => {
            // 403 is the server's role check refusing a non-Admin — reachable if the button was
            // rendered from a stale token, since the claim this component reads is not verified.
            const detail =
              err?.status === 403 ? '權限不足，僅系統管理員可重設密碼' : '重設失敗，請稍後再試';
            this.messages.add({ severity: 'error', summary: '重設失敗', detail });
          },
        });
      },
    });
  }

  back(): void {
    this.router.navigate(['/app-users']);
  }
}
