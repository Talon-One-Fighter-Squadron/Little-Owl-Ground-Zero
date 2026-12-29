from aid_weave import bake_aid
from arms import weapons
from rigging import rigging
from shapes import bake
from support import hardware, travel
from canopy import bake_silk
from coach import vehicle_parts

bake({**weapons(),**rigging(),**hardware(),**travel(),**vehicle_parts()})
bake_silk()
bake_aid()
from field import bake_sights
bake_sights()
