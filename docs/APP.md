## This file was created before anything was implemented. It is just a document of brainstorming, not a source of truth. 

# Booty by Beighley — App Definition

This document is the **product source of truth** for the Booty by Beighley application.
All features, agent work, and architectural decisions must align with this definition.

---

## Overview

**Booty by Beighley** is a fitness instructing platform built around a single coach and her students.
The coach creates and manages workout content through an admin interface; students consume that content through a **mobile-first experience** optimized for iOS and Android.

The app will be distributed via the **Apple App Store and Google Play Store** as its primary delivery channels. The Angular frontend is wrapped with **Capacitor** for native app store submission. Desktop is a secondary concern.

## Product experience priorities

Ease of use, simplicity, and mobile friendliness are core product differentiators, not optional polish. Apply them to every feature, workflow, and release:

1. **Ease of use** — make the next action obvious, minimize steps in common tasks, provide sensible defaults, and give users a clear path to recover from errors.
2. **Simplicity** — keep screens focused, present only information needed for the current task, use familiar controls, and favor one clear primary action over competing choices.
3. **Mobile friendliness** — design for a phone and one-handed use first, support 375px-wide layouts, use at least 44x44px touch targets, respect safe areas and keyboard behavior, and verify the full workflow at mobile viewport sizes.

A feature is not complete when only its functionality exists. It must also feel straightforward to a first-time user and work comfortably on the student's phone. Avoid features or controls that add complexity without a concrete, current user need.

Use `COMPETITOR_RESEARCH.md` as supporting evidence for scope and interaction decisions. It identifies recurring signals from coaching platforms and features that should be protected, avoided, or deprioritized. This app definition remains the product source of truth when the two documents differ.

---

## Branding

### Current Theme: Cobalt, Blue, Blush & Warm Off-White

The app uses a calm cobalt-blue foundation with pale blue, blush, and warm off-white surfaces.

| Element | Color | Token |
|---|---|---|
| App name | Booty by Beighley | — |
| Primary color | Cobalt `#2541A3` | `--color-primary` |
| Secondary surface | Pale blue `#CBDAF0` | `--color-surface` |
| Accent | Soft blush `#EDBBCF` | `--color-secondary` |
| Background | Warm off-white `#FFFDFA` | `--color-background` |
| Text | Deep navy `#20243A` | `--color-text-primary` |
| Logo | TBD | Use a text wordmark as fallback |

### Design Tokens & Theming

All colors, typography, spacing, and layout are defined as **CSS custom properties** in `frontend/app/src/styles/_theme.scss` and `frontend/app/src/styles/_tokens.scss`.

**To change the theme:**
- Edit the theme variables in `_theme.scss`
- All component colors update automatically
- See [THEMING.md](THEMING.md) for full documentation on creating and managing themes

---

## User Roles

### Coach (Admin)
- Single account — there is one coach.
- Full admin access to the backend CMS-style interface.
- Can create, edit, publish, and archive workout plans and individual workouts.
- Can assign published plans to students, including the start date and the exact number of training days required by each plan.
- Can pause, resume, complete, or archive an enrollment and can swap a student to a different published plan. Terminal and replaced enrollments remain historical records.
- Assigning the same plan to a student with an active enrollment revises it in place only when it has no workout history. Once logs exist, the active enrollment is archived and a replacement is created from the new effective date so prior occurrences retain their original schedule meaning.
- Defines priority-ordered **questionnaire matching rules** that determine which published plan a student receives. The coach can create, edit, and deactivate rules; active priorities are unique, exact full matches are evaluated in ascending priority order, and the first valid match wins. A rule's optional frequency condition must agree with its published target plan.
- Reviews persisted no-match onboarding submissions in the coach review queue and manually assigns a compatible published plan with an explicit start date. Review assignment uses the student's submitted training days and does not automate phase selection.
- Can upload movement demonstration videos via a dedicated **video upload page** in the admin.
- Can view **individual student workout logs** — sets, reps, weight, notes, and completion history per student.
- Can manage student accounts (deactivate).
- Can view student progress and engagement.

### Student
- The primary end-user audience.
- **Self-registers** — no coach invite required.
- Account defaults to **active** status; a subscription/payment gate will be added in a future phase (see Payments below).
- Receives a plan from the coach or through automated matching after onboarding.
- Can be enrolled in **multiple plans simultaneously** (e.g. a strength plan and a conditioning plan at the same time).
- Can select or edit the training days for each active enrollment they own, using exactly the plan's required number of distinct weekdays. Students still cannot assign plans or swap between plans; those actions remain coach-only.
- Logs workout completions, sets, reps, and weight for each movement.
- Can **leave personal notes** on any completed workout session.
- Can **submit feedback** on a workout (difficulty rating + optional comment visible to the coach).
- Can re-take the questionnaire at any time. Every retake creates a separate submission record without rewriting an earlier one, and only enrollment state is reconciled; automatic phase progression remains planned. A pending review record can transition to matched only through manual coach resolution.
- All historical workout data and prior onboarding submissions are retained when changing or adding plans.
- Can watch demonstration videos for each movement within a workout.
- Has no access to admin/content-creation screens.

---

## Onboarding Questionnaire

The core questionnaire and automated matching workflow are operational. New students are routed to `/student/onboarding` after registration or when the student home has no active plan and onboarding is incomplete. Students can explicitly retake the questionnaire from student home.

**Fixed seeded questions:**

> The application seeds and serves exactly five fixed questions with fixed answer options (no free text). Coach editing of question definitions is not part of the current workflow.

| Question | Answer options | Purpose |
|---|---|---|
| Current fitness/experience level | Beginner / Intermediate / Advanced | Match plan difficulty |
| Primary goal | Tone up / Lose weight / Build strength / Improve endurance | Match plan outcome focus |
| How many days per week can you train? | 2 / 3 / 4 / 5 | Match plan frequency |
| Any injuries or limitations? | None / Upper body / Lower body / Back / Multiple | Flag for coach review |
| Equipment available | No equipment / Resistance bands / Dumbbells / Full gym | Filter appropriate movements |

**Plan phases:**
- Each workout plan has one or more **phases** (e.g. Phase 1, Phase 2, Phase 3).
- The coach publishes new phases on a rolling basis throughout the year.
- Phase progression is manual in the operational product. Automatic questionnaire-driven progression remains planned, and the matcher currently targets a workout plan rather than phase advancement.

**Persisted submission and matching logic:**
- Each submission is persisted as an `OnboardingSubmission` aggregate with its five responses and selected training days. A unique student/operation ID prevents duplicate submission persistence, and a retry of an already-submitted operation is rejected rather than mutating the original record.
- Matching is **rule-based** — the coach creates, updates, and deactivates explicit fixed-option condition rules in the admin.
- Active-rule priorities are unique at the application and database levels. Rules are evaluated in ascending priority; the first rule whose conditions all match and whose target is a published plan with the selected training frequency wins.
- The final onboarding step and every assignment path require the plan's exact training frequency as a distinct weekday count. Server-side validation rejects a frequency condition that disagrees with its target plan.
- A new match creates a plan enrollment. A retake never rewrites the prior submission or responses: enrollment reconciliation preserves the current assignment when unchanged, revises an untouched future assignment, or atomically archives and replaces a started/logged assignment. Re-takes that change to another plan archive only the prior onboarding-owned active enrollment.
- If no rule produces a valid published-plan match, onboarding persists a `CoachReview` submission and its five responses without creating an enrollment. The no-match coach queue is operational; the coach chooses an eligible published plan and manually assigns it with a start date.
- Students can re-take the questionnaire at any time. Phase progression and auto-renewal remain separate pending workflows.

**Pending questionnaire scope:**
- Richer matching-rule authoring, such as compound/grouped condition editing, remains planned; the operational editor supports basic condition maps, priority, target plan, update, and deactivation.
- Endpoint-level authorization and integration coverage for onboarding, coach review, and matching-rule endpoints remains pending.
- Automatic phase progression and plan auto-renewal remain pending; the current review and roster workflows assign plans manually.

---

## Core Concepts

### Workout Plan
A structured, multi-week program created by the coach. Each plan is a **distinct object** with its own goals, difficulty, and content — phases are separate plan objects linked in a progression sequence.
- Has a name, description, difficulty level, and duration (in weeks).
- Linked to a **next phase plan** (optional) so the system knows what follows when a student completes it.
- Specifies a **training frequency** (days per week — 2 through 5) so the schedule matches the student's availability.
- When the coach assigns a plan, they select the **start date and specific training days** (e.g. Mon / Wed / Fri). The count must exactly match the plan frequency, and those days drive the operational student schedule.
- Updating an active assignment to the same plan revises an untouched enrollment in place. If the enrollment already has workout logs, changing its schedule archives the old enrollment and creates a replacement effective today or later, preserving history under the original schedule.
- Coaches can pause and resume an unexpired enrollment, or complete/archive an active or paused enrollment. Swapping plans archives the source enrollment and creates a new plan enrollment while retaining the source history.
- Only active enrollments produce Today, next, or weekly scheduled occurrences. Paused, completed, and archived enrollments remain queryable as history and do not contribute active schedule occurrences.
- Archiving an enrollment preserves it as history. Assigning that same plan again creates a new active enrollment rather than reopening the archived record.
- Authenticated students can self-select or edit training days only for their own active enrollment. The selected days must be distinct and exactly match the plan frequency; changing frequency requires a different plan assigned by the coach.
- Student day changes are history-safe: an untouched enrollment with a future start date is revised in place. If the enrollment has started or has workout logs, the active assignment is archived and a replacement enrollment starts today with the new same-day weekday schedule, preserving prior history.
- A saved day change immediately refreshes the student's plans, Today view, and weekly calendar. Students cannot use this workflow to assign a plan or swap plans.
- Contains an ordered list of **Workouts** mapped to day slots within the week.
- Can be in draft (coach-only) or active (visible to matched students) state.
- A student can be enrolled in multiple plans simultaneously.

**Plan completion behavior:**
- Beginning 2 weeks before a plan ends, the student home shows a progression decision. The student can explicitly advance a configured phase or retake the questionnaire for a broader recommendation.
- Near-end retakes remain recommendation-only: matching rules propose a compatible published plan, the coach approves or overrides it, and the student explicitly accepts before any enrollment changes. No-match recommendations also enter this coach approval queue.
- Advancing a phase or accepting an approved recommendation schedules the linked plan after the current end date while preserving the current plan's remaining workouts.
- If no next phase is configured or published, an expired active plan renews automatically from its inherited training days. The renewal is an idempotent history-safe replacement, not a read-side write.
- Questionnaire-driven re-matching and coach assignment remain available; students cannot freely assign or swap outside the constrained progression choices.

### Workout
A single training session within a plan.
- Has a name, description, and estimated duration.
- Contains an ordered list of **Movements** with prescribed sets, reps, and rest periods.
- Can be reused across multiple plans.
- The initial student execution workflow is intentionally focused on starting a workout, recording actual performance, and saving completion or missed status. It may later expand toward capabilities offered by established coaching apps, such as richer scheduling, history, media, messaging, and progress tools, only when concrete student or coach needs justify the added complexity.

### Workout Log Entry
A student's record of completing a workout.
- Created when a student **manually marks a workout as complete**.
- Stores the date completed and the student's **actual performance per movement**: sets performed, reps per set, and weight used.
- Students may adjust sets from the prescribed amount — the log records what they actually did, not just what was prescribed.
- Students can attach a **personal note** to the log entry (private, visible only to the student).
- Students can submit **workout feedback** (difficulty rating 1–5 + optional comment) that is visible to the coach.
- All log entries are retained permanently; history is never deleted when a student changes plans.

### Missed Workout
- Students can explicitly **mark a workout as missed**.
- A missed workout is recorded in the log with a `Missed` status and an optional reason.
- Missed workouts do not auto-reschedule in v1 — the student simply continues from the next scheduled workout.
- The coach can see missed workouts per student in the individual log view.
- A catch-up / rescheduling policy will be defined in a future iteration.

### Personal Record (PR)
- A PR is the **heaviest weight ever logged for a specific movement** by a student, across all time and all plans.
- A new PR is automatically detected the moment a student saves a log entry with a weight exceeding their previous best for that movement.
- When a new PR is detected, the saved-workout state celebrates it and links directly to the student's Progress view.
- The Progress view shows workout totals, every current movement record, and chronological weighted history with a movement selector.
- A coach-managed branded congratulatory image remains planned. PRs are tracked per movement, not per workout or plan.

### Offline Workout Download *(future feature)*
- Students will be able to download a workout to their device for use without a network connection (e.g. at the gym).
- Downloaded workouts include all movement data and video references; video streaming offline is TBD.
- This feature is deferred to a later release and should not block v1 architecture decisions.

### Movement
An individual movement or drill (referred to in the UI as a "movement", not "exercise").
- Has a name, description, and **demonstration video** stored in **Azure Blob Storage** (URL reference stored in PostgreSQL).
- Defined with prescribed sets, reps, duration, or distance.
- Lives in a reusable movement library — add once, use across many workouts.
- Students can tap/click a movement to watch the demonstration video before or during a workout.
- When the coach replaces a video on a movement, **all students see the updated video immediately** — there is no per-student video versioning.

**Movement video requirements:**
- Each video has **dubbed audio** — a voiceover coaching track recorded by the coach.
- The full text of the dub is stored as a **caption/transcript** alongside the video and displayed on screen while the video plays (styled as subtitles).
- The app **must not interrupt the student's background audio** (Spotify, Apple Music, podcasts, etc.) when a video plays.
  - This is controlled by a **user setting: "Allow background audio during videos"**, defaulted to **ON**.
  - When ON: the video plays muted and caption text is the primary coaching delivery method.
  - When OFF: the dubbed coaching audio plays and background audio is interrupted as normal.
- The caption text must always be visible regardless of the audio setting.

**Video storage architecture:**
- Videos uploaded via the coach admin interface are stored in **Azure Blob Storage** (existing Azure account).
- Blob URLs are stored in **PostgreSQL** on the `Movement` table via EF Core.
- No maximum file size or duration is enforced by the app — the coach is responsible for keeping uploads reasonable.
- Azure CDN will be layered on top in a future phase for global delivery performance and reduced egress cost.

## Coach Home Screen

The coach's home screen is tabbed with three sections:

1. **Students** — full roster with each student's active plans, selected training days, last workout date, coach plan-assignment controls, and a flag for any pending feedback or unread PR achievements.
2. **Content** — content management dashboard: plans, workouts, movement library, matching rules, and video uploads.
3. **Activity Feed** — a chronological feed of recent student completions, feedback submissions, missed workouts, and new PRs across all students.

## Coach Profile

The coach has a public-facing profile page visible to all students inside the app.
- Contains a **photo**, **bio/about text**, and optional **social links**.
- Managed by the coach via the admin interface.
- Displayed on a dedicated "About" or "Your Coach" screen in the student-facing app.

---

## Student Home Screen

The student's home screen has three sections, with **Today's Workout as the primary focus**:

1. **Today's Workout** (hero section) — the scheduled workout(s) for today based on the enrollment start date and its current selected training days. **If multiple active plans have a workout on the same day, all are shown.** One-tap to start each. If nothing is scheduled today, shows the next upcoming workout.
2. **Weekly Calendar** — an operational Monday-to-Sunday view with Previous, Today, and Next navigation. It shows every scheduled occurrence from active plans and labels each as upcoming, completed, or missed. Completed/missed occurrences open history.
3. **My Plans** — a list of all active plans the student is currently enrolled in, with progress indicators and authenticated controls to edit each plan's training days. Saving immediately refreshes the plans, Today view, and current week.

**Timezone**: Scheduling uses the student's device-local calendar date sent explicitly to the API. Scheduled workout occurrences are stored as `DateOnly` values with no timezone conversion; timestamps for when a log is saved remain UTC.

---

## Authentication

- **Provider**: self-hosted ASP.NET Core cookie authentication backed by the application's PostgreSQL `User` records. No external identity provider is required for v1.
- Passwords are hashed with ASP.NET Core's `PasswordHasher` and never returned by DTOs. Registration always creates a `Student`; coach access is granted only through a controlled database/admin provisioning workflow.
- Login issues an `HttpOnly`, `Secure`, `SameSite=Strict` authentication cookie. The Angular app does not store access tokens in browser storage.
- Mutating same-origin requests use antiforgery tokens, login/register attempts are rate-limited, and the API validates sessions and the current database role on authenticated requests.
- **Roles**: the `role` cookie claim is populated from `User.Role` and refreshed from the database, distinguishing `Coach` from `Student`. Backend policies remain authoritative; frontend guards only improve navigation.
- A future passkey/WebAuthn rollout should be preferred over adding more password-only flows. Social login remains a later integration decision and is not an authentication dependency.

---

## High-Level Feature Areas

> Details for each area will be expanded in `docs/FEATURES.md` as they are designed and built.

| Area | Summary | Status |
|---|---|---|
| Authentication (self-hosted) | Email/password, secure cookies, CSRF protection, role policies, and Angular role routing | Partial — core login/logout/role flow complete; account lifecycle pending |
| Self-registration | Students create their own accounts; registration always assigns the Student role | Operational; registration hands off to questionnaire onboarding |
| Onboarding questionnaire | Persisted idempotent submission aggregate, five fixed questions, exact distinct training-day count, priority matching, immutable retake reconciliation, and persisted no-match coach review | Operational; endpoint integration, phase progression, and richer editor pending |
| Questionnaire matching rules | Coach creates, edits, and deactivates priority-ordered rules; active priorities and plan-frequency consistency are server-enforced; first valid full match wins | Operational basic CRUD; richer condition editor pending |
| Coach-managed student plan assignment | Coach manually assigns published plans, including from the no-match review queue, with start dates and required training days; can revise, pause, resume, complete, archive, and swap while preserving history | Operational |
| Plan completion & auto-renewal | 2-week decision window, explicit linked-phase advancement, and automatic expired same-plan renewal with operation-id replay protection | Operational |
| Student day self-selection | Authenticated students pick or edit distinct weekdays for an active enrollment they own, exactly matching plan frequency; history-safe same-day versioning refreshes Today and week immediately | Operational; students cannot assign or swap plans |
| Movement library | Coach-managed reusable movements with Azure Blob-hosted demo videos | Planned |
| Video upload (coach) | Dedicated upload page in admin; stores to Azure Blob Storage | Planned |
| Coach admin — content management | List/create/publish eligible plans, list/create movements, and manage basic matching rules | Partial — editing, media, richer matching editor, and endpoint integration pending |
| Coach admin — student log view | View individual student workout logs, feedback, missed workouts | Planned |
| Student — home screen | Today's workout (hero) + Monday-based 7-day calendar + my plans | Operational — deterministic multi-plan Today/next scheduling, Previous/Today/Next calendar navigation, occurrence status, Resume, history, and active-only schedule generation |
| Student — multi-plan enrollment | Students enrolled in multiple plans simultaneously | Operational; students can edit training days only on their own active enrollments and cannot assign or swap plans |
| Student — workout execution | Step through workout, watch captioned videos, log sets/reps/weight, adjust sets | Partial — authenticated nested execution, set logging, idempotent completion, missed logging, previous performance, and optional feedback operational; rich player/captions/background audio pending |
| Workout notes | Students attach private notes to completed workout log entries | Operational in the workout execution flow |
| Workout feedback | Students rate difficulty (1–5) and leave a comment visible to the coach | Partial — persisted after completion from the student flow; coach attention/activity presentation pending |
| Missed workout tracking | Students mark workouts missed; logged with optional reason; no auto-reschedule in v1 | Operational in scheduling and student history; coach event UI pending |
| Student — progress tracking | Full history, streaks, and PRs (heaviest weight per movement) | Partial — detailed history and transactional PR detection exist; streaks, analytics, and dedicated PR UI pending |
| PR celebration | Coach uploads a branded image shown to the student when a new PR is hit | Planned UI; completion responses already identify newly detected PRs |
| Coach profile | Coach photo, bio, and social links; visible to students on a dedicated screen | Planned |
| Coach home screen | Tabbed: Students roster / Content management / Activity feed | Planned |
| Workout download (offline) | Students download a workout for offline gym use | Planned (later) |
| Background audio setting | Per-student setting (default ON) to keep Spotify/Apple Music playing during videos | Planned |
| Smartwatch health sync | Pull heart rate + calories from HealthKit / Health Connect at workout completion | Planned (v2) |
| Social login (Google & Apple) | Optional future enhancement; not required for the self-hosted v1 identity model | Planned (v2) |
| Payments | Stripe integration; student subscription gating access | Planned (v2) |
| Notifications | Push/email reminders for scheduled workouts | Out of scope (v1) |
| Mobile app distribution | Capacitor wrapper for iOS App Store and Google Play Store | Planned |
| Azure CDN for video delivery | CDN layer over Blob Storage for performance and egress cost | Planned (v2) |
| Branding & theming | Apply final brand tokens once brand guide is delivered | Placeholder |

---

## What This App Is Not (initial scope)

- Not a marketplace — there is one coach, not multiple trainers in v1. The `Coach` role is a DB flag so additional coaches can be added in the future.
- Not a social platform — no student-to-student interaction in v1.
- Not a live-streaming app — all content is pre-recorded or text/image based.
- Not a subscription billing platform in v1 — Stripe integration is planned for v2; all accounts are active by default until then.
- Notifications (push/email) are explicitly out of scope for v1 — no reminder system will be built initially.

---

## Smartwatch Integration (v2)

**Scope**: Read-only health data sync — no companion watch app required.

- When a student completes a workout, the app pulls **heart rate** and **calories burned** data from the device's health platform and attaches it to the `WorkoutLogEntry`.
- **iOS**: [Apple HealthKit](https://developer.apple.com/health-fitness/) via a Capacitor HealthKit plugin.
- **Android**: [Google Health Connect](https://developer.android.com/health-and-fitness/guides/health-connect) via a Capacitor Health Connect plugin.
- Both APIs require explicit user permission grants — the app must request authorization on first use.
- Data is **pulled at workout completion**, not streamed in real time in v1 of this feature.
- The `WorkoutLogEntry` domain entity must include optional fields for `heartRateAvgBpm`, `heartRateMaxBpm`, and `caloriesBurned` from day one so they can be populated without a schema migration in v2.
- No native watchOS or Wear OS companion app is required for this scope; the phone app handles all HealthKit / Health Connect calls.

**What this is not (in this scope)**:
- No workout control from the watch face.
- No real-time heart rate display during the workout in v1.
- No GPS/distance tracking (not relevant to this workout style).

---

## Payments (v2)

- **Provider**: Stripe (or equivalent) — decision to be confirmed before v2 build begins.
- Students will require an active subscription to access plan content.
- The `User` domain entity must carry a subscription status field from day one so the gate can be enforced without a schema migration in v2.
- For v1 all users default to `SubscriptionStatus.Active`.

---

## Mobile Strategy

- The Angular frontend is wrapped with **Capacitor** for native iOS and Android app store distribution.
- All UI is designed mobile-first; desktop is supported but secondary.
- Capacitor gives access to native device APIs (audio session control for the background audio feature, push notifications in v2, etc.).
- The web PWA build is maintained alongside the Capacitor build for potential web access.

---

## Technical Alignment

This app is built on the **Booty by Beighley** already in this repo.
The template's original Cosmos DB infrastructure layer has been **replaced with PostgreSQL + EF Core** — the Domain and Application layers were unaffected by this change.

### Database
- **Azure Database for PostgreSQL — Flexible Server**
- Accessed via **EF Core** with the **Npgsql** provider
- The existing Azure PostgreSQL server (used by another app) will host this app's database until dedicated server capacity is needed
- All relational entities (plans, enrollments, log entries, PRs, etc.) are mapped as EF Core entities with proper foreign keys and indexes
- Migrations managed with `dotnet ef migrations`

### Layer mapping

| Concept | Layer |
|---|---|
| `WorkoutPlan`, `Workout`, `Movement`, `Questionnaire`, `QuestionnaireResponse`, `OnboardingSubmission`, `MatchingRule`, `PlanEnrollment`, `WorkoutLogEntry`, `WorkoutFeedback`, `MissedWorkout`, `PersonalRecord`, `User` | `BootyByBeighley.Domain` |
| EF Core `DbContext`, repositories, PostgreSQL configuration | `BootyByBeighley.Infrastructure` |
| Azure Blob Storage client (video upload/retrieval) | `BootyByBeighley.Infrastructure` |
| Cookie authentication, CSRF, session validation, and role policies | `BootyByBeighley.Api` |
| CQRS handlers for each feature | `BootyByBeighley.Application` |
| Minimal API endpoints | `BootyByBeighley.Api` |
| Angular feature modules | `frontend/app/src/app/features/` |

### Infrastructure migration note
`DependencyInjection.cs` registers the EF Core `AppDbContext` (via `UseNpgsql`) and no longer registers a `CosmosClient`. A handful of unused template files from the original Cosmos DB implementation (`CosmosDocument`, `TodoItemDocument`, `TodoItemMappings`) remain in `BootyByBeighley.Infrastructure` pending removal — none of them are referenced by the active repositories or DI registration.

The app name `BootyByBeighley` used throughout the codebase is a **placeholder** inherited from the template and will be renamed.
