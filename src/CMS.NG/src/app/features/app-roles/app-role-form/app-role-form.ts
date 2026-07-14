import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { InputNumberModule } from 'primeng/inputnumber';
import { MultiSelectModule } from 'primeng/multiselect';
import { ToastModule } from 'primeng/toast';
import { MessageService } from 'primeng/api';

import { AppRoleService } from '@core/services/app-role.service';
import { AppRoleRequest, AppUserLookup } from '@core/models/app-role.model';

@Component({
  selector: 'app-app-role-form',
  imports: [
    CommonModule,
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    InputNumberModule,
    MultiSelectModule,
    ToastModule,
  ],
  providers: [MessageService],
  templateUrl: './app-role-form.html',
  styleUrl: './app-role-form.scss',
})
export class AppRoleForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(AppRoleService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  protected readonly isEdit = signal(false);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly users = signal<AppUserLookup[]>([]);

  private roleId: string | null = null;

  protected readonly form = this.fb.group({
    roleId: ['', [Validators.required, Validators.maxLength(200)]],
    roleName: ['', [Validators.required, Validators.maxLength(200)]],
    permissionLevel: [100 as number, [Validators.required]],
    description: [null as string | null, [Validators.maxLength(400)]],
    userIds: [[] as string[]],
  });

  ngOnInit(): void {
    this.roleId = this.route.snapshot.paramMap.get('id');
    this.isEdit.set(this.roleId != null);

    forkJoin({
      users: this.service.getAppUsers(),
      role: this.roleId ? this.service.getById(this.roleId) : of(null),
    }).subscribe({
      next: ({ users, role }) => {
        this.users.set(users);
        if (role) {
          this.form.patchValue({
            roleId: role.roleId,
            roleName: role.roleName,
            permissionLevel: role.permissionLevel,
            description: role.description,
            userIds: role.userIds,
          });
          // RoleId is the primary key — immutable in edit mode.
          this.form.controls.roleId.disable();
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

    // getRawValue() includes the disabled roleId control (edit mode).
    const raw = this.form.getRawValue();
    const request: AppRoleRequest = {
      roleId: raw.roleId!,
      roleName: raw.roleName!,
      permissionLevel: raw.permissionLevel!,
      description: raw.description ?? null,
      userIds: raw.userIds ?? [],
    };

    this.saving.set(true);
    const op$ = this.isEdit() ? this.service.update(request) : this.service.create(request);
    op$.subscribe({
      next: () => {
        this.messages.add({ severity: 'success', summary: '已儲存', detail: request.roleId });
        this.router.navigate(['/app-roles', request.roleId]);
      },
      error: (err) => {
        this.saving.set(false);
        const detail =
          err?.status === 409 ? '角色代碼已存在' : '儲存失敗，請稍後再試';
        this.messages.add({ severity: 'error', summary: '錯誤', detail });
      },
    });
  }

  cancel(): void {
    if (this.isEdit() && this.roleId) {
      this.router.navigate(['/app-roles', this.roleId]);
    } else {
      this.router.navigate(['/app-roles']);
    }
  }

  protected invalid(control: string): boolean {
    const c = this.form.get(control);
    return !!c && c.invalid && (c.dirty || c.touched);
  }
}
