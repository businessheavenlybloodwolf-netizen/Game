// Export für Unreal Engine: startet das normale Spiel und stellt window.__lumiExport(w, i) bereit.
// Liefert pro Level ein glTF (.glb) mit der unbewegten Szenerie und ein JSON mit allen Spieldaten.
// Koordinaten bleiben im Spiel-System (Meter, Y oben); die Umrechnung nach Unreal (cm, Z oben) macht der C++-Lader.
import '../../src/main.js';
import * as THREE from 'three';
import { GLTFExporter } from 'three/examples/jsm/exporters/GLTFExporter.js';
import { TERRAIN_TEX } from '../../src/terrain.js';
import * as M from '../../src/models.js';
import { GameAudio } from '../../src/audio.js';
import { Level } from '../../src/world.js';
import * as Q from '../../src/quests.js';
import { WORLDS } from '../../src/worlds.js';

const r3 = (v) => Math.round(v * 1000) / 1000;
const vec = (v) => [r3(v.x), r3(v.y), r3(v.z)];
const hex = (c) => (c === undefined || c === null ? null : '#' + new THREE.Color(c).getHexString());

function collectDynamic(L) {
  const s = new Set();
  const addObj = (o) => { if (o) o.traverse((x) => s.add(x)); };
  for (const m of L.movers) addObj(m.mesh);
  for (const c of L.crumbles) addObj(c.mesh);
  for (const b of L.blinks) addObj(b.mesh);
  for (const g of L.ghosts) addObj(g.mesh);
  for (const e of L.enemies) addObj(e.mesh);
  for (const m of L.moonstones) addObj(m.mesh);
  for (const p of L.pieces) addObj(p.mesh);
  for (const h of L.hearts) addObj(h.mesh);
  for (const c of L.checkpoints) addObj(c.mesh);
  for (const it of L.interactables) if (it.kind !== 'portal' && it.kind !== 'ship') addObj(it.mesh);
  for (const f of L.firebars) addObj(f.piv);
  for (const gz of L.geysers) { addObj(gz.col); addObj(gz.base); }
  for (const u of L.updrafts) { addObj(u.mesh); addObj(u.base); }
  for (const c of L.crates) addObj(c.mesh);
  for (const b of L.bouncers) addObj(b.mesh);
  if (L.hazardMeshes) for (const h of L.hazardMeshes) addObj(h);
  if (L.goal) { addObj(L.goal.mesh); addObj(L.goal.beam); }
  if (L.keyItem) addObj(L.keyItem.mesh);
  if (L.lost) addObj(L.lost.mesh);
  if (L.sparkMesh) addObj(L.sparkMesh);
  if (L.sky) addObj(L.sky);
  if (L.boss) {
    addObj(L.boss.mesh);
    const B = L.boss;
    for (const f of B.fists || []) addObj(f.g);          // Golem-Fäuste (bewegen sich frei in der Arena)
    for (const pl of B.pillars || []) addObj(pl.g);      // Kristallsäulen (zerbrechen)
    for (const k of ['line', 'mound', 'ice']) if (B[k]) addObj(B[k]); // Ziellinie, Sandhügel, Eisboden
  }
  if (L.quests) { addObj(L.quests.beam); for (const q of L.quests.list) addObj(q.mark); }
  for (const a of L.anim || []) if (ANIM_KINDS.has(a.kind)) addObj(a.obj); // bewegte Szenerie: eigene Modelle (prepareAnims)
  if (L.rings) for (const r of L.rings.rings) addObj(r.mesh);
  return s;
}

// Szenerie: alle unbewegten Meshes mit eingerechneter Welt-Transformation, pro Material zu EINEM Mesh zusammengefasst.
// So landet in Unreal pro Level ein einziges Static Mesh (plus Gelände) im Ursprung – keine Transformationsfehler beim Import.
function subGeometry(src, start, count, mw) {
  const s = src.index ? src : src.clone().setIndex([...Array(src.attributes.position.count).keys()]);
  const ix = s.index.array, used = new Map(), order = [];
  const end = Math.min(ix.length, start + count);
  for (let k = start; k < end; k++) if (!used.has(ix[k])) { used.set(ix[k], order.length); order.push(ix[k]); }
  const P = s.attributes.position, N = s.attributes.normal, U = s.attributes.uv;
  const pos = new Float32Array(order.length * 3), nor = new Float32Array(order.length * 3), uv = new Float32Array(order.length * 2);
  order.forEach((v, j) => {
    pos[j * 3] = P.getX(v); pos[j * 3 + 1] = P.getY(v); pos[j * 3 + 2] = P.getZ(v);
    if (N) { nor[j * 3] = N.getX(v); nor[j * 3 + 1] = N.getY(v); nor[j * 3 + 2] = N.getZ(v); }
    if (U) { uv[j * 2] = U.getX(v); uv[j * 2 + 1] = U.getY(v); }
  });
  const idx = new Uint32Array(end - start);
  for (let k = start; k < end; k++) idx[k - start] = used.get(ix[k]);
  if (mw.determinant() < 0) for (let k = 0; k + 2 < idx.length; k += 3) { const t = idx[k]; idx[k] = idx[k + 1]; idx[k + 1] = t; }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('normal', new THREE.BufferAttribute(nor, 3));
  g.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  if (!N) g.computeVertexNormals();
  g.applyMatrix4(mw);
  return g;
}

function mergeAll(list) {
  let nv = 0, ni = 0;
  for (const g of list) { nv += g.attributes.position.count; ni += g.index.count; }
  const pos = new Float32Array(nv * 3), nor = new Float32Array(nv * 3), uv = new Float32Array(nv * 2), idx = new Uint32Array(ni);
  let ov = 0, oi = 0;
  for (const g of list) {
    pos.set(g.attributes.position.array, ov * 3); nor.set(g.attributes.normal.array, ov * 3); uv.set(g.attributes.uv.array, ov * 2);
    const ix = g.index.array; for (let k = 0; k < ix.length; k++) idx[oi + k] = ix[k] + ov;
    ov += g.attributes.position.count; oi += ix.length;
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('normal', new THREE.BufferAttribute(nor, 3));
  g.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  return g;
}

function exportMaterial(m) {
  // nur Eigenschaften, die der glTF-Import von Unreal versteht
  const o = new THREE.MeshStandardMaterial({
    color: m.color ? m.color.clone() : new THREE.Color(1, 1, 1), map: m.map || null, normalMap: m.normalMap || null,
    roughness: m.roughness ?? 0.8, metalness: m.metalness ?? 0, emissive: m.emissive ? m.emissive.clone() : new THREE.Color(0),
    emissiveIntensity: m.emissiveIntensity ?? 1, emissiveMap: m.emissiveMap || null,
    transparent: !!m.transparent && (m.opacity ?? 1) < 0.99, opacity: m.opacity ?? 1, side: m.side,
  });
  o.name = m.name || '';
  return o;
}

// Sammelt alle sichtbaren Meshes unter root (ohne die in skip), rechnet sie mit inv·matrixWorld um und fasst pro Material zusammen.
// chunk > 0: zusätzlich räumlich in Kacheln (chunk Meter) aufteilen → in Unreal mehrere Meshes (besseres Culling, Lumen-Distanzfelder, Nanite).
function mergeObject(root, skip, inv, onTerrain, chunk = 0) {
  const cells = new Map(); // Kachel → Map(Material → Teilgeometrien)
  let parts = 0;
  root.updateMatrixWorld(true);
  const mw = new THREE.Matrix4(), c = new THREE.Vector3();
  root.traverse((o) => {
    if (!o.isMesh || (skip && skip.has(o)) || o.isInstancedMesh) return;
    for (let q = o; q && q !== root.parent; q = q.parent) if (!q.visible) return;
    if (onTerrain && o.userData.terrain) { onTerrain(o); return; }
    mw.multiplyMatrices(inv, o.matrixWorld);
    const mats = Array.isArray(o.material) ? o.material : [o.material];
    const groups = o.geometry.groups.length ? o.geometry.groups : [{ start: 0, count: o.geometry.index ? o.geometry.index.count : o.geometry.attributes.position.count, materialIndex: 0 }];
    for (const gr of groups) {
      const mat = mats[gr.materialIndex ?? 0] || mats[0];
      if (!mat || mat.visible === false) continue;
      if (mat.type === 'ShaderMaterial' || mat.type === 'RawShaderMaterial') continue;
      if (mat.transparent && mat.blending === THREE.AdditiveBlending) continue;
      if (mat.side === THREE.BackSide) continue; // Toon-Umrisse (in Unreal: Post-Process statt Hülle)
      const sg = subGeometry(o.geometry, gr.start, gr.count, mw);
      let key = '0';
      if (chunk > 0) { sg.computeBoundingBox(); sg.boundingBox.getCenter(c); key = Math.floor(c.x / chunk) + '_' + Math.floor(c.z / chunk); }
      if (!cells.has(key)) cells.set(key, new Map());
      const byMat = cells.get(key);
      if (!byMat.has(mat)) byMat.set(mat, []);
      byMat.get(mat).push(sg);
      parts++;
    }
  });
  const matCache = new Map();
  const em = (m) => { if (!matCache.has(m)) { const e = exportMaterial(m); if (!e.name) e.name = 'Mat_' + matCache.size; matCache.set(m, e); } return matCache.get(m); };
  const meshes = [];
  for (const [key, byMat] of cells) {
    const list = [], matList = [];
    for (const [mat, geos] of byMat) { list.push(mergeAll(geos)); matList.push(em(mat)); }
    const g = mergeAll(list);
    let off = 0;
    list.forEach((sg, k) => { g.addGroup(off, sg.index.count, k); off += sg.index.count; });
    const m = new THREE.Mesh(g, matList); m.name = key; meshes.push(m);
  }
  return { meshes, parts, materials: matCache.size };
}

// Gelände in Kacheln zerlegen (Dreiecke nach Schwerpunkt), Vertex-Farben bleiben erhalten
function chunkTerrain(geo, size) {
  const P = geo.attributes.position, N = geo.attributes.normal, U = geo.attributes.uv, C = geo.attributes.color;
  const ix = geo.index ? geo.index.array : [...Array(P.count).keys()];
  const tris = new Map();
  for (let t = 0; t < ix.length; t += 3) {
    const cx = (P.getX(ix[t]) + P.getX(ix[t + 1]) + P.getX(ix[t + 2])) / 3, cz = (P.getZ(ix[t]) + P.getZ(ix[t + 1]) + P.getZ(ix[t + 2])) / 3;
    const key = Math.floor(cx / size) + '_' + Math.floor(cz / size);
    if (!tris.has(key)) tris.set(key, []);
    tris.get(key).push(ix[t], ix[t + 1], ix[t + 2]);
  }
  const out = [];
  for (const [key, list] of tris) {
    const remap = new Map(), order = [];
    for (const v of list) if (!remap.has(v)) { remap.set(v, order.length); order.push(v); }
    const g = new THREE.BufferGeometry();
    const copy = (A, n) => { const a = new Float32Array(order.length * n); order.forEach((v, j) => { for (let q = 0; q < n; q++) a[j * n + q] = A.array[v * A.itemSize + q]; }); return new THREE.BufferAttribute(a, n); };
    g.setAttribute('position', copy(P, 3));
    if (N) g.setAttribute('normal', copy(N, 3));
    if (U) g.setAttribute('uv', copy(U, 2));
    if (C) g.setAttribute('color', copy(C, C.itemSize));
    g.setIndex(new THREE.BufferAttribute(Uint32Array.from(list, (v) => remap.get(v)), 1));
    out.push({ key, geo: g });
  }
  return out;
}

function buildExportScene(L) {
  const scene = new THREE.Scene();
  const CH = 48;
  const onTerrain = (o) => {
    // Gelände: weltbezogene UVs statt triplanarem Shader, Vertex-Farben bleiben
    const geo = o.geometry.clone().applyMatrix4(o.matrixWorld);
    const p = geo.attributes.position, uv = new Float32Array(p.count * 2);
    for (let k = 0; k < p.count; k++) { uv[k * 2] = p.getX(k) / 4; uv[k * 2 + 1] = p.getZ(k) / 4; }
    geo.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
    const top = L.T[(TERRAIN_TEX[L.worldDef.id] || TERRAIN_TEX.meadow)[0]];
    const mat = new THREE.MeshStandardMaterial({ map: top || null, vertexColors: !!geo.attributes.color, roughness: 0.9 });
    mat.name = 'Terrain';
    for (const { key, geo: g } of chunkTerrain(geo, CH)) { const m = new THREE.Mesh(g, mat); m.name = 'Terrain_' + key; scene.add(m); }
  };
  const r = mergeObject(L.group, collectDynamic(L), new THREE.Matrix4(), onTerrain, CH);
  for (const m of r.meshes) { m.name = 'Scenery_' + m.name; scene.add(m); }
  scene.userData.parts = r.parts; scene.userData.materials = r.materials;
  return scene;
}

// Einzelnes Modell (Gegner, Boss, Sammelobjekt …) im eigenen Koordinatensystem, Füße/Mitte im Ursprung wie im Spiel
async function modelGlb(obj, name) {
  const scene = new THREE.Scene();
  obj.updateMatrixWorld(true);
  const inv = obj.matrixWorld.clone().invert();
  const r = mergeObject(obj, null, inv, null, 0);
  if (!r.meshes.length) return null;
  r.meshes[0].name = name; scene.add(r.meshes[0]);
  return toBase64(await new GLTFExporter().parseAsync(scene, { binary: true, maxTextureSize: 1024 }));
}

function toBase64(buf) {
  const bytes = new Uint8Array(buf);
  let bin = '';
  for (let k = 0; k < bytes.length; k += 0x8000) bin += String.fromCharCode.apply(null, bytes.subarray(k, k + 0x8000));
  return btoa(bin);
}

function levelData(g, L, w, i) {
  const th = L.def.theme;
  const d = {
    version: 1, world: w, index: i, kind: L.spec.kind, worldId: L.worldDef.id,
    name: i < 0 ? g.t(`worlds.${w}.name`) : g.levelName(w, i),
    music: L.worldDef.music, gravity: L.gravity,
    theme: { skyTop: hex(th.skyTop), skyHorizon: hex(th.skyHorizon), skyBottom: hex(th.skyBottom), fog: hex(th.fog), fogNear: th.fogNear, fogFar: th.fogFar,
      sunDir: th.sunDir || [0.5, 0.8, 0.3], sunColor: hex(th.sunLight || 0xfff1d6), sunI: th.sunI ?? 2.6, hemiSky: hex(th.hemiSky), hemiGround: hex(th.hemiGround), hemiI: th.hemiI ?? 1.6, snow: !!th.snow, bubbles: !!th.bubbles },
    spawn: { ...L.spawnPoint },
    checkpoints: L.checkpoints.map((c) => ({ x: c.x, y: c.y, z: c.z, yaw: c.yaw })),
    sparks: L.sparks.map((s) => vec({ x: s.pos.x, y: s.base ?? s.pos.y, z: s.pos.z })),
    hearts: L.hearts.map((h) => vec({ x: h.pos.x, y: h.base ?? h.pos.y, z: h.pos.z })),
    moons: L.moonstones.map((m) => ({ id: m.id, pos: vec({ x: m.pos.x, y: m.base ?? m.pos.y, z: m.pos.z }) })),
    goal: L.goal ? vec(L.goal.pos) : null,
    // Mondfunken (5 Stück → Mondsplitter), Ringlauf, Nebelnester, „alle Funken“-Mondsplitter, Eisflächen
    pieces: L.pieces.map((p) => vec({ x: p.pos.x, y: p.base, z: p.pos.z })),
    piecesMoon: L.piecesMoon ? { id: L.piecesMoon.id, pos: vec(L.piecesMoon.pos) } : null,
    rings: L.rings ? { id: L.rings.id, time: L.rings.time, points: L.rings.rings.map((r) => vec(r.pos)) } : null,
    nests: L.nests.map((n) => ({ id: n.id, pos: vec(n), enemies: n.enemies.map((e) => L.enemies.indexOf(e)) })),
    sparkMoon: (L.spec.kind === 'normal' || L.spec.kind === 'bonus') ? L.idPrefix + 'm2' : null,
    ice: L.colliders.filter((c) => c.ice).map((c) => c.type === 'cyl' ? { t: 'cyl', x: c.x, z: c.z, r: c.r, top: c.maxY } : { t: 'box', minX: c.minX, maxX: c.maxX, minZ: c.minZ, maxZ: c.maxZ, top: c.maxY }),
    key: L.keyItem ? vec({ x: L.keyItem.pos.x, y: L.keyItem.base ?? L.keyItem.pos.y, z: L.keyItem.pos.z }) : null,
    pipes: L.portals.filter((p) => p.pipe).map((p) => ({ x: p.x, y: p.y, z: p.z, top: p.top, target: p.target, name: p.name, locked: !!p.locked })),
    gates: L.portals.filter((p) => !p.pipe).map((p) => ({ x: p.x, y: p.y, z: p.z, target: p.target, name: p.name, locked: !!p.locked })),
    ship: (L.interactables.find((it) => it.kind === 'ship') || null) && vec(L.interactables.find((it) => it.kind === 'ship').mesh.position),
    npcs: L.interactables.filter((it) => it.kind !== 'portal' && it.kind !== 'ship').map((it) => ({ kind: it.kind, x: it.x, y: it.y, z: it.z, quest: it.quest ?? null })),
    lost: L.lost ? { x: L.lost.home.x, y: L.lost.home.y, z: L.lost.home.z } : null,
    quests: L.quests ? L.quests.list.map((q) => ({ i: q.i, type: q.type, name: q.name, o: JSON.parse(JSON.stringify(q.o, (k, v) => (k === 'arena' ? undefined : v))) })) : [],
    enemies: L.enemies.map((e) => ({ type: e.type, pos: vec(e.home), range: e.range, axis: e.axis, speed: e.speed, chase: !!e.chase })),
    movers: L.movers.map((m) => ({ shape: m.col.type === 'cyl' ? 'cyl' : 'box', r: m.col.r || 0, w: m.col.type === 'box' ? r3(m.col.maxX - m.col.minX) : 0, d: m.col.type === 'box' ? r3(m.col.maxZ - m.col.minZ) : 0, h: r3(m.col.maxY - m.col.minY), from: vec(m.from), to: vec(m.to), period: m.period, phase: r3(m.phase - (L.time || 0)), circle: m.circle })),
    crumbles: L.crumbles.map((c) => ({ shape: c.col.type, pos: vec(c.home), r: c.col.r || 0, w: c.col.type === 'box' ? r3(c.col.maxX - c.col.minX) : 0, d: c.col.type === 'box' ? r3(c.col.maxZ - c.col.minZ) : 0 })),
    blinks: L.blinks.map((b) => ({ pos: vec(b.mesh.position), r: b.col.r, group: b.group, period: b.period })),
    ghosts: L.ghosts.map((b) => ({ x: b.x, y: b.y, z: b.z, r: b.col.r })),
    bouncers: L.bouncers.map((b) => ({ x: b.col.x, y: b.col.minY, z: b.col.z, strength: b.col.bounce })),
    updrafts: L.updrafts.map((u) => ({ x: u.x, z: u.z, r: u.r, y0: u.y0, y1: u.y1, strength: u.strength })),
    geysers: L.geysers.map((gz) => ({ x: gz.x, z: gz.z, top: gz.top, phase: gz.phase, period: gz.period })),
    firebars: L.firebars.map((f) => ({ pos: vec(f.piv.position), len: f.len, speed: f.speed, balls: f.balls.length })),
    crates: L.crates.map((c) => ({ pos: vec(c.mesh.position), sparks: c.sparks, moon: c.moonId || null })),
    poundSpots: L.poundSpots.map((p) => ({ x: p.x, y: p.y, z: p.z, id: p.id })),
    hazards: L.terrain ? L.terrain.hazards.map((h) => ({ level: h.level, minX: h.minX, maxX: h.maxX, minZ: h.minZ, maxZ: h.maxZ })) : [],
    hazardStyle: L.worldDef.id,
    bound: L.terrain ? L.terrain.bound : null,
    killY: L.killY > -1e5 ? L.killY : null,
    par: L.par ?? null,
    courses: (L.courses || []).filter(Boolean).map((c) => ({ k: c.k, par: c.par, gate: c.gate ? vec(c.gate) : null, goal: c.goal ? vec(c.goal) : null })),
    grass: { root: hex(th.grassRoot ?? 0x2f7a2c), tip: hex(th.grassTip ?? 0xb6e86a),
      areas: (L.grassAreas || []).filter((a) => !(a.mesh && a.mesh.userData && a.mesh.userData.dyn)).map((a) => ({ k: a.kind, x: r3(a.x), z: r3(a.z), w: r3(a.w || 0), d: r3(a.d || 0), r: r3(a.r || 0), top: r3(a.top ?? 0) })) },
    boss: L.boss ? { type: L.boss.cfg.type, center: vec(L.boss.center), arenaR: L.boss.arenaR, hp: L.boss.maxHp, speed: L.boss.speed, final: !!L.boss.cfg.final } : null,
  };
  return d;
}

// Boss in bewegliche Teile zerlegen (wie die Lumi-Teile): Hauptteil + Teile mit eigener Ruhelage und Eltern-Teil.
// Ergebnis: meta (für die Leveldaten) und je Teil die verschmolzene Geometrie im eigenen Koordinatensystem.
const BOSS_PARTS = {
  bulb: (u) => [['body', u.body], ['leaves', u.leaves]],
  beast: (u) => [['body', u.body], ['head', u.head], ...u.legs.map((l, i) => ['leg' + i, l])],
  ship: (u) => [['captain', u.captain], ['cannon', u.cannon], ['prop', u.prop]],
  golem: (u) => [['body', u.body], ...u.fists.map((f, i) => ['fist' + i, f])],
  frost: (u) => [['body', u.body]],
  worm: (u) => [['head', u.head], ['tail', u.tail], ['gem', u.gem], ...u.segs.map((sg, i) => ['seg' + i, sg.mesh, sg.r])],
  squid: (u) => [['body', u.body], ...u.tentacles.map((t, i) => ['tent' + i, t])],
  final: (u) => [['body', u.body], ['gem', u.gem], ['puffs', u.puffs], ['pupils', u.pupils], ...u.hands.map((h, i) => ['hand' + i, h])],
};
function prepareBossParts(B) {
  const m = B.mesh, keep = [m.position.clone(), m.rotation.clone(), m.scale.clone()];
  m.position.set(0, 0, 0); m.rotation.set(0, 0, 0); m.scale.set(1, 1, 1);
  const type = B.cfg.type || 'final';
  const fn = BOSS_PARTS[type];
  const list = fn ? fn(B.model.userData).filter((e) => e[1] && e[1].isObject3D) : [];
  const parts = new Set(list.map((e) => e[1]));
  const meshesOf = (o) => { const a = []; o.traverse((q) => { if (q.isMesh) a.push(q); }); return a; };
  // unsichtbare Teile (z. B. Wurmschwanz unter dem Sand) trotzdem exportieren
  const vis = []; m.traverse((q) => { vis.push([q, q.visible]); q.visible = true; });
  for (const [, o] of list) { let q = o; while (q) { if (!q.visible) { vis.push([q, false]); q.visible = true; } q = q.parent; } }
  for (const [, o] of list) o.updateMatrixWorld(true);
  m.updateMatrixWorld(true);
  const all = new Set(list.flatMap((e) => meshesOf(e[1])));
  const out = { meta: [], geo: [] };
  const main = mergeObject(m, all, m.matrixWorld.clone().invert(), null, 0);
  out.geo.push(['Boss', main.meshes]);
  const tmp = new THREE.Matrix4(), pos = new THREE.Vector3(), quat = new THREE.Quaternion(), scl = new THREE.Vector3();
  for (const [name, o, r] of list) {
    // Eltern-Teil = nächster Vorfahr, der selbst ein Teil ist (sonst der Boss selbst)
    let par = o.parent; while (par && par !== m && !parts.has(par)) par = par.parent;
    const parentName = par && parts.has(par) ? list.find((e) => e[1] === par)[0] : 'root';
    const parentWorld = parentName === 'root' ? m.matrixWorld : par.matrixWorld;
    tmp.copy(parentWorld).invert().multiply(o.matrixWorld).decompose(pos, quat, scl);
    // eigene Geometrie ohne die Teile, die darunter hängen
    const skip = new Set();
    for (const [, q] of list) if (q !== o) { let a = q.parent; while (a && a !== o) a = a.parent; if (a === o) for (const x of meshesOf(q)) skip.add(x); }
    const g = mergeObject(o, skip, o.matrixWorld.clone().invert(), null, 0);
    out.geo.push(['Boss_' + name, g.meshes]);
    out.meta.push({ name, parent: parentName, p: pos.toArray(), q: quat.toArray(), s: scl.toArray(), r: r ?? null, mesh: g.meshes.length > 0 });
  }
  // Kristallsäule (Splitterzahn) als eigenes Modell
  if (B.pillars && B.pillars.length) {
    const pg = B.pillars[0].g; pg.updateMatrixWorld(true);
    out.geo.push(['BossPillar', mergeObject(pg, null, pg.matrixWorld.clone().invert(), null, 0).meshes]);
  }
  for (const [q, v] of vis) q.visible = v;
  m.position.copy(keep[0]); m.rotation.copy(keep[1]); m.scale.copy(keep[2]);
  return out;
}

// Bewegte Szenerie (world.js anim): Wolken ziehen, Zahnräder/Windmühlen drehen sich, Luftschiffe schaukeln.
// Jedes Objekt als eigenes Modell in Ruhelage (Drehwinkel 0, Grundhöhe), Maßstab in der Geometrie.
const ANIM_KINDS = new Set(['drift', 'spin', 'windmill', 'ship']);
const r4 = (v) => Math.round(v * 1e4) / 1e4;
function prepareAnims(L) {
  const geo = [], meta = [];
  const meshesOf = (o) => { const s = []; o.traverse((q) => { if (q.isMesh) s.push(q); }); return s; };
  for (const a of L.anim || []) {
    if (!ANIM_KINDS.has(a.kind) || !a.obj) continue;
    const o = a.obj, keep = [o.position.clone(), o.rotation.clone()];
    if (a.kind !== 'drift') o.rotation.z = 0;
    if (a.kind === 'ship') o.position.y = a.base;
    o.updateMatrixWorld(true);
    const p = new THREE.Vector3(), q = new THREE.Quaternion(), sc = new THREE.Vector3();
    o.matrixWorld.decompose(p, q, sc);
    const inv = new THREE.Matrix4().compose(p, q, new THREE.Vector3(1, 1, 1)).invert();
    const prop = a.kind === 'ship' ? o.userData.prop : null;
    const r = mergeObject(o, prop ? new Set(meshesOf(prop)) : null, inv, null, 0);
    let pr = null, pl = null;
    if (prop) {
      const pw = new THREE.Vector3(); prop.getWorldPosition(pw); pl = pw.applyMatrix4(inv.clone());
      pr = mergeObject(prop, null, new THREE.Matrix4().makeTranslation(-pl.x, -pl.y, -pl.z).multiply(inv), null, 0);
    }
    o.position.copy(keep[0]); o.rotation.copy(keep[1]); o.updateMatrixWorld(true);
    if (!r.meshes.length) continue;
    const name = 'Anim_' + meta.length;
    geo.push([name, r.meshes]);
    const m = { kind: a.kind, model: name, pos: vec(p), q: [r4(q.x), r4(q.y), r4(q.z), r4(q.w)], sp: a.sp ?? 0, ph: a.ph ?? 0 };
    if (a.kind === 'drift') { m.x0 = a.x0; m.x1 = a.x1; }
    if (pr && pr.meshes.length) { geo.push([name + '_Prop', pr.meshes]); m.prop = vec(pl); }
    meta.push(m);
  }
  return { geo, meta };
}

// Gegner je Typ: Körper (ohne Flügel) im Wurzel-Raum, jeder Flügel um sein Gelenk; Gelenkpunkte → data.enemyRig
function prepareEnemyParts(L) {
  const geo = [], rig = {};
  const meshesOf = (o) => { const s = []; o.traverse((q) => { if (q.isMesh) s.push(q); }); return s; };
  const done = new Set();
  for (const e of L.enemies) {
    if (done.has(e.type)) continue;
    done.add(e.type);
    const m = e.mesh, u = m.userData || {}, keep = [m.position.clone(), m.rotation.clone(), m.visible, m.scale.clone()];
    const wings = u.wings || [];
    const bodyKeep = u.body ? [u.body.scale.clone(), u.body.rotation.clone()] : null;
    const wingKeep = wings.map((w) => w.rotation.clone());
    m.position.set(0, 0, 0); m.rotation.set(0, 0, 0); m.visible = true;
    if (u.body) { u.body.scale.set(1, 1, 1); u.body.rotation.set(0, 0, 0); }
    for (const w of wings) w.rotation.set(0, 0, 0);
    m.updateMatrixWorld(true);
    const inv = m.matrixWorld.clone().invert();
    const skip = new Set(wings.flatMap(meshesOf));
    const body = mergeObject(m, skip.size ? skip : null, inv, null, 0);
    if (body.meshes.length) geo.push(['Enemy_' + e.type, body.meshes]);
    if (wings.length) {
      const r = { wings: [] };
      wings.forEach((w, j) => {
        const p = new THREE.Vector3(); w.getWorldPosition(p); m.worldToLocal(p);
        r.wings.push(vec({ x: p.x, y: p.y, z: p.z }));
        const mat = new THREE.Matrix4().makeTranslation(-p.x, -p.y, -p.z).multiply(inv);
        const wm = mergeObject(w, null, mat, null, 0);
        if (wm.meshes.length) geo.push([`Enemy_${e.type}_Wing${j}`, wm.meshes]);
      });
      rig[e.type] = r;
    }
    m.position.copy(keep[0]); m.rotation.copy(keep[1]); m.visible = keep[2];
    if (bodyKeep) { u.body.scale.copy(bodyKeep[0]); u.body.rotation.copy(bodyKeep[1]); }
    wings.forEach((w, j) => w.rotation.copy(wingKeep[j]));
  }
  return { geo, rig };
}

async function meshesGlb(meshes, name) {
  if (!meshes || !meshes.length) return null;
  const scene = new THREE.Scene();
  meshes[0].name = name; scene.add(meshes[0]);
  return toBase64(await new GLTFExporter().parseAsync(scene, { binary: true, maxTextureSize: 1024 }));
}

window.__lumiExport = async (w, i) => {
  const g = window.__lumi;
  g.loadLevel(w, i);
  const L = g.level;
  // Spieldaten sofort nach dem Laden erfassen – während des (asynchronen) glTF-Exports läuft das Spiel weiter
  const data = levelData(g, L, w, i);
  const bossParts = L.boss ? prepareBossParts(L.boss) : null; // synchron, bevor das Spiel weiterläuft
  if (bossParts && data.boss) data.boss.parts = bossParts.meta;
  const enemyParts = prepareEnemyParts(L); // synchron: Körper ohne Flügel + Flügel je Gelenk, in Ruhehaltung
  data.enemyRig = enemyParts.rig;
  const animParts = prepareAnims(L);
  data.anims = animParts.meta;
  const json = JSON.stringify(data);
  const scene = buildExportScene(L);
  const glb = toBase64(await new GLTFExporter().parseAsync(scene, { binary: true, maxTextureSize: 1024 }));
  // Gegner-Typen dieses Levels (mit Welt-Tönung) und der Boss als eigene Modelle
  const models = {};
  for (const [name, meshes] of enemyParts.geo) models[name] = await meshesGlb(meshes, name);
  for (const [name, meshes] of animParts.geo) models[name] = await meshesGlb(meshes, name);
  // Figuren (gleiche Reihenfolge wie "npcs" im JSON)
  let k = 0;
  for (const it of L.interactables.filter((x) => x.kind !== 'portal' && x.kind !== 'ship')) {
    const m = it.mesh;
    if (m) {
      const keep = [m.position.clone(), m.rotation.clone()];
      m.position.set(0, 0, 0); m.rotation.set(0, 0, 0);
      models['Npc_' + k] = await modelGlb(m, 'Npc_' + k);
      m.position.copy(keep[0]); m.rotation.copy(keep[1]);
    }
    k++;
  }
  if (bossParts) for (const [name, meshes] of bossParts.geo) models[name] = await meshesGlb(meshes, name);
  return { glb, json, models, meshes: scene.userData.parts, materials: scene.userData.materials };
};

// Allgemeine Modelle (einmal für alle Level)
window.__lumiExportModels = async () => {
  const out = {};
  const list = { Lumi: M.createLumi(), Spark: M.createSpark(), Heart: M.createHeart(), Shard: M.createShard(), Checkpoint: M.createCheckpoint(),
    Bouncer: M.createBouncer(), Crate: M.createCrate(), Moonstone: M.createMoonstone(), Key: M.createKey(), Sign: M.createSign() };
  for (const [n, o] of Object.entries(list)) out[n] = await modelGlb(o, n);
  Object.assign(out, await lumiParts());
  // Quest-Gegenstände (quests.js), Brummel (Fundbüro), kleine Glimmlinge (Verirrte Kleine) – Glüh-Sprites fallen weg
  const lost = new THREE.Group();
  {
    const b = M.toon(0xb08ad8);
    lost.add(new THREE.Mesh(new THREE.SphereGeometry(0.35, 14, 10), b));
    for (const sx of [-1, 1]) { const e = new THREE.Mesh(new THREE.SphereGeometry(0.13, 8, 6), b); e.position.set(sx * 0.25, 0.32, 0); lost.add(e); }
    const eye = M.toon(0x1a1020);
    for (const sx of [-1, 1]) { const e = new THREE.Mesh(new THREE.SphereGeometry(0.05, 6, 4), eye); e.position.set(sx * 0.12, 0.08, 0.32); lost.add(e); }
  }
  const quest = { QBerry: Q.berry(), QParcel: Q.parcel(), QFlag: Q.flag(), QWusel: Q.wusel(), QLantern: Q.lantern(), QTelescope: Q.telescope(), Brummel: lost };
  const COLS = [0xffd36b, 0x9fe8ff, 0xc9b6ff, 0xa8f0a0, 0xffb38a, 0xff9ad0];
  COLS.forEach((c, k) => { quest['Glimmling' + k] = M.createGlimmling(c); });
  for (const [n, o] of Object.entries(quest)) out[n] = await modelGlb(o, n);
  // Zwischensequenzen: Graf Nebelmaul (ganz) und der Leuchtturm
  out.Nebelmaul = await modelGlb(M.createBoss(WORLDS[7].boss), 'Nebelmaul');
  out.Lighthouse = await modelGlb(M.createLighthouse(), 'Lighthouse');
  return out;
};

// ---------------- Prüfung: versperren Bäume/Deko Röhren oder Tore? ----------------
// Freiraum: Röhre = Zylinder r 3,4 m um die Öffnung, Tor = Zylinder r 3,2 m um den Durchgang; Höhe Oberkante … +5 m.
// Geprüft werden alle statischen Teile (Bäume, Steine, Büsche, Wahrzeichen …) – Boden/Plattformen (unterhalb oder > 25 m) zählen nicht.
// Umrisse aller statischen Teile VOR dem Verschmelzen merken (danach sind die Gruppen leer)
const origBake = Level.prototype.bakeStatic;
Level.prototype.bakeStatic = function () {
  this.group.updateMatrixWorld(true);
  this._decor = [];
  for (const root of this.staticRoots) {
    const bx = new THREE.Box3().setFromObject(root);
    if (!bx.isEmpty()) this._decor.push(bx);
  }
  return origBake.call(this);
};

window.__lumiPortalBlockers = (w, i) => {
  const g = window.__lumi;
  g.loadLevel(w, i);
  const L = g.level, res = [];
  const size = new THREE.Vector3();
  for (const p of L.portals) {
    const R = p.pipe ? 3.4 : 3.2, y0 = p.pipe ? p.top - 0.2 : p.y + 0.3, y1 = y0 + 5;
    const hits = [];
    for (const box of L._decor || []) {
      box.getSize(size);
      if (size.x > 25 || size.z > 25) continue;                 // Gelände, große Inseln
      if (size.y < 1.2) continue;                               // Blumen, Gras, flache Steine – stören nicht
      if (box.max.y <= y0 || box.min.y >= y1) continue;          // darunter (Boden) oder darüber
      const dx = Math.max(box.min.x - p.x, 0, p.x - box.max.x), dz = Math.max(box.min.z - p.z, 0, p.z - box.max.z);
      if (Math.hypot(dx, dz) >= R) continue;
      const cx = (box.min.x + box.max.x) / 2, cz = (box.min.z + box.max.z) / 2;
      hits.push({ x: +cx.toFixed(1), z: +cz.toFixed(1), y: +box.min.y.toFixed(1), h: +size.y.toFixed(1), w: +Math.max(size.x, size.z).toFixed(1), name: 'Deko' });
    }
    if (hits.length) res.push({ portal: p.target.type + (p.target.i ?? ''), pipe: p.pipe, x: +p.x.toFixed(1), z: +p.z.toFixed(1), top: +(p.top ?? p.y).toFixed(1), hits });
  }
  return res;
};

// ---------------- Audio: Effekte und Musik des Web-Spiels als WAV (gleiche Synthese wie src/audio.js) ----------------
const SFX = ['jump', 'jump2', 'land', 'spark', 'stomp', 'hurt', 'bounce', 'checkpoint', 'shard', 'crumble', 'pound', 'spin', 'bosshit',
  'bossroar', 'oneup', 'heart', 'die', 'orb', 'boom', 'select', 'confirm', 'kill', 'clear', 'text'];
const TRACKS = ['title', 'meadow', 'crystal', 'sky', 'tower', 'boss', 'lava', 'ice', 'desert', 'coral', 'bonus', 'finalboss', 'ending'];
const SR = 44100;

// Klanggraph wie GameAudio.init(), aber auf einem OfflineAudioContext
function offlineAudio(seconds) {
  const ctx = new OfflineAudioContext(1, Math.ceil(seconds * SR), SR);
  const ga = new GameAudio();
  ga.ctx = ctx; ga.muted = false;
  ga.master = ctx.createGain(); ga.master.gain.value = 0.8;
  const comp = ctx.createDynamicsCompressor();
  ga.master.connect(comp); comp.connect(ctx.destination);
  ga.music = ctx.createGain(); ga.music.gain.value = 0.32; ga.music.connect(ga.master);
  ga.sfx = ctx.createGain(); ga.sfx.gain.value = 0.7; ga.sfx.connect(ga.master);
  ga.delay = ctx.createDelay(1.0);
  ga.delayFb = ctx.createGain(); ga.delayFb.gain.value = 0.35;
  ga.delaySend = ctx.createGain(); ga.delaySend.gain.value = 0.2;
  ga.delaySend.connect(ga.delay); ga.delay.connect(ga.delayFb); ga.delayFb.connect(ga.delay); ga.delay.connect(ga.music);
  ga.noiseBuf = ctx.createBuffer(1, SR, SR);
  const d = ga.noiseBuf.getChannelData(0);
  for (let i = 0; i < SR; i++) d[i] = Math.random() * 2 - 1;
  return ga;
}

function wav(samples) { // 16 Bit, mono
  const n = samples.length, buf = new ArrayBuffer(44 + n * 2), v = new DataView(buf);
  const s = (o, t) => { for (let i = 0; i < t.length; i++) v.setUint8(o + i, t.charCodeAt(i)); };
  s(0, 'RIFF'); v.setUint32(4, 36 + n * 2, true); s(8, 'WAVE'); s(12, 'fmt '); v.setUint32(16, 16, true);
  v.setUint16(20, 1, true); v.setUint16(22, 1, true); v.setUint32(24, SR, true); v.setUint32(28, SR * 2, true);
  v.setUint16(32, 2, true); v.setUint16(34, 16, true); s(36, 'data'); v.setUint32(40, n * 2, true);
  for (let i = 0; i < n; i++) v.setInt16(44 + i * 2, Math.max(-1, Math.min(1, samples[i])) * 32767, true);
  return toBase64(buf);
}

window.__lumiExportAudio = async () => {
  const out = { sfx: {}, music: {} };
  for (const name of SFX) {
    const ga = offlineAudio(2.5);
    ga.play(name);
    const data = (await ga.ctx.startRendering()).getChannelData(0);
    let end = data.length; while (end > 0 && Math.abs(data[end - 1]) < 1e-4) end--;
    out.sfx[name] = wav(data.subarray(0, Math.min(data.length, end + Math.round(0.05 * SR))));
  }
  for (const name of TRACKS) {
    // eine Schleife (Takte × 16 Sechzehntel) + 4 s Nachhall; der Nachhall wird auf den Anfang gelegt → nahtlose Schleife
    const probe = offlineAudio(0.1); probe.playMusic(name);
    const { def, deg, melody } = probe.track;
    const s16 = 60 / def.bpm / 4, steps = def.prog.length * 16, loop = steps * s16;
    const ga = offlineAudio(loop + 4);
    ga.playMusic(name);
    for (let st = 0; st < steps; st++) ga.playStep(st, 0.0001 + st * s16, s16, def, deg, melody);
    const data = (await ga.ctx.startRendering()).getChannelData(0);
    const L = Math.round(loop * SR), res = new Float32Array(L);
    for (let i = 0; i < data.length; i++) res[i % L] += data[i];
    out.music[name] = wav(res);
  }
  return out;
};

// Lumi in Einzelteilen für die Animation (wie updateVisual in src/player.js): jedes Teil mit eigenem Drehpunkt.
//   LumiBody (Körper ohne Flamme/Schal-Ende/Hände, Ursprung = Füße), LumiFlame, LumiTail (Ursprung = Gelenk),
//   LumiHand, LumiFoot (Ursprung = Mitte; in Unity links/rechts gesetzt). Positionen: siehe createLumi in src/models.js.
async function lumiParts() {
  const L = M.createLumi(), u = L.userData;
  L.updateMatrixWorld(true);
  const meshesOf = (o) => { const s = []; o.traverse((q) => { if (q.isMesh) s.push(q); }); return s; };
  const skip = new Set([...meshesOf(u.flame), ...meshesOf(u.tail), ...u.hands.flatMap(meshesOf)]);
  const at = (o) => new THREE.Matrix4().makeTranslation(-o.matrixWorld.elements[12], -o.matrixWorld.elements[13], -o.matrixWorld.elements[14]);
  async function part(root, skipSet, inv, name) {
    const scene = new THREE.Scene();
    const r = mergeObject(root, skipSet, inv, null, 0);
    if (!r.meshes.length) return null;
    r.meshes[0].name = name; scene.add(r.meshes[0]);
    return toBase64(await new GLTFExporter().parseAsync(scene, { binary: true, maxTextureSize: 1024 }));
  }
  return {
    LumiBody: await part(u.body, skip, u.body.matrixWorld.clone().invert(), 'LumiBody'),
    LumiFlame: await part(u.flame, null, at(u.flame), 'LumiFlame'),
    LumiTail: await part(u.tail, null, at(u.tail), 'LumiTail'),
    LumiHand: await part(u.hands[0], null, at(u.hands[0]), 'LumiHand'),
    LumiFoot: await part(u.feet[0], null, at(u.feet[0]), 'LumiFoot'),
  };
}
