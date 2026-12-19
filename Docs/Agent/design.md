# Design

## Current Project Structure

- Android scans run locally through ITargetScanService. Keep image processing off the UI thread.
  Return confirmed shots in image order and preserve gaps. Compare against known positions as well as the reference backend.
  Verify the signed APK offline and inspect its merged permissions when changing Android packages.

## Design Entries in Project.xlsx

### Architecture

- **Prioritize Reuse** — For recurring problems, reuse proven design patterns and shared components to reduce duplicate implementations and save development, testing, and maintenance effort.

- Keep scan controller actions focused on passing the bound request and cancellation token to the service and returning the result. The service validates input through a dedicated validator before opening the analysis stream. Map validation exceptions to public HTTP errors in the shared exception handler.

### SOLID

- **DES-004 · SRP · Separate UI, Business Rules, and Data Access** — MAUI screens handle input and display state. ASP.NET Core endpoints handle HTTP requests and responses. Keep business rules such as schedule validation and record aggregation in separate code. Keep storage and communication changes isolated from the UI and business rules.

- **DES-005 · OCP · Extend Record Analysis Rules** — Reuse the existing API contracts and screens when adding ways to aggregate training and competition records. Structure the shared workflow so each new calculation rule can be added as a separate implementation.

- **DES-006 · LSP · Preserve Contracts When Replacing Implementations** — A test implementation of the record repository must honor the same contract as the production implementation, including result ordering, behavior when no records exist, and error handling.

- **DES-007 · ISP · Define Interfaces Around Consumer Needs** — Give the schedule view only the operations needed to read schedules. Put operations for other tasks, such as editing schedules or saving training records, in interfaces for those tasks.

- **DES-008 · DIP · Inject External Dependencies** — Inject scan services into MAUI presentation logic and repositories into ASP.NET Core business logic. Configure the concrete HTTP and database implementations at each app's entry point so tests can substitute them.

### Design Documentation

- **DES-014 · Architecture Proposal Deliverable**
테스트에서 교체할 수 있게 한다.
