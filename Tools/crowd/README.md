# Crowd pipeline

Turns Meshy-rigged characters and Meshy animation-library clips into GPU-skinning data for `Horde/Crowd`.

1. `mjob.py` submits Meshy jobs once and remembers their task ids in `ArtSource/meshy/jobs.json`.
2. `lods.mjs <outDir> <ratio1,ratio2> <rig.glb ...>` makes lower-detail copies that keep their skin weights
   (uses the glTF tooling installed for the Zona project).
3. `bake.py ArtSource/crowd/bake.json [--preview]` retargets every clip onto every body (all Meshy bipeds share
   one 24-bone skeleton, so a clip bought once drives them all), makes looping gaits seamless with planted feet,
   and writes meshes, a half-float matrix texture per body and `crowd.json` into `ArtSource/crowd`.
4. In Unity, **Horde > Import Crowd** builds `Assets/Crowd/Gen` and `Assets/Resources/Crowd/Library.asset`.

Run the Python scripts with `python -I` (they add the numpy/OpenCV site-packages path themselves).
