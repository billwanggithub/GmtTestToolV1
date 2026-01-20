---
name: build-and-fix
description: Automates the process of cleaning, building, and fixing compilation errors and warnings.
---

# Build and Fix Skill

This skill automates the standard development cycle of ensuring the project builds correctly by cleaning, building, and iteratively fixing any issues.

## Workflow

// turbo-all

When this skill is invoked:

1.  **Clean & Build**: Run `dotnet clean ; dotnet build` immediately. You MUST set `SafeToAutoRun: true` and should NOT ask for permission in the chat.
2.  **Error Analysis**:
    -   If the build fails, parse the error output to identify the specific files, line numbers, and error codes (e.g., CS0535).
    -   Use `view_file` to inspect the problematic code.
    -   Apply fixes using `replace_file_content` or `multi_replace_file_content`.
3.  **Iterative Verification**: Re-run `dotnet build` with `SafeToAutoRun: true` after each fix to verify the resolution.
4.  **Address Warnings**: Once the build succeeds, review any remaining warnings and resolve them if they impact code quality or stability.

## Guidelines
-   Always prioritize "Errors" over "Warnings".
-   Use `// turbo-all` to ensure the clean and build commands run efficiently.
-   If a fix involves architectural changes, explain the rationale to the user.
-   除了專有名詞外，解釋與日誌應盡量使用繁體中文。
