import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';

import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';

import { CourseService } from '@core/services/course.service';
import { CertificationLookup, Course, JobCategoryLookup } from '@core/models/course.model';
import { courseShowUrl, toQrPngDataUrl } from '@core/utils/qr.util';

@Component({
  selector: 'app-course-detail',
  imports: [CommonModule, RouterLink, ButtonModule, TagModule],
  templateUrl: './course-detail.html',
  styleUrl: './course-detail.scss',
})
export class CourseDetail implements OnInit {
  private readonly service = inject(CourseService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly course = signal<Course | null>(null);
  protected readonly loading = signal(true);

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

  edit(): void {
    const course = this.course();
    if (course) this.router.navigate(['/courses', course.pkid, 'edit']);
  }

  back(): void {
    this.router.navigate(['/courses']);
  }
}
