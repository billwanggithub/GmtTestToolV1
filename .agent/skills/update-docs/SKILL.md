---
name: update-docs
description: Comprehensive workflow to update project documentation (README, PROJECT_STATUS, GEMINI.md) to reflect recent changes.
---

# Update Documentation Skill

This skill guides the process of updating the core project documentation to ensure it stays synchronized with the codebase changes.

## Trigger
Use this skill when the user says **"update documents"** or **"update documentation"**.

## Checklist

You must check for updates in the following files. If changes are found in the codebase that are not reflected in these documents, update them.

### 1. `docs/PROJECT_STATUS.md` (Handoff & Status)
- **Recently Completed**: Move completed items from "In Progress" or "Pending" to "Recently Completed". Add new completed tasks with today's date.
- **Current Obstacles**: Update any resolved or new obstacles.
- **Handoff Notes**: Add any critical architectural changes or decisions made during the session.
- **Version**: Update the "Last Updated" timestamp at the top.

### 2. `GEMINI.md` (Context & Architecture)
- **Latest Updates**: Add a new entry under "Latest Updates" summarizing the key technical changes (refactoring, new features, bug fixes).
- **Core Architecture**: If major architectural patterns changed (e.g., new Service, new generic pattern), update the relevant section.

### 3. `README.md` (General Overview)
- **Features**: Update the "Core Features" or "Technical Stack" if new capabilities were added.
- **Version**: Update the "Version" and "Last Updated" date at the bottom of the file.
- **Performance**: If performance optimizations were made, document them in the "Performance Optimization" section.

### 4. Other Related Documents
- check `docs/` folder for other specific documents that might be conditioned by the recent changes (e.g., `docs/M8322CA_SpeedCurve_UI_Update_Report.md`, `CLAUDE.md`).

## Execution Flow

1.  **Analyze**: Review the recent changes using `git log` or your conversation history.
2.  **Edit PROJECT_STATUS.md**: Update status, obstacles, and completion lists.
3.  **Edit GEMINI.md**: Append technical details to "Latest Updates".
4.  **Edit README.md**: Sync version and high-level feature descriptions.
5.  **Commit**: Create a single commit with message: `Update documentation: README, PROJECT_STATUS, and GEMINI.md`.
