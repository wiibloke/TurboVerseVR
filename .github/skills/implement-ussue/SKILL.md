---
name: implement-ussue
description: Implement and fix TurboVerseVR GitHub issues by number, ask for implementation approval, add tests, build, deploy to a connected Quest, mark solved priorities, and push issue-closing references. Use for implement-ussue 38 or implement-ussue 38, 30.
argument-hint: '<issue-number>[, <issue-number>...]'
user-invocable: true
---

# Implement TurboVerseVR issues

Use this workflow for `/implement-ussue 38` or `/implement-ussue 38, 30`.
The spelling `implement-ussue` is intentional. The target is
`wiibloke/TurboVerseVR`, never `wiibloke/turboverselite`.

## 1. Read and clarify before editing

1. Parse comma-separated positive issue numbers, optionally prefixed with `#`.
   Trim whitespace and deduplicate; reject empty entries or invalid values.
   If no issue number was supplied, ask for one or more instead of guessing.
2. Find `TurboVerseVR-issue-priorities.txt`: check the workspace parent
   (`../TurboVerseVR-issue-priorities.txt` from the VR checkout), then the
   tracked `TurboVerseVR-issue-priorities.txt` in the checkout. When both
   exist and differ, explain the discrepancy and ask which copy to follow if
   it affects scope or priority; never silently overwrite differing content.
   The tracked copy is the source for pushes when the parent copy is absent.
   The parent copy is the user's editable export when present.
3. Read the matching issue headings and rationale from the priorities file,
   then fetch the corresponding GitHub issues, including their bodies and
   relevant comments or linked issues. A missing priority entry is not an
   implementation instruction: report it and ask whether to add it to the
   priorities file or stop. A closed issue is not a new fix: report it and
   ask before reopening or doing additional work. Use the file's priority
   order for multiple issues unless the user explicitly requests another order.
4. Use the available user-input tool to ask a few focused questions before
   editing. Summarize what the issue asks and present a proposed approach.
   Ask about desired behavior or acceptance criteria (and any conflicting
   requirements), which surfaces or modes must change (native Quest/Unity,
   Classic Arcade, Immersive VR, and/or web), and how the user wants to
   validate it (automated checks, device/manual verification, or both).
   For multiple issues, ask whether they should be implemented together or
   separately if dependencies or scope are unclear. Do not assume that a
   device is available. Say that a connected Quest will be updated after a
   successful native build. Do not ask for permission to push or deploy again
   after this approval: both are explicit parts of this workflow.
5. Wait for explicit confirmation, such as "confirm", "yes", "approved",
   or "go ahead". If the user declines or changes scope, stop or ask again;
   do not start implementing, committing or pushing without confirmation.

## 2. Implement and verify

1. Inspect the affected code and existing tests before editing. The active
   native game is `TurboVerseVR/` inside the checkout; its Unity project
   instructions are in `TurboVerseVR/README.md`. The outer project is the web
   app; legacy `unity/` is not the active native project. Follow the issue and
   confirmed scope rather than assuming all issues affect both surfaces.
2. Implement only the approved scope. Add focused automated tests for changed
   behavior, including regressions for bugs. Update directly related docs when
   behavior or configuration changes. Preserve unrelated work in the checkout.
3. Run the smallest relevant tests first, then the appropriate build and
   project checks. For the web project, use `npm test`, `npm run typecheck`,
   `npm run lint`, `npm run format:check` and `npm run build` from the
   checkout root. For native Unity changes, use the editor and commands in
   `TurboVerseVR/README.md`: EditMode tests and the Android build for Quest
   changes; a standalone build is appropriate if desktop is affected. Never
   invent a passing result. If tooling or a device is unavailable, state
   exactly what could not run; do not claim completion or close an issue
   when required validation is blocked.
4. After the tests pass and the Android build succeeds, deploy that build if a
   Quest is present. Run this from the checkout root every time; it checks for
   the headset itself:
   `scripts/deploy-quest.sh`
   It signs the APK with the installed app's identity, updates the app in
   place, launches it and confirms it is running.

   Skip this step for web-only changes, and never deploy after a failed test or
   build. The APK contains everything in the checkout, so if there are other
   uncommitted changes, tell the user they are included. A failed or skipped
   deployment does not block closing an issue unless the user chose device
   verification.

   Act on the result:
   - Exit 0, `DEPLOYED`: report the headset and any startup errors it lists.
   - Exit 3, `SKIPPED`: no Quest is ready. This is not a failure; continue, and
     tell the user the reason and that they can run the script later.
   - Any other exit, `FAILED`: fix and retry if the cause is clear, otherwise
     report it. Never uninstall the app or clear its data to get past an error;
     that erases progress and scores.

5. For player-facing VR changes, report manual Quest/comfort verification
   separately from automated checks. A successful deployment shows that the
   game installs and starts, not that the change was tried in the headset. If
   the user confirmed automated-only validation, do not imply that a physical
   device was tested.

## 3. Mark solved, commit, push and close

1. Only after implementation and required validation succeed, mark each
   completed issue in the priorities file. Append ` [SOLVED]` to that issue's
   own heading (not its ranking group or other issues in the same group),
   preserving the rest of the file and existing markers. The tracked copy
   must be updated for GitHub; also update the parent export when it exists
   and agrees with the tracked copy. If the copies differ, preserve unrelated
   differences and apply the same status to the same issue in both only when
   the user confirmed that the files represent the same issue; otherwise ask.
   Never mark an unimplemented, failed or still-blocked issue solved.
2. Use the helper from the checkout root:
   `node --experimental-strip-types --disable-warning=ExperimentalWarning scripts/issue-priorities.ts 38 TurboVerseVR-issue-priorities.txt`
   Add `../TurboVerseVR-issue-priorities.txt` as a second file when it exists
   and is in sync. For multiple issues use `38,30` as the first argument.
   The helper is idempotent and rejects unknown IDs without writing changes.
3. Stage only task-related files, including the tracked priorities file;
   preserve unrelated changes. Commit with a meaningful summary and include
   `Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`
   unless the user explicitly asks not to include it.
4. Push to the current branch on `wiibloke/TurboVerseVR` after the user
   approved this workflow. Do not force-push, change a remote, or push to
   Lite. If the current branch is `main` and branch protection prevents a
   direct push, create a branch and pull request against the default branch
   instead; do not bypass protection. If no remote write access is available,
   report the blocker and do not claim the issue closed.
5. Link each completed issue in GitHub. For a direct push to the default
   branch, include `Closes #38` (and a separate line for each additional
   issue) in the commit message so GitHub can auto-close it. For a feature
   branch/PR, include the same closing lines in the PR body; a PR link alone
   does not close the issue before merge. Never manually close an unmerged
   issue or claim it is closed.
6. Add an issue comment for each completed issue describing what changed,
   tests/builds actually run and their results, whether the build was deployed
   to a Quest, manual checks or limitations,
   and the commit or PR link. Do not post a generic "done" comment. If a PR
   is pending, state that closure will happen when it merges. Verify the push
   and comment/PR links; report what is actually closed versus pending.
7. In the final response, list each issue, its outcome, validation results,
   Quest deployment (deployed, skipped or failed, and why), commit/PR links, and any remaining blocker. Do not say an issue was closed
   unless GitHub confirms it or the commit is on the default branch and the
   closing reference was verified; if GitHub has not yet reflected closure,
   report that it is pending rather than guessing.
