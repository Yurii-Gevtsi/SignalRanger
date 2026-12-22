from pathlib import Path
from PIL import Image
asset=Path('Assets/_Game/Content/Resources/Visuals/frozen_feet.png')
assert asset.is_file(), "A4 overlay missing from Resources/Visuals"
im=Image.open(asset)
assert im.mode=='RGBA' and im.width<=512 and im.height<=256
a=im.getchannel('A')
assert a.getpixel((im.width//2,im.height//2))>=230
assert a.getbbox()[0]>0 and a.getbbox()[1]>0 and a.getbbox()[2]<im.width and a.getbbox()[3]<im.height
print('Frozen feet A4:',im.size,a.getbbox())
