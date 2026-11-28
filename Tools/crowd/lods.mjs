// Makes lower-detail copies of rigged character GLBs, keeping skin weights.
//   node lods.mjs <outDir> <ratio1,ratio2,...> <in.glb> [more.glb ...]
// Writes <outDir>/<name>_lod1.glb, _lod2.glb ... (lod0 is the input itself).
// Uses the glTF tooling installed for the Zona project (read-only use of its node_modules).
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
import path from 'node:path';
import fs from 'node:fs';

const ZONA = 'C:/Users/perci/source/repos/Zona/package.json';
const req = createRequire(ZONA);
const imp = async (name) => import(pathToFileURL(req.resolve(name)).href);
const core = req('@gltf-transform/core');
const ext = req('@gltf-transform/extensions');
const fn = req('@gltf-transform/functions');
const { MeshoptSimplifier } = await imp('meshoptimizer');
await MeshoptSimplifier.ready;

const [outDir, ratioArg, ...inputs] = process.argv.slice(2);
const ratios = ratioArg.split(',').map(Number);
fs.mkdirSync(outDir, { recursive: true });

const tris = (doc) => {
  let n = 0;
  for (const mesh of doc.getRoot().listMeshes()) for (const p of mesh.listPrimitives()) n += (p.getIndices() ? p.getIndices().getCount() : p.getAttribute('POSITION').getCount()) / 3;
  return n;
};

for (const input of inputs) {
  const name = path.basename(input).replace(/\.glb$/i, '');
  const line = [name];
  for (let i = 0; i < ratios.length; i++) {
    const io = new core.NodeIO().registerExtensions(ext.ALL_EXTENSIONS);
    const doc = await io.read(input);
    doc.setLogger(new core.Logger(core.Logger.Verbosity.ERROR));
    const before = tris(doc);
    // Animations are not needed in the LOD files (the bake reads clips from the animation files).
    for (const a of doc.getRoot().listAnimations()) a.dispose();
    const far = ratios[i] < 0.2;
    if (far) {
      // Far copies: drop tangents and let vertices merge across normal seams so the simplifier can go further.
      for (const mesh of doc.getRoot().listMeshes()) for (const p of mesh.listPrimitives()) { p.setAttribute('TANGENT', null); }
    }
    await doc.transform(
      fn.weld({}),
      fn.simplify({ simplifier: MeshoptSimplifier, ratio: ratios[i], error: far ? 0.08 : 0.01, lockBorder: false }),
      fn.prune({ keepAttributes: true }),
    );
    const after = tris(doc);
    line.push(`lod${i + 1}: ${before} -> ${after}`);
    await io.write(path.join(outDir, `${name}_lod${i + 1}.glb`), doc);
  }
  console.log(line.join(' | '));
}
