---
name: swift-lsp
description: Provides Swift language support and intelligence using SourceKit-LSP.
---

# Swift LSP Skill

This skill provides intelligence for Swift development, helping with code navigation, type checking, and refactoring.

## Capabilities
- **Code Intelligence**: Understands Swift project structure (SwiftPM).
- **Navigation**: Helps find definitions, references, and implementations.
- **Diagnostics**: Identifies Swift compiler errors and warnings.
- **Auto-fix**: Suggests corrections for common Swift issues.

## Usage
When working on `.swift` files, this skill guides the agent to use available system tools (like `sourcekit-lsp` or `swift build`) to validate code and provide accurate information.
