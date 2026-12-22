from os import environ
from pathlib import Path
from PIL import Image, ImageChops

before = Path("output/tasks-hub-atlas/tasks-03-claimed.png")
reference = Path("output/tasks-hub-unity/tasks-03-claimed.png")
observed = Path(environ.get("GAME_TASKS_STYLE_CAPTURE", str(before)))
panel = (600, 113, 1230, 155)
with Image.open(reference) as wanted, Image.open(observed) as actual:
    assert actual.size == wanted.size == (1560, 720)
    assert not ImageChops.difference(wanted.convert("RGB").crop(panel), actual.convert("RGB").crop(panel)).getbbox(), "The runtime panel interior differs from the selected light reference"
print("The rendered title area matches the selected light panel pixel for pixel.")
