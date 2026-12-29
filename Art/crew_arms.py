"""Shared crew weapon dispatch and offset prism mount."""
from shapes import BLACK, GLASS, Z, np
from support import part


def _block(g, material, center, size, bevel=0, rotation=Z):
    g.box(material, tuple(v*.001 for v in center), tuple(v*.001 for v in size),
          rotation, bevel*.001)


def _sight(g, gun, eye):
    if gun:
        from prism import optic
        # Keep the prism's eye axis, pupil split and world LODs. Substitute
        # a side-mounted shoe for the wide crossbar used on a solid top.
        class Shoe:
            def __init__(self, mesh):
                self.mesh=mesh

            def __getattr__(self, name):
                return getattr(self.mesh, name)

            def face(self, material, points, ns=None, uv=None):
                if len(points)>=64 and ns is None and uv is None:
                    # Triangulate scalloped dials from their axis, not the rim.
                    centre=np.mean(points,axis=0)
                    for i in range(len(points)):
                        self.mesh.face(material,[centre,points[i-1],points[i]])
                else:
                    self.mesh.face(material,points,ns,uv)

            def box(self, material, center, size, *args, **kwargs):
                if center==(-.036,.144,.027) and size[0]>.1:
                    _block(self.mesh, BLACK, (-63,141,27), (39,19,94), 3)
                else:
                    self.mesh.box(material, center, size, *args, **kwargs)

            def rod(self, material, a, b, r, *args, **kwargs):
                # The simplified glass must stay under the narrow waist.
                if material==GLASS and not self.mesh.hi:
                    r=min(r,.0245)
                self.mesh.rod(material,a,b,r,*args,**kwargs)

        part(g, lambda o: optic(Shoe(o),'Peregrine',eye), (0,.008,0))
        return

def chassis(g,k,first_person=False,fore=None):
    if k=='Peregrine':
        from peregrine import chassis
    else:
        from condor import chassis
    return chassis(g,k,first_person,fore)


def mag(g,key):
    if key=='Peregrine':
        from peregrine import mag
    else:
        from condor import mag
    return mag(g,key)
