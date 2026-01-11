items = []
for i in range(256):
    val = round(i * -0.12 - 10, 3)
    items.append("{0:.3f}V".format(val))
