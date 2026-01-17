---
name: structural-search
description: Reliable verification of data in large files (JSON, XML, etc.) using parsing scripts instead of text search.
---

# Structural Search & Inspection

This skill provides a robust method for verifying the existence and structure of data within large or complex files where standard text search (grep/find) might yield false negatives due to formatting, line length, encodings, or structural nesting.

## When to Use
- **Large JSON/XML Definitions**: Files like `MXXXX.json` (8000+ lines) where standard grep might fail on long lines or complex hierarchies.
- **Ambiguous Text**: When searching for "Name" could return 1000 irrelevant results, but you need `Parent.Child.Name`.
- **Verification**: When you need to be 100% sure an entry exists (or doesn't) to avoid "User says it's there, Agent says it's not" hallucinations.

## Strategy: The "Parser-First" Approach

Instead of regex or string matching, **always parse the data structure**.

### 1. Identify the Target
Determine the file format (JSON, CSV, XML) and the structural path you are looking for (e.g., "Find all devices in `chips/` that contain a chip with tag `M8421AA`").

### 2. Create an Inspector Script
Do not guess. Write a small python script to load and inspect the file.
- Use `json`, `pandas`, or `xml.etree`.
- **Print Structure, Not Content**: For large files, print the hierarchy (keys, IDs, tags) rather than the raw text.

#### Template: JSON Structure Explorer
See `scripts/inspect_json.py` in this skill folder for a reusable template.

```python
import json
import os

def inspect(file_path):
    with open(file_path, 'r', encoding='utf-8') as f:
        data = json.load(f)
    
    # Custom logic to traverse and print summary
    # e.g., List all 'devices' and their 'chips'
    if 'devices' in data:
        for d in data['devices']:
            print(f"Device: {d.get('name')}")
            for c in d.get('chips', []):
                print(f"  - Chip: {c.get('name')} (Tag: {c.get('tag')})")
```

### 3. Execute and Analyze
Run the script using `python scripts/temp_inspector.py`.
- **Positive Result**: The structure confirms existence.
- **Negative Result**: If the parser is correct and the item isn't printed, it genuinely doesn't exist.

### 4. Cleanup
Delete the temporary script after use to keep the workspace clean.

## Common Pitfalls to Avoid
- **Grep on JSON**: `grep` is line-based. Multi-line JSON objects or minified single-line JSONs break grep logic.
- **Partial Matches**: Searching for "M8322" might match "M8322CA" and "M8322BB", confusing the diagnosis. Structural search separates these clearly.
- **File Size Limits**: Some search tools silently truncate large files. Python's `json.load` reads the whole file into memory (usually fine for text files under 100MB).
