# Archery

An integrated archery app for managing schedules, tracking training and
competition results, accessing lessons, documenting adjustments, and
analyzing progress.

> This project is in its initial setup phase.
> The technology stack and features below describe the planned direction.

## Project Goal

Bring archery schedules, training logs, and competition results together
in one app, helping archers understand their progress over time.

The app aims to connect planning, practice, learning, adjustments, and
analysis so users can review their results and make informed decisions
about their next training session.

## Planned Technology Stack

| Component | Technology / Target | Purpose |
| --- | --- | --- |
| Backend | ASP.NET Core | APIs, application logic, and data storage and retrieval |
| Frontend | .NET MAUI | Mobile screens and user interactions |
| Distribution | Android APK | An installable application for Android devices |

The .NET MAUI app will communicate with the ASP.NET Core backend through
APIs to manage schedules, records, lessons, and other application data.

## Planned Features

| Feature | Goal |
| --- | --- |
| Schedule Management | Organize training sessions, competitions, and other archery activities |
| Record Keeping | Save and review training and competition results |
| Lessons | Provide educational content about archery and training methods |
| Adjustment Tracking | Document archery-related adjustments and changes |
| Performance Analysis | Explore trends, compare results, and identify areas for improvement |

### Schedule Management

- Create and manage training and competition schedules.
- View upcoming activities by date.
- Eventually connect planned activities with completed training records.

### Record Keeping

- Save results from training sessions and competitions.
- Review previous records by date.
- Build a history that helps users reflect on their practice and performance.

### Lessons

- Provide lessons covering archery fundamentals and training methods.
- Help users apply what they learn during practice.
- Define content formats and delivery methods during future design work.

### Adjustment Tracking

- Record and organize archery-related adjustments.
- Preserve a history of changes for reference alongside training results.
- Define the specific adjustment categories and supported workflows
  during future design work.

### Performance Analysis

- Show performance trends using saved training and competition records.
- Support comparisons across different periods.
- Help users identify areas for improvement and plan future training.

## Current Development Status

Docker Compose runs the ASP.NET Core API. The initial API provides a
health endpoint. The Android frontend is a .NET MAUI project in `frontend/`.

## Running Locally

Start Docker Desktop, then run the following from the project root:

```sh
docker compose up --build
curl http://localhost:8000/api/health/
```

Docker Compose loads the optional root `.env` file. Copy `.env.example`
to customize the host API port or allow specific browser origins.

### Android frontend

Install the .NET 10 SDK, Android SDK, and JDK 21. Install the MAUI Android
workload with `dotnet workload install maui-android` if it is missing.

Run these commands from the repository root. Start an Android emulator
before running the second command.

```sh
dotnet build frontend/Archery.App.csproj
dotnet build frontend/Archery.App.csproj -t:Run
```

The Debug app connects to `http://10.0.2.2:8000/` on the standard Android
emulator. With the API running, tap **Check API connection** to call
`/api/health/`. For a physical device, pass
`-p:ArcheryApiUrl=http://<host-lan-ip>:8000/` to the build command.
If you change `ARCHERY_API_PORT` in `.env`, pass the matching emulator URL
through `ArcheryApiUrl` when building the app. For Release, pass an HTTPS
URL through the same property.
