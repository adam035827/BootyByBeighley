# Future Features for Agentic Engineering

This document tracks course-ready work and the remaining extensions of features already implemented. Some vertical slices are operational, while their scheduling, presentation, history, and endpoint-integration-test requirements remain incomplete.

## 1. Student Workout Logging — Operational Core, Partial Product Workflow

Authenticated students can consume coach-assigned active published plans, open a nested workout, record completed or missed work, and return to the student home.

### Implemented

- Student-protected endpoints expose active published-plan summaries, workout execution detail, completion, missed logging, and optional feedback.
- Workout detail returns ordered movement prescriptions and prior completed set performance for the same enrollment/workout.
- The mobile-oriented Angular form records reps, weight, duration, and private notes; it supports failed-save retention and retry.
- Completion uses a stable operation ID with repository pre-check and unique-conflict handling for idempotent retries.
- Completed saves update personal records by canonical movement in the completion transaction and flow into the coach's recent-completion activity feed.
- Missed saves accept an optional reason and notes. Optional 1–5 feedback accepts a coach-visible comment after completion.
- The NSwag client is generated, and focused frontend component/backend application tests cover the core execution behavior.

### Remaining Scope

- Expose the persisted coach-selected training days in a weekly schedule/calendar.
- Add student self-selection and day-editing controls without changing the plan's required frequency.
- Add a rich captioned video player and native background-audio/session behavior.
- Add a PR history/celebration UI (dated student workout history is already operational).
- Add coach activity event types/presentation for missed workouts and feedback; the current feed only projects completed workouts.
- Add endpoint-level integration tests for Student/Coach authorization, ownership, CSRF, active/published enrollment validation, idempotent replay, feedback persistence, and coach activity propagation.
- Add an authenticated Playwright workflow and dedicated mobile viewport coverage.

### Operational Acceptance Baseline

- Today's workout and no-schedule/next-workout states are derived from persisted coach-selected training days.
- Completed and missed workouts are available through the student history UI.
- Repeating the same completion operation returns the existing result without duplicate logs or PR changes.
- The student flow remains straightforward and comfortable on a phone, including loading, error, retry, empty, and success states.

### Remaining Acceptance Criteria

- Endpoint integration tests prove cross-student access is rejected and feedback/completion activity reaches the expected coach workflow.
- The weekly calendar accurately exposes each assigned plan's persisted training days.
- Student self-selection preserves each plan's required frequency and produces understandable schedule updates.

### Course Value

The remaining work extends endpoint-security integration, weekly-calendar presentation, student day editing, rich media, and progress UI around an operational vertical slice.

## 2. Coach Workout Plan Assignment — Operational Core, Remaining Lifecycle UI

Coaches can assign published workout plans to students from the student roster. This connects existing plan authoring to active student schedules.

### Implemented

- A Coach-protected API creates plan enrollments with a student, published plan, start date, and exactly the plan's required number of distinct training days.
- The Angular student roster provides a focused, mobile-friendly assignment form with published plans, start-date validation, exact training-day selection, loading/error states, CSRF, and generated-client calls.
- Assigning a plan that is already active is labeled as an update. An assignment with no workout logs is revised in place. Once logs exist, the old enrollment is archived and a replacement is created effective today or later, preserving the original schedule and history.
- If the student's earlier enrollment for that plan is archived, assignment creates a new active enrollment with a new ID; the archived enrollment remains historical data.
- Students may hold multiple active plan enrollments, and the persisted enrollment values drive their Today/next workout schedule. Students cannot assign or change plans themselves.
- Focused application tests cover no-history revision, logged-history archive-and-replace, archived re-enrollment, invalid/missing data, unpublished plans, end-date scheduling, and day-count constraints. Frontend component and 375px Playwright coverage exercise assignment and responsive interaction.

### Remaining Scope

- Add coach UI and APIs to archive, pause, or complete an assignment and explicitly swap one plan for another while retaining history.
- Add student self-selection or editing of training days, preserving the plan's required frequency and making schedule changes explicit.
- Add questionnaire capture and coach-configured matching rules so future assignments can be automated instead of only manual.
- Define and test the product rule for changing/deleting a published plan that has active enrollments.
- Add endpoint-level authorization, CSRF, ownership, concurrency, and history-preservation integration tests.

### Current Acceptance Rules

- Only coaches can assign or revise a student's plan.
- The assigned plan must be published and the selected user must be a student.
- The start date must be today or later in UTC, and selected training days must be distinct and exactly match the plan frequency.
- Only one active enrollment may exist for a student and plan. A repeated active same-plan assignment revises it rather than creating a duplicate.
- Assigning a plan after the prior enrollment was archived creates a new record and retains the archived record.
- Students can consume active assignments through their own schedule but cannot modify them.

### Course Value

The operational slice exercises domain invariants, active/history modeling, persistence constraints, role-based authorization, generated API integration, mobile interaction, and automated component/application/E2E testing. The remaining work focuses on lifecycle controls and questionnaire-driven assignment rather than rebuilding the existing assignment flow.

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

1. Coach enrollment lifecycle controls: archive/swap UI, explicit history behavior, and endpoint integration coverage
2. Student day self-selection and weekly calendar presentation
3. Questionnaire capture and matching-rule assignment
4. Personal Record progress and celebration UI

Coach plan assignment, training-day selection, student scheduling, workout history, and completion-time PR detection are already operational. Subsequent work should extend those foundations rather than duplicate them.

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