# Datily

Personal, open source running analytics app built as an alternative to Strava Premium: a **.NET 10** API deployed on **Azure Container Apps**, a **PostgreSQL** database on **Supabase** (or Neon), a **Tauri v2** desktop app (React + TypeScript) in `desktop/`, and a scheduled **GitHub Actions** cron that syncs data from the official **Garmin Personal API**.

This file holds only what the code doesn't tell you. Database schema is managed with EF Core Code-First migrations in `src/Datily.Infrastructure/Persistence/Migrations/`.

## Checks

Run the ones for what you touched before committing.

| Area | Commands |
|---|---|
| Backend (root) | `dotnet build Datily.slnx --configuration Release` |
| Desktop UI (`desktop/`) | `npm run build` (`tsc && vite build`) |
| Desktop native (`desktop/`) | `npm run tauri build` (requires Rust / Cargo) |

## How to work

- Backend follows **Clean Architecture** under `src/`: `Datily.Domain` → `Datily.Application` → `Datily.Infrastructure` → `Datily.Api`.
- Do the work yourself in this session, including tasks that span backend and desktop. Use subagents only when the owner asks for them.
- An API contract change also updates the client in `desktop/src/api.ts` and the affected views.
- Don't write design documents or plans in the repo. Explain a non-obvious decision in a comment next to the code or in the PR.
- Code, comments, commits and docs are in English.
- A new NuGet or npm package needs a reason in the PR. Check current docs before pinning a Microsoft, Azure or Garmin SDK version.

## Security rules

- **The repo is public.** No secrets, API keys, database URLs, or personal Garmin data (`*.fit`, exports, dumps) in git.
- Local values live in `dotnet user-secrets` (preferred, matching `yuzuy`) or gitignored local files. Production values live in Azure Container Apps secrets and GitHub Actions Secrets (`API_BASE_URL`, `SYNC_SECRET`).
- `POST /api/sync` must always validate `X-Sync-Secret` when `SYNC_SECRET` is configured.
- **Cost is a constraint (target: €0/month):**
  - API runs on **Azure Container Apps** (Consumption Plan, `minReplicas: 0` scale-to-zero) to stay inside the permanent monthly free grant.
  - Database + raw `.FIT` storage live on **Supabase** (or Neon) free tier. Do **not** provision Azure Database for PostgreSQL (paid after 12 months).
  - Scheduled sync runs on **GitHub Actions** (free and unlimited on public repos), which also keeps Supabase active so it never auto-pauses.

## Gotchas

- **Garmin Personal API is read-only** and personal-use only: it cannot push workouts back to Garmin devices and does not expose some proprietary Garmin metrics (*Training Readiness*, *Training Status*, *Race Predictions*). Derive load/form metrics from raw `.FIT` streams and daily health data instead.
- **Read [docs/garmin-api.md](docs/garmin-api.md) before touching anything Garmin**: auth, every endpoint and its fields, date-range limits, pitfalls, and the recommended calls for each metric. Update it when you find something new about the API.
- Garmin Personal API keys are exchanged for **24-hour Bearer tokens**. Always respect throttling (`429`) with exponential backoff and the per-endpoint date-range limits.
- Garmin downloads often wrap original `.FIT` files inside a single-entry `.zip`; `GarminPersonalApiClient.DownloadOriginalFitAsync` unwraps this automatically.
- `Dynastream.Fit.DateTime` conflicts with `System.DateTime` when `using Dynastream.Fit;` is imported — alias `System.DateTime` (e.g. `using SysDateTime = System.DateTime;`).
- `desktop/src-tauri/` requires `rustc` and `cargo` installed locally to run `npm run tauri dev` or `npm run tauri build`. Frontend development works standalone with `npm run dev`.

## Ask the owner first

- Azure infrastructure changes, anything that costs money, and production deploys.
- Secrets, Garmin API keys, GitHub settings and environments.
- Product scope and roadmap order.
- Anything that publishes: releases, tags, installers.

## Roadmap

Delete an item when it ships.

**Next: Phase 1 & 2 — Core Running ("Replace Strava Premium")**
- Connect live Supabase instance and verify first end-to-end sync with Garmin Personal API
- Store raw `.FIT` files in Supabase Storage during sync
- Activity detail screen in `desktop/`: interactive GPS map colored by pace/HR, synchronized pace/HR/altitude/cadence charts, laps/splits table, and HR/pace zones
- Interactive Fitness / Fatigue / Form (`CTL` / `ATL` / `TSB`) chart
- Shoe / gear tracking UI (assign shoes to runs, mileage alerts)
- Bulk historical backfill helper (from Garmin GDPR export `.zip`)

**Later: Phase 3 — Health Correlation & AI**
- Daily health dashboard: sleep stages, HRV trend, Body Battery, resting HR, and stress correlated with running performance
- Automatic post-run AI summary (cached in `ai_insights`)
- AI running coach chat with direct tool access to PostgreSQL training history
- Automated backend tests (`xUnit`) and Azure Container Apps deployment workflow (Bicep / GitHub Actions)

**Not planned:** multi-user social feed, segments leaderboards, or paid subscriptions.
