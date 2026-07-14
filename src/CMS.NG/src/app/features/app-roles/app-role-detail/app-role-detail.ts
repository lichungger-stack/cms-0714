import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';

import { AppRoleService } from '@core/services/app-role.service';
import { AppRole } from '@core/models/app-role.model';

@Component({
  selector: 'app-app-role-detail',
  imports: [CommonModule, ButtonModule, TagModule],
  templateUrl: './app-role-detail.html',
  styleUrl: './app-role-detail.scss',
})
export class AppRoleDetail implements OnInit {
  private readonly service = inject(AppRoleService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly role = signal<AppRole | null>(null);
  protected readonly userLabels = signal<string[]>([]);
  protected readonly loading = signal(true);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id')!;
    forkJoin({
      role: this.service.getById(id),
      users: this.service.getAppUsers(),
    }).subscribe({
      next: ({ role, users }) => {
        this.role.set(role);
        const byId = new Map(users.map((u) => [u.userId, u.label]));
        this.userLabels.set(role.userIds.map((uid) => byId.get(uid) ?? uid));
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  edit(): void {
    const role = this.role();
    if (role) this.router.navigate(['/app-roles', role.roleId, 'edit']);
  }

  back(): void {
    this.router.navigate(['/app-roles']);
  }
}
