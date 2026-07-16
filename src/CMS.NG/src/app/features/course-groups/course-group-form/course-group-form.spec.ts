import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { CourseGroupForm } from './course-group-form';
import { CourseGroupService } from '@core/services/course-group.service';
import { CourseGroup } from '@core/models/course-group.model';

const existing: CourseGroup = { pkid: 2, description: 'Adobe 設計' };

function setup(routeId: string | null) {
  const serviceSpy = jasmine.createSpyObj<CourseGroupService>('CourseGroupService', [
    'getById',
    'create',
    'update',
  ]);
  serviceSpy.getById.and.returnValue(of(existing));
  serviceSpy.create.and.returnValue(of(existing));
  serviceSpy.update.and.returnValue(of(existing));

  TestBed.configureTestingModule({
    imports: [CourseGroupForm],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: CourseGroupService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => routeId } } },
      },
    ],
  });

  const fixture: ComponentFixture<CourseGroupForm> = TestBed.createComponent(CourseGroupForm);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('CourseGroupForm (add mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('starts in add mode with an empty required form', () => {
    const { component } = setup(null);
    expect(component['isEdit']()).toBeFalse();
    expect(component['form'].invalid).toBeTrue();
  });

  it('does not save when the form is invalid', () => {
    const { component, serviceSpy } = setup(null);
    component.save(); // required field empty
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('creates a course group on valid save (pkid sent as 0)', () => {
    const { component, serviceSpy } = setup(null);
    component['form'].patchValue({ description: '微軟認證' });
    component.save();
    expect(serviceSpy.create).toHaveBeenCalled();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(0);
    expect(arg.description).toBe('微軟認證');
  });
});

describe('CourseGroupForm (edit mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('loads the course group and populates the form', () => {
    const { component, serviceSpy } = setup('2');
    expect(serviceSpy.getById).toHaveBeenCalledWith(2);
    expect(component['isEdit']()).toBeTrue();
    expect(component['pkid']).toBe(2);
    expect(component['form'].controls.description.value).toBe('Adobe 設計');
  });

  it('updates the course group on save (pkid preserved from the route)', () => {
    const { component, serviceSpy } = setup('2');
    component['form'].patchValue({ description: 'Adobe 設計（更新）' });
    component.save();
    expect(serviceSpy.update).toHaveBeenCalled();
    const arg = serviceSpy.update.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(2);
    expect(arg.description).toBe('Adobe 設計（更新）');
  });

  it('cancel navigates back to the detail page', () => {
    const { component } = setup('2');
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.cancel();
    expect(nav).toHaveBeenCalledWith(['/course-groups', 2]);
  });
});
