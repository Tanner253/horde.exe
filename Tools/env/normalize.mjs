// Unpacks compressed GLB models (meshopt, quantized attributes, WebP textures) into plain GLB files and makes
// lower-detail copies.
//   node normalize.mjs <outDir> <jobs.json>
// jobs.json: [{ "name": "police_car", "src": "C:/.../police_car.glb", "lod1": "C:/.../police_car_lod1.glb" | null,
//               "simplify": [0.1, 0.03], "maxTexture": 1024 }]
// Writes <outDir>/<name>_lod0.glb, _lod1.glb ... Reads only; uses the glTF tooling installed for the Zona project.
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
const sharp = req('sharp');
const { MeshoptDecoder, MeshoptSimplifier } = await imp('meshoptimizer');
await MeshoptDecoder.ready;
await MeshoptSimplifier.ready;

const [outDir, jobsPath] = process.argv.slice(2);
const jobs = JSON.parse(fs.readFileSync(jobsPath, 'utf8'));
fs.mkdirSync(outDir, { recursive: true });

const newIO = () => new core.NodeIO().registerExtensions(ext.ALL_EXTENSIONS).registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
const tris = (doc) => {
  let n = 0;
  for (const mesh of doc.getRoot().listMeshes()) for (const p of mesh.listPrimitives()) n += (p.getIndices() ? p.getIndices().getCount() : p.getAttribute('POSITION').getCount()) / 3;
  return Math.round(n);
};

async function unpack(file, maxTexture, withTextures) {
  const doc = await newIO().read(file);
  doc.setLogger(new core.Logger(core.Logger.Verbosity.ERROR));
  const root = doc.getRoot();
  if (withTextures && root.listTextures().length) {
    await doc.transform(fn.textureCompress({ encoder: sharp, targetFormat: 'png', resize: [maxTexture, maxTexture] }));
  } else if (!withTextures) {
    for (const t of root.listTextures()) t.dispose();
  }
  await doc.transform(fn.dequantize());
  for (const e of root.listExtensionsUsed()) {
    if (['EXT_meshopt_compression', 'KHR_mesh_quantization', 'EXT_texture_webp'].includes(e.extensionName)) e.dispose();
  }
  return doc;
}

for (const job of jobs) {
  const maxTexture = job.maxTexture || 1024;
  const line = [job.name];
  try {
    const doc0 = await unpack(job.src, maxTexture, true);
    line.push(`lod0 ${tris(doc0)}`);
    await newIO().write(path.join(outDir, `${job.name}_lod0.glb`), doc0);
    let k = 1;
    if (job.lod1 && fs.existsSync(job.lod1)) {
      const d = await unpack(job.lod1, maxTexture, false);
      line.push(`lod1(file) ${tris(d)}`);
      await newIO().write(path.join(outDir, `${job.name}_lod${k++}.glb`), d);
    }
    for (const ratio of job.simplify || []) {
      const d = await unpack(job.src, maxTexture, false);
      await doc_simplify(d, ratio);
      line.push(`lod${k}(${ratio}) ${tris(d)}`);
      await newIO().write(path.join(outDir, `${job.name}_lod${k++}.glb`), d);
    }
  } catch (err) {
    line.push('FAILED ' + (err && err.message ? err.message : err));
  }
  console.log(line.join(' | '));
}

async function doc_simplify(doc, ratio) {
  for (const mesh of doc.getRoot().listMeshes()) for (const p of mesh.listPrimitives()) p.setAttribute('TANGENT', null);
  await doc.transform(
    fn.weld({}),
    fn.simplify({ simplifier: MeshoptSimplifier, ratio, error: ratio < 0.15 ? 0.05 : 0.01, lockBorder: false }),
    fn.prune({ keepAttributes: true }),
  );
}
