import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { PublishStatusForm } from './publish-status-form';
import { PublishStatusService } from '@core/services/publish-status.service';
import { PublishStatus } from '@core/models/publish-status.model';

const existing: PublishStatus = {
  pkid: 2,
  description: '已發布',
  isDraft: false,
  isPublished: true,
  isDiscontinued: false,
};

function setup(routeId: string | null) {
  const serviceSpy = jasmine.createSpyObj<PublishStatusService>('PublishStatusService', [
    'getById',
    'create',
    'update',
  ]);
  serviceSpy.getById.and.returnValue(of(existing));
  serviceSpy.create.and.returnValue(of(existing));
  serviceSpy.update.and.returnValue(of(existing));

  TestBed.configureTestingModule({
    imports: [PublishStatusForm],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: PublishStatusService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => routeId } } },
      },
    ],
  });

  const fixture: ComponentFixture<PublishStatusForm> = TestBed.createComponent(PublishStatusForm);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('PublishStatusForm (add mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('starts in add mode with pkid enabled', () => {
    const { component } = setup(null);
    expect(component['isEdit']()).toBeFalse();
    expect(component['form'].controls.pkid.enabled).toBeTrue();
  });

  it('does not save when the form is invalid', () => {
    const { component, serviceSpy } = setup(null);
    component.save(); // pkid & description empty
    expect(serviceSpy.create).not.toHaveBeenCalled();
  });

  it('creates a status on valid save', () => {
    const { component, serviceSpy } = setup(null);
    component['form'].patchValue({ pkid: 5, description: '草稿', isDraft: true });
    component.save();
    expect(serviceSpy.create).toHaveBeenCalled();
    const arg = serviceSpy.create.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(5);
    expect(arg.description).toBe('草稿');
  });
});

describe('PublishStatusForm (edit mode)', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('loads the status and disables the pkid control', () => {
    const { component, serviceSpy } = setup('2');
    expect(serviceSpy.getById).toHaveBeenCalledWith(2);
    expect(component['isEdit']()).toBeTrue();
    expect(component['form'].controls.pkid.disabled).toBeTrue();
    expect(component['form'].controls.description.value).toBe('已發布');
  });

  it('updates the status on save (pkid preserved via getRawValue)', () => {
    const { component, serviceSpy } = setup('2');
    component['form'].patchValue({ description: '已發布（更新）' });
    component.save();
    expect(serviceSpy.update).toHaveBeenCalled();
    const arg = serviceSpy.update.calls.mostRecent().args[0];
    expect(arg.pkid).toBe(2);
    expect(arg.description).toBe('已發布（更新）');
  });

  it('cancel navigates back to the detail page', () => {
    const { component } = setup('2');
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.cancel();
    expect(nav).toHaveBeenCalledWith(['/publish-statuses', 2]);
  });
});
