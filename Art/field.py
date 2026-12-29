"""Dedicated ironwork for sights the local player can see through."""
from arms import chassis
from shapes import OUT, Shape, BLACK, BRASS, EDGE
from forge import spin

def bake_sights():
    model=Shape(0)
    spin(model,[(-.021,.0057,BRASS),(-.019,.0057,BRASS),(-.018,.0048,BLACK),
        (-.017,.0057,BRASS),(.011,.0053,BRASS),(.014,.0036,BRASS),
        (.020,.0036,BRASS),(.020,.0028,EDGE),(.013,.0028,BLACK)],0,0,10,True,True)
    with (OUT/'CaseSight.bytes').open('wb') as f:
        model.write(f)
    bake_heron()
    from field_survey import survey
    survey()
    from clove import shell, yoke
    from condor_drum import drum
    from peregrine import feed_box, feed_link
    with (OUT/'PeregrineFeedSight.bytes').open('wb') as f:
        for builder in (feed_box, feed_link):
            model=Shape(0)
            builder(model)
            model.write(f)
    for key, builder in (('CondorDrum',lambda g:drum(g,True)),('Condor',lambda g:chassis(g,'Condor',True)),('CloveShell',shell),('CloveArm',yoke)):
        model=Shape(0)
        builder(model)
        with (OUT/(key+'Sight.bytes')).open('wb') as f:
            model.write(f)
    with (OUT/'FeedSight.bytes').open('wb') as f:
        bake_feed_sight(f)
    for key in ('Kite', 'Clove', 'Kestrel', 'Peregrine'):
        model,fore=Shape(0),Shape(0)
        chassis(model,key,first_person=True,fore=fore)
        from prism import clear_pupil
        clear_pupil(model,fore,0,tern=key=='Kite')
        with (OUT/(key+'Sight.bytes')).open('wb') as f:
            model.write(f)
            fore.write(f)

def bake_feed_sight(f):
    from arms import hatch
    from prism import clear_pupil
    lid,inside=Shape(0),Shape(0)
    hatch(lid,True)
    clear_pupil(lid,inside,0)
    lid.write(f)
    inside.write(f)

def bake_heron():
    from heron_glass import plate,clear_pupil
    plate()
    model,bolt,front=Shape(0),Shape(0),Shape(0)
    chassis(model,'Heron',first_person=True,fore=bolt)
    clear_pupil(model,front)
    with (OUT/'HeronSight.bytes').open('wb') as f:
        model.write(f)
        bolt.write(f)
        front.write(f)

if __name__=='__main__':
    bake_sights()
