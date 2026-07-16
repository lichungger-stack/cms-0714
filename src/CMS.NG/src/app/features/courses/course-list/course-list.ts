import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin, switchMap } from 'rxjs';

import { TableModule } from 'primeng/table';
import { ButtonModule } from 'primeng/button';
import { DrawerModule } from 'primeng/drawer';
import { InputTextModule } from 'primeng/inputtext';
import { InputNumberModule } from 'primeng/inputnumber';
import { CheckboxModule } from 'primeng/checkbox';
import { AutoFocusModule } from 'primeng/autofocus';
import { SelectModule } from 'primeng/select';
import { DatePickerModule } from 'primeng/datepicker';
import { TooltipModule } from 'primeng/tooltip';
import { ToastModule } from 'primeng/toast';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { MessageService, ConfirmationService } from 'primeng/api';

import { CourseService } from '@core/services/course.service';
import { Course, CourseQuery, CourseRequest } from '@core/models/course.model';
import { PartnerLookup } from '@core/models/partner.model';
import { CourseGroupLookup } from '@core/models/course-group.model';
import { PublishStatusLookup } from '@core/models/publish-status.model';
import { fromIso, toIso } from '@core/utils/date.util';

const FILTERS_KEY = 'course-list-filters';
const SORT_KEY = 'course-list-sort';
const PAGE_KEY = 'course-list-page';

/**
 * The list columns that can be edited in place. pkid (the PK) plus the two FK label columns
 * (partnerName, courseGroupDescription) are deliberately absent — they stay read-only.
 */
export type EditableField =
  | 'displayOrder'
  | 'courseId'
  | 'prodCourseId'
  | 'title'
  | 'publishStatusPkid'
  | 'scheduleOn'
  | 'scheduleOff'
  | 'hour'
  | 'listPrice'
  | 'learningCredit'
  | 'canRepeat';

const EDITABLE_FIELDS: readonly EditableField[] = [
  'displayOrder',
  'courseId',
  'prodCourseId',
  'title',
  'publishStatusPkid',
  'scheduleOn',
  'scheduleOff',
  'hour',
  'listPrice',
  'learningCredit',
  'canRepeat',
];

/** Free-text columns that are NOT NULL in the schema — an inline edit may not blank them. */
const REQUIRED_TEXT_FIELDS: readonly EditableField[] = ['title', 'courseId', 'prodCourseId'];

/** Columns that must hold a number and may not go negative. */
const NON_NEGATIVE_FIELDS: readonly EditableField[] = ['hour', 'listPrice', 'learningCredit'];

/** Which cell is open for editing, and the value being edited in it. */
interface EditingCell {
  pkid: number;
  field: EditableField;
}

/** The one member of a PrimeNG overlay editor (p-select / p-datepicker) the blur guard needs. */
interface OverlayEditor {
  overlayVisible?: boolean | null;
}

/** Blank filter — also the shape restored from sessionStorage. */
const emptyFilter = (): CourseQuery => ({
  keyword: null,
  partnerPkid: null,
  courseGroupPkid: null,
  publishStatusPkid: null,
  scheduleOnFrom: null,
  scheduleOnTo: null,
  scheduleOffFrom: null,
  scheduleOffTo: null,
  canRepeat: null,
});

@Component({
  selector: 'app-course-list',
  imports: [
    CommonModule,
    FormsModule,
    RouterLink,
    TableModule,
    ButtonModule,
    DrawerModule,
    InputTextModule,
    InputNumberModule,
    CheckboxModule,
    AutoFocusModule,
    SelectModule,
    DatePickerModule,
    TooltipModule,
    ToastModule,
    ConfirmDialogModule,
  ],
  providers: [MessageService, ConfirmationService],
  templateUrl: './course-list.html',
  styleUrl: './course-list.scss',
})
export class CourseList implements OnInit {
  private readonly service = inject(CourseService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly messages = inject(MessageService);
  private readonly confirm = inject(ConfirmationService);

  protected readonly courses = signal<Course[]>([]);
  protected readonly loading = signal(false);
  protected readonly filterOpen = signal(false);

  // Filter-drawer dropdown options.
  protected readonly partners = signal<PartnerLookup[]>([]);
  protected readonly courseGroups = signal<CourseGroupLookup[]>([]);
  protected readonly publishStatuses = signal<PublishStatusLookup[]>([]);
  protected readonly repeatOptions = [
    { label: '是', value: true },
    { label: '否', value: false },
  ];

  // Filter model (bound in the drawer). The two date pairs bind Date objects and are
  // converted to 'yyyy-MM-dd' only when the query is sent.
  protected filter: CourseQuery = emptyFilter();
  protected scheduleOnFrom: Date | null = null;
  protected scheduleOnTo: Date | null = null;
  protected scheduleOffFrom: Date | null = null;
  protected scheduleOffTo: Date | null = null;

  // Persisted paging / sorting.
  protected first = 0;
  protected rows = 20;
  protected sortField = 'displayOrder';
  protected sortOrder = 1;

  ngOnInit(): void {
    this.restoreState();
    this.applyIncomingParams();

    // Lookups drive the drawer's dropdowns only — the table's FK labels come JOINed from the
    // API, so the list can render before these resolve.
    forkJoin({
      partners: this.service.getPartners(),
      courseGroups: this.service.getCourseGroups(),
      publishStatuses: this.service.getPublishStatuses(),
    }).subscribe({
      next: ({ partners, courseGroups, publishStatuses }) => {
        this.partners.set(partners);
        this.courseGroups.set(courseGroups);
        this.publishStatuses.set(publishStatuses);
      },
      error: () =>
        this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得搜尋選項' }),
    });

    this.load();
  }

  private restoreState(): void {
    const f = sessionStorage.getItem(FILTERS_KEY);
    if (f) {
      this.filter = { ...this.filter, ...JSON.parse(f) };
      this.scheduleOnFrom = fromIso(this.filter.scheduleOnFrom);
      this.scheduleOnTo = fromIso(this.filter.scheduleOnTo);
      this.scheduleOffFrom = fromIso(this.filter.scheduleOffFrom);
      this.scheduleOffTo = fromIso(this.filter.scheduleOffTo);
    }

    const s = sessionStorage.getItem(SORT_KEY);
    if (s) {
      const parsed = JSON.parse(s);
      this.sortField = parsed.sortField ?? this.sortField;
      this.sortOrder = parsed.sortOrder ?? this.sortOrder;
    }

    const p = sessionStorage.getItem(PAGE_KEY);
    if (p) {
      const parsed = JSON.parse(p);
      this.first = parsed.first ?? 0;
      this.rows = parsed.rows ?? 20;
    }
  }

  /**
   * Cross-entity navigation (e.g. /courses?partnerPkid=3 from a Partner detail page)
   * overrides any saved filter state.
   */
  private applyIncomingParams(): void {
    const params = this.route.snapshot.queryParamMap;
    const partnerPkid = params.get('partnerPkid');
    const courseGroupPkid = params.get('courseGroupPkid');
    if (partnerPkid === null && courseGroupPkid === null) return;

    this.filter = emptyFilter();
    this.clearDatePickers();
    if (partnerPkid !== null) this.filter.partnerPkid = Number(partnerPkid);
    if (courseGroupPkid !== null) this.filter.courseGroupPkid = Number(courseGroupPkid);
    this.first = 0;
  }

  load(): void {
    this.cancelEdit(); // a reload replaces the row objects an open editor points at
    this.loading.set(true);
    this.service.query(this.filter).subscribe({
      next: (data) => {
        this.courses.set(data);
        this.loading.set(false);
      },
      error: () => {
        this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得課程資料' });
        this.loading.set(false);
      },
    });
  }

  applyFilter(): void {
    this.filter.scheduleOnFrom = toIso(this.scheduleOnFrom);
    this.filter.scheduleOnTo = toIso(this.scheduleOnTo);
    this.filter.scheduleOffFrom = toIso(this.scheduleOffFrom);
    this.filter.scheduleOffTo = toIso(this.scheduleOffTo);

    sessionStorage.setItem(FILTERS_KEY, JSON.stringify(this.filter));
    this.first = 0;
    this.persistPage();
    this.filterOpen.set(false);
    this.load();
  }

  clearFilter(): void {
    this.filter = emptyFilter();
    this.clearDatePickers();
    sessionStorage.removeItem(FILTERS_KEY);
    this.first = 0;
    this.persistPage();
    this.load();
  }

  private clearDatePickers(): void {
    this.scheduleOnFrom = null;
    this.scheduleOnTo = null;
    this.scheduleOffFrom = null;
    this.scheduleOffTo = null;
  }

  onSort(event: { field?: string; order?: number }): void {
    this.sortField = event.field ?? this.sortField;
    this.sortOrder = event.order ?? this.sortOrder;
    sessionStorage.setItem(
      SORT_KEY,
      JSON.stringify({ sortField: this.sortField, sortOrder: this.sortOrder }),
    );
  }

  onPage(event: { first?: number; rows?: number }): void {
    this.first = event.first ?? 0;
    this.rows = event.rows ?? this.rows;
    this.persistPage();
  }

  private persistPage(): void {
    sessionStorage.setItem(PAGE_KEY, JSON.stringify({ first: this.first, rows: this.rows }));
  }

  add(): void {
    this.router.navigate(['/courses/new']);
  }

  // ---- In-place editing -------------------------------------------------------------------
  //
  // PrimeNG's own pEditableColumn directive opens the editor on a *single* click, which the spec
  // rules out, and it offers no dblclick mode. So the cell state is held here and the template
  // drives it from (dblclick); the editors themselves are the usual PrimeNG inputs.

  protected readonly editing = signal<EditingCell | null>(null);
  protected readonly editError = signal<string | null>(null);
  protected readonly savingCell = signal(false);

  /** Bound to whichever editor is open — a string, number, Date or boolean per field. */
  protected editValue: unknown = null;

  protected isEditing(course: Course, field: EditableField): boolean {
    const cell = this.editing();
    return cell !== null && cell.pkid === course.pkid && cell.field === field;
  }

  /** Opens a cell for editing. Only ever called from (dblclick) — single click must not edit. */
  startEdit(course: Course, field: EditableField): void {
    // Ignore a double-click landing elsewhere while a save is still in flight, and refuse any
    // field outside the editable set (belt-and-braces against a template typo).
    if (this.savingCell() || !EDITABLE_FIELDS.includes(field)) return;

    this.editing.set({ pkid: course.pkid, field });
    this.editError.set(null);
    this.editValue =
      field === 'scheduleOn' || field === 'scheduleOff'
        ? fromIso(course[field])
        : course[field];
  }

  /**
   * Blur handler: validate, then persist via the Course update endpoint. A validation failure
   * keeps the cell open and shows the message inline; a failed save reverts and toasts.
   */
  commitEdit(course: Course, field: EditableField): void {
    if (!this.isEditing(course, field) || this.savingCell()) return;

    const error = this.validate(course, field, this.editValue);
    if (error) {
      this.editError.set(error);
      return;
    }

    if (!this.hasChanged(course, field, this.editValue)) {
      this.cancelEdit();
      return;
    }

    this.persist(course, field, this.editValue);
  }

  /**
   * Blur handler for the editors that own an overlay — 上架狀態's p-select and the two date
   * pickers. Clicking inside the panel blurs the input: the option / day cell is a plain span
   * and PrimeNG puts no preventDefault on its mousedown. Committing on that blur would tear the
   * editor down before the click landed, so the pick would be dropped and the cell would close
   * unchanged. While the panel is open the blur is ignored; the panel's close event commits.
   */
  commitFromOverlay(editor: OverlayEditor, course: Course, field: EditableField): void {
    if (editor.overlayVisible) return;
    this.commitEdit(course, field);
  }

  /** Closes the editor without saving (Escape, or a no-op edit). */
  cancelEdit(): void {
    this.editing.set(null);
    this.editError.set(null);
    this.editValue = null;
  }

  /** Returns an error message for an invalid value, or null when the value is acceptable. */
  private validate(course: Course, field: EditableField, value: unknown): string | null {
    if (REQUIRED_TEXT_FIELDS.includes(field)) {
      return typeof value === 'string' && value.trim().length > 0 ? null : '此欄位為必填，不可清空';
    }

    if (field === 'publishStatusPkid') {
      return value === null || value === undefined ? '此欄位為必填，不可清空' : null;
    }

    if (field === 'displayOrder' || NON_NEGATIVE_FIELDS.includes(field)) {
      if (value === null || value === undefined || value === '') return '此欄位為必填，不可清空';
      const n = Number(value);
      if (!Number.isFinite(n)) return '請輸入有效的數字';
      if (n < 0 && NON_NEGATIVE_FIELDS.includes(field)) return '不可為負數';
      return null;
    }

    if (field === 'scheduleOn' || field === 'scheduleOff') {
      if (!(value instanceof Date) || Number.isNaN(value.getTime())) return '請輸入有效的日期';
      // The other end of the range comes from the row's persisted value — only one cell is ever
      // open at a time, so the unedited side is always current.
      const on = field === 'scheduleOn' ? value : fromIso(course.scheduleOn);
      const off = field === 'scheduleOff' ? value : fromIso(course.scheduleOff);
      if (on && off && on > off) return '上架日期不可晚於下架日期';
      return null;
    }

    return null; // canRepeat — a checkbox cannot produce an invalid value.
  }

  private hasChanged(course: Course, field: EditableField, value: unknown): boolean {
    if (field === 'scheduleOn' || field === 'scheduleOff') {
      return toIso(value as Date) !== course[field];
    }
    if (REQUIRED_TEXT_FIELDS.includes(field)) {
      return (value as string).trim() !== course[field as 'title'];
    }
    if (field === 'displayOrder' || NON_NEGATIVE_FIELDS.includes(field)) {
      return Number(value) !== course[field as 'hour'];
    }
    return value !== course[field as 'canRepeat'];
  }

  /**
   * Saves one edited cell. The list rows come from POST /query, which leaves certificationPkids
   * and jobCategoryPkids empty to avoid an N+1 — but PUT /api/courses delete-then-reinserts both
   * junction tables from those arrays. Building the request from a list row would therefore wipe
   * every 認證 / 職務類別 assignment on the course, so we re-read the full record first and
   * overlay just the edited field onto it.
   */
  private persist(course: Course, field: EditableField, value: unknown): void {
    this.savingCell.set(true);
    this.service
      .getById(course.pkid)
      .pipe(switchMap((full) => this.service.update(this.toRequest(full, field, value))))
      .subscribe({
        next: (saved) => {
          // The row object is only replaced on success, so the failure path below has nothing
          // to undo — the cell still holds its previous value.
          this.courses.update((list) => list.map((c) => (c.pkid === saved.pkid ? saved : c)));
          this.savingCell.set(false);
          this.cancelEdit();
          this.messages.add({ severity: 'success', summary: '已儲存', detail: saved.courseId });
        },
        error: (err) => {
          this.savingCell.set(false);
          this.cancelEdit();
          const detail =
            err?.status === 400 ? '欄位內容不符合規則，已還原' : '儲存失敗，已還原原值';
          this.messages.add({ severity: 'error', summary: '儲存失敗', detail });
        },
      });
  }

  /** Full record + the one edited field. `full` carries the N-N lists that PUT rewrites. */
  private toRequest(full: Course, field: EditableField, value: unknown): CourseRequest {
    const request: CourseRequest = {
      pkid: full.pkid,
      title: full.title,
      officialTitle: full.officialTitle,
      courseId: full.courseId,
      prodCourseId: full.prodCourseId,
      friendlyUrl: full.friendlyUrl,
      displayOrder: full.displayOrder,
      partnerPkid: full.partnerPkid,
      courseGroupPkid: full.courseGroupPkid,
      publishStatusPkid: full.publishStatusPkid,
      scheduleOn: full.scheduleOn,
      scheduleOff: full.scheduleOff,
      hour: full.hour,
      listPrice: full.listPrice,
      learningCredit: full.learningCredit,
      material: full.material,
      objective: full.objective,
      target: full.target,
      prerequisites: full.prerequisites,
      outline: full.outline,
      towardCertOrExam: full.towardCertOrExam,
      note: full.note,
      otherInfo: full.otherInfo,
      canRepeat: full.canRepeat,
      certificationPkids: full.certificationPkids ?? [],
      jobCategoryPkids: full.jobCategoryPkids ?? [],
    };

    switch (field) {
      case 'title':
      case 'courseId':
      case 'prodCourseId':
        request[field] = (value as string).trim();
        break;
      case 'scheduleOn':
      case 'scheduleOff':
        // toIso() keeps local components — this UTC+8 machine would shift a naive conversion.
        request[field] = toIso(value as Date)!;
        break;
      case 'displayOrder':
      case 'hour':
      case 'listPrice':
      case 'learningCredit':
      case 'publishStatusPkid':
        request[field] = Number(value);
        break;
      case 'canRepeat':
        request.canRepeat = value as boolean;
        break;
    }
    return request;
  }

  view(course: Course): void {
    this.router.navigate(['/courses', course.pkid]);
  }

  edit(course: Course): void {
    this.router.navigate(['/courses', course.pkid, 'edit']);
  }

  remove(course: Course): void {
    this.confirm.confirm({
      message: `確定要刪除主代碼 <b>${course.pkid}</b>「${course.title}」？`,
      header: '刪除確認',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: '刪除',
      rejectLabel: '取消',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => {
        this.service.delete(course.pkid).subscribe({
          next: () => {
            this.messages.add({ severity: 'success', summary: '已刪除', detail: course.courseId });
            this.load();
          },
          error: (err) => {
            const detail =
              err?.status === 409
                ? '此課程仍被課程問答／相關連結／熱門課程參照，無法刪除'
                : course.courseId;
            this.messages.add({ severity: 'error', summary: '刪除失敗', detail });
          },
        });
      },
    });
  }
}
