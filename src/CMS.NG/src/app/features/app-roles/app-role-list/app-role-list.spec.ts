import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { AppRoleList } from './app-role-list';
import { AppRoleService } from '@core/services/app-role.service';
import { AppRole } from '@core/models/app-role.model';

describe('AppRoleList', () => {
  let fixture: ComponentFixture<AppRoleList>;
  let component: AppRoleList;
  let serviceSpy: jasmine.SpyObj<AppRoleService>;

  const roles: AppRole[] = [
    { pkid: 1, roleId: 'Admin', roleName: 'Administrator', permissionLevel: 1, description: '系統管理員', userCount: 3, userIds: [] },
    { pkid: 2, roleId: 'User', roleName: 'User', permissionLevel: 100, description: '一般使用者', userCount: 9, userIds: [] },
  ];

  beforeEach(async () => {
    sessionStorage.clear();
    serviceSpy = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['query', 'delete']);
    serviceSpy.query.and.returnValue(of(roles));
    serviceSpy.delete.and.returnValue(of(void 0));

    await TestBed.configureTestingModule({
      imports: [AppRoleList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: AppRoleService, useValue: serviceSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AppRoleList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates and loads roles on init', () => {
    expect(component).toBeTruthy();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['roles']().length).toBe(2);
  });

  it('renders role rows in the table', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Administrator');
    expect(text).toContain('一般使用者');
  });

  it('applyFilter persists filters and reloads', () => {
    component['filter'] = { keyword: 'admin', permissionLevel: 1 };
    component.applyFilter();
    expect(sessionStorage.getItem('app-role-list-filters')).toContain('admin');
    expect(serviceSpy.query).toHaveBeenCalledWith({ keyword: 'admin', permissionLevel: 1 });
  });

  it('clearFilter resets the filter model', () => {
    component['filter'] = { keyword: 'x', permissionLevel: 5 };
    component.clearFilter();
    expect(component['filter'].keyword).toBeNull();
    expect(component['filter'].permissionLevel).toBeNull();
  });

  it('navigates to the detail page on view', () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.view(roles[0]);
    expect(nav).toHaveBeenCalledWith(['/app-roles', 'Admin']);
  });
});
