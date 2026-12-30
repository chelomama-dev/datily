# Datily

**Datily** is an open source personal running analytics desktop app designed to replace Strava Premium. It syncs your runs and daily health metrics from the official **Garmin Personal API**, parses raw `.FIT` files, calculates advanced running metrics, and prepares your data for AI-powered training insights — all running on free cloud tiers.

## What makes Datily different

- **Raw `.FIT` telemetry:** downloads and parses original Garmin `.FIT` files with the official `Garmin.FIT.Sdk`, keeping second-by-second GPS, heart rate, pace, altitude, cadence, and power data.
- **Running-first metrics:** automatically calculates **GAP** (Grade Adjusted Pace), **TRIMP** training load, **Aerobic Decoupling** (cardiac drift), **Best Efforts** (400m, 1K, 5K, 10K, Half Marathon, Marathon), and **Fitness / Fatigue / Form** (`CTL` / `ATL` / `TSB`).
- **Health ↔ Performance correlation:** stores daily Garmin health metrics (HRV, sleep stages, Body Battery, resting HR, stress, VO2 Max) alongside your runs — something Strava doesn't offer.
- **AI-ready architecture:** structured PostgreSQL schema with cached `ai_insights` for post-run analysis and conversational coaching over your real training history.
- **€0/month cloud footprint:** .NET 10 API on Azure Container Apps (scale-to-zero free grant), PostgreSQL + `.FIT` storage on Supabase/Neon free tier, and daily sync via GitHub Actions.

## Stack

- **Desktop:** Tauri v2, React 19, TypeScript, Vite (`desktop/`).
- **Backend API:** .NET 10 (C#), Clean Architecture (`src/Datily.Domain`, `src/Datily.Application`, `src/Datily.Infrastructure`, `src/Datily.Api`), ASP.NET Core Minimal APIs, EF Core (Code-First migrations), Dapper, Npgsql, official `Garmin.FIT.Sdk`.
- **Database & Storage:** PostgreSQL (Supabase or Neon), EF Core Code-First migrations in `src/Datily.Infrastructure/Persistence/Migrations/`.
- **Automation & Cloud:** GitHub Actions (scheduled Garmin sync + CI), Docker + Azure Container Apps (Consumption Plan).

## Documentation

- [GEMINI.md](GEMINI.md) — instructions for AI coding agents, security rules, gotchas, and the roadmap.
- [docs/garmin-api.md](docs/garmin-api.md) — Garmin Personal API reference: endpoints, limits, and recommended calls.

## Local development

### Prerequisites
- .NET 10 SDK
- Node.js 22+
- PostgreSQL 15+ (e.g. a free Supabase or Neon project)
- Rust & Cargo (optional, only needed for `npm run tauri dev` / native desktop builds)

### Setup
1. Configure local secrets with `dotnet user-secrets` in `src/Datily.Api` (or environment variables): `DATABASE_URL`, `GARMIN_PERSONAL_API_KEY`, and `SYNC_SECRET`.
2. Apply EF Core Code-First migrations to your PostgreSQL database:
   ```bash
   dotnet ef database update --project src/Datily.Infrastructure --startup-project src/Datily.Api
   ```

### Run
```bash
# Backend API (listens on http://localhost:5050)
dotnet run --project src/Datily.Api

# Desktop UI in browser (fast dev mode)
cd desktop
npm install
npm run dev

# Native desktop app (Tauri — requires Rust)
cd desktop
npm run tauri dev
```

## Automated Garmin sync

The workflow in [.github/workflows/garmin-sync.yml](.github/workflows/garmin-sync.yml) triggers `POST /api/sync` twice a day (and on manual dispatch). Configure these repository secrets in GitHub (*Settings → Secrets and variables → Actions*):

- `API_BASE_URL` — your deployed API URL (e.g. `https://datily-api.xxxx.azurecontainerapps.io`)
- `SYNC_SECRET` — shared secret matching the API's `SYNC_SECRET` environment variable

## Contributing

Bug reports and ideas are welcome as issues.
