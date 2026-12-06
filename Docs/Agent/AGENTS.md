# Repository Guidelines

## Project Structure

- `Assets/Scripts/` contains runtime C# scripts, including `GameManager.cs`.
- `Assets/Scenes/TitleScene.unity` is the first enabled scene in the build settings. The other runtime scenes are `CreditsScene`, `GameScene`, `DokkaebiVillageScene`, and additive `TowerTownScene`. `Assets/Settings/` contains the URP 2D renderer, scene template, and Input System actions. `Assets/Welcome/` contains the Unity template welcome assets.
- `Packages/` records package dependencies and resolved versions. `ProjectSettings/` stores shared editor and player settings.

## Build and Run

Open the project with Unity Hub using Unity `6000.6.7f1`, as recorded in `ProjectSettings/ProjectVersion.txt`. Open `TitleScene` and press **Play** to run locally. To build, open **File > Build Profiles**, select the intended platform, and choose **Build**. Confirm that the profile includes all five runtime scenes in the configured order and put build output outside `Assets/`.

## C# and Unity Conventions

Use four spaces for indentation and put opening braces on their own line, following `GameManager.cs`. Use PascalCase for types and methods and camelCase for local variables and parameters. Match a MonoBehaviour's filename to its class name. Move or rename assets through Unity and include their `.meta` files in the same change to preserve references.

## Testing

The project includes Unity Test Framework, with no project test suites currently under `Assets/`. Add Edit Mode tests under `Assets/Tests/EditMode/` for isolated logic and Play Mode tests under `Assets/Tests/PlayMode/` for runtime behavior. Use a test assembly and descriptive names such as `ResetRun_ClearsTimer`. Run tests from **Window > General > Test Runner** and smoke-test scene or input changes in Play Mode.

## Commits and Pull Requests

Use a short, imperative commit subject that describes the change. In pull requests, summarize the behavior, link the related issue when available, and include verification steps. Attach screenshots or clips for visible changes. Include relevant asset metadata and package lock changes, and keep generated files such as `Library/`, `Temp/`, and `obj/` out of commits.

## Project Documents

Record agreed behavior and acceptance criteria in [requirements.md](requirements.md). Record design decisions and their rationale in [design.md](design.md). Track implementation work in [todo.md](todo.md) and reference the relevant requirement or design IDs.

Use [project-input-game.xlsx](project-input-game.xlsx) as the single project intake workbook. Edit the `요구사항`, `설계`, `todo`, and `테스트` sheets in place and use `작성 예시` for reference. Whenever you add a task or change its status, update the `todo` sheet and `todo.md` together in the same change using the same task ID. For Play Mode tasks, enter the floor where verification begins as a number in the `검증 시작 층` column and extend the sheet filter when adding rows. Leave the floor blank for tasks without a verification floor. If the workbook is locked, report the blocker and keep the update pending.

Update the `테스트` sheet in the same change whenever you add a task with verification steps or change an existing behavior, test procedure, or expected result. Use a stable TEST ID for each independently verifiable case and link its TODO ID. Record the verification type (for example, Play Mode, Edit Mode, or document review), the starting floor when applicable, the steps, and the expected result. Keep the test filter inclusive of new rows. After a check, record its actual result and evidence, and distinguish pending, passed, failed, and blocked checks. Set a case back to pending when a change requires it to be rerun.

## Agent Working Rules

- **Clarify before coding.** Check the requirements, design, and existing code. Ask the user whenever what to build, why it is needed, or how it should work is unclear. Start coding the affected change only after all three are clear.
- **Review proposals before implementing.** Evaluate the user's proposal against the requirements and existing behavior. Check for problems and compare practical alternatives. If you disagree, explain which part you would challenge, why, and what you would do instead.
- **Get the user’s choice before coding.** Follow the implementation-choice procedure in [requirements.md](requirements.md#개발-절차--구현-방식-선택) and wait for the user’s selection or approval.
- **Run the checks and get user confirmation.** Run the relevant tests yourself and verify the expected behavior through the normal entry point. For gameplay, use Unity Play Mode. Give the user the exact steps and expected results so they can repeat the check. Keep the task pending until your checks pass and the user explicitly confirms their own check passed.
- **Keep project knowledge current.** When you learn something important, update the relevant Markdown file. Remove obsolete or duplicate entries after preserving any information that still applies. When a mistake occurs, fix its cause and record the relevant lesson or verification step to prevent a repeat.
- **Keep a work and verification log.** Record key decisions, changes, test steps, expected and actual results, and the user's confirmation status in [work-log.md](work-log.md). Save screenshots for visual checks under `Agents/evidence/` when feasible and link them from the log. Use command output for checks without a visual result.
