import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';

import { ToastModule } from 'primeng/toast';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { MessageService, ConfirmationService } from 'primeng/api';

import { FeaturedPromoItemService } from '@core/services/featured-promo-item.service';
import { FeaturedPromoItem } from '@core/models/featured-promo-item.model';
import { TrainingCenterLookup } from '@core/models/training-center.model';
import { fromIso, toIso } from '@core/utils/date.util';
import { addDays, formatDayHeader, formatMonthDay, startOfWeek } from '@core/utils/week.util';
import {
  FeaturedPromoItemForm,
  PromoSeed,
} from '../featured-promo-item-form/featured-promo-item-form';

const CENTER_KEY = 'featured-promo-item-list-center';
const WEEK_KEY = 'featured-promo-item-list-week';
const CLIPBOARD_KEY = 'featured-promo-item-list-clipboard';

/** The board renders exactly three slots per day — mirrors the API's 1..3 range. */
const SLOTS = [1, 2, 3] as const;

/** One slot row: the item that fills it, or null for an empty cell. */
interface BoardCell {
  slot: number;
  iso: string;
  item: FeaturedPromoItem | null;
}

/** One day group — a '3/16 (一)' header over its three slot rows. */
interface BoardDay {
  iso: string;
  header: string;
  cells: BoardCell[];
}

/** Which cell has its inline form open, and what that form was seeded with. */
interface EditTarget {
  key: string;
  iso: string;
  slot: number;
  item: FeaturedPromoItem | null;
  seed: PromoSeed | null;
}

const cellKey = (iso: string, slot: number): string => `${iso}#${slot}`;

/**
 * The FeaturedPromoItem weekly board (上稿作業): a TrainingCenter tab strip over a Monday–Sunday
 * week, each day showing its three slots. Unlike the other features there is no separate
 * detail/form page — Edit / New / Paste all open `FeaturedPromoItemForm` inline in the cell.
 */
@Component({
  selector: 'app-featured-promo-item-list',
  imports: [CommonModule, ToastModule, ConfirmDialogModule, FeaturedPromoItemForm],
  providers: [MessageService, ConfirmationService],
  templateUrl: './featured-promo-item-list.html',
  styleUrl: './featured-promo-item-list.scss',
})
export class FeaturedPromoItemList implements OnInit {
  private readonly service = inject(FeaturedPromoItemService);
  private readonly messages = inject(MessageService);
  private readonly confirm = inject(ConfirmationService);

  protected readonly centers = signal<TrainingCenterLookup[]>([]);
  protected readonly activeCenterPkid = signal<number | null>(null);
  protected readonly weekStart = signal<Date>(startOfWeek(new Date()));
  protected readonly items = signal<FeaturedPromoItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly clipboard = signal<PromoSeed | null>(null);
  protected readonly editing = signal<EditTarget | null>(null);

  /** The week's seven day-groups, each row resolved to its item (or null when the slot is free). */
  protected readonly board = computed<BoardDay[]>(() => {
    const byCell = new Map<string, FeaturedPromoItem>();
    for (const item of this.items()) byCell.set(cellKey(item.scheduleOn, item.slot), item);

    const monday = this.weekStart();
    return Array.from({ length: 7 }, (_, i) => {
      const day = addDays(monday, i);
      const iso = toIso(day)!;
      return {
        iso,
        header: formatDayHeader(day),
        cells: SLOTS.map((slot) => ({ slot, iso, item: byCell.get(cellKey(iso, slot)) ?? null })),
      };
    });
  });

  /** '3/16 -- 3/22' — the week navigator's label. */
  protected readonly weekLabel = computed(
    () => `${formatMonthDay(this.weekStart())} -- ${formatMonthDay(addDays(this.weekStart(), 6))}`,
  );

  ngOnInit(): void {
    this.restoreState();

    this.service.getTrainingCenters().subscribe({
      next: (centers) => {
        this.centers.set(centers);
        // Default to the first tab unless a saved one is still valid.
        const saved = this.activeCenterPkid();
        const known = saved !== null && centers.some((c) => c.pkid === saved);
        if (!known) this.activeCenterPkid.set(centers[0]?.pkid ?? null);
        this.load();
      },
      error: () => {
        this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得中心清單' });
        this.load();
      },
    });
  }

  private restoreState(): void {
    const center = sessionStorage.getItem(CENTER_KEY);
    if (center) this.activeCenterPkid.set(Number(center));

    const week = sessionStorage.getItem(WEEK_KEY);
    const parsed = fromIso(week);
    if (parsed) this.weekStart.set(startOfWeek(parsed));

    const clip = sessionStorage.getItem(CLIPBOARD_KEY);
    if (clip) this.clipboard.set(JSON.parse(clip) as PromoSeed);
  }

  load(): void {
    this.loading.set(true);
    this.service
      .query({ trainingCenterPkid: this.activeCenterPkid(), weekStart: toIso(this.weekStart()) })
      .subscribe({
        next: (data) => {
          this.items.set(data);
          this.loading.set(false);
        },
        error: () => {
          this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得上稿資料' });
          this.loading.set(false);
        },
      });
  }

  selectCenter(pkid: number): void {
    if (this.activeCenterPkid() === pkid) return;
    this.activeCenterPkid.set(pkid);
    sessionStorage.setItem(CENTER_KEY, String(pkid));
    this.editing.set(null);
    this.load();
  }

  prevWeek(): void {
    this.shiftWeek(-7);
  }

  nextWeek(): void {
    this.shiftWeek(7);
  }

  private shiftWeek(days: number): void {
    const next = addDays(this.weekStart(), days);
    this.weekStart.set(next);
    sessionStorage.setItem(WEEK_KEY, toIso(next)!);
    this.editing.set(null);
    this.load();
  }

  /** Edit on a filled cell, or New on an empty one — same form, seeded differently. */
  edit(cell: BoardCell): void {
    this.editing.set({
      key: cellKey(cell.iso, cell.slot),
      iso: cell.iso,
      slot: cell.slot,
      item: cell.item,
      seed: null,
    });
  }

  /** Copy holds the promo values only; the target cell's own date/slot always win on Paste. */
  copy(item: FeaturedPromoItem): void {
    const seed: PromoSeed = {
      promotionPkid: item.promotionPkid,
      promoCode: item.promoCode,
      topic: item.topic,
      description: item.description,
    };
    this.clipboard.set(seed);
    sessionStorage.setItem(CLIPBOARD_KEY, JSON.stringify(seed));
    this.messages.add({ severity: 'info', summary: '已複製', detail: item.promoCode });
  }

  paste(cell: BoardCell): void {
    const seed = this.clipboard();
    if (!seed) return;
    this.editing.set({
      key: cellKey(cell.iso, cell.slot),
      iso: cell.iso,
      slot: cell.slot,
      item: null,
      seed,
    });
  }

  moveDown(item: FeaturedPromoItem): void {
    this.move(this.service.moveDown(item.pkid));
  }

  moveUp(item: FeaturedPromoItem): void {
    this.move(this.service.moveUp(item.pkid));
  }

  // A move swaps two rows server-side, so the board reloads rather than patching one row.
  private move(op$: ReturnType<FeaturedPromoItemService['moveDown']>): void {
    op$.subscribe({
      next: () => this.load(),
      error: (err) => {
        const detail = err?.status === 400 ? '已在最上／最下，無法再移動' : '移動失敗，請稍後再試';
        this.messages.add({ severity: 'error', summary: '移動失敗', detail });
      },
    });
  }

  remove(item: FeaturedPromoItem): void {
    this.confirm.confirm({
      message: `確定要刪除 ${item.scheduleOn} 順序 ${item.slot}「${item.promoCode}」？`,
      header: '刪除確認',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => {
        this.service.delete(item.pkid).subscribe({
          next: () => {
            this.messages.add({ severity: 'success', summary: '已刪除', detail: item.promoCode });
            this.load();
          },
          error: () =>
            this.messages.add({ severity: 'error', summary: '刪除失敗', detail: item.promoCode }),
        });
      },
    });
  }

  onSaved(item: FeaturedPromoItem): void {
    this.editing.set(null);
    this.messages.add({ severity: 'success', summary: '已儲存', detail: item.promoCode });
    this.load();
  }

  onCancelled(): void {
    this.editing.set(null);
  }

  onFailed(detail: string): void {
    this.messages.add({ severity: 'error', summary: '儲存失敗', detail });
  }

  protected isEditing(cell: BoardCell): boolean {
    return this.editing()?.key === cellKey(cell.iso, cell.slot);
  }
}
