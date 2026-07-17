import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin, finalize } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { ToastModule } from 'primeng/toast';
import { TooltipModule } from 'primeng/tooltip';
import { MessageService } from 'primeng/api';

import { CourseService } from '@core/services/course.service';
import { CertificationLookup, Course, JobCategoryLookup } from '@core/models/course.model';
import { courseShowUrl, toQrPngDataUrl } from '@core/utils/qr.util';

@Component({
  selector: 'app-course-detail',
  imports: [CommonModule, RouterLink, ButtonModule, TagModule, ToastModule, TooltipModule],
  providers: [MessageService],
  templateUrl: './course-detail.html',
  styleUrl: './course-detail.scss',
})
export class CourseDetail implements OnInit {
  private readonly service = inject(CourseService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  protected readonly course = signal<Course | null>(null);
  protected readonly loading = signal(true);

  /** True while the server renders the PDF — disables the button and shows a spinner. */
  protected readonly savingPdf = signal(false);

  private readonly certifications = signal<CertificationLookup[]>([]);
  private readonly jobCategories = signal<JobCategoryLookup[]>([]);

  /** The public course page the QR code encodes. */
  protected readonly qrTargetUrl = computed(() => {
    const course = this.course();
    return course ? courseShowUrl(course.pkid, course.courseId) : '';
  });

  /** PNG data URL of `qrTargetUrl`, rendered once the course loads; '' until then. */
  protected readonly qrDataUrl = signal('');

  /** N-N pkids resolved to their labels for display. */
  protected readonly certificationLabels = computed(() => {
    const pkids = this.course()?.certificationPkids ?? [];
    const byPkid = new Map(this.certifications().map((c) => [c.pkid, c.label]));
    return pkids.map((pkid) => byPkid.get(pkid) ?? `#${pkid}`);
  });

  protected readonly jobCategoryLabels = computed(() => {
    const pkids = this.course()?.jobCategoryPkids ?? [];
    const byPkid = new Map(this.jobCategories().map((j) => [j.pkid, j.description]));
    return pkids.map((pkid) => byPkid.get(pkid) ?? `#${pkid}`);
  });

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    forkJoin({
      course: this.service.getById(id),
      certifications: this.service.getCertifications(),
      jobCategories: this.service.getJobCategories(),
    }).subscribe({
      next: ({ course, certifications, jobCategories }) => {
        this.course.set(course);
        this.certifications.set(certifications);
        this.jobCategories.set(jobCategories);
        this.loading.set(false);
        this.renderQr();
      },
      error: () => this.loading.set(false),
    });
  }

  private renderQr(): void {
    const url = this.qrTargetUrl();
    if (!url) return;
    toQrPngDataUrl(url).then(
      (dataUrl) => this.qrDataUrl.set(dataUrl),
      () => this.qrDataUrl.set(''),
    );
  }

  /** Saves the rendered QR code as `{courseId}.png`. */
  downloadQr(): void {
    const course = this.course();
    const dataUrl = this.qrDataUrl();
    if (!course || !dataUrl) return;

    const link = document.createElement('a');
    link.href = dataUrl;
    link.download = `${course.courseId}.png`;
    link.click();
  }

  /**
   * Fetches the server-rendered one-pager PDF and downloads it. Unlike the QR (a data URL), the PDF
   * comes back as a Blob behind the auth interceptor, so it goes through createObjectURL and the
   * object URL is revoked once the click has fired. The server owns the filename via
   * Content-Disposition, so no `link.download` here.
   */
  savePdf(): void {
    const course = this.course();
    if (!course || this.savingPdf()) return;

    this.savingPdf.set(true);
    this.service
      .getPdfBlob(course.pkid)
      .pipe(finalize(() => this.savingPdf.set(false)))
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.click();
          URL.revokeObjectURL(url);
        },
        // The error body is a Blob under responseType:'blob' — don't parse it; show a generic toast.
        error: () =>
          this.messages.add({ severity: 'error', summary: '匯出失敗', detail: '無法產生課程 PDF' }),
      });
  }

  edit(): void {
    const course = this.course();
    if (course) this.router.navigate(['/courses', course.pkid, 'edit']);
  }

  back(): void {
    this.router.navigate(['/courses']);
  }
}
