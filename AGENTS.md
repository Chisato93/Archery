# Repository Guidelines

## Commits and Pull Requests

Use a short, imperative commit subject that describes the change. In pull requests, summarize the behavior, link the related issue when available, and include verification steps. Attach screenshots or clips for visible changes. Include relevant package lock changes and keep generated files out of commits.

## Required workflow

The agent handling the request performs these steps in order. Read both linked guides for every task. Apply their instructions directly in this session.

1. **Review the request.** Read [Request Review](Docs/Agent/request.md). Identify the goal, scope, constraints and acceptance criteria. Inspect the relevant files and dependencies. Clarify ambiguities that would change the outcome.
2. **Review the design.** Read [Design](Docs/Agent/design.md). Check reuse, responsibilities, API contracts and existing behavior. Explain any conflicts and feasible options. For a question or review, provide findings without changing the project unless requested.
3. **Confirm the approach.** For source changes follow [Code Change Approval](Docs/Agent/request.md#code-change-approval) before editing or staging. Explain affected components and risks, distinguish verified impacts from estimates and resolve outstanding decisions. Ask three O/X questions together covering the reason for the change, how the current project works, and how the proposal affects that structure. Keep correct answers and replace only missed questions until the total reaches 3/3. Carry forward progress and approvals for the same scope.
4. **Implement.** Apply the agreed changes within scope. Preserve unrelated work. Revisit affected decisions if the scope changes.
5. **Verify.** Run relevant checks through the normal entry point when available. Compare expected and actual results. Fix failures and repeat the checks. For documentation changes validate links and instructions. Identify any untested behavior.
6. **Update records.** Check each destination below. Update applicable entries in place, preserving existing workbook structure and unrelated data. Verify saved changes.
7. **Report.** Summarize changes, checks, results, assumptions and remaining limitations. Include reproducible steps and expected outcomes for user checks. Distinguish completed agent checks from pending user confirmation.

## Record destinations

**Workbook changes go through [per-user JSON](Docs/JSON/README.md).** On task branches, read UserAccount from Docs/Info.Properties.
Write only the contributor's Docs/JSON/{User}_{Book}.json and run Docs/Merge.bat --check.
Treat the workbook and sheet rules below as target schemas. Use --snapshot for existing records.
Reserve actual workbook writes and commits for the integration branch when merging is requested.
Never change another contributor's queue. Report conflicts without choosing a winner.

Follow the detailed recording rules in [Request Review](Docs/Agent/request.md).

- [Project.xlsx](Docs/Documents/Project.xlsx) records project requirements, acceptance criteria, design decisions and implementation progress. Use the appropriate existing sheets and IDs. Record failure cases in `Exception Handling` and preventive checks in `Defensive Logic`.
- Record error handling in [Error.xlsx](Docs/Documents/Error.xlsx) on the relevant feature sheet. Create the sheet if missing. Update existing cases by ID. Specify the trigger, location, HTTP status when applicable, error code or exception, exact message or return value, and recovery behavior. Distinguish internal exceptions, API responses and visible UI messages. Keep shared API definitions in `공통 API`. Cross-reference project risks by ID.
- [Test.xlsx](Docs/Documents/Test.xlsx) records test cases with setup, ordered steps and expected outcomes. Group unit tests by screen and integration scenarios in `Integration`.
- Read the local alias inside `UserAccount:{name}` in UTF-8 `Docs/Info.Properties`. Follow [record naming](Docs/Agent/request.md#record-naming) for validation and fallback.
- [Log](Docs/Log/) is the daily change history. After every 3/3 approval followed by code changes, append an entry to `YYYYMMDD_{User}_Log.info` following [Execution Logs](Docs/Agent/request.md#execution-logs). Record failures as well as successes.
- [Evidence](Docs/Evidence/) uses one offline report per user and verification day (Asia/Tokyo) at `Docs/Evidence/YYYYMMDD_{User}.html`.
  Use `Docs\Setting.bat --evidence entry.json` as described in [Verification Evidence](Docs/Agent/request.md#verification-evidence).
  Append one tab per verification attempt, including failures and retries. Embed sanitized logs and images.
  Use the returned path including its `#tab-id` in the daily log and related test record. Verify that the linked tab and earlier entries remain accessible.
- Update the request or design guide when reusable review or design criteria change. Follow the archive rules below for reusable technical knowledge.

## Before reporting completion

- [ ] Reviewed both guides and resolved applicable scope and approval questions.
- [ ] Checked the result against the request and identified any verification gaps.
- [ ] Checked project, test, archive, error and evidence records. For each implemented 3/3 proposal, read back the daily log entry and verify its evidence links.
- [ ] Reported results and any outstanding user checks accurately.

## Knowledge Archive

- Keep reusable technical concepts, design rationale, troubleshooting steps, and verification lessons in [Archive.xlsx](Docs/Documents/Archive.xlsx). Use one worksheet per topic, with general principles, project examples, limitations, and relevant source links.
- Update existing topics in place. For each new topic, assign the next unused K-ID, add a worksheet and a linked row in 목차, and link the sheet back to 목차. Preserve existing IDs, registration dates, formatting, and links. Verify navigation after saving.
