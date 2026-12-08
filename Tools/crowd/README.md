# Crowd pipeline

Turns Meshy-rigged characters and Meshy animation-library clips into GPU-skinning data for `Horde/Crowd`.

1. `mjob.py` submits Meshy jobs once and remembers their task ids in `ArtSource/meshy/jobs.json`.
2. `lods.mjs <outDir> <ratio1,ratio2> <rig.glb ...>` makes lower-detail copies that keep their skin weights
   (uses the glTF tooling installed for the Zona project).
3. `bake.py ArtSource/crowd/bake.json [--preview]` retargets every clip onto every body (all Meshy bipeds share
   one 24-bone skeleton, so a clip bought once drives them all), makes looping gaits seamless with planted feet,
   and writes meshes, a half-float matrix texture per body and `crowd.json` into `ArtSource/crowd`.
   `--out DIR` writes somewhere else (another checkout); `--only office,woman` bakes just those bodies.
   A clip with a `"gait"` block is a human run made unnatural at bake time (`gait.py`): procedural layers (bent
   spine, dangling or reaching arms, lowered hips with the legs re-solved, a hitch or stutter in the timing, tremor
   and twitches), then the feet are re-planted and the pace measured. See the top of `gait.py` for the layers.
   Steps can be given uneven lengths and short holds tied to the foot strikes; each leg can be reshaped (shorter
   stride, turned-out or dragged foot, stiff knee swung round); `"pace"` re-times the cycle to a ground speed, so
   the gaits in one crowd stay within a few percent of each other; `"rows"` bakes more texture rows per second for
   a gait with fast limbs (written to `crowd.json` as the clip's `rowRate`, which the horde plays back).
   `strip.py <config> <body> <clip,clip> <out.png>` draws filmstrips of clips (side and front) for tuning.
4. In Unity, **Horde > Import Crowd** builds `Assets/Crowd/Gen` and `Assets/Resources/Crowd/Library.asset`.

Run the Python scripts with `python -I` (they add the numpy/OpenCV site-packages path themselves).
