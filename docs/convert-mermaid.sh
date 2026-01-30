#!/bin/bash
# Mermaid to SVG Converter Script
# Usage: ./convert-mermaid.sh <input.mmd> [output.svg]

if [ $# -lt 1 ]; then
    echo "Usage: $0 <input.mmd> [output.svg]"
    echo "Example: $0 diagram.mmd diagram.svg"
    exit 1
fi

INPUT="$1"
OUTPUT="${2:-${INPUT%.mmd}.svg}"

if [ ! -f "$INPUT" ]; then
    echo "Error: Input file '$INPUT' not found"
    exit 1
fi

echo "Converting $INPUT to $OUTPUT..."
npx -y @mermaid-js/mermaid-cli -i "$INPUT" -o "$OUTPUT" -t default -b transparent

if [ $? -eq 0 ]; then
    echo "✅ Successfully converted to $OUTPUT"
    ls -lh "$OUTPUT"
else
    echo "❌ Conversion failed"
    exit 1
fi
