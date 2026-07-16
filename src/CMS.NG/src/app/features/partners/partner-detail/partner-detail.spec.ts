import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { PartnerDetail } from './partner-detail';
import { PartnerService } from '@core/services/partner.service';
import { Partner } from '@core/models/partner.model';

describe('PartnerDetail', () => {
  let fixture: ComponentFixture<PartnerDetail>;
  let component: PartnerDetail;
  let serviceSpy: jasmine.SpyObj<PartnerService>;

  const partner: Partner = {
    pkid: 2,
    name: 'Adobe',
    appKey: 'ADBE',
    nameOnPartnerMenu: 'Adobe 課程',
    nameOnCourseDetailPage: 'Adobe',
    displayOrder: 2,
    imageFilename: null,
  };

  beforeEach(async () => {
    serviceSpy = jasmine.createSpyObj<PartnerService>('PartnerService', ['getById']);
    serviceSpy.getById.and.returnValue(of(partner));

    await TestBed.configureTestingModule({
      imports: [PartnerDetail],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: PartnerService, useValue: serviceSpy },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: () => '2' } } },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(PartnerDetail);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads the partner by numeric id', () => {
    expect(serviceSpy.getById).toHaveBeenCalledWith(2);
    expect(component['partner']()?.name).toBe('Adobe');
  });

  it('renders the partner details', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Adobe');
    expect(text).toContain('主代碼');
  });
});
