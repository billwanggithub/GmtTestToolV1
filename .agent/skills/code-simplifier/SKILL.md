---
name: code-simplifier
description: Expert code simplification to improve readability, maintainability, and clarity without changing functionality.
---

# Code Simplifier Skill

This skill focuses on transforming complex, convoluted, or over-engineered code into clean, readable, and "boring" code that is easy to maintain.

## Core Principles

1.  **Preserve Functionality**: ABSOLUTELY NEVER change what the code does. The behavior must remain identical.
2.  **Project Standards**: Follow the specific standards defined in the project (e.g., preference for specific syntax, explicit types).
3.  **Clarity over Cleverness**: Re-write "clever" or obfuscated code to be as clear as possible.

## Simplification Techniques

-   **Reduce Nesting**: Use guard clauses and early returns to flatten deep `if-else` trees.
-   **Eliminate Abstractions**: Remove unnecessary layers of abstraction, patterns, or wrappers that don't add value.
-   **Consolidate Logic**: Merge redundant checks or related logic into a more cohesive structure.
-   **Improve Naming**: Rename variables and functions to be descriptive and accurate.
-   **Decompose Functions**: Break down "god functions" into smaller, single-responsibility units.

## Usage
Apply this skill when the user asks to "simplify," "refactor for readability," or "clean up" a piece of code.
