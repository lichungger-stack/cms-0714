import { Component, computed, inject, signal } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive, Router } from '@angular/router';
import { ADMIN_ROLE, AuthService } from '@core/services/auth.service';

// ADMIN_ROLE moved to auth.service.ts — the Admin-only reset-password button on the AppUser pages
// needs it too, and importing it from here would pull this component into those lazy bundles.
// Re-exported so existing importers of `@core/layout/shell/shell` keep working.
export { ADMIN_ROLE };

interface NavItem {
  label: string;
  icon: string;
  route?: string;
}

interface NavGroup {
  label: string;
  icon: string;
  items: NavItem[];
  expanded?: boolean;
  /** Group is shown only to users holding this role. Undefined = visible to everyone. */
  requiresRole?: string;
}

/**
 * The signed-in app chrome: sidebar, header, and the outlet every authenticated route renders
 * into. It exists as a component (rather than living in `App`) so the login page can be routed
 * as its sibling and render with no chrome at all.
 */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly collapsed = signal(false);
  protected readonly userName = this.auth.userName;

  // Sidebar groups. 首頁管理 Home / 課程管理 Course / 系統管理 Admin are wired to real routes;
  // the empty groups mirror the reference layout as placeholders.
  private readonly allGroups = signal<NavGroup[]>([
    {
      label: '首頁管理 Home',
      icon: 'pi pi-home',
      items: [
        {
          label: '上稿作業 FeaturedPromoItem',
          icon: 'pi pi-calendar',
          route: '/featured-promo-items',
        },
      ],
    },
    {
      label: '課程管理 Course',
      icon: 'pi pi-folder',
      items: [
        { label: '課程 Course', icon: 'pi pi-book', route: '/courses' },
        { label: '合作廠商 Partner', icon: 'pi pi-building', route: '/partners' },
        { label: '課程群組 CourseGroup', icon: 'pi pi-sitemap', route: '/course-groups' },
      ],
    },
    { label: '說明會 Seminar', icon: 'pi pi-comments', items: [] },
    { label: '活動管理 Promotion', icon: 'pi pi-megaphone', items: [] },
    { label: '線上報名 Forms', icon: 'pi pi-file-edit', items: [] },
    { label: '網站資訊 WebInfo', icon: 'pi pi-globe', items: [] },
    { label: '考試中心 TestingCenter', icon: 'pi pi-check-circle', items: [] },
    {
      label: '系統管理 Admin',
      icon: 'pi pi-shield',
      expanded: true,
      requiresRole: ADMIN_ROLE,
      items: [
        { label: '角色 AppRole', icon: 'pi pi-id-card', route: '/app-roles' },
        { label: '使用者 AppUser', icon: 'pi pi-user', route: '/app-users' },
        { label: '發布狀態 PublishStatus', icon: 'pi pi-flag', route: '/publish-statuses' },
      ],
    },
  ]);

  /**
   * Menu visibility only. The admin *routes* stay reachable by URL and the API only requires
   * authentication for them, so this hides the entry — it does not restrict access.
   */
  protected readonly groups = computed(() =>
    this.allGroups().filter((g) => !g.requiresRole || this.auth.hasRole(g.requiresRole)),
  );

  toggleCollapsed(): void {
    this.collapsed.update((c) => !c);
  }

  toggleGroup(group: NavGroup): void {
    group.expanded = !group.expanded;
  }

  logout(): void {
    this.auth.clearSession();
    this.router.navigate(['/login']);
  }
}
