import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { PartnerForm } from './partner-form';
import { PartnerService } from '@core/services/partner.service';
import { Partner } from '@core/models/partner.model';

const existing: Partner = {
  pkid: 2,
  name: 'Adobe',
  appKey: 'ADBE',
  nameOnPartnerMenu: 'Adobe 課程',
  nameOnCourseDetailPage: 'Adobe',
  displayOrder: 2,
  imageFilename: null,
};

function setup(routeId: string | null) {
  const serviceSpy = jasmine.createSpyObj<PartnerService>('PartnerService', [
    'getById',
    'create',
    'update',
  ]);
  serviceSpy.getById.and.returnValue(of(existing));
  serviceSpy.create.and.returnValue(of(existing));
  serviceSpy.update.and.returnValue(of(existing));

  TestBed.configureTestingModule({
    imports: [PartnerForm],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: PartnerService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => routeId } } },
      },
    ],
  });

  const fixture: ComponentFixture<PartnerForm> = TestBed.createComponent(PartnerForm);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('PartnerForm (add mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('starts in add mode with an empty required form', () => {
    const { component } = setup(null);
    expect(component['isEdit']()).toBeFalse();
    expect(component['form'].invalid).toBeTrue();
  });

  it('does not save when the form is invalid', () => {
    const { component, serviceSpy } = setup(null);
    component.save(); // required fields empty
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('creates a partner on valid save (pkid sent as 0)', () => {
    const { component, serviceSpy } = setup(null);
    component['form'].patchValue({
      name: '微軟',
      appKey: 'MS',
      nameOnPartnerMenu: '微軟認證課程',
      nameOnCourseDetailPage: '微軟',
      displayOrder: 1,
    });
    component.save();
    expect(serviceSpy.create).toHaveBeenCalled();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(0);
    expect(arg.name).toBe('微軟');
  });
});

describe('PartnerForm (edit mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('loads the partner and populates the form', () => {
    const { component, serviceSpy } = setup('2');
    expect(serviceSpy.getById).toHaveBeenCalledWith(2);
    expect(component['isEdit']()).toBeTrue();
    expect(component['pkid']).toBe(2);
    expect(component['form'].controls.name.value).toBe('Adobe');
  });

  it('updates the partner on save (pkid preserved from the route)', () => {
    const { component, serviceSpy } = setup('2');
    component['form'].patchValue({ name: 'Adobe（更新）' });
    component.save();
    expect(serviceSpy.update).toHaveBeenCalled();
    const arg = serviceSpy.update.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(2);
    expect(arg.name).toBe('Adobe（更新）');
  });

  it('cancel navigates back to the detail page', () => {
    const { component } = setup('2');
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.cancel();
    expect(nav).toHaveBeenCalledWith(['/partners', 2]);
  });
});
