---
name: commit-commands
description: Automates the creation of high-quality, context-aware git commits.
---

# Commit Commands Skill

This skill assists in generating professional and descriptive git commit messages based on the current changes in the workspace.

## Workflow

// turbo-all

When the user wants to commit changes:

1.  **Stage Changes**: Run `git status` to see current state and then run `git add .` to stage all changes.
2.  **Analyze Status**: Run `git status` again to verify staged changes and `git diff --cached` to understand the scope.
3.  **Generate Message**: Create a commit message following these rules:
    -   **Subject Line**: Concise (max 50 chars), imperative mood (e.g., "Add feature" not "Added feature").
    -   **Body**: (Optional) Explain the "why" and "what" in more detail if the change is complex. Break into bullet points for multiple items.
    -   **Context**: Reference relevant issue IDs or project modules.
4.  **Execute Commit**: Execute the `git commit -m "..."` command.

## Message Formatting Rules
- Use the imperative, present tense: "change" not "changed" or "changes".
- Capitalize the first letter of the subject line.
- Do not end the subject line with a period.
- Separate subject from body with a blank line.
- 除了專業術語外，盡可能使用繁體中文
