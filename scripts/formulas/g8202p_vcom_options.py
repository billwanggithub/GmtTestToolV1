items = []
for i in range(256):
    val = round(0 - i * 0.0196, 3)
    items.append("{0:.3f}V".format(val))
