/** Response model for a FeaturedPromoItem (mirrors CMS.API FeaturedPromoItem). */
export interface FeaturedPromoItem {
  pkid: number;
  /** DateOnly — 'yyyy-MM-dd'. */
  scheduleOn: string;
  trainingCenterPkid: number;
  /** JOINed label — TrainingCenter.Name. */
  trainingCenterName: string;
  /** 1..3 — unique per (scheduleOn, trainingCenterPkid). */
  slot: number;
  promotionPkid: number;
  /** JOINed label — Promotion2.PromoCode (the board never shows the raw pkid). */
  promoCode: string;
  topic: string;
  description: string;
}

/** Write DTO for create / update — FK pkids only, no JOINed labels. */
export interface FeaturedPromoItemRequest {
  /** Ignored on create (IDENTITY); the immutable key on update. */
  pkid: number;
  scheduleOn: string;
  trainingCenterPkid: number;
  slot: number;
  promotionPkid: number;
  topic: string;
  description: string;
}

/** Board query — one TrainingCenter tab, one Monday–Sunday week. */
export interface FeaturedPromoItemQuery {
  trainingCenterPkid?: number | null;
  /** Any date in the wanted week; the API snaps it to that week's Monday. */
  weekStart?: string | null;
}

/** Slim Promotion2 row for the PromoCode autocomplete. */
export interface PromoCodeLookup {
  pkid: number;
  promoCode: string;
  topic: string;
  description: string;
}
