# Request Review

Follow these steps when handling a user request.

1. **Review the request.** Use the criteria in this document to identify the request's purpose, scope, constraints, and completion criteria. Ask the user for clarification if an ambiguity could change the outcome or implementation approach.
2. **Review the design.** Check the reviewed request against the design criteria in [design.md](design.md). If the request conflicts with those criteria, describe the conflict and outline feasible options.
3. **Deliver the result.** Provide the requested outcome based on both reviews. Point out any decisions that require the user's input.

## Updating Request Review Criteria

When handling a request reveals a criterion that applies to future requests, add it to this document. If an existing entry covers the same subject, update that entry.

## Execution Logs

Use `Docs/Log/yyyymmdd_Log.info` only for logs produced by actual runs, such as application output, build or test runner output, and error diagnostics. Create the daily file when there is log output to save. Append new output at the end and preserve existing entries. Keep change summaries and document update notes out of this folder.

## Verification Evidence

When evidence is needed to verify a result, automatically collect relevant screenshots, test results, or command output during the work and save them in `Docs/Evidence/`. Reference the saved paths in the related test record or task result so the evidence can be traced to the work it supports.

## Project Records

Record project-related information in the appropriate sheet of [Project.xlsx](../Documents/Project.xlsx). Follow the sheet's existing columns and format when adding an entry. If the item already exists, update its row.

### Exception Handling and Defensive Logic

- Record cases that require exception handling and potentially risky failure scenarios in the `Exception Handling` sheet of [Project.xlsx](../Documents/Project.xlsx). Create the sheet if it is missing. Record where the issue can occur, what triggers it, and how the application should respond or recover.
- Record cases that require preventive checks in the `Defensive Logic` sheet of Project.xlsx. Create the sheet if it is missing. Record the condition to check, the guard or validation to apply, and the expected behavior when the check fails.

## Test Records

When preparing tests, record them in [Test.xlsx](../Documents/Test.xlsx).

- **Unit tests by screen.** Use one sheet per screen and group that screen's unit test cases in its sheet. Record the setup, numbered steps in execution order, and expected results for each case.
- **Integration tests.** Use an `Integration` sheet and create it if it is missing. Record each integration scenario as a single ordered flow from the starting action through the final outcome. Include the relevant screens and component or API interactions, along with the expected results.
