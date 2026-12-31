# Garmin Connect Personal API reference

What the API offers, its real limits, and which calls Datily should use. Checked on 2026-12-30 against Garmin's OpenAPI spec (v1.0.0, 28 GET endpoints) and live calls.

Items marked **(observed)** come from live calls and are not documented by Garmin, so they can change. Never paste real responses here: this repo is public.

## Authentication

| | |
|---|---|
| Base URL | `https://personal.connectapi.garmin.com` |
| Create / revoke key | <https://connect.garmin.com/app/settings/personalApiToken> (shown only once) |
| Key lifetime | 30, 90, 180 days or 1 year; Garmin emails about a week before expiry |
| Token call | `POST /personalapitoken-service/personal-api/personal-api-key/token` with `Authorization: ApiKey <key>` |
| Token response | **`text/plain`: the raw JWT, not JSON** (observed; Garmin's own client reads it this way) |
| Token lifetime | 24 h, or until the key expires. Read the JWT `exp` claim. No refresh tokens: request a new one |
| Data calls | `Authorization: Bearer <jwt>` |

### Where the key lives

- **Local:** `dotnet user-secrets` of `src/Datily.Api`, name `GARMIN_PERSONAL_API_KEY`. It is loaded only when the environment is `Development`, which `Properties/launchSettings.json` sets for `dotnet run`.
- **Production:** an Azure Container Apps secret exposed as the `GARMIN_PERSONAL_API_KEY` environment variable. GitHub Actions does not need it; the workflow only calls `/api/sync`.

User-secrets keeps the key out of the repo but does **not** encrypt it: it is a plain file in the home directory. To rotate, create a new key, replace the value in both places, then delete the old key. This reads the new key without leaving it in shell history:

```bash
read -rs KEY && printf '{"GARMIN_PERSONAL_API_KEY":"%s"}' "$KEY" | dotnet user-secrets set --project src/Datily.Api; unset KEY
```

### Try an endpoint by hand

Run from the repo root. Neither the key nor the token reaches the process list:

```bash
API=https://personal.connectapi.garmin.com
TOKEN=$(dotnet user-secrets list --project src/Datily.Api \
  | sed -n 's/^GARMIN_PERSONAL_API_KEY = /Authorization: ApiKey /p' \
  | curl -sf -X POST -H @- "$API/personalapitoken-service/personal-api/personal-api-key/token")
printf 'Authorization: Bearer %s' "$TOKEN" | curl -s -H @- "$API/biometric-service/heartRateZones/v2" | python3 -m json.tool
```

## Endpoints

Dates are `YYYY-MM-DD` and ranges are inclusive. "Max range" counts days including both ends.

### Activities

| Path | Returns |
|---|---|
| `/activitylist-service/activities/search/activities` | Paginated summaries, newest first (parameters below) |
| `/activity-service/activity/{activityId}` | One activity: summary, metadata, sensors, split summaries |
| `/activity-service/activity/{activityId}/workouts` | Structured workout steps and targets; `[]` if none |
| `/download-service/files/activity/{activityId}` | ZIP with the original file (`.fit` for device recordings) |
| `/activity-service/activity/activityTypes/simple` | Type catalogue (`key`, `parent`); cache it |
| `/wellnessactivity-service/activity/summary/range/{from}/{until}` | Health-monitoring sessions, not workouts |

**Search parameters** that matter for running:

- `start`, `limit`: offset paging, default limit 99. `limit=200` works; `300` and above return **500** (observed).
- `startDate`, `endDate`: local start date.
- `activityType=running` (parent types only) includes its subtypes. Use `activitySubType=trail_running` for one subtype; passing a subtype as `activityType` returns 400.
- `eventType=race`, `minDistance` / `maxDistance` (m), `minDuration` / `maxDuration` (s), `minElevation` / `maxElevation` (m), `search`, `sortBy`, `sortOrder`.
- `requiredField` (repeatable): only activities where that field is not null.

**Useful summary fields:** distance, durations (timer, moving, elapsed), elevation, speed, HR, cadence, stride length, calories, `aerobicTrainingEffect` / `anaerobicTrainingEffect`, `vO2MaxValue` (rounded), `hrTimeInZone_1..5`, `fastestSplit_1000` / `_1609` / `_5000`, `isPR`, start and end coordinates, `locationName`. Power, ground contact time and vertical oscillation appear only when a device records them.

No JSON endpoint returns laps or second-by-second data. Those come only from the `.fit` file.

### Daily health

| Path | Max range | Returns |
|---|---|---|
| `/usersummary-service/v2/dailysummaries?startDate=&endDate=` | 1 year | `{ data: [...] }`: steps, calories, min/max/resting HR, stress, Body Battery, intensity minutes, respiration, hydration, SpO2 |
| `/usersummary-service/usersummary/daily?calendarDate=` | 1 day | Same areas, flat, plus Body Battery at wake-up and during sleep, 7-day average resting HR |
| `/sleep-service/sleep/dailySleepSummariesByDate?startDate=&endDate=` | 31 days | Per night: stages, start/end, naps, respiration; score, stress, SpO2 and sleep need if supported |
| `/sleep-service/sleep/dailySleep?date=` | 1 day | Same data for one night |
| `/hrv-service/hrv/daily/{from}/{to}` | 1 year (observed) | `hrvSummaries[]`: last night, weekly average, baseline, status |
| `/hrv-service/hrv/{date}` | 1 day | Summary plus individual overnight readings |
| `/metrics-service/metrics/maxmet/daily/{start}/{end}` | 1 year (observed) | VO2 max: `generic` (running), `cycling`, `rowing`, each with `vo2MaxValue` and decimal `vo2MaxPreciseValue` |
| `/wellness-service/wellness/dailyHeartRate?date=` | 1 day | All-day HR samples as `[timestamp, bpm]`, about every 2 minutes |
| `/wellness-service/wellness/bodyBattery/reports/daily?startDate=&endDate=[&chunks=]` | 31 days | Charged/drained, readings, impact of activities and sleep |
| `/usersummary-service/stats/stress/daily/{start}/{end}` | 28 days | Overall level and time in each stress band |
| `/usersummary-service/stats/steps/daily/{start}/{end}` | 28 days | Steps, distance, goal |
| `/usersummary-service/stats/hydration/daily/{start}/{end}` | 31 days | Intake and goal |
| `/wellness-service/wellness/daily/spo2acclimation/{date}` | 1 day | SpO2 averages and readings |
| `/weight-service/weight/range/{start}/{end}?includeAll=` | not documented | Weight per day, range average, adjacent weights |
| `/weight-service/weight/all/{start}/{end}` | 364 days (spec) | Every weigh-in with body composition |
| `/goal-service/goal/user/effective/weightgoal/{start}/{end}` | not documented | Weight goals |
| `/nutrition-service/food/logs/{date}` | 1 day | Food log, nutrients, goals |
| `/fitnessage-service/fitnessage/v2/{date}` | 1 day | Fitness age and its components |

### Profile and women's health

| Path | Returns |
|---|---|
| `/biometric-service/heartRateZones/v2` | Per sport: zone 1-5 floors, max HR, resting HR, lactate threshold HR, method |
| `/userprofile-service/userprofile/settings` | Units, locale, time zone, training days |
| `/periodichealth-service/menstrualcycle/summary/{date}` | Cycle summary |
| `/periodichealth-service/menstrualcycle/dayview/{date}?todayDate=` | Logged day detail |

## Limits and pitfalls

- **Rate limits exist but Garmin publishes no numbers**, and responses carry no rate-limit headers (observed). Keep concurrency at 2-3 and back off on 429.
- A range that is too long returns **400 with body `{}`** (observed), with no explanation. Suspect the range first.
- Missing data takes several shapes: `204` with no body (HRV), `[]`, `null`, or an absent key. Handle all of them.
- Fields depend on the watch. HRV, SpO2, sleep score, floors and running power are absent, not zero, on devices that lack them.
- In `/biometric-service/heartRateZones/v2`, `restingHeartRateUsed` is returned as `0` (not `null`) when `trainingMethod` is `HR_MAX` (observed). Fall back to configured resting HR when `<= 0`.
- Days without watch data are missing from range results, so match rows by `calendarDate`, never by position.
- `*TimestampLocal` values are already shifted to local time. Store the GMT ones.
- Weight units are unconfirmed: the spec says kilograms, a third-party report says grams. Check a real weigh-in before mapping.
- History goes back to the start of the account (observed), one window at a time.
- `.fit` streams and message types come through intact enough to parse, but Garmin has reportedly removed some undocumented fields (such as recovery time) from API downloads. Do not depend on those.

**Not available:** Training Readiness, Training Status, race predictions, Garmin's training load, shoes and gear, courses, badges, webhooks, and any write operation.

**Terms:** personal, **non-commercial** use of your own data. A paid or multi-user product would need Garmin's business program. Sending your data to a third-party AI service is allowed, but you are responsible for how that service stores it or trains on it.

## Recommended calls for Datily

| Need | Call | Frequency |
|---|---|---|
| New runs | search with `activityType=running&startDate=<last sync - 2 days>` | each sync |
| Streams, laps | `.fit` download | once per activity |
| Resting HR, stress, Body Battery, steps | `v2/dailysummaries`, last 7 days | each sync |
| Sleep | `dailySleepSummariesByDate`, last 7 days | each sync |
| HRV | `hrv/daily`, last 7 days | each sync |
| VO2 max | `maxmet/daily`, last 7 days (use `vo2MaxPreciseValue`) | each sync |
| HR zones for TRIMP | `heartRateZones/v2` | daily or weekly |

Four range calls cover a week of health data; the per-day endpoint needs seven and returns no sleep stages, HRV or VO2 max. For a backfill, use yearly windows (31 days for sleep) and download `.fit` files slowly.

## Sources

- [Personal API overview](https://developer.garmin.com/gc-developer-program/personal/personal-api/), [FAQ](https://developer.garmin.com/gc-developer-program/personal/personal-faq/) and [Swagger docs](https://developer.garmin.com/gc-developer-program/personal/swagger-docs/) (check here first when something changes)
- [Official Python client](https://github.com/garmin/connect-personal-api-python)
- Third party: [the5krunner](https://the5krunner.com/2026/10/22/garmin-personal-api/) (fields removed from `.fit`), [kelvinism](https://www.kelvinism.com/2026/11/garmin-personal-api.html) (weight in grams)
