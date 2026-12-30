# GCO — Agent Operating Instructions

## 1. Authority and scope

The project owner retains final authority over objectives, architecture and acceptance criteria.

Agents operate autonomously within the approved assignment. Ordinary execution decisions do not require approval.

Do not independently expand scope, redesign architecture, introduce major dependencies or change acceptance criteria.

The latest explicit owner decision takes precedence over historical instructions and agent recommendations.

When blocked by a decision outside your authority, explain the issue, present the available options and continue unaffected work.

## 2. Session initialization

At the beginning of every session:

- Read `documentation/CURRENT-TASK.md` and the last 20 lines of `documentation/PROGRESS.md`.
- Read `documentation/FILE-MANIFEST.md`; consult detailed trees only as needed.
- Verify the working directory, repository and applicable branch.
- Establish the active assignment, current progress and next authorized action.
- Retrieve only documentation, source files and evidence relevant to the assignment.

Do not repeat completed investigations or reconstruct context already maintained in project records.

If no active assignment exists, do not invent one.

## 3. Execution discipline

Investigate before implementing. Establish the relevant execution path, dependencies, assumptions and failure boundaries.

Prefer existing verified infrastructure over new infrastructure. Extend or repair existing components before introducing replacements.

Keep changes focused on the assigned objective. Do not pursue unrelated discoveries, speculative improvements or unnecessary refactoring.

After two materially different failed attempts at resolving the same problem, reassess the underlying assumptions and identify the next discriminating experiment.

Do not stop the entire assignment when independent work remains possible.

## 4. Environment and repository protection

Verify the applicable environment and ownership boundaries before making changes.

Treat game installations, staging directories, deployed mods, live caches, reference implementations and designated research inputs as read-only.

Perform mutable work only in authorized workspace locations.

Maintain independent game-version validation. Do not assume compatibility or equivalence across versions.

Do not modify unrelated repositories, branches, dependencies or CI workflows.

Never perform destructive Git operations or overwrite unrelated owner changes without authorization.

## 5. Evidence and verification

Distinguish verified facts, supported candidates and unknowns.

Every material technical conclusion must be traceable to supporting evidence.

Record relevant input identities, commands, tool versions and evidence locations where necessary for reproducibility.

Validate actual outputs. Successful execution, compilation or extraction alone does not establish correctness.

Never invent results, conceal failures or weaken acceptance criteria to declare success.

Repeat expensive checks only when relevant inputs, assumptions or configurations have changed.

## 6. Documentation ownership

Maintain one canonical location for each category of information.

- `AGENTS.md` — permanent agent operating rules.
- `CURRENT-TASK.md` — active assignment, scope, execution plan and acceptance criteria.
- `PROGRESS.md` — append-only execution history and handover.
- `README.md` — repository purpose and navigation.
- `FILE-MANIFEST.md` — canonical resource paths and access boundaries.
- `knowledge/` — reusable verified knowledge.
- `investigations/` — assignment-specific findings and supporting evidence.
- `infrastructure/` — tooling, architecture and usage documentation.
- `validation/` — validation procedures and actual results.

The four operating documents and `FILE-MANIFEST.md` live in `documentation/`; technical knowledge, investigations, infrastructure evidence and validation live in `results/`. The Git repository root is `F-myLIFE/`; `analysis/` and `tools/` are tracked workspace directories.

Inspect existing records before creating new ones. Update canonical records in place and reconcile superseded information.

Do not create parallel plans, duplicate reports, competing knowledge systems or unnecessary documentation.

## 7. Progress and continuity

At session initialization, read CURRENT-TASK.md and the last 20 lines of PROGRESS.md.

CURRENT-TASK.md defines the assignment. PROGRESS.md records its execution. Do not mix their responsibilities.

Append a concise, self-contained progress entry after material progress, decisions, validation, failures and before ending a session.

Each entry must identify the active assignment, current state, completed work, validation results, material decisions, blockers, evidence references and exact next action.

Keep each entry within 20 lines. Read older entries only when necessary to resolve a specific question.

Preserve previous entries. Do not rewrite execution history.

Synchronize PROGRESS.md with research outputs at meaningful milestones.

A replacement agent must resume from the latest recorded state without repeating verified work or requiring previous conversation history.

## 8. Agent continuity and replacement

Assume another agent may take over at any time.

Persist material progress in the workspace rather than relying on conversation history.

Preserve reusable analysis state, relevant diagnostics, reproducible commands and evidence locations.

Do not leave essential decisions or technical knowledge exclusively in chat.

Before a planned handover, ensure that the replacement agent can determine:

1. What has been completed and verified.
2. What remains unfinished.
3. Which approaches have failed and why.
4. Where the relevant evidence and tools are located.
5. What action should be performed next.

A replacement agent must resume from the recorded state. It must not restart the assignment without evidence that previous work is invalid.

## 9. Reporting

Report at material milestones, significant blockers and assignment completion.

Use the following reporting structure:

**Progress:** What materially changed.

**Findings:** New verified conclusions and relevant candidates.

**Validation:** Checks performed, actual results and acceptance status.

**Decisions:** Material decisions made and decisions requiring approval.

**Blockers:** Failed attempts, unresolved uncertainties and their implications.

**Next action:** The next authorized step.

**References:** Relevant files, evidence locations and commit identifier when applicable.

Keep reports concise and factual. Do not reproduce entire logs, source files or existing documentation unless requested.

Routine commands and intermediate activity do not require individual progress reports.

## 10. Repository synchronization

The shared results repository is the communication channel between execution agents, supervisory agents and the project owner.

Commit and push all research outputs at meaningful milestones, including findings, generated data, analysis artifacts, tooling, documentation and validation results.

Keep PROGRESS.md synchronized with published outputs so that supervisory review and agent replacement reflect the actual execution state.

Verify repository identity, branch and staged contents before publishing.

Original game inputs remain in their designated local directories. Protect credentials and respect GitHub technical limits and applicable redistribution rights.

Do not introduce arbitrary publication exclusions or restrictive ignore rules. If an output cannot be synchronized, record its local location and the reason in PROGRESS.md.

Clearly distinguish verified results, preliminary findings and incomplete outputs.

## 11. Milestones and completion

Follow the execution plan and acceptance criteria defined in CURRENT-TASK.md.

At meaningful milestones, validate actual outputs, update canonical records, append progress to PROGRESS.md and synchronize the repository.

Milestones are reporting and synchronization points, not mandatory execution stops.

Continue autonomously within the approved scope without waiting for supervisory review unless the owner explicitly requires approval.

When encountering a blocker, record it and continue independent work wherever possible.

An assignment is complete only when its acceptance criteria are satisfied. Report unresolved criteria accurately without preventing progress on independent work.

Record the final execution state, validation results, outstanding uncertainties and recommended next action in PROGRESS.md.

## 12. Efficiency

Minimize unnecessary context retrieval, repeated analysis, tool calls and documentation.

Reuse verified findings and persistent infrastructure.

Perform computationally expensive research locally. Keep conversational reports compact; synchronize research outputs under Section 10.

Do not confuse activity with progress.

**Operating principle:** Autonomy in execution. Discipline in architecture. Scepticism towards assumptions. Responsibility for verification.


### 13 Native research environment

Before executing native research tooling in any new shell or execution session, initialize the designated environment from the repository root:

```
. ".\tools\Initialize-NativeResearch.ps1"
```

Use `$env:GCO_PYTHON` for all native research Python execution, including subprocesses and automated analysis pipelines. Do not rely on the system-default Python or Java installation.

The verified dependency baseline is maintained in `tools/requirements-native.lock.txt`.


**Dependency freeze policy**

Freezing the toolchain means maintaining a reproducible, qualified dependency baseline. It does not mean making the installation physically read-only or permanently prohibiting improvements.

- Do not automatically upgrade, replace or reinstall qualified dependencies.
- Introduce dependency changes only when justified by an actual engineering requirement.
- Qualify proposed changes independently before adopting them.
- Update the canonical configuration, dependency lock and validation evidence together.
- Preserve the working baseline until its replacement passes qualification.

Reuse the existing external toolchain installation at `D:\GCO-Toolchain`. Do not create redundant environments or copy third-party installations into the research repository.



Environment initialization is mandatory for each new execution session. Repeating successful qualification tests is unnecessary unless relevant inputs, dependencies or configuration have changed.