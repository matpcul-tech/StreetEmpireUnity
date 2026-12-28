// Pull base color and normal textures out of a character GLB as 1024 px JPEGs (for the Unity materials).
// A directory holding basecolor.png and normal.png (from tools/fbx_stage.py) works in place of the GLB.
// Usage: node extract_textures.mjs <in.glb | texture dir> <out prefix>  -> <prefix>_basecolor.jpg, <prefix>_normal.jpg
import { NodeIO } from '@gltf-transform/core';
import sharp from 'sharp';
import fs from 'node:fs';
import path from 'node:path';
const [src, out] = process.argv.slice(2);
let maps;
if (fs.statSync(src).isDirectory()) {
  maps = ['basecolor', 'normal'].map((name) => {
    const file = path.join(src, name + '.png');
    return [fs.existsSync(file) ? fs.readFileSync(file) : null, name];
  });
} else {
  const doc = await new NodeIO().read(src);
  const m = doc.getRoot().listMaterials()[0];
  maps = [[m.getBaseColorTexture(), 'basecolor'], [m.getNormalTexture(), 'normal']]
    .map(([tex, name]) => [tex ? Buffer.from(tex.getImage()) : null, name]);
}
for (const [img, name] of maps) {
  if (!img) { console.log('no', name); continue; }
  await sharp(img).resize(1024, 1024, { fit: 'inside' }).jpeg({ quality: 88 }).toFile(`${out}_${name}.jpg`);
  console.log('wrote', `${out}_${name}.jpg`);
}
