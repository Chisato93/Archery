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
| Scanning | OpenCvSharp4 | On-device target analysis and scoring |
| Frontend | .NET MAUI | Mobile screens and user interactions |
| Distribution | Android APK | An installable application for Android devices |

Android scanning works offline. The ASP.NET Core and Python projects remain available for algorithm comparisons.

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

## Android offline scan

Install .NET 10 with the MAUI Android workload, Android SDK 36 and JDK 21.
Run from the repository root. The app needs no Docker, server or API URL.

```sh
dotnet build frontend/Archery.App.csproj -c Release -t:SignAndroidPackage -p:RunAOTCompilation=false -p:PublishTrimmed=false
adb install -r frontend/bin/Release/net10.0-android/com.archery.app-Signed.apk
```

Choose 2–6 arrows, then use Gallery or Capture & Analyze. Include the full
ten-zone color target. JPEG and PNG inputs are limited to 10 MiB and 24 MP.
The detector uses orange/red fletchings and visible shafts. Occlusion,
lighting and target markings can affect results. Verify each estimated score.
Only confirmed shots appear. Their numbers follow image position, not shooting time.
Cancellation takes effect between processing steps. No training history is saved.

The Android runtime packages target arm64-v8a and x86_64. Their native libraries
raise XA0141 for 16 KB pages. Check device compatibility before distribution.
Use `-p:OpenCvProbe=true` only for the separate OpenCV diagnostic app.

### Regression checks

On Windows run `dotnet run --project tests/ScanClient/ScanClient.csproj`.
It generates `tests/ScanClient/bin/Debug/net10.0/two-arrows.png` using
[the test chart](frontend/public/mock-target.png). Transfer it to a phone.
In airplane mode select 2 arrows and the file. Expect two scores of 8.
Select 4 for the same photo to check the partial result (2/4).

[Backend reference](backend/SCAN.md) remains optional. The Android app
does not use the legacy web demo, Docker Compose or its environment variables.
