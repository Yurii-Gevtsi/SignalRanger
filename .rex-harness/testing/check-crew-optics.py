from pathlib import Path
from PIL import Image, ImageSequence
import numpy as np

root = Path(__file__).resolve().parents[2]
with Image.open(root / "Captures/crew-combat-emotions/damage-closeup.gif") as gif:
    frames = [np.asarray(frame.convert("RGB"), dtype=float) for frame in ImageSequence.Iterator(gif)]
for actor, left, right in [("raccoon", 131, 149), ("robot", 692, 755), ("dragon", 894, 948)]:
    counts = []
    for frame in frames:
        eyes = frame[77:95, left:right]
        r, g, b = eyes.transpose(2, 0, 1)
        counts.append(int(((r > 130) & (g < .49*r) & (b < .52*r)).sum()))
    print(actor, "red pixels, neutral/peak:", counts[0], max(counts))
    assert max(counts) - counts[0] >= 8, actor + " must visibly redden on damage"
