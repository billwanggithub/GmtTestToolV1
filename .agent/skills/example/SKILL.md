---
name: example-skill
description: An example skill to demonstrate how to create custom skills.
---

# Example Skill

This is an example skill installed by Antigravity to demonstrate the skills infrastructure.

## Structure
- Skills are located in `.agent/skills/<skill-name>/`.
- Each skill MUST have a `SKILL.md` file with the YAML frontmatter above.
- You can add scripts, templates, or other resources in the skill folder.

## Usage
The agent will automatically discover this skill and use it when relevant to the user's request.
