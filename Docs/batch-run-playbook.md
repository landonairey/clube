# Batch run playbook

How a week of playtest fixes runs: one driver chat plans the batches and runs them one at a time in their own sessions, merges each PR whose tests pass, and finishes with a demo exe. Written 2026-11-30 from the week of 2026-11-28 (X55–X61).

## 1. Kick-off prompt (paste into a new driver chat, notes underneath)

```
Below are playtest notes to add fixes into the game. Follow Docs/batch-run-playbook.md.
Read through and organize them into batches at the right model and effort (Opus medium is
the most). First show me a table with the batch plan; I'll review and say go.
This chat stays in charge: it starts each batch in its own session, merges and starts the
next batch when tests pass, and at the end cuts a new exe build for playtesting.
If we're on track to run out of the week's usage before finishing, cut the batch work
cleanly and build the exe as the priority.

<paste notes here>
```

## 2. What the driver does

**Planning (before "go")**
- `get_usage` first. Put the weekly % and the cut line in the plan.
- Order: major bugs → small fixes → UI → big rebuilds last (the first to drop).
- Group by the files they touch; 1–5 GL items per batch. Sonnet medium for text, UI tweaks and small fixes; Opus medium for world generation, new systems and anything spanning several systems. The build row is Sonnet low.
- Flag known decisions in the plan table (anything that could move the world plan or change a rule) and ask them up front, so a batch doesn't stop halfway.

**On "go"**
- Write `Docs/backlogs/<yyyymmdd> clube-backlog.md` (the notes in the user's words, one per line; item N sits on line N+2), the GL entries in the objectives doc (quote plus a backlog link with the correct `#L` line), and `Docs/handoff-<yyyymmdd>.md` (the queue, the cut line, batch notes). Point `CLAUDE.md`'s "Now:" at the new handoff. Commit straight to `main`.
- Start each batch with `start_session`: "user_asked", "fresh", `use_worktree: false`, the row's model and effort, `wake_when_done: true`. Dispatch prompt: "Read `Docs/batch-brief.md` (this week `Docs/handoff-<date>.md` replaces `Docs/handoff-20261116.md`). Batch <name>, GL <ids>, branch `<branch>` cut from `main`." plus the row's notes and "leave the unrelated `ProjectSettings.asset` change and the root notes alone".
- Straight after: `get_session` to confirm model and effort; if `remoteControlState` is "on", `set_remote_control` off.

**When a batch reports a PR**
- Tests passed and mergeable → `gh pr merge <n> --merge`, `git checkout main && git pull`, `get_usage`, start the next batch. Tests failing, not mergeable, or a decision in the report → stop and ask.
- Cut line: if what's left wouldn't cover the next batch plus ~4% for the build, skip to the build row.
- Last row: the demo build (*Clube → Build → Game demo*), then a summary: per batch, what changed, the defaults chosen, and what wasn't verified, plus anything the user must decide.

## 3. Lessons learned (week of 2026-11-28)

- **No scheduled checks while a queue runs.** A cron turn breaks the chain back to the user's message, after which the app refuses to start the next batch and only offers a card. Batch notes wake the driver on their own.
- **Remote Control:** while the user drives from a phone, a batch's note can't start the next batch; the user sends "go" each time. From the desktop app the queue runs itself.
- **Turn Remote Control off on each batch** right after starting it; the app connects new sessions automatically.
- **Ask decisions up front.** X56's north wall stopped on a world-plan choice (a town planned over the quarry yard).
- **Cost per batch:** about 2–3% of the weekly limit for Opus medium and 1–2% for Sonnet medium; the driver chat itself uses little. Seven batches plus a build came to about 11%.
- **Restart the Unity Editor every 2–3 batches and before the build.** After 17 hours and about 200 Play-mode runs and reloads it held 38 GB (9.5 GB in RAM); no leak warnings, just the Editor's growth.
- Backlog links: the file's first two lines are headers, so item N is `#L(N+2)`.
- Merge only from `main`'s side; batch sessions tick their own handoff row on their branch.
