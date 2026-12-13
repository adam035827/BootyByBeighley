# Features

This document catalogs the features built in **Booty by Beighley**, organized by completion status.
For the full product definition and all planned features see `docs/APP.md`.

**Legend:**
- ✅ **Complete** — Feature fully implemented and tested
- 🟡 **Partial** — Core logic implemented, some aspects incomplete
- 🚧 **In Progress** — Skeleton/foundation only; significant work remaining
- 📋 **Planned** — Not yet started; roadmap feature from APP.md

---

## ✅ Complete Features

### Domain Features

### Workout Plans & Phases
- **Status**: ✅ Complete
- **Layer**: backend (Domain + Application + Infrastructure + API)
- **Pattern**: Domain-driven design with repository pattern
- **Description**: Coaches create multi-week workout programs with linked phases, difficulty, training frequency, and duration. Coaches select initial training days when assigning a plan; authenticated students can later edit the days on only their own active enrollments. Plans can be draft or published, and students can hold multiple active plan enrollments.
- **Key files**:
  - `src/BootyByBeighley.Domain/WorkoutPlans/WorkoutPlan.cs`
  - `src/BootyByBeighley.Application/Features/WorkoutPlans/` (commands & queries)
  - `src/BootyByBeighley.Infrastructure/Repositories/WorkoutPlanRepository.cs`
  - `src/BootyByBeighley.Api/Features/CoachEndpoints.cs` (MapWorkoutPlanEndpoint)

---

### Movements Library
- **Status**: ✅ Complete
- **Layer**: backend (Domain + Application + Infrastructure + API)
- **Pattern**: Domain-driven design with repository pattern and Azure Blob Storage integration
- **Description**: Reusable movement definitions with prescribed sets/reps/duration. Each movement stores a demonstration video URL in Azure Blob Storage. Movements are reused across multiple workouts and plans. Captions/transcripts are stored alongside video URLs for accessibility.
- **Key files**:
  - `src/BootyByBeighley.Domain/Movements/Movement.cs`
  - `src/BootyByBeighley.Application/Features/Movements/` (commands & queries)
  - `src/BootyByBeighley.Infrastructure/Repositories/MovementRepository.cs`
  - `src/BootyByBeighley.Infrastructure/Storage/IBlobStorageService.cs` (Azure Blob Storage abstraction)
  - `src/BootyByBeighley.Api/Features/CoachEndpoints.cs` (MapMovementEndpoints)

---

### Workouts
- **Status**: ✅ Complete
- **Layer**: backend (Domain + Application + Infrastructure + API)
- **Pattern**: Domain-driven design with repository pattern
- **Description**: Individual training sessions within a plan. Each workout has a name, description, estimated duration, and an ordered list of movements with prescribed sets, reps, and rest periods. Workouts can be reused across multiple plans.
- **Key files**:
  - `src/BootyByBeighley.Domain/WorkoutPlans/Workout.cs` (nested entity)
  - `src/BootyByBeighley.Infrastructure/Repositories/WorkoutRepository.cs`

---

### Workout Logging, Schedule & Student Performance
- **Status**: 🟡 Partial — authenticated scheduling, weekly calendar, execution, Resume, and history are operational; presentation and integration gaps remain
- **Layer**: backend (Domain + Application + Infrastructure + API) + frontend (student home, workout execution, and history)
- **Pattern**: CQRS commands/queries, repository pattern, generated NSwag client, Signal-driven Angular components
- **Operational**: Authenticated students see all workouts scheduled today across active published plan enrollments, or the next shared upcoming date when today is empty. A Monday-based 7-day calendar supports Previous, Today, and Next navigation and labels occurrences Upcoming, Completed, or Missed. Clicking a completed/missed occurrence opens history. Only active enrollments generate occurrences; paused, completed, archived, or replaced enrollments remain history and do not produce schedule items. The deterministic schedule starts from the enrollment date, follows the selected training days, and cycles ordered plan workouts. `ScheduledDate` is persisted on each new log and protected by a unique enrollment/date index, so recurring workouts cannot share an occurrence log. Students can start or resume date-scoped sessionStorage drafts, enter actual sets/reps/weight/duration, retain failed-save operation IDs, save private notes, mark complete/missed, and submit optional feedback. The history screen shows date, workout, plan, status, planned/logged duration, actual movement/set results, notes, missed reason, and feedback.
- **Integration coverage**: The Docker-dependent API suite exercises real HTTP requests with `WebApplicationFactory` and Testcontainers PostgreSQL, including workout completion idempotency/PRs, missed/feedback ownership, role authorization, and CSRF.
- **Remaining gaps**: Rich video player, captions/background-audio behavior, and PR celebration/history UI. Missed entries and feedback are persisted but are not represented as distinct coach activity-feed event types.
- **Migration**: `20261212120000_AddWorkoutScheduledOccurrence` adds the nullable legacy-compatible `ScheduledDate` column and filtered uniqueness index.
- **Key files**:
  - `backend/src/BootyByBeighley.Api/Features/StudentEndpoints.cs`
  - `backend/src/BootyByBeighley.Application/Features/WorkoutLogging/`
  - `backend/src/BootyByBeighley.Infrastructure/Repositories/WorkoutLogRepository.cs`
  - `frontend/app/src/app/features/student-home/`
  - `frontend/app/src/app/features/workout-execution/`
  - `frontend/app/src/app/features/workout-history/`

---

### Personal Records (PRs)
- **Status**: ✅ Student progress operational; coach view and branded media pending
- **Layer**: backend (Domain + Application + Infrastructure + API) + frontend
- **Pattern**: Transactional automatic detection, authenticated read model, generated NSwag client, and responsive Signal UI
- **Description**: Completion logging tracks the heaviest weight ever logged for each canonical movement per student across all time and plans. New PRs are detected when a completion saves a weight exceeding the previous best, returned on the completion response, and celebrated in the saved-workout state. The `/student/progress` view provides workout totals, current records, movement selection, a chronological weight chart, and recent-session history. Coach presentation and branded celebration media remain pending.
- **Key files**:
  - `src/BootyByBeighley.Domain/PersonalRecords/PersonalRecord.cs`
  - `src/BootyByBeighley.Application/Features/PersonalRecords/` (commands & queries)
  - `src/BootyByBeighley.Infrastructure/Repositories/PersonalRecordRepository.cs`

---

### Coach-Managed Plan Enrollment
- **Status**: ✅ Operational coach assignment/lifecycle controls plus authenticated student training-day editing and matched-plan onboarding enrollment
- **Layer**: backend (Domain + Application + Infrastructure + API) + frontend (coach student roster and student home)
- **Pattern**: Domain-driven design, CQRS command/query handlers, generated NSwag client, Signal-driven Angular UI
- **Operational**: Coaches assign a published plan with a valid effective start date and exactly the plan's required number of distinct training days. Students may have multiple active plans. Authenticated students may edit only an active enrollment they own; they cannot assign plans or swap plans. Day selections must be distinct and exactly match plan frequency. An untouched future-start enrollment revises in place. A past-started or logged enrollment archives and is replaced by a new same-day-effective enrollment starting today, retaining prior schedule history. Onboarding can create or revise the first valid matched-plan enrollment with the same exact-day rules. Coaches can pause/resume unexpired enrollments, complete/archive active or paused enrollments, and swap plans. A successful student edit immediately refreshes My Plans, Today, and the weekly schedule.
- **Integration coverage**: Real HTTP tests cover lifecycle, swap, ownership, training-day edits, and history preservation. The suite skips explicitly when Docker is unavailable.
- **Remaining gaps**: Auto-renewal and phase progression.
- **Key files**:
  - `backend/src/BootyByBeighley.Domain/PlanEnrollments/PlanEnrollment.cs`
  - `backend/src/BootyByBeighley.Application/Features/PlanEnrollment/`
  - `backend/src/BootyByBeighley.Infrastructure/Repositories/PlanEnrollmentRepository.cs`
  - `frontend/app/src/app/features/coach-dashboard/pages/students/`

---

### Questionnaire & Matching System
- **Status**: ✅ Persisted onboarding, matching, coach review, and manual assignment operational with endpoint integration coverage; 🟡 progression and richer editor pending
- **Layer**: backend (Domain + Application + Infrastructure + API) + frontend
- **Pattern**: CQRS workflows, persisted submission aggregate, transactional enrollment reconciliation, fixed seed catalog, generated NSwag client, Signal-driven Angular UI
- **Description**: Development seeding creates five fixed questions with fixed options. New students enter `/student/onboarding`; completed students can explicitly retake it. Every operation is persisted as an `OnboardingSubmission` linked to its five responses and selected training days. A unique student/operation ID rejects duplicate submission operations. Submission requires distinct weekdays whose count exactly matches the selected frequency. Active coach rules use database- and application-enforced unique priorities; the first full match to a published, frequency-compatible plan wins.
- **Retake behavior**: Retakes preserve prior submissions as immutable history and reconcile only enrollment state. An unchanged assignment stays in place, an untouched future assignment can be revised, and a started/logged assignment is atomically archived and replaced; changing plans archives only the prior onboarding-owned active enrollment. A pending review record changes only when the coach resolves it manually.
- **Coach controls**: The coach Content page lists, creates, updates, and deactivates basic rules. Persisted no-match submissions appear in the operational review queue, where the coach manually chooses a frequency-compatible published plan and start date.
- **Validation**: Server-side rules require unique active priorities, valid fixed-question conditions, published targets, exact distinct-day counts, and frequency consistency between a rule, its target plan, the submission, and manual review assignment. Docker-backed HTTP integration tests cover onboarding idempotency, matching-rule CRUD/roles, review/manual assignment, retake reconciliation, and submission history.
- **Remaining gaps**: Automatic phase progression, plan completion and auto-renewal, and richer compound matching-rule authoring.
- **Key files**:
  - `backend/src/BootyByBeighley.Domain/Questionnaires/OnboardingQuestionCatalog.cs`
  - `backend/src/BootyByBeighley.Application/Features/Onboarding/`
  - `backend/src/BootyByBeighley.Api/Features/OnboardingEndpoints.cs`
  - `backend/src/BootyByBeighley.Infrastructure/Repositories/OnboardingRepository.cs`
  - `frontend/app/src/app/features/onboarding/`
  - `frontend/app/src/app/features/coach-dashboard/pages/content/`

---

### User Management
- **Status**: ✅ Complete
- **Layer**: backend (Domain + Application + Infrastructure + API)
- **Pattern**: Domain-driven design with repository pattern
- **Description**: Manages coach and student accounts. Supports user roles (Coach, Student) with different permissions and dashboard views. Students self-register and can be deactivated by the coach. Coach is a single account with full admin access. User profiles include metadata for future expansion (coach public profile, student preferences, etc.).
- **Key files**:
  - `src/BootyByBeighley.Domain/Users/User.cs`
  - `src/BootyByBeighley.Domain/UserRole.cs`
  - `src/BootyByBeighley.Application/Features/Users/` (commands & queries)
  - `src/BootyByBeighley.Infrastructure/Repositories/UserRepository.cs`
  - `src/BootyByBeighley.Api/Features/AuthEndpoints.cs` (registration, profile management)

---

## Architecture & Patterns

### Clean Architecture layer scaffold
- **Status**: ✅ Complete
- **Layer**: backend
- **Pattern**: Clean Architecture (Domain / Application / Infrastructure / API)
- **Description**: Four-project solution with enforced dependency direction. Domain has no external dependencies. Application depends only on Domain. Infrastructure implements Application interfaces. API wires everything together.
- **Key files**:
  - `src/BootyByBeighley.Domain/Common/Entity.cs`
  - `src/BootyByBeighley.Domain/Common/ValueObject.cs`
  - `src/BootyByBeighley.Application/Common/Interfaces/ICqrs.cs`
  - `src/BootyByBeighley.Application/DependencyInjection.cs`
  - `src/BootyByBeighley.Infrastructure/DependencyInjection.cs`
  - `src/BootyByBeighley.Api/Program.cs`

---

### CQRS interfaces
- **Status**: ✅ Complete
- **Layer**: backend — Application
- **Pattern**: CQRS via pure DI (no mediator library)
- **Description**: Marker interfaces `ICommand<T>`, `IQuery<T>`, `ICommandHandler<TCommand, TResponse>`, `IQueryHandler<TQuery, TResponse>` enforce Command/Query separation. Handlers are injected directly into Minimal API endpoints — no `ISender` or dispatch bus required. FluentValidation is not used — validation is done via .NET 10 native data annotations.
- **Key files**:
  - `src/BootyByBeighley.Application/Common/Interfaces/ICqrs.cs`

---

### PostgreSQL + EF Core infrastructure base
- **Status**: ✅ Complete
- **Layer**: backend — Infrastructure
- **Pattern**: Repository pattern over EF Core with Npgsql
- **Description**: `AppDbContext` provides the EF Core entry point for all database access. All entity configurations use Fluent API in `Infrastructure/Persistence/Configurations/`. Repository implementations live in `Infrastructure/Repositories/`. Schema is managed via EF Core migrations. The Cosmos DB infrastructure from the original template is no longer used by any active repository or DI registration; see `docs/INSTRUCTIONS.md` for the remaining unused template files pending removal.
- **Key files**:
  - `src/BootyByBeighley.Infrastructure/Persistence/AppDbContext.cs`
  - `src/BootyByBeighley.Infrastructure/DependencyInjection.cs`

---

### Self-hosted authentication and role authorization
- **Status**: 🟡 Partial — core login/role flow complete, lifecycle enhancements pending
- **Layer**: backend — Domain / Application / Infrastructure / API; frontend — core
- **Pattern**: ASP.NET Core cookie authentication backed by PostgreSQL user roles
- **Description**: Email/password login hashes passwords with ASP.NET Core `PasswordHasher`, issues an `HttpOnly`, `Secure`, `SameSite=Strict` cookie, derives role claims from the database, revalidates the session identity on authenticated requests, enforces named Coach/Student policies, requires antiforgery tokens for mutations, and rate-limits login/registration. Angular uses generated `AuthClient`, role guards, and same-origin credentials without browser token storage.
- **Implemented**: login, logout, current-user lookup, CSRF token endpoint, student registration backend, role-aware Angular routing, coach/student policies, and coach logout
- **Pending**: password change/reset, passkeys/WebAuthn, account lockout policy, and production session/secret deployment configuration
- **Key files**:
  - `backend/src/BootyByBeighley.Api/Program.cs`
  - `backend/src/BootyByBeighley.Api/Features/AuthEndpoints.cs`
  - `frontend/app/src/app/core/services/auth.service.ts`
  - `frontend/app/src/app/core/guards/auth.guards.ts`
  - `frontend/app/src/app/core/interceptors/csrf.interceptor.ts`

---

### ProblemDetails error handling
- **Status**: ✅ Complete
- **Layer**: backend — API
- **Pattern**: RFC 9457 ProblemDetails
- **Description**: All API errors return structured ProblemDetails responses. The built-in .NET 10 exception handler middleware is enabled. Custom exception mappers can be added via `IExceptionHandler` implementations.
- **Key files**:
  - `src/BootyByBeighley.Api/Program.cs`
  - `src/BootyByBeighley.Api/Middleware/ExceptionHandlerExtensions.cs`

---

### NSwag API client generation
- **Status**: ✅ Complete
- **Layer**: cross-cutting (backend → frontend)
- **Pattern**: Code generation from OpenAPI spec
- **Description**: The backend exposes an OpenAPI document via `app.MapOpenApi()`. NSwag reads that spec and generates strongly typed TypeScript client classes and DTO interfaces into `frontend/app/src/app/core/api/`. Feature code imports those generated clients — no handwritten `HttpClient` services or DTO interfaces for backend data.
- **Key files**:
  - `nswag.json` — NSwag configuration (input: OpenAPI spec URL, output: `core/api/`)
  - `src/BootyByBeighley.Api/Program.cs` — `app.MapOpenApi()` exposes the spec
  - `src/app/core/api/` — generated output (do not edit manually)
- **Regeneration**: `nswag run nswag.json` from the repo root whenever a backend DTO or endpoint changes

---

### API endpoint integration suite
- **Status**: ✅ Implemented; environment-dependent
- **Layer**: backend testing
- **Pattern**: `WebApplicationFactory<Program>` + Testcontainers PostgreSQL + real HTTP requests
- **Description**: Nineteen tests exercise the running API through Cookie/CSRF/authenticated requests against a migrated PostgreSQL container. Coverage includes Coach/Student roles, CSRF, cross-student ownership, enrollment lifecycle and swap, training-day history, workout completion idempotency and PR persistence, missed/feedback ownership, onboarding retry and matching, rule CRUD, coach review/manual assignment, retake reconciliation, and submission history. Each integration test is explicitly skipped when Docker is unavailable, so CI must provide Docker to enforce the suite.
- **Key files**:
  - `backend/tests/BootyByBeighley.Infrastructure.Tests/IntegrationTestFixture.cs`
  - `backend/tests/BootyByBeighley.Infrastructure.Tests/DockerFactAttribute.cs`
  - `backend/tests/BootyByBeighley.Infrastructure.Tests/*IntegrationTests.cs`

---

## Frontend

### Angular 21 standalone app scaffold
- **Status**: ✅ Complete
- **Layer**: frontend
- **Pattern**: Standalone components, no NgModules
- **Description**: Angular 21 application with standalone components, SCSS, routing, and `HttpClient` wired with the auth interceptor. `OnPush` change detection is the default for all components.
- **Key files**:
  - `src/app/app.config.ts`
  - `src/app/app.routes.ts`

---

### SCSS design system
- **Status**: ✅ Complete
- **Layer**: frontend
- **Pattern**: Design tokens as CSS custom properties + BEM naming
- **Description**: All design values (colors, spacing, typography, shadows, z-index, transitions) are defined as CSS custom properties in `_tokens.scss`. Components consume tokens via `var(--token-name)` — no raw values in component SCSS.
- **Key files**:
  - `src/styles/_tokens.scss`
  - `src/styles/_reset.scss`
  - `src/styles/_typography.scss`
  - `src/styles.scss`

---

### Cookie and CSRF interceptor
- **Status**: ✅ Complete
- **Layer**: frontend — core
- **Pattern**: `HttpInterceptorFn`
- **Description**: Mutating API requests obtain an antiforgery token, all API calls include the same-origin authentication cookie, and `401`/`403` responses invalidate or refresh Angular auth state and reroute by current role. No token is stored in browser storage.
- **Key files**:
  - `frontend/app/src/app/core/interceptors/csrf.interceptor.ts`
  - `frontend/app/src/app/core/interceptors/csrf.interceptor.ts`
  - `frontend/app/src/app/app.config.ts`

---

### ProblemDetails error service
- **Status**: ✅ Complete
- **Layer**: frontend — core
- **Pattern**: Injectable service
- **Description**: Parses `ProblemDetails` responses from the backend and converts them into user-friendly messages and field-level error maps. Used in feature services and components to display error state.
- **Key files**:
  - `src/app/core/services/error.service.ts`
  - `src/app/core/models/problem-details.model.ts`

---

### Feature-based folder structure
- **Status**: ✅ Complete
- **Layer**: frontend
- **Pattern**: Feature modules with lazy loading
- **Description**: The `features/` directory holds one subfolder per domain feature, each with its own component, service, routes, and SCSS. Features are lazy-loaded via `loadComponent` / `loadChildren` to keep the initial bundle small.
- **Key files**:
  - `src/app/features/` (placeholder — features added per fork)
  - `src/app/shared/index.ts`

---

### Coach activity feed
- **Status**: ✅ Operational slice with authorization
- **Layer**: frontend — coach dashboard / backend
- **Pattern**: Signal-driven generated API client integration
- **Description**: The Signal-based UI provides 7/30-day filtering, refresh/retry, and loading/error/empty states. The backend query is reachable only through the Coach authorization policy.
- **Key files**:
  - `frontend/app/src/app/features/coach-dashboard/pages/activity-feed/`
  - `backend/src/BootyByBeighley.Api/Features/CoachEndpoints.cs`

---

## 🟡 Partially Complete Features

### Authentication lifecycle
- **Status**: 🟡 Core flow complete; account lifecycle pending
- **Layer**: backend — API / frontend — core
- **Implemented**: email/password login, student registration API, logout, current-user lookup, secure cookies, CSRF, rate limiting, database role revalidation, named role policies, Angular guards, coach/student routing, and 401/403 session recovery
- **Pending**: password reset/change, passkeys/WebAuthn, lockout and password-breach checks, and production secret/cookie deployment validation
- **Key files**: `backend/src/BootyByBeighley.Api/Features/AuthEndpoints.cs`, `frontend/app/src/app/core/services/auth.service.ts`, `frontend/app/src/app/core/guards/auth.guards.ts`
- **See**: `docs/INSTRUCTIONS.md` for `Seed:CoachPassword` and database user-secret setup

---

## 📋 Planned Features (from APP.md)

### Self-Registration UI & Onboarding
- **Status**: ✅ Registration-to-onboarding handoff and retake operational
- **Layer**: backend + frontend
- **Description**: The registration screen submits through the generated client to the backend, which securely hashes credentials and always creates a Student. No role selector is exposed. New students route into `/student/onboarding`, and students with completed onboarding can explicitly retake it from student home.

---

### Coach Admin Interface — Content Management
- **Status**: � Partial slice
- **Layer**: backend + frontend — coach-dashboard
- **Description**: The coach can create plans and reusable movements, open a dedicated plan editor, add ordered workouts, assign movements with sets/reps/duration/distance/rest prescriptions, reorder workouts and movements, and publish a complete draft plan. Published plans become read-only.
- **Operational**:
  - Plan builder (name, difficulty, frequency, duration)
  - Workout builder (ordered workouts and movement prescriptions)
  - Movement library (name and description)
- **Remaining**:
  - Editing and deleting existing plans, workouts, and movements
  - Video/caption attachment UI
  - Richer compound/grouped matching-rule editor
  - Drag-and-drop ordering

---

### Coach Admin Interface — Video Upload
- **Status**: 📋 Planned
- **Layer**: backend + frontend
- **Description**: Dedicated upload page in the coach admin for movement demonstration videos. Videos are stored in Azure Blob Storage. Coach defines caption text (shown as subtitles during playback). Handles video encoding/transcoding setup (TBD).
- **Key backend entity**: `Movement` already has `VideoUrl` and `CaptionText` fields ready

---

### Coach Admin Interface — Student Log View
- **Status**: 📋 Planned
- **Layer**: frontend — coach-dashboard
- **Description**: Detailed per-student view showing workout history, logged sets/reps/weights, personal notes, feedback submissions, and missed workouts. Enables coach to track student progress.

---

### Coach Profile Management & Display
- **Status**: 📋 Planned
- **Layer**: backend + frontend
- **Description**: Coach profile page (visible to all students in-app) with photo, bio/about text, and optional social links. Coach edits this via admin interface; students view it on a dedicated "About Coach" screen.

---

### Student Home Screen
- **Status**: ✅ Operational scheduling slice; broader student progress remains partial
- **Layer**: backend + frontend
- **Description**: The signed-in student home computes all workouts due today across active published plan enrollments from start date, selected training days, and ordered plan workouts. If nothing is due today, it displays the earliest upcoming shared training date. The Monday-based 7-day calendar supports Previous, Today, and Next navigation and presents Upcoming, Completed, and Missed occurrence statuses. Completed/missed occurrences open history, interrupted local drafts display Resume, and paused/completed/archived enrollments do not produce active schedule items. Active plans remain visible below the primary schedule action.
- **Related features**: Plan completion & auto-renewal, Student day selection, Student progress tracking

---

### Student Workout Execution & Video Playback
- **Status**: 🟡 Partial — authenticated execution/logging operational; rich playback pending
- **Layer**: backend + frontend
- **Description**: The Student-policy execution route loads an active published enrollment's nested workout, ordered movements, prescriptions, captions/URLs when available, and previous completed set performance. Students can edit per-set reps/weight/duration, save private notes, complete with idempotent operation handling, mark missed, and optionally submit coach-visible difficulty feedback. A rich video player, caption presentation, and native/background-audio behavior remain unimplemented.
- **Related features**: Movement library, Background audio setting, Workout logging, Coach activity feed

---

### Student Progress Tracking
- **Status**: � Partial — detailed workout history operational; aggregate dashboard pending
- **Layer**: backend + frontend
- **Description**: Students can review chronological completed and missed workouts with plan/workout names, logged movement sets, weight/duration, private notes, missed reasons, and submitted feedback. Completion streaks, progress charts, plan/date filters, and dedicated PR history remain planned.

---

### PR Celebration and Progress Screen
- **Status**: ✅ Operational student celebration and progress view
- **Layer**: backend + frontend
- **Description**: After a completion response reports new PRs, the saved-workout state names each movement and weight and links to a mobile Progress view. The view includes current records, selected-movement weight history, and recent sessions. A globally branded congratulatory image remains future work.

---

### Plan Completion & Auto-Renewal Logic
- **Status**: ✅ Operational
- **Layer**: backend + frontend
- **Description**: During the final 14 days, the student home reads plan progression status without mutating enrollment state. A published linked phase is offered as an explicit action; the linked plan must be compatible with the student's selected-day count. If no eligible phase exists, the same plan renews through an explicit client-issued mutation after expiry and starts from the current date.
- **History and idempotency**: Early phase progression schedules the next enrollment after the current end date and preserves the source enrollment's remaining schedule. Expired renewal completes the source. Both transitions store the source enrollment, operation ID, and choice; replays with the same payload return the original result and changed payloads are rejected.
- **Key files**: `backend/src/BootyByBeighley.Application/Features/PlanEnrollment/Commands/ProgressPlanEnrollmentCommand.cs`, `GetPlanProgressionQuery.cs`, `StudentEndpoints.cs`, and `frontend/app/src/app/features/student-home/`.

---

### Student Training-Day Self-Selection and Editing
- **Status**: ✅ Operational
- **Layer**: backend + frontend
- **Description**: An authenticated student can select or edit training days for only an active plan enrollment owned by that student. The chosen weekdays are distinct and must exactly equal the plan frequency (for example, 3 days/week requires 3 unique weekdays). The workflow does not let students assign a plan, change frequency, or swap plans.
- **History-safe behavior**: An untouched future enrollment is revised in place. A started or logged enrollment is archived, and a replacement active enrollment begins today with the new same-day schedule, so prior occurrences and logs retain their original enrollment meaning.
- **Refresh behavior**: A successful save reloads My Plans, Today, and the current weekly calendar immediately.
- **Key files**: `backend/src/BootyByBeighley.Application/Features/PlanEnrollment/Commands/UpdateMyTrainingDaysCommand.cs`, `backend/src/BootyByBeighley.Api/Features/StudentEndpoints.cs`, `frontend/app/src/app/features/student-home/`

---

### Background Audio Setting
- **Status**: 📋 Planned
- **Layer**: frontend
- **Description**: Per-student setting (default ON) to allow background audio (Spotify, Apple Music, podcasts) to continue during video playback. When ON: video plays muted and captions are primary; when OFF: dubbed coaching audio plays and background audio is interrupted.
- **Capacitor integration**: Requires audio session control on iOS/Android

---

### Offline Workout Download
- **Status**: 📋 Planned
- **Layer**: frontend + Capacitor
- **Description**: Allow students to download a workout for offline gym use. Downloaded package includes all movement data and video references. Video streaming offline is TBD in separate design.
- **Note**: Deferred feature; should not block v1 architecture

---

### Smartwatch Health Sync (v2)
- **Status**: 📋 Planned (v2 release)
- **Layer**: frontend + Capacitor
- **Description**: When a student completes a workout, app pulls heart rate and calories burned from HealthKit (iOS) or Health Connect (Android). Attached to workout log entry. No real-time streaming; read-only data pull at completion only. No watch companion app required.
- **Domain readiness**: `WorkoutLog` entity already has optional fields for `HeartRateAvgBpm`, `HeartRateMaxBpm`, `CaloriesBurned`

---

### Social Login — Google & Apple (v2)
- **Status**: 📋 Planned optional enhancement
- **Layer**: backend + frontend auth integration
- **Description**: Add Google and Apple identity providers through a future in-application OIDC integration while preserving database ownership of the `User` record and role. If a third-party social provider is added, Apple must be added for App Store compliance.
- **Note**: Not required for the self-hosted v1 login flow.

---

### Payments & Subscription Gating (v2)
- **Status**: 📋 Planned (v2 release)
- **Layer**: backend + frontend
- **Description**: Stripe integration for student subscriptions. Students require active subscription to access plan content. Enforced at endpoint level via role/status check.
- **Domain readiness**: `User` entity already has `SubscriptionStatus` field; all users default to `Active` in v1

---

### Mobile App Distribution (Capacitor)
- **Status**: 📋 Planned
- **Layer**: Capacitor wrapper + build pipeline
- **Description**: Wrap Angular frontend with Capacitor for iOS App Store and Google Play Store distribution. Enables access to native device APIs (audio session, push notifications in v2, HealthKit/Health Connect in v2).

---

### Azure CDN for Video Delivery (v2)
- **Status**: 📋 Planned (v2 release)
- **Layer**: Infrastructure
- **Description**: Layer Azure CDN over Blob Storage for global video delivery performance and reduced egress costs.

---

### Push Notifications (Out of Scope for v1)
- **Status**: 📋 Out of Scope
- **Description**: Explicitly deferred. Reminder system for scheduled workouts will not be built in v1. Push/email notification infrastructure can be added in v2 without schema changes.

---

## 🚧 In Progress / Blockers

### ⚠️ Authentication Lifecycle
The core authentication, role-routing, and registration-to-questionnaire handoff are implemented, but these account-lifecycle items remain before production release:
- Password reset/change and account recovery
- Passkeys/WebAuthn
- Lockout, breached-password checks, and final rate-limit proxy configuration
- Controlled production coach provisioning and secret rotation

The obsolete Azure AD B2C dependency is no longer part of the implementation plan.

---

# Implementation Audit (2026-12-12)

This audit reflects the source currently present in `backend/src/` and `frontend/app/`, not the planned product catalog above it. Status is based on whether behavior is registered, exposed or routed, and used by the running application.

**Audit statuses:**
- ✅ **Operational slice** — registered and reachable through the active backend or frontend; still subject to the noted security or test limitations
- 🟡 **Partial slice** — useful code exists, but at least one required integration or user workflow is missing
- 📦 **Domain/infrastructure ready** — models, handlers, or persistence exist without an active user workflow
- ⚪ **Scaffold/dormant** — placeholder or code that is not wired into the running application

## Audit Summary

| Area | Status | Current reality |
|---|---|---|
| Backend application architecture | ✅ | Clean Architecture projects, CQRS handler interfaces, DI registrations, EF Core repositories, PostgreSQL migrations, and ProblemDetails are active |
| Coach dashboard navigation | ✅ | `/coach/students`, `/coach/content`, and `/coach/activity` are lazily routed through a shared coach shell |
| Coach student roster | ✅/🟡 | Roster UI supports published-plan assignment, start/training-day updates, pause/resume/complete/archive, and plan swap; feedback/PR attention flags remain missing |
| Coach activity feed | ✅ | Routed UI provides 7/30-day filtering, refresh, states, generated-client usage, and a Coach-authorized backend query |
| Coach content management | 🟡 | Plans and Movements support listing and creation; a plan editor supports ordered workouts, movement prescriptions, reordering, and complete-draft publishing; basic matching-rule CRUD and the persisted no-match review queue with manual assignment are active and covered by API integration tests; editing/deleting, video attachment, and richer rule authoring remain pending |
| Workout-plan APIs | ✅ | Create, nested read, publish, coach-list, add-workout, add-movement, and reorder endpoints are active behind the Coach policy and use generated frontend clients |
| Movement APIs and video storage | 🟡 | Movement creation/listing, video upload to Blob Storage, caption storage, and signed-video-URL behavior exist; no active UI and storage requires valid Azure configuration |
| Plan enrollment APIs | ✅ | Coach-protected manual assignment/lifecycle/swap, student-owned active-enrollment day editing, and onboarding enrollment reconciliation are operational with exact distinct-day frequency and active-only scheduling; Docker-backed HTTP integration coverage is implemented |
| Student plans and workout execution | ✅/🟡 | `/student` computes Today/next and Monday-based weekly occurrences across active plans, supports student-owned training-day editing with immediate refresh, exposes onboarding/retake status, statuses/navigation, Resume, and history, and routes into nested execution; rich playback and PR/progress presentation remain partial |
| Workout logging and PR detection | ✅ | Student endpoints log complete/missed outcomes, preserve set performance and private notes, use operation-ID idempotency for completion, and update PRs transactionally by canonical movement |
| Workout feedback | 🟡 | Student endpoint persists optional 1–5 rating/comment after a completed save, with retry from the completion UI; coach attention/activity event integration remains incomplete |
| Questionnaires and matching | ✅/🟡 | Persisted idempotent submissions, five fixed questions, onboarding/retake routes, immutable prior submissions, exact-day validation, unique-priority first-match evaluation, server-side plan-frequency consistency, coach rule CRUD, history-safe reconciliation, and no-match review queue/manual assignment are operational and endpoint-tested; phase progression and richer rule editing remain pending |
| Authentication and authorization | 🟡 | Self-hosted registration/login/logout/current-user flow, CSRF, throttling, database role revalidation, named policies, Angular guards, registration-to-onboarding handoff, and 401/403 rerouting are active; representative role and CSRF endpoints are integration-tested, while account recovery remains pending |
| Frontend API integration | 🟡 | OpenAPI and NSwag generation are configured; auth, roster, activity, coach authoring, and the student plan/execution flows use generated clients, while adoption should continue for future features |
| Automated coverage | 🟡 | Frontend auth/guard/interceptor/login and coach component tests, backend application/handler tests, and 19 real API HTTP integration tests exist; the integration suite skips when Docker is unavailable and is not yet confirmed as a Docker-enabled CI gate |
| Mobile/native distribution | ⚪ | The code and instructions target mobile-first/Capacitor use, but no Capacitor dependency or native project configuration is present |
| Todo-item template feature | ⚪ | Domain, handlers, endpoints, and repository code exist, but routes are not mapped and the handlers/repository are not registered in active DI |

## Operational or Reachable Features

### Student scheduling, execution, and history
- **Status**: ✅ Operational authenticated slice; 🟡 broader progress product overall
- **Behavior**: The Student-guarded home computes all active-enrollment workout occurrences due today from enrollment start dates, selected training days, and ordered workouts, or shows the earliest upcoming date. A Monday-based 7-day calendar provides Previous, Today, and Next navigation, displays Upcoming/Completed/Missed statuses, and opens history for logged occurrences. Paused, completed, archived, and replaced enrollments are excluded from active schedule generation. `/student/workouts/:planEnrollmentId/:workoutId` carries a scheduled-date occurrence, restores local set/note drafts, supports Resume, and saves completion or missed status idempotently. `/student/history` shows dated plan/workout results, actual set metrics, private notes, missed reasons, and feedback.
- **Limits**: Rich video/caption playback, background-audio control, aggregate progress charts, PR celebration/history, and coach missed/feedback event display remain pending.
- **Coverage**: Backend scheduling/history/logging tests, Vitest component coverage, 375px Playwright coverage, and Docker-backed real HTTP API tests exercise calendar-related completion/missed/feedback behavior, ownership, roles, CSRF, idempotency, and PR persistence.
- **Key files**: `frontend/app/src/app/features/student-home/`, `frontend/app/src/app/features/workout-execution/`, `frontend/app/src/app/features/workout-history/`, `backend/src/BootyByBeighley.Api/Features/StudentEndpoints.cs`, `backend/src/BootyByBeighley.Application/Features/WorkoutScheduling/`

### Coach dashboard shell and routing
- **Status**: ✅ Operational slice
- **Behavior**: The root route resolves the authenticated user from `/auth/me` and routes Coach users to `/coach`; the coach guard prevents Student access. The shell provides Students, Content, Activity, and sign-out actions.
- **Limits**: Content covers plan/movement creation, workout authoring, and basic matching-rule create/edit/deactivate. Existing content editing/deleting, video upload, and richer rule authoring remain deferred. Frontend guards are navigation aids rather than the security boundary; representative coach-only content endpoints are covered by the API integration suite.
- **Key files**: `frontend/app/src/app/app.routes.ts`, `frontend/app/src/app/core/guards/auth.guards.ts`, `frontend/app/src/app/features/coach-dashboard/`

### Coach workout-plan authoring
- **Status**: 🟡 Partial slice
- **Behavior**: `/coach/content/plans/:planId` loads a nested plan, lists workouts and prescribed movements in order, creates workouts, adds library movements with prescriptions, and reorders either level. Drafts with no workouts cannot be published; published plans are read-only in the editor.
- **Limits**: Existing content cannot yet be edited or deleted, reordering uses mobile-sized up/down controls rather than drag-and-drop, and movement video/caption authoring remains outside the flow.
- **Coverage**: Domain and application tests cover creation, movement addition, ordering, publication validation, and nested query projection. Vitest covers editor states and commands.
- **Key files**: `frontend/app/src/app/features/coach-dashboard/pages/plan-editor/`, `backend/src/BootyByBeighley.Api/Features/CoachEndpoints.cs`, `backend/src/BootyByBeighley.Application/Features/WorkoutPlans/`

### Student roster dashboard
- **Status**: ✅/🟡 Operational enrollment lifecycle; attention indicators remain partial
- **Behavior**: Loads students from `GET /api/v1/coach/students`; renders name, email, active plans, training days, last-workout date, loading, error, and empty states. The coach can assign a published plan, update an active same-plan assignment, pause/resume an unexpired enrollment, complete/archive an active or paused enrollment, and swap to another published plan. Updates or swaps with logged history retain the prior enrollment as immutable historical data and remove it from active schedule generation.
- **Limits**: `hasPendingFeedback` and `hasUnreadPrs` are still `false` in the backend. Students can edit only their own active enrollment days and cannot assign or swap plans from the student flow. The roster uses generated clients and requires the Coach policy; lifecycle, swap, ownership, and history behavior have Docker-backed HTTP integration coverage.
- **Key files**: `frontend/app/src/app/features/coach-dashboard/pages/students/`, `backend/src/BootyByBeighley.Application/Features/Users/Queries/GetStudentsForCoachQuery.cs`

### Coach activity feed
- **Status**: 🟡 Partial slice
- **Behavior**: Loads recent completed workouts, supports 7-day and 30-day ranges, refresh/retry, loading, empty, and error states, and displays student, workout, set, movement, and completion-time summaries.
- **Limits**: The endpoint requires the Coach policy. The query performs separate repository reads for each log's user and workout.
- **Coverage**: Vitest component coverage and Playwright E2E coverage exist.
- **Key files**: `frontend/app/src/app/features/coach-dashboard/pages/activity-feed/`, `backend/src/BootyByBeighley.Application/Features/WorkoutLogging/Queries/GetRecentActivityQuery.cs`

### Development data and local demo state
- **Status**: ✅ Operational slice in Development
- **Behavior**: Development startup applies EF migrations and seeds the five fixed onboarding questions, one coach, twelve students, three published-workflow-ready plans, movements, workouts, enrollments, and detailed historical workout logs when the database is empty.
- **Limits**: Seed plans are not published by this seed process, and random data makes exact records non-deterministic.
- **Key file**: `backend/src/BootyByBeighley.Infrastructure/Seeding/SeedData.cs`

### OpenAPI, generated API client, and error presentation
- **Status**: 🟡 Partial slice
- **Behavior**: Development exposes OpenAPI, NSwag generates the Angular client, and auth, roster, coach plan assignment, activity, coach authoring, onboarding submission/status, matching-rule CRUD, student plan/schedule consumption, workout execution, completion, missed logging, and feedback flows use generated clients. The CSRF interceptor uses same-origin cookies; `ErrorService` converts ProblemDetails.
- **Limits**: Future feature clients should continue using generated clients; stale-session behavior now refreshes or clears auth on 401/403.
- **Key files**: `backend/src/BootyByBeighley.Api/Program.cs`, `nswag.json`, `frontend/app/src/app/core/api/api.ts`, `frontend/app/src/app/core/services/error.service.ts`

## Backend Features and Partial Workflows

### Student registration and identity reads
- **Status**: 🟡 Partial slice
- **Behavior**: `POST /api/v1/auth/register` creates a Student with a hashed password, `/login` creates a cookie session, `/logout` clears it, and `/auth/me` resolves the authenticated database user. Coach access to individual student details is role-protected.
- **Limits**: Registration has a frontend flow; password reset/change and account recovery remain pending. Production coach provisioning remains a controlled administrative operation.

### Student plans, schedule, and progress summary
- **Status**: 🟡 Partial slice; calendar, history, and student day editing are operational
- **Behavior**: The authenticated student home consumes active published plans, a Today/next schedule, and a Monday-based 7-day calendar derived from selected training days. Students can edit only their own active enrollment days using an exact, distinct weekday count matching plan frequency. Untouched future assignments revise in place; past-started or logged assignments archive and create a replacement effective today. Saves immediately refresh plans, Today, and the current week. The calendar supports Previous/Today/Next navigation and Upcoming/Completed/Missed statuses, and history displays completed and missed workout details. Aggregate completed-workout, missed-workout, and personal-record count APIs also exist.
- **Limits**: Auto-renewal, questionnaire-driven phase progression, richer matching-rule authoring, and aggregate progress visualization remain pending. No-match reviews are operational and resolved through manual coach assignment; students still cannot assign or swap plans. Representative authorization, CSRF, ownership, and history behavior is covered by the Docker-dependent HTTP suite.

### Workout plan lifecycle
- **Status**: 🟡 Partial slice
- **Behavior**: Coach-protected endpoints can create a plan, retrieve a plan with ordered workout summaries, publish a plan, and list coach-visible plans.
- **Limits**: The coach UI supports plan creation and publishing of non-empty plans. Editing, workout authoring, and phase management remain pending. Coach list access and plan-management writes are role-protected.

### Movement library and video upload
- **Status**: 🟡 Partial slice
- **Behavior**: Coach APIs support movement creation and listing, multipart video upload with required caption text, Azure Blob Storage upload, signed URL generation, and authenticated video URL retrieval.
- **Limits**: The coach UI supports movement creation and library listing, but not video upload/playback or caption editing. There is no encoding/transcoding pipeline, upload-size policy, transcript display, or native audio behavior.

### Plan enrollment
- **Status**: ✅ Operational enrollment lifecycle slice
- **Behavior**: Coach-protected UI and APIs can assign a published plan with selected training days, retrieve student enrollments, revise untouched active assignments, archive and replace logged assignments atomically, pause/resume unexpired enrollments, complete/archive active or paused enrollments, and swap to another published plan. Student-protected UI and APIs can edit distinct training days on only the authenticated student's own active enrollment; exact plan frequency is required, untouched future enrollments revise in place, and past-started or logged enrollments archive with a replacement effective today. Replaced and terminal enrollments retain history and are excluded from active-only schedules.
- **Limits**: Auto-renewal, questionnaire-driven phase progression, and richer matching-rule authoring remain pending. The no-match workflow is operational with manual coach assignment; all plan assignment and swap actions remain coach-only. Lifecycle, swap, training-day ownership, and history preservation have Docker-backed HTTP integration coverage.

## Operational Onboarding and Remaining Progression Work

### Questionnaires and matching rules
- **Status**: ✅ Persisted workflow operational with Docker-backed endpoint integration coverage; 🟡 progression and richer editing remain
- **Operational**: Exactly five fixed questions are seeded and served. Each submission has a persisted aggregate, operation ID, fixed-option answers, responses, and selected days; duplicate student/operation pairs are rejected. The matcher uses ascending unique active priorities and only accepts a published target whose frequency matches the server-validated submission. Retakes preserve earlier submission records and atomically reconcile enrollment history. The coach Content tab supports basic rule create, update, and deactivate plus a no-match review queue with manual, frequency-compatible plan assignment. Real HTTP tests cover submission retry, role boundaries, CSRF, rule CRUD, review/manual assignment, and history-safe retake reconciliation, and skip explicitly when Docker is unavailable.
- **Remaining work**: Automatic phase progression, auto-renewal, and richer compound rule editing remain pending. Manual coach assignment remains the current plan-selection path for review submissions.

### Workout scheduling and plan progression
- **Status**: ✅ Operational
- **Implemented logic**: Plans have duration, weekly frequency, ordered workouts, enrollment start/current selected days, and lifecycle status. The API computes Today, next, and Monday-based 7-day occurrences only from active published enrollments, applies stable occurrence statuses, and logs stable occurrence dates. During the final 14 days it also returns a read-only progression decision. Linked phases use an explicit student mutation; expired plans without an eligible next phase renew automatically from the student home with operation replay protection.
- **Coach-governed recommendations**: Retakes submitted during the final 14 days create a recommendation without mutating the active enrollment. Matching rules supply the initial plan, coaches approve or override in the review queue, and students explicitly accept before the new enrollment is scheduled. Richer compound rules and aggregate progress trends remain separate enhancements.

### Persistence and repositories
- **Status**: ✅ Operational backend foundation
- **Behavior**: PostgreSQL is configured through Npgsql; repositories cover users, plans, workouts, movements, enrollments, workout logs, and personal records. Explicit EF configurations and an initial migration cover the principal domain model.
- **Notable exclusion**: Todo-item persistence exists in code but is not part of active `AddInfrastructure` or endpoint registration.

## Placeholder, Dormant, or Missing Implementations

### Coach Content page
- **Status**: 🟡 Operational base slice
- **Current UI**: A focused Plans/Movements/Matching rules workspace supports loading, empty/error states, draft plan creation and publishing, movement creation, media indicators, and basic matching-rule create/update/deactivate.
- **Remaining work**: Movement video upload/captions from the UI, content editing/deletion, and richer matching-rule authoring. The persisted no-match review queue and manual assignment flow are operational and have Docker-dependent API integration coverage.

### Student experience
- **Status**: 🟡 Partial operational slice
- **Current routes**: `/student` provides Today/next selected-day scheduling, a Monday-based 7-day calendar with Previous/Today/Next navigation, active-plan context, occurrence status, Resume, history navigation, sign-out, onboarding-retake access, and exact-frequency editing for the signed-in student's own active enrollments. `/student/onboarding` handles initial questionnaire onboarding and explicit retake, exact selected-day count, priority first-match enrollment, and no-match coach-review results. Successful edits refresh plans, Today, and the current week immediately. `/student/workouts/:planEnrollmentId/:workoutId` provides nested execution and draft recovery. `/student/history` provides detailed completed and missed workout history. Paused/completed/archived enrollments do not appear in active schedules.
- **Remaining work**: Auto-renewal, questionnaire-driven phase progression, aggregate progress charts, rich video/caption playback, background-audio controls, profile, and PR celebration/history are still missing. Students cannot assign plans or swap plans. Core onboarding, ownership, CSRF, and history behavior has real HTTP integration coverage when Docker is available.

### Authentication experience
- **Status**: 🟡 Core flow implemented; lifecycle pending
- **Present**: Self-hosted cookie login/logout/current-user APIs, secure cookie flags, CSRF protection, rate limiting, database role revalidation, Coach/Student policies, Angular role guards, generated-client auth, login screen, student destination, coach sign-out, and stale-session handling.
- **Missing**: Password change/reset, passkeys/WebAuthn, account lockout, and production proxy/security validation.

### Native mobile distribution
- **Status**: ⚪ Missing
- **Present**: Mobile-first design intent and SCSS behavior.
- **Missing**: Capacitor package, native iOS/Android projects, audio-session integration, push notifications, HealthKit/Health Connect, safe-area integration, and store build configuration.

### Todo-item template code
- **Status**: ⚪ Dormant template code
- **Present**: Domain model, CQRS handlers, document/repository code, and endpoint definitions.
- **Inactive because**: `Program.cs` does not map `TodoItemEndpoints`, and `DependencyInjection` does not register the todo handlers or repository. This feature is not part of the running app.

## Automated Test Audit

| Test surface | Current coverage |
|---|---|
| Frontend app shell | Basic Angular component test exists |
| Student roster | Generated-client component tests cover roster states, assignment validation, active same-plan update labeling/prefill, training-day display, and enrollment lifecycle actions; mobile Playwright covers coach assignment and lifecycle flows |
| Activity feed | Component tests cover range changes, loading/error/empty/data states, retry behavior, and stale responses; Playwright E2E exercises the routed workflow |
| Backend domain/application | Handler tests cover registration/login, persisted onboarding operation idempotency, matching-rule priority/frequency validation, priority first-match, exact-day rejection, no-match coach review, manual review assignment, retake enrollment reconciliation/history, enrollment lifecycle/swap/history, and password hashing scenarios |
| Authentication frontend | Login, registration-to-onboarding, role guards, CSRF credentials, 401/403 rerouting, coach/student logout, and route behavior have focused Vitest coverage |
| API endpoint integration | Nineteen real HTTP tests use `WebApplicationFactory` plus a migrated Testcontainers PostgreSQL database. They cover auth roles, CSRF, cross-student ownership, enrollment lifecycle/swap/training-day history, workout idempotency and PRs, feedback/missed ownership, and onboarding idempotency/matching/rule CRUD/review/history. `[DockerFact]` explicitly skips the tests when Docker is unavailable. |
| Authorization integration | Representative Cookie, CSRF, Coach/Student role, and cross-student ownership boundaries are covered by the API suite; broader production account lifecycle remains pending |
| Mobile/touch/375px workflows | Playwright runs the student calendar/schedule/history and workout execution flows, plus coach enrollment lifecycle flows, at phone width across configured browsers |
| Coach plan/movement content | Content component tests cover tabs, list/error/empty states, create flows, publication eligibility, publishing, and retry behavior; plan query/empty-publish handler tests cover backend mapping and invariants |
| Student scheduling, execution, and history | Backend tests cover Monday-range occurrence generation, active-only cycling, statuses, history projection, logging, PR behavior, and exact-frequency student-owned day updates/versioning; Vitest covers the generated-client edit flow and immediate Today/week reload; Playwright covers calendar/navigation, execution, missed saving, retry, drafts, history, and phone layout |
| Workout endpoint integration | Real API tests cover Cookie/CSRF/Student ownership, completion replay and PR persistence, missed and feedback ownership, and training-day history; coach missed/feedback activity-event behavior is still pending product work |
| Questionnaire, matching rules, rich media, PR UI | Component/application tests cover the workflows, and the API suite covers onboarding retry, matching/rules, review assignment, and retake history. Rich-media presentation and PR UI coverage remain pending |

## Highest-Priority Audit Gaps

1. Add auto-renewal and questionnaire-driven phase-progression workflows while preserving enrollment history and existing immutable submission records.
2. Enable Docker in CI and make the 19-test API integration suite a required gate; local and non-Docker runs currently skip those tests explicitly.
3. Complete the production auth lifecycle: password recovery/change, passkeys, lockout, and cookie proxy configuration.
4. Add progress analytics and PR celebration/history UI while keeping roster feedback/PR flags truthful.
5. Add rich captioned video playback, the background-audio/native audio-session behavior, and movement video/caption editing.
6. Add authenticated mobile E2E coverage for onboarding, coach review, and matched enrollment behavior beyond the existing component, application, API, and lifecycle Playwright coverage.
7. Add richer compound matching-rule authoring. Keep no-match resolution as an operational manual coach workflow unless a later product decision changes it.
