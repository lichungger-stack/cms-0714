import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { AppRoleDetail } from './app-role-detail';
import { AppRoleService } from '@core/services/app-role.service';
import { AppRole, AppUserLookup } from '@core/models/app-role.model';

describe('AppRoleDetail', () => {
  let fixture: ComponentFixture<AppRoleDetail>;
  let component: AppRoleDetail;
  let serviceSpy: jasmine.SpyObj<AppRoleService>;

  const role: AppRole = {
    pkid: 1,
    roleId: 'Admin',
    roleName: 'Administrator',
    permissionLevel: 1,
    description: '系統管理員',
    userCount: 2,
    userIds: ['helen', 'miles'],
  };

  const users: AppUserLookup[] = [
    { userId: 'helen', userName: 'helen', label: 'helen (helen)' },
    { userId: 'miles', userName: 'Miles Sun', label: 'Miles Sun (miles)' },
  ];

  beforeEach(async () => {
    serviceSpy = jasmine.createSpyObj<AppRoleService>('AppRoleService', ['getById', 'getAppUsers']);
    serviceSpy.getById.and.returnValue(of(role));
    serviceSpy.getAppUsers.and.returnValue(of(users));

    await TestBed.configureTestingModule({
      imports: [AppRoleDetail],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: AppRoleService, useValue: serviceSpy },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: () => 'Admin' } } },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AppRoleDetail);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads the role by id', () => {
    expect(serviceSpy.getById).toHaveBeenCalledWith('Admin');
    expect(component['role']()?.roleName).toBe('Administrator');
  });

  it('resolves user ids to display labels', () => {
    expect(component['userLabels']()).toEqual(['helen (helen)', 'Miles Sun (miles)']);
  });

  it('renders the role details', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Administrator');
    expect(text).toContain('系統管理員');
  });
});
