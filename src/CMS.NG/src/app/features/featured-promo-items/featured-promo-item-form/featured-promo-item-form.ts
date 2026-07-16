import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { AutoCompleteModule } from 'primeng/autocomplete';

import { FeaturedPromoItemService } from '@core/services/featured-promo-item.service';
import {
  FeaturedPromoItem,
  FeaturedPromoItemRequest,
  PromoCodeLookup,
} from '@core/models/featured-promo-item.model';

/** The three fields Copy carries to a Paste — a FeaturedPromoItem minus its cell coordinates. */
export interface PromoSeed {
  promotionPkid: number;
  promoCode: string;
  topic: string;
  description: string;
}

/**
 * The inline Edit / New panel that opens inside one board cell (see `ui-update.spec.png` /
 * `ui-new.spec.png`). Not routed — the board renders it in place of a row, so the cell
 * coordinates arrive as inputs and only PromoCode / Topic / Description are editable.
 *
 * Three ways in: Edit an existing row (`item`), New on an empty cell (neither input),
 * or Paste into an empty cell (`seed` from the board's clipboard).
 */
@Component({
  selector: 'app-featured-promo-item-form',
  imports: [CommonModule, ReactiveFormsModule, ButtonModule, InputTextModule, AutoCompleteModule],
  templateUrl: './featured-promo-item-form.html',
  styleUrl: './featured-promo-item-form.scss',
})
export class FeaturedPromoItemForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(FeaturedPromoItemService);

  // Cell coordinates — fixed by which cell was clicked, so they are never form fields.
  readonly scheduleOn = input.required<string>();
  readonly trainingCenterPkid = input.required<number>();
  readonly slot = input.required<number>();

  /** The row being edited; null for New / Paste. */
  readonly item = input<FeaturedPromoItem | null>(null);

  /** Copied values to pre-fill a New form (the Paste action). */
  readonly seed = input<PromoSeed | null>(null);

  readonly saved = output<FeaturedPromoItem>();
  readonly cancelled = output<void>();
  readonly failed = output<string>();

  protected readonly saving = signal(false);
  protected readonly suggestions = signal<PromoCodeLookup[]>([]);

  protected readonly form = this.fb.group({
    // forceSelection means this control holds the picked PromoCodeLookup, not a bare string —
    // that is what carries pkid through to Promotion_pkid on save.
    promo: [null as PromoCodeLookup | null, [Validators.required]],
    topic: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', [Validators.required, Validators.maxLength(300)]],
  });

  protected get isEdit(): boolean {
    return this.item() !== null;
  }

  ngOnInit(): void {
    const item = this.item();
    if (item) {
      this.form.patchValue({
        // Only pkid and promoCode are known for an existing row; the promo's own topic/description
        // are irrelevant here because the prefill never overwrites filled fields.
        promo: { pkid: item.promotionPkid, promoCode: item.promoCode, topic: '', description: '' },
        topic: item.topic,
        description: item.description,
      });
      return;
    }

    const seed = this.seed();
    if (seed) {
      this.form.patchValue({
        promo: {
          pkid: seed.promotionPkid,
          promoCode: seed.promoCode,
          topic: seed.topic,
          description: seed.description,
        },
        topic: seed.topic,
        description: seed.description,
      });
    }
  }

  /** p-autoComplete completeMethod — the API does the matching and caps the result. */
  protected search(event: { query: string }): void {
    this.service.searchPromoCodes(event.query).subscribe({
      next: (rows) => this.suggestions.set(rows),
      error: () => this.suggestions.set([]),
    });
  }

  /**
   * Picking a PromoCode fills Topic / Description from the promo, but only while they are still
   * blank — FeaturedPromoItem owns its own copies, so hand-written text is never clobbered.
   */
  protected onPromoSelected(event: { value: PromoCodeLookup }): void {
    const promo = event.value;
    const patch: { topic?: string; description?: string } = {};
    if (!this.form.controls.topic.value?.trim()) patch.topic = promo.topic;
    if (!this.form.controls.description.value?.trim()) patch.description = promo.description;
    if (Object.keys(patch).length) this.form.patchValue(patch);
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const request: FeaturedPromoItemRequest = {
      pkid: this.item()?.pkid ?? 0,
      scheduleOn: this.scheduleOn(),
      trainingCenterPkid: this.trainingCenterPkid(),
      slot: this.slot(),
      promotionPkid: raw.promo!.pkid,
      topic: raw.topic!.trim(),
      description: raw.description!.trim(),
    };

    this.saving.set(true);
    const op$ = this.isEdit ? this.service.update(request) : this.service.create(request);
    op$.subscribe({
      next: (item) => {
        this.saving.set(false);
        this.saved.emit(item);
      },
      error: (err) => {
        this.saving.set(false);
        this.failed.emit(
          err?.status === 409 ? '此日期／中心／順序已有資料' : '儲存失敗，請稍後再試',
        );
      },
    });
  }

  cancel(): void {
    this.cancelled.emit();
  }

  protected invalid(control: 'promo' | 'topic' | 'description'): boolean {
    const c = this.form.get(control);
    return !!c && c.invalid && (c.dirty || c.touched);
  }
}
