import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of } from 'rxjs';

import { PublishStatusList } from './publish-status-list';
import { PublishStatusService } from '@core/services/publish-status.service';
import { PublishStatus } from '@core/models/publish-status.model';

describe('PublishStatusList', () => {
  let fixture: ComponentFixture<PublishStatusList>;
  let component: PublishStatusList;
  let serviceSpy: jasmine.SpyObj<PublishStatusService>;

  const statuses: PublishStatus[] = [
    { pkid: 1, description: '草稿', isDraft: true, isPublished: false, isDiscontinued: false },
    { pkid: 2, description: '已發布', isDraft: false, isPublished: true, isDiscontinued: false },
  ];

  beforeEach(async () => {
    sessionStorage.clear();
    serviceSpy = jasmine.createSpyObj<PublishStatusService>('PublishStatusService', ['query', 'delete']);
    serviceSpy.query.and.returnValue(of(statuses));
    serviceSpy.delete.and.returnValue(of(void 0));

    await TestBed.configureTestingModule({
      imports: [PublishStatusList],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        { provide: PublishStatusService, useValue: serviceSpy },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(PublishStatusList);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('creates and loads statuses on init', () => {
    expect(component).toBeTruthy();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['statuses']().length).toBe(2);
  });

  it('renders status rows in the table', () => {
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('草稿');
    expect(text).toContain('已發布');
  });

  it('applyFilter persists filters and reloads', () => {
    component['filter'] = { keyword: '發布', isDraft: null, isPublished: true, isDiscontinued: null };
    component.applyFilter();
    expect(sessionStorage.getItem('publish-status-list-filters')).toContain('發布');
    expect(serviceSpy.query).toHaveBeenCalledWith({
      keyword: '發布',
      isDraft: null,
      isPublished: true,
      isDiscontinued: null,
    });
  });

  it('clearFilter resets the filter model', () => {
    component['filter'] = { keyword: 'x', isDraft: true, isPublished: false, isDiscontinued: true };
    component.clearFilter();
    expect(component['filter'].keyword).toBeNull();
    expect(component['filter'].isDraft).toBeNull();
    expect(component['filter'].isPublished).toBeNull();
    expect(component['filter'].isDiscontinued).toBeNull();
  });

  it('navigates to the detail page on view', () => {
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.view(statuses[0]);
    expect(nav).toHaveBeenCalledWith(['/publish-statuses', 1]);
  });
});
