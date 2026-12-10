# Repository Guidelines

## Commits and Pull Requests

Use a short, imperative commit subject that describes the change. In pull requests, summarize the behavior, link the related issue when available, and include verification steps. Attach screenshots or clips for visible changes. Include relevant package lock changes and keep generated files out of commits.

## Project Documents

Record agreed behavior and acceptance criteria in [requirements.md](requirements.md). Record design decisions and their rationale in [design.md](design.md). Track implementation work in [todo.md](todo.md) and reference the relevant requirement or design IDs.

## Agent Working Rules

- **Clarify before coding.** Check the requirements, design, and existing code. Ask the user whenever what to build, why it is needed, or how it should work is unclear. Start coding the affected change only after all three are clear.
- **Review proposals before implementing.** Evaluate the user's proposal against the requirements and existing behavior. Check for problems and compare practical alternatives. If you disagree, explain which part you would challenge, why, and what you would do instead.
- **Get the user’s choice before coding.** Follow the implementation-choice procedure in [requirements.md](requirements.md#개발-절차--구현-방식-선택) and wait for the user’s selection or approval.
- **Run the checks and get user confirmation.** Run the relevant tests yourself and verify the expected behavior through the normal entry point. Give the user the exact steps and expected results so they can repeat the check. Keep the task pending until your checks pass and the user explicitly confirms their own check passed.
- **Keep project knowledge current.** When you learn something important, update the relevant Markdown file. Remove obsolete or duplicate entries after preserving any information that still applies. When a mistake occurs, fix its cause and record the relevant lesson or verification step to prevent a repeat.
- **Keep a work and verification log.** Record key decisions, changes, test steps, expected and actual results, and the user's confirmation status in [work-log.md](work-log.md). Save screenshots for visual checks under `Agents/evidence/` when feasible and link them from the log. Use command output for checks without a visual result.
