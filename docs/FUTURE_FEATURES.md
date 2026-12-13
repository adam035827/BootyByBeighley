# Future Features for Agentic Engineering

This document tracks course-ready work and remaining extensions of features already implemented. The weekly training calendar, coach enrollment lifecycle, authenticated student-owned training-day editing, persisted questionnaire submissions, idempotent onboarding, immutable retake reconciliation, basic priority matching-rule management, the no-match coach review queue, and manual plan assignment are operational. Nineteen real `WebApplicationFactory` plus Testcontainers PostgreSQL HTTP tests cover representative auth roles, CSRF, ownership, lifecycle, swap, training days, workout idempotency/PR, feedback/missed ownership, and onboarding/matching/rules/review/history behavior. They skip explicitly when Docker is unavailable. Auto-renewal, phase progression, richer rule authoring, richer presentation, and Docker-enabled CI enforcement remain pending.

## Questionnaire and Matching Baseline

- Five fixed onboarding questions are seeded from the application catalog and exposed to students with fixed answer options.
- `/student/onboarding` is reachable after registration or from the incomplete-onboarding redirect; completed students can explicitly retake it from student home.
- Each submission persists an onboarding aggregate, all five responses, selected training days, and a unique student/operation ID. Duplicate operation IDs are rejected so retries do not create or rewrite another submission.
- Submission requires an exact count of distinct weekdays matching the selected training frequency. This invariant is also enforced when a coach assigns from review.
- Active matching-rule priorities are unique at the application and database levels. Rules are evaluated in ascending priority; all conditions must match, and the first published plan with the same server-validated frequency wins. Rule frequency conditions that disagree with the target plan are rejected.
- A valid match creates or history-safely reconciles the plan enrollment. A later retake preserves prior submission history: unchanged schedules stay in place, untouched future schedules may be revised, and started/logged assignments are atomically archived and replaced. The only allowed transition of an existing pending review is manual coach resolution.
- A no-match persists the submission and responses in `CoachReview` without creating an enrollment. The coach review queue is operational; the coach manually selects a compatible published plan and start date.
- Coach-protected APIs and the Content tab support basic matching-rule create, update, and deactivate operations. The existing workflow does not automate phase progression or replace manual coach assignment.
- Docker-backed HTTP integration coverage exercises onboarding retry, role authorization, CSRF, rule CRUD, review/manual assignment, and history-safe matching/retake behavior; each test skips explicitly when Docker is unavailable.
- Pending scope is questionnaire-driven phase progression, auto-renewal, and richer compound rule editing.

## 1. Student Workout Logging — Operational Calendar, Execution, and History

Authenticated students can consume coach-assigned active published plans, open a nested workout, record completed or missed work, and return to the student home.

### Implemented

- Student-protected endpoints expose active published-plan summaries, workout execution detail, completion, missed logging, and optional feedback.
- Workout detail returns ordered movement prescriptions and prior completed set performance for the same enrollment/workout.
- The mobile-oriented Angular form records reps, weight, duration, and private notes; it supports failed-save retention and retry.
- The student home provides a Monday-based 7-day calendar with Previous, Today, and Next navigation. It displays Upcoming, Completed, and Missed occurrence statuses and opens logged occurrences in history.
- Authenticated students can edit training days only for an active enrollment they own. Choices must be distinct and exactly match the plan frequency. Untouched future enrollments revise in place; past-started or logged enrollments archive and receive a replacement starting today. The save immediately refreshes My Plans, Today, and the current week.
- Students cannot assign plans or swap plans; those controls remain coach-only.
- Schedule queries use only active published enrollments, so paused, completed, archived, and replaced enrollments do not produce active occurrences.
- Completion uses a stable operation ID with repository pre-check and unique-conflict handling for idempotent retries.
- Completed saves update personal records by canonical movement in the completion transaction and flow into the coach's recent-completion activity feed.
- Missed saves accept an optional reason and notes. Optional 1–5 feedback accepts a coach-visible comment after completion.
- The NSwag client is generated, and focused frontend component/backend application plus 375px E2E coverage exercise calendar, schedule, execution, and history behavior.
- Nineteen Docker-dependent API integration tests use real `WebApplicationFactory` HTTP requests and migrated Testcontainers PostgreSQL. They cover auth roles, CSRF, ownership, lifecycle/swap/training-day history, workout idempotency and PR persistence, feedback/missed ownership, and onboarding/matching/rules/review/history. The suite skips explicitly without Docker.

### Remaining Scope

- Enable Docker in CI so the implemented API suite runs and gates changes instead of skipping in environments without Docker.
- Add a rich captioned video player and native background-audio/session behavior.
- Add a PR history/celebration UI (dated student workout history is already operational).
- Add coach activity event types/presentation for missed workouts and feedback; the current feed only projects completed workouts.
- Add an authenticated Playwright workflow and dedicated mobile viewport coverage where it is not already covered by the current phone-width suite.

### Operational Acceptance Baseline

- Today's workout and no-schedule/next-workout states are derived from each active enrollment's current persisted training days, whether initially coach-selected or later student-edited.
- The Monday-based calendar exposes the persisted active-enrollment schedule, supports Previous/Today/Next navigation, and shows Upcoming, Completed, and Missed occurrence states.
- Only active enrollments generate schedule occurrences; lifecycle history remains preserved without appearing in the active schedule.
- Completed and missed workouts are available through the student history UI.
- Repeating the same completion operation returns the existing result without duplicate logs or PR changes.
- The student flow remains straightforward and comfortable on a phone, including loading, error, retry, empty, and success states.

### Remaining Acceptance Criteria

- CI provisions Docker and executes the 19 implemented API integration tests rather than allowing their explicit local/environment skip to conceal regressions.
- Auto-renewal and phase progression preserve existing enrollment, workout, and onboarding submission history. They are future work and do not replace operational manual coach assignment.
- Rich media playback keeps captions, transcripts, and background-audio behavior usable on mobile.

### Course Value

The remaining work extends CI enforcement, progression automation, rich media, and progress UI around operational, endpoint-tested onboarding, enrollment, calendar, and workout vertical slices.

## 2. Coach Workout Plan Assignment — Operational Lifecycle

Coaches can assign and manage published workout plans for students from the student roster. Assignment, lifecycle actions, swaps, and historical preservation connect existing plan authoring to active student schedules.

### Implemented

- A Coach-protected API creates plan enrollments with a student, published plan, start date, and exactly the plan's required number of distinct training days.
- The Angular student roster provides a focused, mobile-friendly assignment form with published plans, start-date validation, exact training-day selection, loading/error states, CSRF, and generated-client calls.
- Assigning a plan that is already active is labeled as an update. An assignment with no workout logs is revised in place. Once logs exist, the old enrollment is archived and a replacement is created effective today or later, preserving the original schedule and history.
- Coaches can pause/resume unexpired enrollments, complete/archive active or paused enrollments, and swap to a different published plan. Swap archives the source and creates the replacement from the effective date without deleting the prior enrollment or logs.
- If the student's earlier enrollment for that plan is archived, assignment creates a new active enrollment with a new ID; the archived enrollment remains historical data.
- Students may hold multiple active plan enrollments, and the persisted enrollment values drive Today, next, and weekly workout schedules. Only active enrollments generate occurrences. Students can edit training days for only an active enrollment they own, but cannot assign or swap plans themselves.
- Focused application tests cover lifecycle transitions, no-history revision, logged-history archive-and-replace, plan swap, archived re-enrollment, invalid/missing data, unpublished plans, end-date scheduling, and day-count constraints. Frontend component and 375px Playwright coverage exercise assignment, lifecycle, swap, history preservation, and responsive interaction.

### Remaining Scope

- Enable Docker in CI so the implemented onboarding, matching, rule, lifecycle, ownership, CSRF, and history HTTP integration tests become mandatory.
- Add a richer compound matching-rule editor; basic rule management and the no-match review queue are already operational.
- Extend progression with richer questionnaire-driven phase recommendations and coach-authored alternatives beyond the configured next-phase link.
- Define and test the product rule for changing/deleting a published plan that has active enrollments.
- Add concurrency-focused integration coverage if the product introduces simultaneous enrollment or swap operations.

### Current Acceptance Rules

- Only coaches can assign or swap a student's plan. Authenticated students can revise training days only on an active enrollment they own.
- The assigned plan must be published and the selected user must be a student.
- Student and coach day selections must be distinct and exactly match the plan frequency. A student cannot change the frequency itself.
- Only one active enrollment may exist for a student and plan. A repeated active same-plan coach assignment revises it rather than creating a duplicate.
- For a student day edit, an untouched future enrollment revises in place. If it has started or has logs, it archives and a replacement begins today so prior history keeps its original schedule meaning.
- Assigning a plan after the prior enrollment was archived creates a new record and retains the archived record.
- Pause, complete, archive, and swap transitions preserve the source enrollment as history; only active enrollments contribute schedule occurrences.
- After a successful student day edit, My Plans, Today, and the current week refresh immediately.

### Course Value

- The operational slice exercises domain invariants, lifecycle state transitions, active/history modeling, student ownership, persistence constraints, role-based authorization, generated API integration, persisted onboarding, manual review assignment, mobile interaction, and automated component/application/API/E2E testing. The 19-test Docker-backed suite implements representative endpoint coverage; remaining enrollment work extends progression, richer matching administration, concurrency, and CI enforcement rather than rebuilding assignment, review, onboarding, or self-service day editing.

## 3. Personal Record Progress and Coach UI

The student experience now detects and celebrates personal records, exposes current records and chronological movement history, and provides a mobile progress chart. Remaining work extends presentation to coaches and broader metrics.

### Scope

- Extend the existing heaviest-weight detection into broader progress records such as estimated one-repetition maximum and highest repetitions at a given weight where product semantics are approved.
- Extend the implemented movement history and current-record API with coach-authorized student progress access.
- Add estimated one-repetition maximum and repetition-based trend views when product semantics are approved.
- Add a coach progress surface with student ownership/assignment boundaries.
- Preserve the existing operation-ID/transaction idempotency when extending record calculations.
- The existing PR detection and replay behavior already has Docker-backed API integration coverage; add calculation, richer-query, Angular component, and E2E tests for future presentation/query extensions.

### Acceptance Criteria

- Preserve the implemented behavior: completion updates a personal record only when heaviest weight improves.
- Preserve idempotent completion behavior so replaying the same operation does not duplicate records.
- Add endpoint/integration and boundary coverage for any expanded record calculations, while retaining the existing transactional HTTP coverage.
- Students can only see their own progress.
- Coaches can only view progress for students they are authorized to manage.
- The dashboard supports loading, empty, error, and populated states.
- Users can select a movement and see its performance history over time.

### Course Value

This feature introduces nontrivial and highly testable business logic rather than primarily CRUD behavior. The existing `PersonalRecords`, `Movements`, and `WorkoutLogs` domain areas make it a natural extension of the application.

## Recommended Implementation Order

1. Docker-enabled CI for the implemented API integration suite
2. Richer questionnaire-driven phase recommendations
3. Richer compound matching-rule authoring
4. Rich captioned media and native/background-audio behavior
5. Coach PR visibility and branded celebration media

Coach plan assignment, authenticated student-owned training-day editing, persisted five-question onboarding and retake, operation-ID idempotency, exact distinct-day selection, unique-priority first-match evaluation, server-side plan-frequency consistency, basic matching-rule CRUD, matched-plan enrollment reconciliation, persisted no-match coach review with manual plan assignment, the Monday-based weekly calendar, active-only schedules, enrollment pause/resume/complete/archive, plan swap, linked-phase progression, expired same-plan renewal, prior-submission and workout-history preservation, and completion-time PR detection are operational. Students still cannot freely assign or swap plans outside constrained progression choices; subsequent work should extend these foundations rather than duplicate them.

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

**4. Backend API Integration Tests**
- **Command:** `cd backend/tests/BootyByBeighley.Infrastructure.Tests && dotnet test --filter FullyQualifiedName~IntegrationTests`
- **What passes tell you:** Nineteen real HTTP scenarios pass through `WebApplicationFactory` against a migrated Testcontainers PostgreSQL database, including role/CSRF/ownership boundaries and the operational lifecycle/onboarding/workout flows.
- **Current status:** Implemented and environment-dependent. `[DockerFact]` skips the suite explicitly when Docker is unavailable; CI enablement is required to make the coverage a reliable gate.

**5. End-to-End Tests (Playwright)**
- **Command:** `cd frontend/app && npx playwright test` (from `frontend/app` with backend running)
- **What passes tell you:** Full integration works end-to-end; frontend API routing is correct; filters and refresh buttons trigger correct backend calls; data flows through all layers without errors
- **Current status:** The maintained suite covers student and coach workflows, including 375px layouts across configured browsers.

### Recommended GitHub Actions Workflow

Create `.github/workflows/ci.yml` to run on all pull requests:

1. **Backend Validation** (always)
   - Restore and build .NET project
   - Report any compilation errors
   - Provision Docker and run the 19 API integration tests as a required gate; do not treat Docker-unavailable skips as a successful release signal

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
- All pull requests must run the Docker-backed API integration suite without environment skips and pass all 19 tests before merge
- All pull requests must pass frontend build and unit tests before merge
- The workflow reports which check failed and why (not generic "build failed")
- Developers can run the same checks locally before pushing (reproducible locally, with Docker for integration coverage)
- The workflow completes in under 5 minutes for common PRs
- Flaky tests are identified and fixed or made deterministic

### Course Value

This demonstrates that the agentic system can verify code quality before accepting changes. It establishes a foundation for future modules where agents submit PRs and automated checks gate acceptance.