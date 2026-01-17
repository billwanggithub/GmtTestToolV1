import pandas as pd
import json

file_path = r'docs/chips/M8160 register table.xlsx'

try:
    # Read the 'Backdoor' sheet
    df = pd.read_excel(file_path, sheet_name='Backdoor', nrows=5)
    print("Columns found in 'Backdoor' sheet:")
    print(df.columns.tolist())
    print("-" * 20)
    print("First 2 rows:")
    print(df.head(2).to_string())
except Exception as e:
    print(f"Error reading excel: {e}")
