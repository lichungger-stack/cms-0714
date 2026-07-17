import { TestBed, ComponentFixture, fakeAsync, tick } from '@angular/core/testing';
import { provideRouter, Router, ActivatedRoute } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';

import { CourseList } from './course-list';
import { CourseService } from '@core/services/course.service';
import { Course } from '@core/models/course.model';

const base: Course = {
  pkid: 1,
  title: 'Azure 系統管理',
  officialTitle: null,
  courseId: 'AZ-104',
  prodCourseId: 'P-AZ-104',
  friendlyUrl: 'az-104',
  displayOrder: 10,
  partnerPkid: 1,
  partnerName: 'Microsoft',
  courseGroupPkid: 2,
  courseGroupDescription: '微軟認證',
  publishStatusPkid: 1,
  publishStatusDescription: '已上架',
  isPublished: true,
  scheduleOn: '2026-01-01',
  scheduleOff: '2036-01-01',
  hour: 35,
  listPrice: 24000,
  learningCredit: 3.5,
  material: null,
  objective: null,
  target: null,
  prerequisites: null,
  outline: null,
  towardCertOrExam: null,
  note: null,
  otherInfo: null,
  canRepeat: true,
  certificationPkids: [],
  jobCategoryPkids: [],
};

const courses: Course[] = [
  base,
  { ...base, pkid: 2, title: 'Adobe Photoshop 基礎', courseId: 'PS-101', partnerName: 'Adobe' },
];

/**
 * What GET /api/courses/{id} returns — unlike a list row it carries the N-N pkid lists, which
 * PUT delete-then-reinserts. The inline save must round-trip these untouched.
 */
const full: Course = { ...base, certificationPkids: [7, 8], jobCategoryPkids: [3] };

function setup(queryParams: Record<string, string> = {}) {
  sessionStorage.clear();
  const serviceSpy = jasmine.createSpyObj<CourseService>('CourseService', [
    'query',
    'delete',
    'getById',
    'update',
    'getPartners',
    'getCourseGroups',
    'getPublishStatuses',
  ]);
  serviceSpy.query.and.returnValue(of(courses));
  serviceSpy.delete.and.returnValue(of(void 0));
  serviceSpy.getById.and.returnValue(of(full));
  serviceSpy.update.and.callFake((req) => of({ ...full, ...req } as Course));
  serviceSpy.getPartners.and.returnValue(of([{ pkid: 1, name: 'Microsoft' }]));
  serviceSpy.getCourseGroups.and.returnValue(of([{ pkid: 2, description: '微軟認證' }]));
  serviceSpy.getPublishStatuses.and.returnValue(
    of([
      { pkid: 1, description: '已上架' },
      { pkid: 2, description: '已下架' },
    ]),
  );

  TestBed.configureTestingModule({
    imports: [CourseList],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: CourseService, useValue: serviceSpy },
      {
        provide: ActivatedRoute,
        useValue: {
          snapshot: { queryParamMap: { get: (k: string) => queryParams[k] ?? null } },
        },
      },
    ],
  });

  const fixture: ComponentFixture<CourseList> = TestBed.createComponent(CourseList);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('CourseList', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('creates and loads courses on init', () => {
    const { component, serviceSpy } = setup();
    expect(component).toBeTruthy();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['courses']().length).toBe(2);
  });

  it('loads the filter-drawer lookups on init', () => {
    const { component, serviceSpy } = setup();
    expect(serviceSpy.getPartners).toHaveBeenCalled();
    expect(serviceSpy.getCourseGroups).toHaveBeenCalled();
    expect(serviceSpy.getPublishStatuses).toHaveBeenCalled();
    expect(component['partners']().length).toBe(1);
  });

  it('renders course rows with the JOINed FK labels', () => {
    const { fixture } = setup();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Azure 系統管理');
    expect(text).toContain('Microsoft');
    expect(text).toContain('微軟認證');
    expect(text).toContain('已上架');
  });

  it('defaults the sort to displayOrder ascending', () => {
    const { component } = setup();
    expect(component['sortField']).toBe('displayOrder');
    expect(component['sortOrder']).toBe(1);
  });

  it('applyFilter persists filters and reloads', () => {
    const { component, serviceSpy } = setup();
    component['filter'].keyword = 'Azure';
    component.applyFilter();
    expect(sessionStorage.getItem('course-list-filters')).toContain('Azure');
    expect(serviceSpy.query).toHaveBeenCalledWith(
      jasmine.objectContaining({ keyword: 'Azure' }),
    );
  });

  it('applyFilter serializes the date pickers with local components', () => {
    const { component, serviceSpy } = setup();
    component['scheduleOnFrom'] = new Date(2026, 0, 1); // local 2026-01-01
    component.applyFilter();
    const arg = serviceSpy.query.calls.mostRecent().args[0];
    expect(arg.scheduleOnFrom).toBe('2026-01-01');
  });

  it('clearFilter resets the filter model and the date pickers', () => {
    const { component } = setup();
    component['filter'].keyword = 'x';
    component['scheduleOnFrom'] = new Date(2026, 0, 1);
    component.clearFilter();
    expect(component['filter'].keyword).toBeNull();
    expect(component['scheduleOnFrom']).toBeNull();
  });

  it('an incoming partnerPkid query param overrides saved filter state', () => {
    sessionStorage.setItem('course-list-filters', JSON.stringify({ keyword: 'stale' }));
    const { component, serviceSpy } = setup({ partnerPkid: '3' });
    expect(component['filter'].partnerPkid).toBe(3);
    expect(component['filter'].keyword).toBeNull();
    expect(serviceSpy.query).toHaveBeenCalledWith(
      jasmine.objectContaining({ partnerPkid: 3, keyword: null }),
    );
  });

  it('navigates to the detail page on view', () => {
    const { component } = setup();
    const router = TestBed.inject(Router);
    const nav = spyOn(router, 'navigate');
    component.view(courses[0]);
    expect(nav).toHaveBeenCalledWith(['/courses', 1]);
  });
});

// ---- In-place editing -----------------------------------------------------------------------

/** The first row's 課程名稱 cell — the DOM anchor for the click/dblclick tests. */
function titleCell(fixture: ComponentFixture<CourseList>): HTMLTableCellElement {
  const row = (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr')[0];
  return row.querySelectorAll('td')[4] as HTMLTableCellElement;
}

function cellsOf(fixture: ComponentFixture<CourseList>): HTMLTableCellElement[] {
  const row = (fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr')[0];
  return Array.from(row.querySelectorAll('td'));
}

describe('CourseList in-place editing', () => {
  beforeEach(() => TestBed.resetTestingModule());

  describe('entering edit mode', () => {
    it('opens the editor on double-click', () => {
      const { fixture, component } = setup();
      titleCell(fixture).dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      fixture.detectChanges();

      expect(component['isEditing'](courses[0], 'title')).toBeTrue();
      expect(titleCell(fixture).querySelector('input')).toBeTruthy();
    });

    it('does NOT open the editor on a single click', () => {
      const { fixture, component } = setup();
      titleCell(fixture).dispatchEvent(new MouseEvent('click', { bubbles: true }));
      fixture.detectChanges();

      expect(component['editing']()).toBeNull();
      expect(titleCell(fixture).querySelector('input')).toBeNull();
    });

    it('seeds the editor with the cell’s current value', () => {
      const { component } = setup();
      component.startEdit(courses[0], 'title');
      expect(component['editValue']).toBe('Azure 系統管理');
    });

    it('seeds a date editor with a Date built from local components', () => {
      const { component } = setup();
      component.startEdit(courses[0], 'scheduleOn');
      const d = component['editValue'] as Date;
      expect(d instanceof Date).toBeTrue();
      expect([d.getFullYear(), d.getMonth(), d.getDate()]).toEqual([2026, 0, 1]);
    });

    it('only one cell is open at a time', () => {
      const { component } = setup();
      component.startEdit(courses[0], 'title');
      component.startEdit(courses[1], 'hour');
      expect(component['isEditing'](courses[0], 'title')).toBeFalse();
      expect(component['isEditing'](courses[1], 'hour')).toBeTrue();
    });
  });

  describe('read-only columns', () => {
    it('the three read-only cells carry no dblclick affordance', () => {
      const { fixture } = setup();
      const cells = cellsOf(fixture);
      // 主代碼 (0), 原廠 (5), 課程群組 (6).
      expect(cells[0].classList).not.toContain('editable-cell');
      expect(cells[5].classList).not.toContain('editable-cell');
      expect(cells[6].classList).not.toContain('editable-cell');
    });

    it('double-clicking a read-only cell does not open an editor', () => {
      const { fixture, component } = setup();
      const cells = cellsOf(fixture);
      for (const i of [0, 5, 6]) {
        cells[i].dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
        fixture.detectChanges();
        expect(component['editing']()).toBeNull();
        expect(cells[i].querySelector('input')).toBeNull();
      }
    });

    it('every other data column is marked editable', () => {
      const { fixture } = setup();
      const cells = cellsOf(fixture);
      // displayOrder, courseId, prodCourseId, title, publishStatus, scheduleOn, scheduleOff,
      // hour, listPrice, learningCredit, canRepeat — 操作 (14) is not a data column.
      for (const i of [1, 2, 3, 4, 7, 8, 9, 10, 11, 12, 13]) {
        expect(cells[i].classList).toContain('editable-cell');
      }
    });

    it('startEdit refuses a field outside the editable set', () => {
      const { component } = setup();
      component.startEdit(courses[0], 'pkid' as never);
      expect(component['editing']()).toBeNull();
    });
  });

  describe('persisting on blur', () => {
    it('calls the update endpoint with the edited value', () => {
      const { component, serviceSpy } = setup();
      component.startEdit(courses[0], 'title');
      component['editValue'] = 'Azure 系統管理 (2026)';
      component.commitEdit(courses[0], 'title');

      expect(serviceSpy.update).toHaveBeenCalledWith(
        jasmine.objectContaining({ pkid: 1, title: 'Azure 系統管理 (2026)' }),
      );
    });

    it('re-reads the full record so the N-N lists survive the PUT', () => {
      const { component, serviceSpy } = setup();
      component.startEdit(courses[0], 'hour');
      component['editValue'] = 40;
      component.commitEdit(courses[0], 'hour');

      // PUT delete-then-reinserts both junctions from these arrays — sending the list row's
      // empty arrays would wipe every 認證 / 職務類別 assignment.
      expect(serviceSpy.getById).toHaveBeenCalledWith(1);
      expect(serviceSpy.update).toHaveBeenCalledWith(
        jasmine.objectContaining({ hour: 40, certificationPkids: [7, 8], jobCategoryPkids: [3] }),
      );
    });

    it('serializes an edited date with local components', () => {
      const { component, serviceSpy } = setup();
      component.startEdit(courses[0], 'scheduleOn');
      component['editValue'] = new Date(2026, 2, 5); // local 2026-03-05
      component.commitEdit(courses[0], 'scheduleOn');

      expect(serviceSpy.update.calls.mostRecent().args[0].scheduleOn).toBe('2026-03-05');
    });

    it('trims a text edit before sending it', () => {
      const { component, serviceSpy } = setup();
      component.startEdit(courses[0], 'courseId');
      component['editValue'] = '  AZ-305  ';
      component.commitEdit(courses[0], 'courseId');

      expect(serviceSpy.update.calls.mostRecent().args[0].courseId).toBe('AZ-305');
    });

    it('closes the editor and updates the row on success', () => {
      const { component } = setup();
      component.startEdit(courses[0], 'title');
      component['editValue'] = '新課名';
      component.commitEdit(courses[0], 'title');

      expect(component['editing']()).toBeNull();
      expect(component['courses']()[0].title).toBe('新課名');
    });

    it('skips the request when the value is unchanged', () => {
      const { component, serviceSpy } = setup();
      component.startEdit(courses[0], 'title');
      component.commitEdit(courses[0], 'title');

      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editing']()).toBeNull();
    });

    it('a blur on a cell that is not open does nothing', () => {
      const { component, serviceSpy } = setup();
      component.commitEdit(courses[0], 'title');
      expect(serviceSpy.update).not.toHaveBeenCalled();
    });
  });

  describe('validation blocks the save', () => {
    /** Opens `field`, blurs with `value`, and reports whether the save was blocked. */
    function attempt(field: Parameters<CourseList['startEdit']>[1], value: unknown) {
      TestBed.resetTestingModule(); // specs below call this once per field, in a loop
      const ctx = setup();
      ctx.component.startEdit(courses[0], field);
      ctx.component['editValue'] = value;
      ctx.component.commitEdit(courses[0], field);
      return ctx;
    }

    it('a required text field cannot be cleared', () => {
      for (const field of ['title', 'courseId', 'prodCourseId'] as const) {
        const { component, serviceSpy } = attempt(field, '   ');
        expect(serviceSpy.update).not.toHaveBeenCalled();
        expect(component['editError']()).toBe('此欄位為必填，不可清空');
        // The cell stays in edit mode so the value can be corrected.
        expect(component['isEditing'](courses[0], field)).toBeTrue();
      }
    });

    it('shows the inline error in the cell', () => {
      const { fixture, component } = setup();
      component.startEdit(courses[0], 'title');
      component['editValue'] = '';
      component.commitEdit(courses[0], 'title');
      fixture.detectChanges();

      const error = titleCell(fixture).querySelector('.cell-error');
      expect(error?.textContent).toContain('必填');
    });

    it('a numeric field rejects a negative value', () => {
      for (const field of ['hour', 'listPrice', 'learningCredit'] as const) {
        const { component, serviceSpy } = attempt(field, -1);
        expect(serviceSpy.update).not.toHaveBeenCalled();
        expect(component['editError']()).toBe('不可為負數');
        expect(component['isEditing'](courses[0], field)).toBeTrue();
      }
    });

    it('a numeric field rejects a non-number', () => {
      const { component, serviceSpy } = attempt('hour', 'abc');
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editError']()).toBe('請輸入有效的數字');
    });

    it('a numeric field cannot be cleared', () => {
      const { component, serviceSpy } = attempt('listPrice', null);
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editError']()).toBe('此欄位為必填，不可清空');
    });

    it('accepts zero for a non-negative field', () => {
      const { component, serviceSpy } = attempt('listPrice', 0);
      expect(component['editError']()).toBeNull();
      expect(serviceSpy.update).toHaveBeenCalledWith(jasmine.objectContaining({ listPrice: 0 }));
    });

    it('a date field rejects an invalid date', () => {
      const { component, serviceSpy } = attempt('scheduleOn', new Date('nope'));
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editError']()).toBe('請輸入有效的日期');
      expect(component['isEditing'](courses[0], 'scheduleOn')).toBeTrue();
    });

    it('a date field cannot be cleared', () => {
      const { component, serviceSpy } = attempt('scheduleOff', null);
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editError']()).toBe('請輸入有效的日期');
    });

    it('rejects an 上架日期 later than the row’s 下架日期', () => {
      // Row 1 is on 2026-01-01 / off 2036-01-01.
      const { component, serviceSpy } = attempt('scheduleOn', new Date(2037, 0, 1));
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editError']()).toBe('上架日期不可晚於下架日期');
    });

    it('rejects a 下架日期 earlier than the row’s 上架日期', () => {
      const { component, serviceSpy } = attempt('scheduleOff', new Date(2025, 0, 1));
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['editError']()).toBe('上架日期不可晚於下架日期');
    });

    it('accepts 上架日期 equal to 下架日期', () => {
      const { component, serviceSpy } = attempt('scheduleOn', new Date(2036, 0, 1));
      expect(component['editError']()).toBeNull();
      expect(serviceSpy.update).toHaveBeenCalledWith(
        jasmine.objectContaining({ scheduleOn: '2036-01-01' }),
      );
    });

    it('clears a stale error when the cell is reopened', () => {
      const { component } = attempt('title', '');
      expect(component['editError']()).not.toBeNull();
      component.startEdit(courses[1], 'title');
      expect(component['editError']()).toBeNull();
    });
  });

  describe('reverting a failed save', () => {
    it('leaves the row at its previous value and surfaces the error', () => {
      const { component, serviceSpy } = setup();
      serviceSpy.update.and.returnValue(throwError(() => ({ status: 500 })));

      component.startEdit(courses[0], 'title');
      component['editValue'] = '不會存下來';
      component.commitEdit(courses[0], 'title');

      expect(component['courses']()[0].title).toBe('Azure 系統管理');
      expect(component['editing']()).toBeNull();
      expect(component['savingCell']()).toBeFalse();
    });

    it('reverts when the re-read of the full record fails', () => {
      const { component, serviceSpy } = setup();
      serviceSpy.getById.and.returnValue(throwError(() => ({ status: 404 })));

      component.startEdit(courses[0], 'hour');
      component['editValue'] = 99;
      component.commitEdit(courses[0], 'hour');

      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['courses']()[0].hour).toBe(35);
      expect(component['editing']()).toBeNull();
    });

    it('surfaces an API 400 as a revert too', () => {
      const { component, serviceSpy } = setup();
      serviceSpy.update.and.returnValue(throwError(() => ({ status: 400 })));

      component.startEdit(courses[0], 'prodCourseId');
      component['editValue'] = 'X';
      component.commitEdit(courses[0], 'prodCourseId');

      expect(component['courses']()[0].prodCourseId).toBe('P-AZ-104');
      expect(component['editing']()).toBeNull();
    });
  });

  // The p-select and p-datepicker editors open an overlay whose option / day cell is a plain
  // <span> with no preventDefault on its mousedown — so clicking one blurs the editor's input.
  // These drive the real PrimeNG overlay: a naive (onBlur)="commitEdit(...)" tears the cell down
  // before the click lands and the pick is silently dropped, which no mocked-out test would catch.
  describe('overlay editors commit the picked value', () => {
    /** Drains PrimeNG's overlay teardown timers so fakeAsync doesn't fail on pending work. */
    function flushOverlay() {
      tick(1000);
    }

    /** Opens `cell`'s editor and its overlay panel, then returns the panel. */
    function openOverlay(fixture: ComponentFixture<CourseList>, cell: HTMLTableCellElement) {
      cell.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      fixture.detectChanges();
      tick(300);
      fixture.detectChanges();

      const input = cell.querySelector('input') as HTMLInputElement;
      input.focus();
      input.dispatchEvent(new Event('focus'));
      input.click();
      fixture.detectChanges();
      tick(300);
      fixture.detectChanges();
      return { input, panel: document.querySelector('.p-datepicker-panel, .p-select-overlay') };
    }

    function settle(fixture: ComponentFixture<CourseList>) {
      fixture.detectChanges();
      tick(300);
      fixture.detectChanges();
      tick(300);
      fixture.detectChanges();
    }

    it('a date picked in the calendar is saved, not swallowed by the blur', fakeAsync(() => {
      const { fixture, component, serviceSpy } = setup();
      const cell = cellsOf(fixture)[8]; // 上架日期
      const { input, panel } = openOverlay(fixture, cell);
      expect(panel).withContext('calendar panel opened').toBeTruthy();

      const day = Array.from(panel!.querySelectorAll('span')).find(
        (s) => s.textContent?.trim() === '15' && s.className.includes('p-datepicker-day'),
      );
      expect(day).withContext('day cell 15 found').toBeTruthy();

      // Clicking the day blurs the input first — the cell must survive that blur.
      day!.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));
      input.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
      expect(component['editing']())
        .withContext('blur inside the panel must not close the cell')
        .not.toBeNull();

      day!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      settle(fixture);

      // Local components: the clicked 15th must not shift to the 14th on this UTC+8 machine.
      expect(serviceSpy.update.calls.mostRecent().args[0].scheduleOn).toBe('2026-01-15');
      expect(component['editing']()).toBeNull();
      flushOverlay();
    }));

    it('an option picked in the 上架狀態 dropdown is saved', fakeAsync(() => {
      const { fixture, component, serviceSpy } = setup();
      const cell = cellsOf(fixture)[7]; // 上架狀態
      cell.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      fixture.detectChanges();
      tick(300);
      fixture.detectChanges();

      const trigger = cell.querySelector('.p-select') as HTMLElement;
      trigger.click();
      settle(fixture);

      const panel = document.querySelector('.p-select-overlay');
      expect(panel).withContext('select overlay opened').toBeTruthy();
      const option = Array.from(panel!.querySelectorAll('li')).find((li) =>
        li.textContent?.includes('已下架'),
      );
      expect(option).withContext('option 已下架 found').toBeTruthy();

      // A non-editable p-select's #focusInput is a <span class="p-select-label">, not an <input> —
      // dispatching the blur at an <input> here would silently no-op and prove nothing.
      const focusEl = cell.querySelector('.p-select-label') as HTMLElement;
      expect(focusEl).withContext('select focus element found').toBeTruthy();

      option!.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));
      focusEl.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
      expect(component['editing']())
        .withContext('blur inside the panel must not close the cell')
        .not.toBeNull();

      option!.click();
      settle(fixture);

      expect(serviceSpy.update.calls.mostRecent().args[0].publishStatusPkid).toBe(2);
      expect(component['editing']()).toBeNull();
      flushOverlay();
    }));
  });

  describe('cancelling', () => {
    it('cancelEdit closes the cell without saving', () => {
      const { component, serviceSpy } = setup();
      component.startEdit(courses[0], 'title');
      component['editValue'] = '丟棄';
      component.cancelEdit();

      expect(component['editing']()).toBeNull();
      expect(serviceSpy.update).not.toHaveBeenCalled();
      expect(component['courses']()[0].title).toBe('Azure 系統管理');
    });

    it('a reload closes any open editor', () => {
      const { component } = setup();
      component.startEdit(courses[0], 'title');
      component.load();
      expect(component['editing']()).toBeNull();
    });
  });
});
