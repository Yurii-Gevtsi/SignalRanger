"""Compact workings in the original 1672-pixel mine coordinate system (Y down)."""
from PIL import Image, ImageDraw


FREIGHT_LIP_Y = 444


def apply_relief(art, mask, offset):
    lip_y = FREIGHT_LIP_Y
    def points(coords):
        return [(x+offset,y) for x,y in coords]

    def cut(coords):
        ImageDraw.Draw(mask).polygon(points(coords),fill=0)
        ImageDraw.Draw(art).polygon(points(coords),fill=(0,0,0,0))

    stone = art.crop((offset+60,731,offset+220,795)).convert("RGB")
    def rock(coords):
        polygon = points(coords)
        shape = Image.new("L",mask.size)
        draw = ImageDraw.Draw(shape)
        draw.polygon(polygon,fill=255)
        x,y,r,b = shape.getbbox()
        art.paste(stone.resize((r-x,b-y),Image.Resampling.BICUBIC),(x,y),shape.crop((x,y,r,b)))
        ImageDraw.Draw(mask).polygon(polygon,fill=255)

    def drift(floor, height):
        # A bevel at the heading leaves the full working clearance behind it.
        x,y = floor[-1]
        sign = 1 if x>floor[-2][0] else -1
        nose = [(x+sign*12,y-14),(x+sign*14,y-height+16)]
        cut(floor + nose + [(x,y-height) for x,y in reversed(floor)])

    # Remove the old overhead connection between the west hill and the boss crown.
    cut([(121,166),(321,166),(306,309),(266,334),(195,304),(121,268)])
    # The west ore pocket forks behind the old lower chamber.
    drift([(151,604),(74,606),(21,581),(-36,535),(-93,504)],74)
    drift([(28,586),(-26,597),(-66,617),(-119,623)],64)
    rock([(226,616),(247,636),(266,648),(286,658),(301,680),
          (303,708),(226,692)])
    # The freight incline enters a diagonal excavation. The obvious upper
    # continuation ends in a vertical face above a level take-off shelf.
    drift([(1470,590),(1500,550),(1530,523),(1610,523),(1650,523)],91)
    rock([(1570,523),(1650,523),(1650,lip_y),(1696,lip_y),(1725,465),
          (1725,570),(1592,583),(1544,552)])
    cut([(1495,421),(1570,377),(1702,355),(1733,369),(1734,428),
         (1700,lip_y-1),(1650,lip_y-1),(1650,522),(1531,522),(1495,548)])
    drift([(1560,523),(1573,523),(1586,542),(1594,569),(1620,577),
           (1659,569),(1694,564),(1740,539),(1770,519),(1808,492)],71)
    cut([(1573,498),(1650,498),(1650,566),(1620,576),(1594,568),(1586,541),(1573,522)])
    # Leave the rock lip above the side drift intact.
    rock([(1650,lip_y),(1695,lip_y),(1710,lip_y+8),(1702,471),(1661,483),(1650,483)])
    # A compact take-off chamber occupies the old space between two ore slabs.
    rock([(507,555),(719,555),(749,566),(731,582),(550,581),(505,573)])
    cut([(508,463),(574,383),(644,365),(674,369),(674,554),(507,554)])
    rock([(674,441),(731,438),(770,424),(788,438),(752,464),(693,469),(674,464)])
    # Upper fork: an exploration heading below the boss and an oblique
    # breakthrough onto the surface, both entered from the same small shelf.
    drift([(674,441),(736,441),(791,420),(845,422),(897,423),
           (952,396),(990,393)],76)
    # The low heading continues under the tooth. Its raised far end is a
    # take-off back to the west; the final jump turns east across the notch.
    cut([(837,297),(858,251),(957,237),(956,275),(951,296),(956,317),
         (987,330),(1002,350),(998,382),(956,392),(902,422),(860,422),(837,401)])
    rock([(790,315),(827,311),(860,312),(893,316),(897,320),
          (886,332),(852,341),(815,344),(790,339)])
    rock([(905,421),(930,393),(949,365),(975,365),(989,376),
          (994,397),(953,411)])
    # The high eastern rib carries the rope over the freight fork. A separate
    # sloping spur joins the boss's island, leaving an open swing between them.
    cut([(1346,243),(1449,243),(1449,368),(1404,325),(1369,294),(1346,274)])
    rock([(1328,275),(1349,274),(1381,298),(1418,327),(1452,360),
          (1484,382),(1503,384),(1507,391),(1491,405),(1454,405),
          (1413,378),(1362,336),(1316,317)])
    rock([(1494,294),(1528,280),(1577,281),(1621,269),(1696,241),
          (1707,288),(1652,306),(1606,308),(1550,321),(1510,317),(1494,309)])
    # A second route starts at the end of the low freight heading. Its shaft
    # opens onto a higher return gallery leading out along the top of the rib.
    drift([(1561,278),(1613,275),(1655,298),(1707,327),(1751,355),
           (1786,363),(1809,363)],79)
    cut([(1784,285),(1849,285),(1868,305),(1868,466),(1852,492),
         (1807,492),(1789,506),(1774,482),(1786,410),(1786,360)])
    rock([(1788,504),(1807,492),(1846,492),(1858,480),(1870,513),
          (1842,533),(1801,537)])
