---
name: build-and-fix
description: Automates the process of cleaning, building, and fixing compilation errors and warnings.
---

# Build and Fix Skill

This skill automates the standard development cycle of ensuring the project builds correctly by cleaning, building, and iteratively fixing any issues.

## Workflow

// turbo-all

When this skill is invoked:

1.  **Clean Project**: Run `dotnet clean` to ensure a fresh build state.
2.  **Execute Build**: Run `dotnet build` and capture the complete output.
3.  **Error Analysis**:
    -   If the build fails, parse the error output to identify the specific files, line numbers, and error codes (e.g., CS0535).
    -   Use `view_file` to inspect the problematic code.
    -   Apply fixes using `replace_file_content` or `multi_replace_file_content`.
4.  **Iterative Verification**: Re-run `dotnet build` after each fix to verify the resolution and check for new errors.
5.  **Address Warnings**: Once the build succeeds, review any remaining warnings and resolve them if they impact code quality or stability.

## Guidelines
-   Always prioritize "Errors" over "Warnings".
-   Use `// turbo-all` to ensure the clean and build commands run efficiently.
-   If a fix involves architectural changes, explain the rationale to the user.
-   除了專有名詞外，解釋與日誌應盡量使用繁體中文。
