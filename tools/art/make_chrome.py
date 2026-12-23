"""Полосы отражений для хромированных пальцев ригелей (safe_door_bolts): по окружности чередуются тёмные зоны, серые поля и узкие яркие блики."""
import numpy as np
from PIL import Image
u = np.arange(512) / 512
def band(c, w, s): d = np.abs((u - c + .5) % 1 - .5); return 1 / (1 + np.exp((d - w / 2) / s))
v = np.full(512, .52)
for c, w, s, k in ((.12, .12, .020, .22), (.36, .09, .022, .32), (.60, .14, .020, .20), (.84, .09, .022, .30), (.02, .028, .004, .95), (.235, .045, .007, .88), (.47, .035, .005, .94), (.72, .040, .006, .90), (.945, .016, .004, .8)):
    b = band(c, w, s); v = v * (1 - b) + k * b
rgb = np.stack([v * .99, v, np.minimum(1, v * 1.02)], -1)
Image.fromarray((np.repeat(rgb[None], 16, 0) * 255).astype(np.uint8)).save("Assets/ADM/Textures/T_ChromeBand.png")
