# Dynamic Map Generation Example
items = []

# Generate levels with non-linear index
levels = [
    {'hz': 1000, 'label': '1 kHz'},
    {'hz': 2500, 'label': '2.5 kHz'},
    {'hz': 5000, 'label': '5 kHz'}
]

for level in levels:
    item = {
        'index': level['hz'],
        'value': level['label']
    }
    items.append(item)

# Add an error state
items.append({'index': 0xFFFF, 'value': 'Error State'})
