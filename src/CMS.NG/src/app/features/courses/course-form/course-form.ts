import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { InputNumberModule } from 'primeng/inputnumber';
import { TextareaModule } from 'primeng/textarea';
import { SelectModule } from 'primeng/select';
import { MultiSelectModule } from 'primeng/multiselect';
import { DatePickerModule } from 'primeng/datepicker';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { ToastModule } from 'primeng/toast';
import { MessageService } from 'primeng/api';

import { CourseService } from '@core/services/course.service';
import {
  CertificationLookup,
  CourseRequest,
  JobCategoryLookup,
} from '@core/models/course.model';
import { PartnerLookup } from '@core/models/partner.model';
import { CourseGroupLookup } from '@core/models/course-group.model';
import { PublishStatusLookup } from '@core/models/publish-status.model';
import { fromIso, toIso } from '@core/utils/date.util';

/** 下架日期 must not precede 上架日期 (a UI rule; the API enforces it too). */
function scheduleRangeValidator(group: AbstractControl): ValidationErrors | null {
  const on = group.get('scheduleOn')?.value as Date | null;
  const off = group.get('scheduleOff')?.value as Date | null;
  if (!on || !off) return null;
  return off < on ? { scheduleRange: true } : null;
}

@Component({
  selector: 'app-course-form',
  imports: [
    CommonModule,
    ReactiveFormsModule,
    ButtonModule,
    InputTextModule,
    InputNumberModule,
    TextareaModule,
    SelectModule,
    MultiSelectModule,
    DatePickerModule,
    ToggleSwitchModule,
    ToastModule,
  ],
  providers: [MessageService],
  templateUrl: './course-form.html',
  styleUrl: './course-form.scss',
})
export class CourseForm implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(CourseService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  protected readonly isEdit = signal(false);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);

  protected readonly partners = signal<PartnerLookup[]>([]);
  protected readonly courseGroups = signal<CourseGroupLookup[]>([]);
  protected readonly publishStatuses = signal<PublishStatusLookup[]>([]);
  protected readonly certifications = signal<CertificationLookup[]>([]);
  protected readonly jobCategories = signal<JobCategoryLookup[]>([]);

  private pkid = 0;

  protected readonly form = this.fb.group(
    {
      title: ['', [Validators.required, Validators.maxLength(200)]],
      officialTitle: [null as string | null, [Validators.maxLength(300)]],
      courseId: ['', [Validators.required, Validators.maxLength(50)]],
      prodCourseId: ['', [Validators.required, Validators.maxLength(50)]],
      friendlyUrl: ['', [Validators.required, Validators.maxLength(100)]],
      displayOrder: [0 as number, [Validators.required]],
      partnerPkid: [null as number | null, [Validators.required]],
      courseGroupPkid: [null as number | null],
      publishStatusPkid: [null as number | null, [Validators.required]],
      scheduleOn: [null as Date | null, [Validators.required]],
      scheduleOff: [null as Date | null, [Validators.required]],
      hour: [0 as number, [Validators.required]],
      listPrice: [0 as number, [Validators.required]],
      learningCredit: [0 as number, [Validators.required]],
      material: [null as string | null, [Validators.maxLength(500)]],
      objective: [null as string | null, [Validators.maxLength(4000)]],
      target: [null as string | null, [Validators.maxLength(500)]],
      prerequisites: [null as string | null, [Validators.maxLength(4000)]],
      outline: [null as string | null],
      towardCertOrExam: [null as string | null],
      note: [null as string | null, [Validators.maxLength(4000)]],
      otherInfo: [null as string | null, [Validators.maxLength(4000)]],
      canRepeat: [false],
      certificationPkids: [[] as number[]],
      jobCategoryPkids: [[] as number[]],
    },
    { validators: scheduleRangeValidator },
  );

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    this.isEdit.set(id != null);
    this.pkid = id ? Number(id) : 0;

    forkJoin({
      partners: this.service.getPartners(),
      courseGroups: this.service.getCourseGroups(),
      publishStatuses: this.service.getPublishStatuses(),
      certifications: this.service.getCertifications(),
      jobCategories: this.service.getJobCategories(),
      course: id ? this.service.getById(Number(id)) : of(null),
    }).subscribe({
      next: ({ partners, courseGroups, publishStatuses, certifications, jobCategories, course }) => {
        this.partners.set(partners);
        this.courseGroups.set(courseGroups);
        this.publishStatuses.set(publishStatuses);
        this.certifications.set(certifications);
        this.jobCategories.set(jobCategories);

        if (course) {
          this.form.patchValue({
            title: course.title,
            officialTitle: course.officialTitle,
            courseId: course.courseId,
            prodCourseId: course.prodCourseId,
            friendlyUrl: course.friendlyUrl,
            displayOrder: course.displayOrder,
            partnerPkid: course.partnerPkid,
            courseGroupPkid: course.courseGroupPkid,
            publishStatusPkid: course.publishStatusPkid,
            scheduleOn: fromIso(course.scheduleOn),
            scheduleOff: fromIso(course.scheduleOff),
            hour: course.hour,
            listPrice: course.listPrice,
            learningCredit: course.learningCredit,
            material: course.material,
            objective: course.objective,
            target: course.target,
            prerequisites: course.prerequisites,
            outline: course.outline,
            towardCertOrExam: course.towardCertOrExam,
            note: course.note,
            otherInfo: course.otherInfo,
            canRepeat: course.canRepeat,
            certificationPkids: course.certificationPkids,
            jobCategoryPkids: course.jobCategoryPkids,
          });
        }
        this.loading.set(false);
      },
      error: () => {
        this.messages.add({ severity: 'error', summary: '載入失敗', detail: '無法取得資料' });
        this.loading.set(false);
      },
    });
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const request: CourseRequest = {
      pkid: this.pkid,
      title: raw.title!,
      officialTitle: raw.officialTitle ?? null,
      courseId: raw.courseId!,
      prodCourseId: raw.prodCourseId!,
      friendlyUrl: raw.friendlyUrl!,
      displayOrder: raw.displayOrder ?? 0,
      partnerPkid: raw.partnerPkid!,
      courseGroupPkid: raw.courseGroupPkid ?? null,
      publishStatusPkid: raw.publishStatusPkid!,
      // Local components only — toIso()/fromIso() keep UTC+8 off the day boundary.
      scheduleOn: toIso(raw.scheduleOn)!,
      scheduleOff: toIso(raw.scheduleOff)!,
      hour: raw.hour ?? 0,
      listPrice: raw.listPrice ?? 0,
      learningCredit: raw.learningCredit ?? 0,
      material: raw.material ?? null,
      objective: raw.objective ?? null,
      target: raw.target ?? null,
      prerequisites: raw.prerequisites ?? null,
      outline: raw.outline ?? null,
      towardCertOrExam: raw.towardCertOrExam ?? null,
      note: raw.note ?? null,
      otherInfo: raw.otherInfo ?? null,
      canRepeat: raw.canRepeat ?? false,
      certificationPkids: raw.certificationPkids ?? [],
      jobCategoryPkids: raw.jobCategoryPkids ?? [],
    };

    this.saving.set(true);
    const op$ = this.isEdit() ? this.service.update(request) : this.service.create(request);
    op$.subscribe({
      next: (saved) => {
        this.messages.add({ severity: 'success', summary: '已儲存', detail: request.courseId });
        this.router.navigate(['/courses', this.isEdit() ? this.pkid : saved.pkid]);
      },
      error: () => {
        this.saving.set(false);
        this.messages.add({ severity: 'error', summary: '錯誤', detail: '儲存失敗，請稍後再試' });
      },
    });
  }

  cancel(): void {
    if (this.isEdit()) {
      this.router.navigate(['/courses', this.pkid]);
    } else {
      this.router.navigate(['/courses']);
    }
  }

  protected invalid(control: string): boolean {
    const c = this.form.get(control);
    return !!c && c.invalid && (c.dirty || c.touched);
  }

  /** Read-only 主代碼 shown in edit mode (IDENTITY PK — hidden on create). */
  protected get pkidDisplay(): number {
    return this.pkid;
  }

  protected get scheduleRangeInvalid(): boolean {
    return this.form.hasError('scheduleRange') && !!this.form.get('scheduleOff')?.touched;
  }
}
