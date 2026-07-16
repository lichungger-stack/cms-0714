import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';

import { FeaturedPromoItemList } from './featured-promo-item-list';
import { FeaturedPromoItemService } from '@core/services/featured-promo-item.service';
import { FeaturedPromoItem } from '@core/models/featured-promo-item.model';

const centers = [
  { pkid: 1, name: '台北' },
  { pkid: 2, name: '新竹' },
];

const base: FeaturedPromoItem = {
  pkid: 1,
  scheduleOn: '2026-03-16',
  trainingCenterPkid: 1,
  trainingCenterName: '台北',
  slot: 1,
  promotionPkid: 12,
  promoCode: '20251204_SkillTrainAI',
  topic: '成為能AI協作的程式設計師',
  description: '轉職就業養成班，三大主流語言任你選',
};

const items: FeaturedPromoItem[] = [
  base,
  { ...base, pkid: 2, slot: 2, promoCode: '251211_GoogleAI', topic: 'Google AI工具一次掌握' },
];

function setup() {
  sessionStorage.clear();
  const serviceSpy = jasmine.createSpyObj<FeaturedPromoItemService>('FeaturedPromoItemService', [
    'query',
    'delete',
    'moveUp',
    'moveDown',
    'getTrainingCenters',
    'searchPromoCodes',
  ]);
  serviceSpy.query.and.returnValue(of(items));
  serviceSpy.delete.and.returnValue(of(void 0));
  serviceSpy.moveUp.and.returnValue(of(void 0));
  serviceSpy.moveDown.and.returnValue(of(void 0));
  serviceSpy.getTrainingCenters.and.returnValue(of(centers));
  serviceSpy.searchPromoCodes.and.returnValue(of([]));

  TestBed.configureTestingModule({
    imports: [FeaturedPromoItemList],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: FeaturedPromoItemService, useValue: serviceSpy },
    ],
  });

  const fixture: ComponentFixture<FeaturedPromoItemList> =
    TestBed.createComponent(FeaturedPromoItemList);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

/** Monday 2026-03-16 — pins the board to a known week regardless of when the suite runs. */
function pinWeek(component: FeaturedPromoItemList): void {
  component['weekStart'].set(new Date(2026, 2, 16));
}

describe('FeaturedPromoItemList', () => {
  beforeEach(() => TestBed.resetTestingModule());
  afterEach(() => sessionStorage.clear());

  it('creates and loads the board on init', () => {
    const { component, serviceSpy } = setup();
    expect(component).toBeTruthy();
    expect(serviceSpy.getTrainingCenters).toHaveBeenCalled();
    expect(serviceSpy.query).toHaveBeenCalled();
    expect(component['items']().length).toBe(2);
  });

  // ---- TrainingCenter tabs ----

  describe('TrainingCenter tabs', () => {
    it('renders one tab per centre and activates the first by default', () => {
      const { component, fixture } = setup();
      const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
      expect(text).toContain('台北');
      expect(text).toContain('新竹');
      expect(component['activeCenterPkid']()).toBe(1);
    });

    it('queries with the active centre pkid', () => {
      const { serviceSpy } = setup();
      expect(serviceSpy.query).toHaveBeenCalledWith(
        jasmine.objectContaining({ trainingCenterPkid: 1 }),
      );
    });

    it('selecting a tab re-queries with that centre and persists it', () => {
      const { component, serviceSpy } = setup();
      component.selectCenter(2);

      expect(component['activeCenterPkid']()).toBe(2);
      expect(serviceSpy.query).toHaveBeenCalledWith(
        jasmine.objectContaining({ trainingCenterPkid: 2 }),
      );
      expect(sessionStorage.getItem('featured-promo-item-list-center')).toBe('2');
    });

    it('re-selecting the active tab does not re-query', () => {
      const { component, serviceSpy } = setup();
      const before = serviceSpy.query.calls.count();
      component.selectCenter(1);
      expect(serviceSpy.query.calls.count()).toBe(before);
    });

    it('restores the saved tab on init', () => {
      sessionStorage.setItem('featured-promo-item-list-center', '2');
      const serviceSpy = jasmine.createSpyObj<FeaturedPromoItemService>('FeaturedPromoItemService', [
        'query',
        'getTrainingCenters',
      ]);
      serviceSpy.query.and.returnValue(of([]));
      serviceSpy.getTrainingCenters.and.returnValue(of(centers));
      TestBed.configureTestingModule({
        imports: [FeaturedPromoItemList],
        providers: [
          provideRouter([]),
          provideNoopAnimations(),
          { provide: FeaturedPromoItemService, useValue: serviceSpy },
        ],
      });
      const fixture = TestBed.createComponent(FeaturedPromoItemList);
      fixture.detectChanges();

      expect(fixture.componentInstance['activeCenterPkid']()).toBe(2);
    });

    it('falls back to the first tab when the saved centre no longer exists', () => {
      sessionStorage.setItem('featured-promo-item-list-center', '99');
      const { component } = setup();
      expect(component['activeCenterPkid']()).toBe(1);
    });
  });

  // ---- One-week ScheduleOn window ----

  describe('week navigator', () => {
    it('anchors the board on a Monday', () => {
      const { component } = setup();
      expect(component['weekStart']().getDay()).toBe(1);
    });

    it('labels the week Monday to Sunday', () => {
      const { component, fixture } = setup();
      pinWeek(component);
      fixture.detectChanges();
      expect(component['weekLabel']()).toBe('3/16 -- 3/22');
    });

    it('builds seven day groups of three slots each', () => {
      const { component } = setup();
      pinWeek(component);
      const board = component['board']();
      expect(board.length).toBe(7);
      expect(board[0].header).toBe('3/16 (一)');
      expect(board[6].header).toBe('3/22 (日)');
      expect(board[0].cells.map((c) => c.slot)).toEqual([1, 2, 3]);
    });

    it('places each item in its own date + slot cell and leaves the rest empty', () => {
      const { component } = setup();
      pinWeek(component);
      const monday = component['board']()[0];
      expect(monday.cells[0].item?.promoCode).toBe('20251204_SkillTrainAI');
      expect(monday.cells[1].item?.promoCode).toBe('251211_GoogleAI');
      expect(monday.cells[2].item).toBeNull();
      expect(component['board']()[1].cells.every((c) => c.item === null)).toBeTrue();
    });

    it('nextWeek advances seven days and re-queries the new window', () => {
      const { component, serviceSpy } = setup();
      pinWeek(component);
      component.nextWeek();

      expect(component['weekLabel']()).toBe('3/23 -- 3/29');
      expect(serviceSpy.query).toHaveBeenCalledWith(
        jasmine.objectContaining({ weekStart: '2026-03-23' }),
      );
    });

    it('prevWeek rewinds seven days and re-queries', () => {
      const { component, serviceSpy } = setup();
      pinWeek(component);
      component.prevWeek();

      expect(component['weekLabel']()).toBe('3/9 -- 3/15');
      expect(serviceSpy.query).toHaveBeenCalledWith(
        jasmine.objectContaining({ weekStart: '2026-03-09' }),
      );
    });

    it('sends weekStart as a local yyyy-MM-dd, not a UTC-shifted one', () => {
      // The UTC+8 trap: toISOString() on local midnight would send 2026-03-15.
      const { component, serviceSpy } = setup();
      pinWeek(component);
      component.nextWeek();
      component.prevWeek();
      expect(serviceSpy.query.calls.mostRecent().args[0].weekStart).toBe('2026-03-16');
    });

    it('persists the week and restores it snapped to a Monday', () => {
      const { component } = setup();
      pinWeek(component);
      component.nextWeek();
      expect(sessionStorage.getItem('featured-promo-item-list-week')).toBe('2026-03-23');

      // A mid-week value in storage must still open on that week's Monday.
      sessionStorage.setItem('featured-promo-item-list-week', '2026-03-25');
      const restored = setupPreservingStorage();
      expect(restored.component['weekLabel']()).toBe('3/23 -- 3/29');
    });
  });

  // ---- Board rows ----

  it('renders the promo code, topic and description of each filled slot', () => {
    const { component, fixture } = setup();
    pinWeek(component); // The fixture rows live in the 3/16 week, not whichever week is current.
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('20251204_SkillTrainAI');
    expect(text).toContain('成為能AI協作的程式設計師');
    expect(text).toContain('轉職就業養成班，三大主流語言任你選');
  });

  // ---- Slot moves ----

  describe('slot moves', () => {
    it('+ moves the row down a slot and reloads', () => {
      const { component, serviceSpy } = setup();
      const before = serviceSpy.query.calls.count();
      component.moveDown(base);
      expect(serviceSpy.moveDown).toHaveBeenCalledWith(1);
      expect(serviceSpy.query.calls.count()).toBe(before + 1);
    });

    it('-- moves the row up a slot and reloads', () => {
      const { component, serviceSpy } = setup();
      component.moveUp(items[1]);
      expect(serviceSpy.moveUp).toHaveBeenCalledWith(2);
    });

    it('does not reload when the move is rejected at the boundary', () => {
      const { component, serviceSpy } = setup();
      serviceSpy.moveDown.and.returnValue(throwError(() => ({ status: 400 })));
      const before = serviceSpy.query.calls.count();
      component.moveDown(base);
      expect(serviceSpy.query.calls.count()).toBe(before);
    });
  });

  // ---- Copy / Paste ----

  describe('copy and paste', () => {
    it('starts with an empty clipboard', () => {
      const { component } = setup();
      expect(component['clipboard']()).toBeNull();
    });

    it('copy stores the promo values and persists them', () => {
      const { component } = setup();
      component.copy(base);

      expect(component['clipboard']()).toEqual({
        promotionPkid: 12,
        promoCode: '20251204_SkillTrainAI',
        topic: '成為能AI協作的程式設計師',
        description: '轉職就業養成班，三大主流語言任你選',
      });
      expect(sessionStorage.getItem('featured-promo-item-list-clipboard')).toContain(
        '20251204_SkillTrainAI',
      );
    });

    it('paste opens a New form on the target cell seeded with the copied values', () => {
      const { component } = setup();
      pinWeek(component);
      component.copy(base);
      const emptyCell = component['board']()[0].cells[2];

      component.paste(emptyCell);

      const editing = component['editing']()!;
      expect(editing.item).toBeNull();
      expect(editing.slot).toBe(3);
      expect(editing.iso).toBe('2026-03-16');
      expect(editing.seed?.promoCode).toBe('20251204_SkillTrainAI');
    });

    it('paste on an empty clipboard does nothing', () => {
      const { component } = setup();
      pinWeek(component);
      component.paste(component['board']()[0].cells[2]);
      expect(component['editing']()).toBeNull();
    });

    it('restores the clipboard from storage', () => {
      sessionStorage.setItem(
        'featured-promo-item-list-clipboard',
        JSON.stringify({ promotionPkid: 12, promoCode: 'X', topic: 't', description: 'd' }),
      );
      const { component } = setupPreservingStorage();
      expect(component['clipboard']()?.promoCode).toBe('X');
    });
  });

  // ---- Inline edit ----

  describe('inline form', () => {
    it('Edit on a filled cell opens the form with that item', () => {
      const { component } = setup();
      pinWeek(component);
      const cell = component['board']()[0].cells[0];

      component.edit(cell);

      expect(component['editing']()!.item?.pkid).toBe(1);
      expect(component['isEditing'](cell)).toBeTrue();
    });

    it('Edit on an empty cell opens a blank form for that cell', () => {
      const { component } = setup();
      pinWeek(component);
      const cell = component['board']()[0].cells[2];

      component.edit(cell);

      expect(component['editing']()!.item).toBeNull();
      expect(component['editing']()!.seed).toBeNull();
      expect(component['editing']()!.slot).toBe(3);
    });

    it('only the clicked cell is in edit mode', () => {
      const { component } = setup();
      pinWeek(component);
      const board = component['board']();
      component.edit(board[0].cells[0]);
      expect(component['isEditing'](board[0].cells[1])).toBeFalse();
      expect(component['isEditing'](board[1].cells[0])).toBeFalse();
    });

    it('saving closes the form and reloads', () => {
      const { component, serviceSpy } = setup();
      pinWeek(component);
      component.edit(component['board']()[0].cells[0]);
      const before = serviceSpy.query.calls.count();

      component.onSaved(base);

      expect(component['editing']()).toBeNull();
      expect(serviceSpy.query.calls.count()).toBe(before + 1);
    });

    it('cancelling closes the form without reloading', () => {
      const { component, serviceSpy } = setup();
      pinWeek(component);
      component.edit(component['board']()[0].cells[0]);
      const before = serviceSpy.query.calls.count();

      component.onCancelled();

      expect(component['editing']()).toBeNull();
      expect(serviceSpy.query.calls.count()).toBe(before);
    });

    it('switching tab or week closes an open form', () => {
      const { component } = setup();
      pinWeek(component);
      component.edit(component['board']()[0].cells[0]);
      component.selectCenter(2);
      expect(component['editing']()).toBeNull();

      component.edit(component['board']()[0].cells[0]);
      component.nextWeek();
      expect(component['editing']()).toBeNull();
    });
  });

  // ---- Delete ----

  it('delete asks for confirmation before calling the API', () => {
    const { component, serviceSpy } = setup();
    component.remove(base);
    // The dialog is not auto-accepted here, so nothing should have been deleted yet.
    expect(serviceSpy.delete).not.toHaveBeenCalled();
  });
});

/**
 * Same wiring as `setup()` but without clearing sessionStorage first — for the restore-state
 * tests, which seed storage before the component boots.
 */
function setupPreservingStorage() {
  const serviceSpy = jasmine.createSpyObj<FeaturedPromoItemService>('FeaturedPromoItemService', [
    'query',
    'getTrainingCenters',
  ]);
  serviceSpy.query.and.returnValue(of(items));
  serviceSpy.getTrainingCenters.and.returnValue(of(centers));

  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    imports: [FeaturedPromoItemList],
    providers: [
      provideRouter([]),
      provideNoopAnimations(),
      { provide: FeaturedPromoItemService, useValue: serviceSpy },
    ],
  });
  const fixture = TestBed.createComponent(FeaturedPromoItemList);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}
