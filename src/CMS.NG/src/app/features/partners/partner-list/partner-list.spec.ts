import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { PartnerList } from './partner-list';
import { PartnerService } from '@core/services/partner.service';
import { Partner } from '@core/models/partner.model';

describe('PartnerList', () => {
  let fixture: ComponentFixture<PartnerList>;
  let component: PartnerList;
  let serviceSpy: jasmine.SpyObj<PartnerService>;

  const partners: Partner[] = [
    {
      pkid: 1,
      name: '微軟',
      appKey: 'MS',
      nameOnPartnerMenu: '微軟認證課程',
      nameOnCourseDetailPage: '微軟',
      displayOrder: 1,
      imageFilename: 'ms.png',
    },
    {
      pkid: 2,
      name: 'Adobe',
      appKey: 'ADBE',
      nameOnPartnerMenu: 'Adobe 課程',
      nameOnCourseDetailPage: 'Adobe',
      displayOrder: 2,
      imageFilename: null,
    },
  ];

  beforeEach(async () => {
    sessionStorage.clear();
    serviceSpy = jasmine.createSpyObj<PartnerService>('PartnerService', ['query', 'delete']);
    serviceSpy.query.and.returnValue(of(partners));
    serviceSpy.delete.and.returnValue(of(void 0));

    await TestBed.configureTestingModule({
      imports: [PartnerList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: PartnerService, useValue: serviceSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(PartnerList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates and loads partners on init', () => {
    expect(component).toBeTruthy();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['partners']().length).toBe(2);
  });

  it('renders partner rows in the table', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('微軟');
    expect(text).toContain('Adobe');
  });

  it('applyFilter persists filters and reloads', () => {
    component['filter'] = { keyword: '微軟' };
    component.applyFilter();
    expect(sessionStorage.getItem('partner-list-filters')).toContain('微軟');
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
    component.view(partners[0]);
    expect(nav).toHaveBeenCalledWith(['/partners', 1]);
  });
});
