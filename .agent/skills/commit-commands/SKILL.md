---
name: commit-commands
description: Automates the creation of high-quality, context-aware git commits.
---

# Commit Commands Skill

This skill assists in generating professional and descriptive git commit messages based on the current changes in the workspace.

## Workflow

// turbo-all

When the user wants to commit changes:

1.  **Fast Stage & Analyze**: Immediately run `git add . ; git status ; git diff --cached` in a single command. You MUST set `SafeToAutoRun: true` and should NOT ask for permission in the chat.
2.  **Generate Message**: Analyze the staged changes and create a professional commit message following the rules below.
3.  **Execute Commit**: Immediately run `git commit -m "..."`. You MUST set `SafeToAutoRun: true` to complete the workflow without user interaction.

## Message Formatting Rules
- Use the imperative, present tense: "change" not "changed" or "changes".
- Capitalize the first letter of the subject line.
- Do not end the subject line with a period.
- Separate subject from body with a blank line.
- 除了專業術語外，盡可能使用繁體中文
