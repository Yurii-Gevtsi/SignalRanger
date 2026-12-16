const fs = require('node:fs');
const path = require('node:path');
const sharp = require('sharp');

const source = path.resolve('art_source/resources_review/Visuals/DungeonPreview');
const reports = path.resolve('output/art-generation/dungeon-enemies/strike_rig');
const canvas = {width: 640, height: 508, channels: 4};
const empty = {r: 0, g: 0, b: 0, alpha: 0};

const designs = [
  {
    id: '01_reptiloid', grip: [312, 372],
    bladeHeading: 117,
    near: {
      shoulder: [340, 322], elbow: [327, 350], wrist: [315, 364], hold: [312, 372],
      upper: [[317,305],[349,305],[359,312],[359,322],[348,334],[346,344],[334,358],[321,356],[315,344]],
      lower: [[321,342],[338,344],[340,350],[331,360],[321,371],[309,370],[307,362]],
      hand: [[309,357],[318,359],[323,364],[322,372],[319,378],[312,381],[306,377],[302,369],[303,363]]
    },
    blade: [[261,279],[281,299],[309,347],[315,351],[311,359],[296,365],[291,357]],
    pommel: [[311,375],[320,374],[326,384],[316,391],[310,384]],
    handle: [[301,354],[307,350],[321,381],[316,385]],
    stance: {crop:[220,58,298,642], height:240, shoulder:[448,269], groundX:370}
  },
  {
    id: '02_xenoid', grip: [303, 374],
    bladeHeading: 180,
    near: {
      shoulder: [327, 280], elbow: [311, 323], wrist: [300, 363], hold: [303, 374],
      upper: [[285,266],[312,252],[334,252],[356,268],[351,288],[341,303],[325,320],[324,330],[302,331],[291,318],[287,300]],
      lower: [[299,314],[321,315],[330,324],[324,340],[317,357],[313,370],[293,370],[289,359],[292,338]],
      hand: [[289,357],[305,355],[314,360],[318,368],[317,378],[308,386],[292,385],[286,377],[285,368]]
    },
    blade: [[139,361],[286,361],[290,370],[291,381],[285,390],[139,390]],
    pommel: [[314,364],[326,362],[324,385],[315,383]],
    handle: [[279,369],[320,369],[320,379],[279,379]],
    stance: {crop:[917,47,337,660], height:300, shoulder:[1183,244], groundX:1088}
  },
  {
    id: '03_mechanoid', grip: [332, 334], bladeHeading: 180,
    blade: [[82,304],[270,304],[276,295],[285,294],[303,312],[309,332],[303,358],[289,374],[277,374],[272,364],[82,364]],
    pommel: [[353,326],[359,326],[359,340],[353,340]],
    handle: [[298,327],[359,327],[359,340],[298,340]],
    near: {
      shoulder: [323, 224], elbow: [290, 268], wrist: [320, 320], hold: [332, 340],
      upper: [[257,227],[277,203],[312,192],[330,191],[347,205],[353,220],[345,240],[337,249],[320,256],[307,273],[289,279],[269,273],[262,252]],
      lower: [[269,265],[293,257],[312,261],[325,271],[326,290],[339,311],[330,328],[311,333],[296,318],[289,298],[272,288]],
      hand: [[307,314],[320,307],[334,310],[346,318],[351,325],[350,338],[345,345],[324,349],[314,347],[309,341],[308,330]]
    },
    stance: {crop:[1616,13,402,697], height:360, shoulder:[1936,221], groundX:1817}
  },
];

function polygon(points) {
  const coords = points.map(p => p.join(',')).join(' ');
  return '<polygon points="' + coords + '" fill="white"/>';
}

async function matte(shapes) {
  return sharp(Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="640" height="508">' +
    shapes.map(polygon).join('') + '</svg>')).ensureAlpha().raw().toBuffer();
}

async function restFrame(id) {
  return sharp(path.join(source, id + '_strike.png')).extract({
    left: 0, top: 0, width: canvas.width, height: canvas.height
  }).ensureAlpha().raw().toBuffer();
}

function multiplyAlpha(source, mask) {
  const result = Buffer.from(source);
  for (let p = 3; p < result.length; p += 4) {
    result[p] = Math.round(result[p] * mask[p] / 255);
    if (!result[p]) result.fill(0, p - 3, p);
  }
  return result;
}

function mix(upper, lower) {
  const result = Buffer.from(lower);
  for (let p = 0; p < upper.length; p += 4) {
    const front = upper[p + 3] / 255;
    const back = lower[p + 3] / 255 * (1 - front);
    if (!front) continue;
    for (let c = 0; c < 3; c++) result[p + c] = Math.round((upper[p + c] * front + lower[p + c] * back) / (front + back));
    result[p + 3] = Math.round((front + back) * 255);
  }
  return result;
}

function handlePixels(poly, reinforcedGrip) {
  const rgb = Buffer.alloc(640 * 508 * 4);
  for (let y = 0; y < 508; y++)
    for (let x = 0; x < 640; x++) {
      const offset = (y * 640 + x) * 4;
      const wrap = x % 9 > 6 ? 14 : 0;
      const intensity = reinforcedGrip
        ? (y <= 334 || y >= 346 ? 26 : y <= 338 ? 92 : 67) - wrap
        : 26 + wrap / 2;
      rgb.set([intensity, intensity - 2, intensity + 3, poly[offset + 3]], offset);
    }
  return rgb;
}

function extents(raw) {
  let left = 640, right = 0, top = 508, bottom = 0;
  for (let y = 0; y < 508; y++) for (let x = 0; x < 640; x++) {
    if (raw[(y * 640 + x) * 4 + 3] === 0) continue;
    left = Math.min(left, x); right = Math.max(right, x);
    top = Math.min(top, y); bottom = Math.max(bottom, y);
  }
  if (left > right) throw Error('Empty part');
  return {left, top, width: right - left + 1, height: bottom - top + 1};
}

function silhouette(raw, rect, sheetWidth = canvas.width) {
  const boundary = [];
  for (let x = rect.left; x < rect.left + rect.width; x++) {
    let first = rect.top + rect.height, last = -1;
    for (let y = rect.top; y < rect.top + rect.height; y++) if (raw[(y * sheetWidth + x) * 4 + 3] > 128) {
      first = Math.min(first, y); last = y;
    }
    if (last >= first) {
      boundary.push([x, first]);
      if (first !== last) boundary.push([x, last]);
    }
  }
  function outer(points) {
    const result = [];
    for (const c of points) {
      while (result.length >= 2) {
        const [a, b] = result.slice(-2);
        if ((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]) > 0) break;
        result.pop();
      }
      result.push(c);
    }
    return result.slice(0, -1);
  }
  return outer(boundary).concat(outer(boundary.toReversed()))
    .map(([x,y]) => ({x:(x + 0.5 - rect.left) / rect.width, y:1 - (y + 0.5 - rect.top) / rect.height}));
}

function v(point) { return {x: point[0], y: point[1]}; }

async function prepare(design) {
  const rest = await restFrame(design.id);
  // Source landmarks are in sheet pixels. All three skins share the attack rig's ground origin.
  const {crop: [left, top, width, height], height: targetHeight, shoulder, groundX} = design.stance;
  const scale = targetHeight / height;
  const bodyLeft = 370 - Math.round((groundX - left) * scale);
  const bodyTop = 481 - targetHeight;
  const newShoulder = [bodyLeft + Math.round((shoulder[0]-left)*scale),
    bodyTop + Math.round((shoulder[1]-top)*scale)];
  const dx = newShoulder[0] - design.near.shoulder[0];
  const dy = newShoulder[1] - design.near.shoulder[1];
  const body = await sharp(path.join(source,'left_stance_source.png')).extract({left,top,width,height})
    .resize(Math.round(width*scale),targetHeight,{fit:'fill'}).png().toBuffer();
  const chest = await sharp({create:{...canvas,background:empty}}).composite([{input:body,left:bodyLeft,top:bodyTop}])
    .raw().toBuffer();
  const sheets = [{name:'Body', raw:chest, origin:[370,481]}];
  const weapon = mix(multiplyAlpha(rest, await matte([design.blade, design.pommel])),
    handlePixels(await matte([design.handle]), design.id === '03_mechanoid'));
  sheets.push({name:'Weapon', raw:weapon, origin:design.grip});
  const arm = design.near;
  sheets.push(
    {name:'NearUpper', raw:multiplyAlpha(rest, await matte([arm.upper])), origin:arm.shoulder},
    {name:'NearForearm', raw:multiplyAlpha(rest, await matte([arm.lower])), origin:arm.elbow},
    {name:'NearHand', raw:multiplyAlpha(rest, await matte([arm.hand])), origin:arm.hold});
  const layerOrder = ['Body','NearUpper','NearForearm','Weapon','NearHand'];
  const restComposite = [];
  let x = 2, y = 2, rowHeight = 0;
  const cells = [];
  const parts = [];
  for (const sheet of sheets) {
    const cut = extents(sheet.raw);
    if (x + cut.width + 2 > 512) { x = 2; y += rowHeight + 4; rowHeight = 0; }
    const pixels = await sharp(sheet.raw,{raw:canvas}).extract(cut).png().toBuffer();
    cells.push({input:pixels,left:x,top:y});
    restComposite.push({input:pixels,left:cut.left + (sheet.name === 'Body' ? 0 : dx),top:cut.top + (sheet.name === 'Body' ? 0 : dy),name:sheet.name});
    parts.push({
      name:sheet.name,x,y,width:cut.width,height:cut.height,
      pivot:{x:(sheet.origin[0]-cut.left)/cut.width,y:1-(sheet.origin[1]-cut.top)/cut.height},
      outline:silhouette(sheet.raw,cut)
    });
    x += cut.width + 4;
    rowHeight = Math.max(rowHeight,cut.height);
  }
  const packHeight = y + rowHeight + 2;
  await sharp({create:{width:512,height:packHeight,channels:4,background:empty}})
    .composite(cells).png().toFile(path.join(reports,design.id+'_melee_rig.png'));
  await sharp({create:{width:640,height:508,channels:4,background:'#253241'}})
    .composite(restComposite.sort((a,b)=>layerOrder.indexOf(a.name)-layerOrder.indexOf(b.name))
      .map(({input,left,top})=>({input,left,top}))).png().toFile(path.join(reports,design.id+'_assembly.png'));
  const near = Object.fromEntries(['shoulder','elbow','wrist','hold'].map(key =>
    [key,v([arm[key][0]+dx, arm[key][1]+dy])]));
  const configuration = {parts,bladeHeading:design.bladeHeading,near};
  fs.writeFileSync(path.join(reports,design.id+'_melee_rig.json'),JSON.stringify(configuration)+'\n');
  console.log(design.id, parts.map(p=>p.name).join(', '), 'height', packHeight);
}
(async()=>{fs.mkdirSync(reports,{recursive:true});for(const design of designs)await prepare(design);})()
  .catch(error=>{console.error(error);process.exitCode=1});

