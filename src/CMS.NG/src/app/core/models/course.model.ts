/** Response model for a Course (mirrors CMS.API Course). */
export interface Course {
  pkid: number;
  title: string;
  officialTitle: string | null;
  courseId: string;
  prodCourseId: string;
  friendlyUrl: string;
  displayOrder: number;
  partnerPkid: number;
  /** JOINed label — Partner.Name. */
  partnerName: string;
  courseGroupPkid: number | null;
  /** JOINed label — CourseGroup.Description (null when unassigned). */
  courseGroupDescription: string | null;
  publishStatusPkid: number;
  /** JOINed label — PublishStatus.Description. */
  publishStatusDescription: string;
  /** JOINed flag — PublishStatus.IsPublished. Gates the Save-as-PDF QR (public page 404s for a draft). */
  isPublished: boolean;
  /** DateOnly — 'yyyy-MM-dd'. */
  scheduleOn: string;
  /** DateOnly — 'yyyy-MM-dd'. */
  scheduleOff: string;
  hour: number;
  listPrice: number;
  learningCredit: number;
  material: string | null;
  objective: string | null;
  target: string | null;
  prerequisites: string | null;
  outline: string | null;
  towardCertOrExam: string | null;
  note: string | null;
  otherInfo: string | null;
  canRepeat: boolean;
  /** Assigned Certification pkids (populated on GET by id). */
  certificationPkids: number[];
  /** Assigned JobCategory pkids (populated on GET by id). */
  jobCategoryPkids: number[];
}

/** Write DTO for create / update — FK pkids only, no JOINed labels. */
export interface CourseRequest {
  /** Ignored on create (IDENTITY); the immutable key on update. */
  pkid: number;
  title: string;
  officialTitle: string | null;
  courseId: string;
  prodCourseId: string;
  friendlyUrl: string;
  displayOrder: number;
  partnerPkid: number;
  courseGroupPkid: number | null;
  publishStatusPkid: number;
  scheduleOn: string;
  scheduleOff: string;
  hour: number;
  listPrice: number;
  learningCredit: number;
  material: string | null;
  objective: string | null;
  target: string | null;
  prerequisites: string | null;
  outline: string | null;
  towardCertOrExam: string | null;
  note: string | null;
  otherInfo: string | null;
  canRepeat: boolean;
  certificationPkids: number[];
  jobCategoryPkids: number[];
}

/** Search DTO for the list filter drawer. */
export interface CourseQuery {
  keyword?: string | null;
  partnerPkid?: number | null;
  courseGroupPkid?: number | null;
  publishStatusPkid?: number | null;
  scheduleOnFrom?: string | null;
  scheduleOnTo?: string | null;
  scheduleOffFrom?: string | null;
  scheduleOffTo?: string | null;
  canRepeat?: boolean | null;
}

/** Slim Certification lookup row for the certification multiselect. */
export interface CertificationLookup {
  pkid: number;
  title: string;
  partnerName: string;
  label: string;
}

/** Slim JobCategory lookup row for the job-category multiselect. */
export interface JobCategoryLookup {
  pkid: number;
  description: string;
}
