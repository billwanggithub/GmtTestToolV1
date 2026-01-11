items = []
for i in range(256):
    val = i if i < 128 else i - 256
    items.append("{}°C".format(val))
