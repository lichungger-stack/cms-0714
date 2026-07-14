import { Component, signal } from '@angular/core';
import { RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';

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
}

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly collapsed = signal(false);

  // Sidebar groups. Only 系統管理 Admin is wired to real routes for this first feature;
  // the rest mirror the reference layout as placeholders.
  protected readonly groups = signal<NavGroup[]>([
    { label: '首頁管理 Home', icon: 'pi pi-home', items: [] },
    { label: '課程管理 Course', icon: 'pi pi-folder', items: [] },
    { label: '說明會 Seminar', icon: 'pi pi-comments', items: [] },
    { label: '活動管理 Promotion', icon: 'pi pi-megaphone', items: [] },
    { label: '線上報名 Forms', icon: 'pi pi-file-edit', items: [] },
    { label: '網站資訊 WebInfo', icon: 'pi pi-globe', items: [] },
    { label: '考試中心 TestingCenter', icon: 'pi pi-check-circle', items: [] },
    {
      label: '系統管理 Admin',
      icon: 'pi pi-shield',
      expanded: true,
      items: [
        { label: '角色 AppRole', icon: 'pi pi-id-card', route: '/app-roles' },
        { label: '使用者 AppUser', icon: 'pi pi-user', route: '/app-users' },
      ],
    },
  ]);

  toggleCollapsed(): void {
    this.collapsed.update((c) => !c);
  }

  toggleGroup(group: NavGroup): void {
    group.expanded = !group.expanded;
  }
}
