import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';

import { FeaturedPromoItemForm } from './featured-promo-item-form';
import { FeaturedPromoItemService } from '@core/services/featured-promo-item.service';
import { FeaturedPromoItem, PromoCodeLookup } from '@core/models/featured-promo-item.model';

const promo: PromoCodeLookup = {
  pkid: 12,
  promoCode: '20251204_SkillTrainAI',
  topic: '成為能AI協作的程式設計師',
  description: '轉職就業養成班，三大主流語言任你選',
};

const existing: FeaturedPromoItem = {
  pkid: 5,
  scheduleOn: '2026-03-16',
  trainingCenterPkid: 1,
  trainingCenterName: '台北',
  slot: 2,
  promotionPkid: 12,
  promoCode: '20251204_SkillTrainAI',
  topic: '既有主題',
  description: '既有說明',
};

function setup(inputs: Partial<{ item: FeaturedPromoItem | null; seed: unknown }> = {}) {
  const serviceSpy = jasmine.createSpyObj<FeaturedPromoItemService>('FeaturedPromoItemService', [
    'create',
    'update',
    'searchPromoCodes',
  ]);
  serviceSpy.create.and.returnValue(of({ ...existing, pkid: 9 }));
  serviceSpy.update.and.returnValue(of(existing));
  serviceSpy.searchPromoCodes.and.returnValue(of([promo]));

  TestBed.configureTestingModule({
    imports: [FeaturedPromoItemForm],
    providers: [provideNoopAnimations(), { provide: FeaturedPromoItemService, useValue: serviceSpy }],
  });

  const fixture: ComponentFixture<FeaturedPromoItemForm> =
    TestBed.createComponent(FeaturedPromoItemForm);
  fixture.componentRef.setInput('scheduleOn', '2026-03-16');
  fixture.componentRef.setInput('trainingCenterPkid', 1);
  fixture.componentRef.setInput('slot', 2);
  fixture.componentRef.setInput('item', inputs.item ?? null);
  fixture.componentRef.setInput('seed', inputs.seed ?? null);
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance, serviceSpy };
}

describe('FeaturedPromoItemForm', () => {
  beforeEach(() => TestBed.resetTestingModule());

  // ---- New ----

  describe('New', () => {
    it('starts empty and invalid', () => {
      const { component } = setup();
      expect(component['form'].value.promo).toBeNull();
      expect(component['form'].value.topic).toBe('');
      expect(component['form'].invalid).toBeTrue();
    });

    it('does not save while a required field is missing', () => {
      const { component, serviceSpy } = setup();
      component.save();
      expect(serviceSpy.create).not.toHaveBeenCalled();
      expect(component['form'].touched).toBeTrue();
    });

    it('creates with the cell coordinates from its inputs and the picked promo pkid', () => {
      const { component, serviceSpy } = setup();
      component['form'].patchValue({ promo, topic: '主題', description: '說明' });

      component.save();

      expect(serviceSpy.create).toHaveBeenCalledWith({
        pkid: 0,
        scheduleOn: '2026-03-16',
        trainingCenterPkid: 1,
        slot: 2,
        promotionPkid: 12,
        topic: '主題',
        description: '說明',
      });
      expect(serviceSpy.update).not.toHaveBeenCalled();
    });

    it('trims topic and description before sending', () => {
      const { component, serviceSpy } = setup();
      component['form'].patchValue({ promo, topic: '  主題  ', description: '  說明  ' });
      component.save();
      const sent = serviceSpy.create.calls.mostRecent().args[0];
      expect(sent.topic).toBe('主題');
      expect(sent.description).toBe('說明');
    });

    it('emits saved with the created item', () => {
      const { component, fixture } = setup();
      const saved = jasmine.createSpy('saved');
      component.saved.subscribe(saved);
      component['form'].patchValue({ promo, topic: '主題', description: '說明' });
      component.save();
      fixture.detectChanges();
      expect(saved).toHaveBeenCalledWith(jasmine.objectContaining({ pkid: 9 }));
    });
  });

  // ---- Edit ----

  describe('Edit', () => {
    it('opens with the existing values', () => {
      const { component } = setup({ item: existing });
      expect(component['form'].value.topic).toBe('既有主題');
      expect(component['form'].value.description).toBe('既有說明');
      expect(component['form'].value.promo?.promoCode).toBe('20251204_SkillTrainAI');
      expect(component['form'].valid).toBeTrue();
    });

    it('updates rather than creates, keeping the pkid', () => {
      const { component, serviceSpy } = setup({ item: existing });
      component['form'].patchValue({ topic: '改過的主題' });

      component.save();

      expect(serviceSpy.update).toHaveBeenCalledWith(
        jasmine.objectContaining({ pkid: 5, topic: '改過的主題', slot: 2 }),
      );
      expect(serviceSpy.create).not.toHaveBeenCalled();
    });
  });

  // ---- Paste ----

  describe('Paste', () => {
    it('pre-fills from the copied values but still creates a new row', () => {
      const seed = {
        promotionPkid: 12,
        promoCode: '20251204_SkillTrainAI',
        topic: '複製的主題',
        description: '複製的說明',
      };
      const { component, serviceSpy } = setup({ seed });

      expect(component['form'].value.topic).toBe('複製的主題');

      component.save();

      expect(serviceSpy.create).toHaveBeenCalledWith(
        jasmine.objectContaining({ pkid: 0, promotionPkid: 12, topic: '複製的主題' }),
      );
    });
  });

  // ---- PromoCode lookup ----

  describe('PromoCode lookup', () => {
    it('searches server-side with the typed term', () => {
      const { component, serviceSpy } = setup();
      component['search']({ query: '2025' });
      expect(serviceSpy.searchPromoCodes).toHaveBeenCalledWith('2025');
      expect(component['suggestions']().length).toBe(1);
    });

    it('empties the suggestions when the search fails', () => {
      const { component, serviceSpy } = setup();
      serviceSpy.searchPromoCodes.and.returnValue(throwError(() => new Error('boom')));
      component['search']({ query: 'x' });
      expect(component['suggestions']()).toEqual([]);
    });

    it('fills blank topic and description from the picked promo', () => {
      const { component } = setup();
      component['onPromoSelected']({ value: promo });
      expect(component['form'].value.topic).toBe('成為能AI協作的程式設計師');
      expect(component['form'].value.description).toBe('轉職就業養成班，三大主流語言任你選');
    });

    it('leaves already-typed topic and description untouched', () => {
      const { component } = setup();
      component['form'].patchValue({ topic: '我自己打的', description: '我自己打的說明' });

      component['onPromoSelected']({ value: promo });

      expect(component['form'].value.topic).toBe('我自己打的');
      expect(component['form'].value.description).toBe('我自己打的說明');
    });

    it('treats a whitespace-only field as blank and fills it', () => {
      const { component } = setup();
      component['form'].patchValue({ topic: '   ' });
      component['onPromoSelected']({ value: promo });
      expect(component['form'].value.topic).toBe('成為能AI協作的程式設計師');
    });

    it('does not overwrite an existing row fields when the promo is re-picked', () => {
      const { component } = setup({ item: existing });
      component['onPromoSelected']({ value: promo });
      expect(component['form'].value.topic).toBe('既有主題');
    });
  });

  // ---- Failure / cancel ----

  it('reports the 409 slot clash in plain language', () => {
    const { component, serviceSpy } = setup();
    serviceSpy.create.and.returnValue(throwError(() => ({ status: 409 })));
    const failed = jasmine.createSpy('failed');
    component.failed.subscribe(failed);

    component['form'].patchValue({ promo, topic: '主題', description: '說明' });
    component.save();

    expect(failed).toHaveBeenCalledWith('此日期／中心／順序已有資料');
    expect(component['saving']()).toBeFalse();
  });

  it('reports a generic message for other failures', () => {
    const { component, serviceSpy } = setup();
    serviceSpy.create.and.returnValue(throwError(() => ({ status: 500 })));
    const failed = jasmine.createSpy('failed');
    component.failed.subscribe(failed);

    component['form'].patchValue({ promo, topic: '主題', description: '說明' });
    component.save();

    expect(failed).toHaveBeenCalledWith('儲存失敗，請稍後再試');
  });

  it('emits cancelled without saving', () => {
    const { component, serviceSpy } = setup({ item: existing });
    const cancelled = jasmine.createSpy('cancelled');
    component.cancelled.subscribe(cancelled);

    component.cancel();

    expect(cancelled).toHaveBeenCalled();
    expect(serviceSpy.update).not.toHaveBeenCalled();
  });
});
