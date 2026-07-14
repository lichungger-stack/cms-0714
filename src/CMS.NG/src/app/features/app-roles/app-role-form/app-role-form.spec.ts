import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { AppRoleForm } from './app-role-form';
import { AppRoleService } from '@core/services/app-role.service';
import { AppRole, AppUserLookup } from '@core/models/app-role.model';

const users: AppUserLookup[] = [
  { userId: 'helen', userName: 'helen', label: 'helen (helen)' },
  { userId: 'miles', userName: 'Miles Sun', label: 'Miles Sun (miles)' },
];

const existing: AppRole = {
  pkid: 1,
  roleId: 'Admin',
  roleName: 'Administrator',
  permissionLevel: 1,
  description: '系統管理員',
  userCount: 2,
  userIds: ['helen'],
};

function setup(routeId: string | null) {
  const serviceSpy = jasmine.createSpyObj<AppRoleService>('AppRoleService', [
    'getAppUsers',
    'getById',
    'create',
    'update',
  ]);
  serviceSpy.getAppUsers.and.returnValue(of(users));
  serviceSpy.getById.and.returnValue(of(existing));
  serviceSpy.create.and.returnValue(of(existing));
  serviceSpy.update.and.returnValue(of(existing));

  TestBed.configureTestingModule({
    imports: [AppRoleForm],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: AppRoleService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => routeId } } },
      },
    ],
  });

  const fixture: ComponentFixture<AppRoleForm> = TestBed.createComponent(AppRoleForm);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('AppRoleForm (add mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('starts in add mode with default permission level 100', () => {
    const { component } = setup(null);
    expect(component['isEdit']()).toBeFalse();
    expect(component['form'].controls.permissionLevel.value).toBe(100);
    expect(component['form'].controls.roleId.enabled).toBeTrue();
  });

  it('does not save when the form is invalid', () => {
    const { component, serviceSpy } = setup(null);
    component.save(); // roleId & roleName empty
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('creates a role on valid save', () => {
    const { component, serviceSpy } = setup(null);
    component['form'].patchValue({ roleId: 'Editor', roleName: 'Editor', permissionLevel: 50 });
    component.save();
    expect(serviceSpy.create).toHaveBeenCalled();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.roleId).toBe('Editor');
  });
});

describe('AppRoleForm (edit mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('loads the role and disables the roleId control', () => {
    const { component, serviceSpy } = setup('Admin');
    expect(serviceSpy.getById).toHaveBeenCalledWith('Admin');
    expect(component['isEdit']()).toBeTrue();
    expect(component['form'].controls.roleId.disabled).toBeTrue();
    expect(component['form'].controls.roleName.value).toBe('Administrator');
  });

  it('updates the role on save (roleId preserved via getRawValue)', () => {
    const { component, serviceSpy } = setup('Admin');
    component['form'].patchValue({ roleName: 'Administrator (updated)' });
    component.save();
    expect(serviceSpy.update).toHaveBeenCalled();
    const arg = serviceSpy.update.calls.mostRecent().args[0];
    expect(arg.roleId).toBe('Admin');
    expect(arg.roleName).toBe('Administrator (updated)');
  });

  it('cancel navigates back to the detail page', () => {
    const { component } = setup('Admin');
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.cancel();
    expect(nav).toHaveBeenCalledWith(['/app-roles', 'Admin']);
  });
});
