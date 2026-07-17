# TODOs

## Reconcile CLAUDE.md's "Global error handling" section with actual interceptors
- **What:** CLAUDE.md describes a `serverErrorInterceptor` and a global error toast, and tells every component handler to use `if (err?.status >= 500) return;` to avoid double-firing it. This worktree has no such interceptor — `app.config.ts` wires only `authInterceptor` + `unauthorizedInterceptor`, and errors are handled per-component (local `MessageService` + `<p-toast>`, e.g. `course-list.ts`).
- **Why:** A dev copying the `>=500 return` rule (as the CMS docs instruct) onto a component with no local toast ships a silent-failure handler. Surfaced while planning the course-detail PDF export, whose `course-detail` component has no toast at all.
- **Pros:** Docs match reality; the next feature's error handling is built correctly the first time.
- **Cons:** Touches a shared, cross-cutting doc; need to confirm whether the global interceptor was intended and dropped, or never existed on this branch.
- **Context:** Verified 2026-07-17 against `src/CMS.NG/src/app/app.config.ts` (line 23) and a repo-wide grep (no `serverError` match). Start by checking whether `develop`/main has a `serverErrorInterceptor` this worktree branched before — that decides "restore the interceptor" vs "correct the doc."
- **Depends on / blocked by:** None. Independent of the course-PDF feature.
