import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { CourseGroupList } from './course-group-list';
import { CourseGroupService } from '@core/services/course-group.service';
import { CourseGroup } from '@core/models/course-group.model';

describe('CourseGroupList', () => {
  let fixture: ComponentFixture<CourseGroupList>;
  let component: CourseGroupList;
  let serviceSpy: jasmine.SpyObj<CourseGroupService>;

  const courseGroups: CourseGroup[] = [
    { pkid: 1, description: '微軟認證' },
    { pkid: 2, description: 'Adobe 設計' },
  ];

  beforeEach(async () => {
    sessionStorage.clear();
    serviceSpy = jasmine.createSpyObj<CourseGroupService>('CourseGroupService', ['query', 'delete']);
    serviceSpy.query.and.returnValue(of(courseGroups));
    serviceSpy.delete.and.returnValue(of(void 0));

    await TestBed.configureTestingModule({
      imports: [CourseGroupList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: CourseGroupService, useValue: serviceSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CourseGroupList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates and loads course groups on init', () => {
    expect(component).toBeTruthy();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['courseGroups']().length).toBe(2);
  });

  it('renders course group rows in the table', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('微軟認證');
    expect(text).toContain('Adobe 設計');
  });

  it('applyFilter persists filters and reloads', () => {
    component['filter'] = { keyword: '微軟' };
    component.applyFilter();
    expect(sessionStorage.getItem('courseGroup-list-filters')).toContain('微軟');
    expect(serviceSpy.query).toHaveBeenCalledWith({ keyword: '微軟' });
  });

  it('clearFilter resets the filter model', () => {
    component['filter'] = { keyword: 'x' };
    component.clearFilter();
    expect(component['filter'].keyword).toBeNull();
  });

  it('navigates to the detail page on view', () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.view(courseGroups[0]);
    expect(nav).toHaveBeenCalledWith(['/course-groups', 1]);
  });
});
