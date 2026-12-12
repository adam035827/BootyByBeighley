# Future Features for Agentic Engineering

This document tracks course-ready work and the remaining extensions of features already implemented. Some vertical slices are operational, while their scheduling, presentation, history, and endpoint-integration-test requirements remain incomplete.

## 1. Student Workout Logging — Operational Core, Partial Product Workflow

Authenticated students can select an active published plan, open a nested workout, record completed or missed work, and return to the student home.

### Implemented

- Student-protected endpoints expose active published-plan summaries, workout execution detail, completion, missed logging, and optional feedback.
- Workout detail returns ordered movement prescriptions and prior completed set performance for the same enrollment/workout.
- The mobile-oriented Angular form records reps, weight, duration, and private notes; it supports failed-save retention and retry.
- Completion uses a stable operation ID with repository pre-check and unique-conflict handling for idempotent retries.
- Completed saves update personal records by canonical movement in the completion transaction and flow into the coach's recent-completion activity feed.
- Missed saves accept an optional reason and notes. Optional 1–5 feedback accepts a coach-visible comment after completion.
- The NSwag client is generated, and focused frontend component/backend application tests cover the core execution behavior.

### Remaining Scope

- Compute today's/next workout from the student's selected training days and expose the weekly schedule/calendar.
- Add a rich captioned video player and native background-audio/session behavior.
- Add student workout history and a PR history/celebration UI.
- Add coach activity event types/presentation for missed workouts and feedback; the current feed only projects completed workouts.
- Add endpoint-level integration tests for Student/Coach authorization, ownership, CSRF, active/published enrollment validation, idempotent replay, feedback persistence, and coach activity propagation.
- Add an authenticated Playwright workflow and dedicated mobile viewport coverage.

### Remaining Acceptance Criteria

- Today's workout and no-schedule/next-workout states are derived from persisted selected training days.
- A completed or missed workout is available through student history UI.
- Repeating the same completion operation returns the existing result without duplicate logs or PR changes.
- Endpoint integration tests prove cross-student access is rejected and feedback/completion activity reaches the expected coach workflow.
- The student flow remains straightforward and comfortable on a phone, including loading, error, retry, empty, and success states.

### Course Value

The remaining work exercises scheduling, endpoint-security integration, mobile presentation, rich media, and history against an already operational vertical slice.

## 2. Coach Workout Plan Assignment

Allow coaches to create workout plans and assign them to students.

### Scope

- Add CRUD endpoints for workout plans and their exercises.
- Support ordered exercises with prescribed sets, repetitions, and optional load.
- Add an endpoint that assigns a plan to a student through a plan enrollment.
- Enforce coach-only authorization for plan management and assignment.
- Build Angular plan list, plan editor, and student assignment views.
- Regenerate the NSwag TypeScript client.
- Add tests for authorization, duplicate enrollment, missing students, and plan changes.

### Acceptance Criteria

- Only a coach can create, edit, delete, or assign workout plans.
- A coach can add, remove, edit, and reorder exercises in a plan.
- Assigning a plan creates an active enrollment for the selected student.
- Duplicate active assignments of the same plan are rejected.
- Students can view their active assigned plan but cannot modify it.
- Deleting or changing a plan with active enrollments follows an explicitly documented business rule.
- Unauthorized requests return an appropriate `401` or `403` response.

### Course Value

This feature exercises richer domain behavior, database relationships, and role-based authorization while remaining bounded. The existing `WorkoutPlans` and `PlanEnrollments` domain areas provide a natural starting point.

## 3. Personal Record Progress and Student/Coach UI

The backend already detects personal records by canonical movement during completed workout saves. The remaining feature is presentation, richer queries, and validation coverage.

### Scope

- Extend the existing heaviest-weight detection into broader progress records such as estimated one-repetition maximum and highest repetitions at a given weight where product semantics are approved.
- Add API queries for movement history and current personal records.
- Build a student progress dashboard with movement selection, summary metrics, and a progress chart.
- Allow coaches to view progress for their assigned students.
- Preserve the existing operation-ID/transaction idempotency when extending record calculations.
- Add endpoint integration coverage for existing PR detection, plus calculation tests, richer query tests, Angular component tests, and an end-to-end test.

### Acceptance Criteria

- Preserve the implemented behavior: completion updates a personal record only when heaviest weight improves.
- Preserve idempotent completion behavior so replaying the same operation does not duplicate records.
- Add endpoint/integration and boundary coverage for any expanded record calculations and the existing transactional update path.
- Students can only see their own progress.
- Coaches can only view progress for students they are authorized to manage.
- The dashboard supports loading, empty, error, and populated states.
- Users can select a movement and see its performance history over time.

### Course Value

This feature introduces nontrivial and highly testable business logic rather than primarily CRUD behavior. The existing `PersonalRecords`, `Movements`, and `WorkoutLogs` domain areas make it a natural extension of the application.

## Recommended Implementation Order

1. Student workout scheduling/history and endpoint integration coverage
2. Coach Workout Plan Assignment
3. Personal Record progress and celebration UI

Operational workout logging now supplies source data and completion-time PR detection. Plan assignment should connect prescribed programming to students; scheduling, history, and richer progress UI can then use that foundation.

Each feature can be divided among the project's orchestrator, backend implementer, frontend implementer, test writer, architecture reviewer, code reviewer, and documentation agent. This makes the work suitable for demonstrating planning, delegation, implementation, validation, review, and iteration in an agentic engineering workflow.

## 4. CI/CD Automated Testing Strategy (Module 4 Requirement)

Before code changes are accepted by the agentic system, automated checks must validate correctness across all layers.

### Existing Automated Checks

**1. Backend Build Validation**
- **Command:** `cd backend/src/BootyByBeighley.Api && dotnet build`
- **What passes tell you:** C# code compiles without errors; NuGet dependencies resolve; domain models and API contracts are valid; Entity Framework migrations are correct
- **Current status:** Passing (18 warnings for known vulnerable dependencies, not blocking)

**2. Frontend Build Validation**
- **Command:** `cd frontend/app && npm run build`
- **What passes tell you:** TypeScript compiles without errors; Angular AOT compilation succeeds; no bundle bloat or regressions; generated NSwag client interfaces match usage
- **Current status:** Passing with no warnings

**3. Unit Tests (Angular + Vitest)**
- **Command:** `cd frontend/app && npm test`
- **What passes tell you:** Component logic works correctly; Signal-driven state management handles state transitions; RxJS subscription cancellation prevents race conditions; error handling and retry logic function as designed
- **Current status:** 7/7 tests passing for activity-feed component; test suite covers initial load, range switching, empty state, error with retry, and race-condition regressions

**4. End-to-End Tests (Playwright)**
- **Command:** `cd frontend/app && npx playwright test` (from `frontend/app` with backend running)
- **What passes tell you:** Full integration works end-to-end; frontend API routing is correct; filters and refresh buttons trigger correct backend calls; data flows through all layers without errors
- **Current status:** Passing test in `frontend/app/e2e/activity-feed.spec.ts` validates filter switching, refresh endpoint calls, and data rendering

### Recommended GitHub Actions Workflow

Create `.github/workflows/ci.yml` to run on all pull requests:

1. **Backend Validation** (always)
   - Restore and build .NET project
   - Report any compilation errors

2. **Frontend Validation** (always)
   - Install dependencies
   - Run TypeScript type check
   - Build Angular application
   - Run unit tests with Vitest
   - Report coverage changes

3. **Optional: Database Migrations** (when schema files change)
   - Verify migrations apply cleanly to a fresh database

4. **Optional: E2E Tests** (on-demand or nightly)
   - Start backend
   - Run Playwright tests
   - Longer running; may not run on every PR but should run before merge

### Acceptance Criteria for CI/CD Implementation

- All pull requests must pass backend build before merge
- All pull requests must pass frontend build and unit tests before merge
- The workflow reports which check failed and why (not generic "build failed")
- Developers can run the same checks locally before pushing (reproducible locally)
- The workflow completes in under 5 minutes for common PRs
- Flaky tests are identified and fixed or made deterministic

### Course Value

This demonstrates that the agentic system can verify code quality before accepting changes. It establishes a foundation for future modules where agents submit PRs and automated checks gate acceptance.