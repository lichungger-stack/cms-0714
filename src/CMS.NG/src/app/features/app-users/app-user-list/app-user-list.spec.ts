import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { AppUserList } from './app-user-list';
import { AppUserService } from '@core/services/app-user.service';
import { AppUser } from '@core/models/app-user.model';

describe('AppUserList', () => {
  let fixture: ComponentFixture<AppUserList>;
  let component: AppUserList;
  let serviceSpy: jasmine.SpyObj<AppUserService>;

  const list: AppUser[] = [
    { pkid: 1, userId: 'helen', userName: 'Helen Wang', isActive: true, passwordUpdatedTime: null, roleCount: 2, roleIds: [] },
    { pkid: 2, userId: 'miles', userName: 'Miles Sun', isActive: false, passwordUpdatedTime: null, roleCount: 0, roleIds: [] },
  ];

  beforeEach(async () => {
    sessionStorage.clear();
    serviceSpy = jasmine.createSpyObj<AppUserService>('AppUserService', ['query', 'delete']);
    serviceSpy.query.and.returnValue(of(list));
    serviceSpy.delete.and.returnValue(of(void 0));

    await TestBed.configureTestingModule({
      imports: [AppUserList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: AppUserService, useValue: serviceSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AppUserList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates and loads users on init', () => {
    expect(component).toBeTruthy();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['users']().length).toBe(2);
  });

  it('renders user rows in the table', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Helen Wang');
    expect(text).toContain('Miles Sun');
  });

  it('applyFilter persists filters and reloads', () => {
    component['filter'] = { keyword: 'helen', isActive: true };
    component.applyFilter();
    expect(sessionStorage.getItem('app-user-list-filters')).toContain('helen');
    expect(serviceSpy.query).toHaveBeenCalledWith({ keyword: 'helen', isActive: true });
  });

  it('clearFilter resets the filter model', () => {
    component['filter'] = { keyword: 'x', isActive: false };
    component.clearFilter();
    expect(component['filter'].keyword).toBeNull();
    expect(component['filter'].isActive).toBeNull();
  });

  it('navigates to the detail page on view', () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.view(list[0]);
    expect(nav).toHaveBeenCalledWith(['/app-users', 'helen']);
  });
});
