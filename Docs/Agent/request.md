# Request Review

Follow these steps when handling a user request.

1. **Review the request.** Use the criteria in this document to identify the request's purpose, scope, constraints, and completion criteria. Ask the user for clarification if an ambiguity could change the outcome or implementation approach.
2. **Review the design.** Check the reviewed request against the design criteria in [design.md](design.md). If the request conflicts with those criteria, describe the conflict and outline feasible options.
3. **Deliver the result.** Provide the requested outcome based on both reviews. Point out any decisions that require the user's input.

## Code Change Approval

1. **Explain the proposed change and its expected impact.** Before applying code, show what will change and why. Trace the relevant callers and dependencies, then tell the user which files, components, or flows are expected to be affected and how. Include indirect effects on shared code, API contracts, stored data, configuration, or tests where relevant. Identify which connections are confirmed and which effects are estimates or still need verification.
2. **Ask three O/X questions together.** Start at 0/3. Use the current working tree to verify the relevant components and their relationships.
   Ask one numbered statement per topic, in this order. Accept O (true) or X (false) in order.

   1. **Reason for the change.** Describe a concrete problem and what the user would experience if the behavior stayed the same.
   2. **Current project structure.** Name actual project components and test who owns a responsibility or how data or control passes between them.
   3. **Impact on the structure.** Describe a specific scenario after the proposed change. Ask how it would affect a caller, a dependency,
      a shared contract or a test, or which behavior would stay the same.

   Make each statement independently answerable. Distinguish existing behavior from proposed behavior.
   Avoid syntax trivia, file-name recall and generic design claims. Resolve uncertain dependencies before using them in a question.

3. **Keep correct answers.** Grade each response briefly. For structural questions, trace the relevant path using actual component or file names
   and explain why the proposed change affects or preserves that behavior. Show cumulative progress out of three.
   For each incorrect answer, ask one fresh O/X question on the same topic and concept. Present all replacements together.
   Keep unanswered questions pending. Repeat until the user has three correct answers in total.
4. **Apply the approved proposal.** Wait for 3/3 before editing project source files, staging, committing, or otherwise registering the proposed code. Stop the quiz at 3/3. Preserve progress across turns for the same proposal. Explain material scope changes and start a new set for a new proposal.

## Source Line Length

- Keep new or edited source lines at or below 150 characters where practical, including indentation.
- If a line exceeds 150 characters, search backward from the limit for the nearest legal, readable break.
  Recheck each continuation line including its indentation. If needed, move the break earlier or restructure the expression.
- In indentation-sensitive languages, preserve block structure. In Python, prefer implicit continuation inside parentheses,
  brackets or braces. Never insert a literal hyphen as a continuation marker.
- Preserve behavior and literal values. Leave indivisible content intact if wrapping would change its meaning.
  Verify the changed lines and run the appropriate syntax check after wrapping.

## Private Functions and Comments

- Extract important logic with a distinct responsibility into a descriptively named private helper.
  Follow the language and project's private naming conventions and preserve the public interface.
- Place two single-line comments immediately above each such helper. Use the language's comment syntax.
  The first line briefly describes what the helper does. The second gives a concrete example with the expected result or effect.

## Updating Request Review Criteria

When handling a request reveals a criterion that applies to future requests, add it to this document. If an existing entry covers the same subject, update that entry.

## Record Naming

Set a unique alias in the local UTF-8 file `Docs/Info.Properties` using one line such as `UserAccount:{kumin}`.
Only [Info.Properties.example](../Info.Properties.example) is shared. Keep the personal file Git-ignored.
Run `Docs/Setting.bat` to apply the value. On first run it copies the template if needed. Empty, duplicate or invalid accounts stop setup before .env changes.
Read the trimmed value between braces for all logs and evidence. Never include .env contents in records.
For agent records before setup, use a valid `git config user.name` for that run and disclose the fallback. Never write it into the personal file.
Use 1–40 letters, decimal digits, dots, underscores or hyphens, starting with a letter or digit. Reject Windows device names before a dot.
Choose names that differ even when case is ignored. Use the Asia/Tokyo date. Leave historical files and their links in place.

## Execution Logs

After each 3/3 approval that leads to a code change, append a UTF-8 entry to `Docs/Log/YYYYMMDD_{User}_Log.info` before reporting completion.
Use the local implementation date (Asia/Tokyo). Create the directory and daily file if needed. Preserve earlier entries.
Record the local time, proposal or task ID, O/X score, affected paths, change summary, verification command or method,
actual outcome and relative evidence paths. Include failures, skipped checks and their reasons. Append follow-up results for retries.
Quiz answers alone do not count as implementation. Label reconstructed entries and identify their source. Never invent timestamps or results.
Read the new entry back and check the evidence links. If logging fails, report the failure.

## Verification Evidence

Use one self-contained UTF-8 report per user per verification day (Asia/Tokyo), `Docs/Evidence/YYYYMMDD_{User}.html`.
Keep historical links intact. Use [the shared template](report.html) for new reports through [the writer](report.ps1).
Each execution of `Docs\Setting.bat` adds a setup tab and its full link to the daily log after successful setup.
The evidence-only command adds a verification tab without running setup, changing .env or touching document queues.

1. Prepare a temporary UTF-8 JSON file outside the contributor queues, for example `entry.json` in the working directory.
   Use a stable ASCII task ID (letters, digits, hyphens, underscores). Use PASS, FAIL or PARTIAL for the verification outcome.
   Write the title, summary, purpose, checks and limitations in the team's language. Explain the user-visible change,
   input data, expected and observed outcomes, intentional errors, unresolved failures and untested cases.
   Include reproducible commands and sanitized output in details. Optional images use local PNG or JPEG paths and descriptive captions.
   Resolve relative paths from the command's working directory. Include before/after screenshots for visual changes when available.
   Keep credentials, personal data, raw uploads and .env values out of report entries.
2. From the repository root, run `Docs\Setting.bat --evidence entry.json` with the account in Docs/Info.Properties.
   For records before setup, use the validated Git fallback in [Record Naming](#record-naming) with the writer directly.
   Use a new tab for every retry. The writer suffixes duplicate IDs with -2, -3 and so on.
   Totals count each attempt. A successful negative test counts as PASS when its expected error matches.
3. Use the exact link printed by the command, such as `Docs/Evidence/20261215_kyumin.html#SCAN-01-2`,
   in the daily entry and related test record. The evidence-only command leaves log and test updates to the contributor.
   Verify the tab, summary counts, image display and previous anchors before removing temporary inputs.
   If the report is locked, retry after the other write finishes. If its structure is invalid, preserve the file and report the problem.
   Keep the HTML as the evidence artifact. Avoid separate daily folders, standalone screenshots and TXT sidecars.

Example input for a verification tab

```json
{
  "id": "SCAN-01",
  "status": "PASS",
  "title": "입력 누락",
  "summary": "빈 이미지 요청에 오류 안내를 반환했습니다.",
  "purpose": "빈 파일이 분석 단계로 넘어가지 않는지 확인합니다.",
  "checks": [{"name": "빈 파일", "expected": "400 MISSING_FIELD", "actual": "400 MISSING_FIELD"}],
  "limitations": "기기 화면은 확인하지 않았습니다.",
  "details": "python backend/tests/scan_http.py",
  "images": []
}
```

For an image, use an item such as `{"path":"preview.png","caption":"검증 화면"}` in images.

## Project Records

**Workbook changes go through [per-user JSON](../JSON/README.md).** On task branches, read UserAccount from Docs/Info.Properties.
Write only the contributor's Docs/JSON/{User}_{Book}.json and run Docs/Merge.bat --check.
Treat the workbook and sheet rules below as target schemas. Use --snapshot for existing records.
Reserve actual workbook writes and commits for the integration branch when merging is requested.
Never change another contributor's queue. Report conflicts without choosing a winner.

Record project-related information in the appropriate sheet of [Project.xlsx](../Documents/Project.xlsx). Follow the sheet's existing columns and format when adding an entry. If the item already exists, update its row.

### Exception Handling and Defensive Logic

- Record error handling in [Error.xlsx](../Documents/Error.xlsx) on the relevant feature sheet. Create the sheet if missing. Update existing cases by ID. Specify the trigger, location, HTTP status when applicable, error code or exception, exact message or return value, and recovery behavior. Distinguish internal exceptions, API responses and visible UI messages. Keep shared API definitions in `공통 API`. Cross-reference project risks by ID.
- Record cases that require exception handling and potentially risky failure scenarios in the `Exception Handling` sheet of [Project.xlsx](../Documents/Project.xlsx). Create the sheet if it is missing. Record where the issue can occur, what triggers it, and how the application should respond or recover.
- Record cases that require preventive checks in the `Defensive Logic` sheet of Project.xlsx. Create the sheet if it is missing. Record the condition to check, the guard or validation to apply, and the expected behavior when the check fails.

## Test Records

When preparing tests, record them in [Test.xlsx](../Documents/Test.xlsx).

- **Unit tests by screen.** Use one sheet per screen and group that screen's unit test cases in its sheet. Record the setup, numbered steps in execution order, and expected results for each case.
- **Integration tests.** Use an `Integration` sheet and create it if it is missing. Record each integration scenario as a single ordered flow from the starting action through the final outcome. Include the relevant screens and component or API interactions, along with the expected results.
