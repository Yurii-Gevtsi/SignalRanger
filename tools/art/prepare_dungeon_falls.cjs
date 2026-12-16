const fs = require('node:fs');
const path = require('node:path');
const sharp = require('sharp');

const art = path.resolve('Assets/_Game/Content/Resources/Visuals/DungeonPreview');
const sourceArt = path.resolve('art_source/resources_review/Visuals/DungeonPreview');
const qa = path.resolve('output/art-generation/dungeon-enemies/strike_rig');
const {jobs} = JSON.parse(fs.readFileSync(path.join(qa, 'fall_brief.json'), 'utf8'));
const transparent = {r: 0, g: 0, b: 0, alpha: 0};
const normalHeights = [240, 300, 360, 300];

const gunShapes = [
  {main: [[0,252],[85,252],[96,261],[98,273],[92,281],[80,285],[67,285],[53,290],[43,297],[23,293],[16,284],[0,284]],
    grip: [[52,282],[74,282],[80,310],[62,314],[54,306]]},
  {main: [[1,260],[33,260],[52,249],[91,249],[103,240],[270,239],[295,249],[301,260],[294,277],[276,279],
          [245,277],[212,284],[204,298],[180,303],[126,303],[125,309],[112,310],[107,298],[72,297],[49,305],[1,301]],
    grip: [[220,277],[258,279],[265,312],[246,328],[228,319],[207,292]]},
  {main: [[0,262],[34,259],[48,245],[80,245],[100,237],[131,237],[150,228],[195,228],[211,241],
          [268,241],[280,249],[280,268],[291,274],[285,287],[260,287],[244,290],[222,290],[214,307],
          [200,321],[169,325],[118,324],[103,312],[49,315],[44,319],[13,314],[0,309]],
    grip: [[226,284],[252,286],[258,298],[255,340],[231,343],[221,320],[211,302]]}
];

function svgPolygon(points, color, stroke) {
  return '<polygon points="' + points.map(point => point.join(',')).join(' ') +
    '" fill="' + color + '"' + (stroke ? ' stroke="' + stroke + '" stroke-width="4" stroke-linejoin="round"' : '') + '/>';
}

async function isolateGun(id, shapes, height) {
  const source = sharp(path.join(sourceArt, id + '_ranged.png'));
  const {width, height: rawHeight} = await source.metadata();
  const svg = (body) => Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="' + width + '" height="' + rawHeight + '">' + body + '</svg>');
  const shell = await source.ensureAlpha().composite([{input:svg(svgPolygon(shapes.main, 'white')), blend:'dest-in'}]).png().toBuffer();
  const handle = svg(svgPolygon(shapes.grip, '#34313a', '#19151c'));
  const weapon = await sharp(handle).composite([{input:shell}]).png().toBuffer();
  const cut = await clean(sharp(weapon), id + ' dropped gun');
  return resize(cut, height / rawHeight);
}

async function clean(source, label) {
  const {data, info} = await source.ensureAlpha().raw().toBuffer({resolveWithObject:true});
  let left=info.width, right=-1, top=info.height, bottom=-1;
  for(let y=0;y<info.height;y++) for(let x=0;x<info.width;x++){
    const p = (y * info.width + x) * 4;
    if(data[p+3] <= 12) { data.fill(0,p,p+4); continue; }
    left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=Math.max(bottom,y);
  }
  if (right < left) throw Error('Empty cell ' + label);
  return {data, info, bounds:{left,top,width:right-left+1,height:bottom-top+1}};
}

async function resize(item, scale) {
  return sharp(item.data,{raw:{width:item.info.width,height:item.info.height,channels:4}}).extract(item.bounds)
    .resize({height:Math.round(item.bounds.height*scale)}).png().toBuffer({resolveWithObject:true});
}

async function outline(tile) {
  const {data, info} = await sharp(tile.data).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  const points=[];
  for(let x=0;x<info.width;x++){
    let first=info.height,last=-1;
    for(let y=0;y<info.height;y++) if(data[(y*info.width+x)*4+3]>128){
      first=Math.min(first,y);last=y;
    }
    if(last<first)continue;
    points.push({x:(x+.5)/info.width,y:1-(first+.5)/info.height});
    if(first!==last)points.push({x:(x+.5)/info.width,y:1-(last+.5)/info.height});
  }
  return points;
}

async function build(job, index) {
  const sourceFile = path.join(qa, job.id + '_fall_source.png');
  fs.copyFileSync(job.source, sourceFile);
  const source = sharp(sourceFile);
  if (!(await source.metadata()).hasAlpha) throw Error('Needs RGBA ' + job.id);
  const {width,height} = await source.metadata();
  // The upper figures use the first half plus a little extra space for their feet.
  const divider = Math.round(height * 0.54);
  const frames=[];
  for(let i=0;i<4;i++){
    const x0=Math.floor(i%2*width/2), y0=i>=2?divider:0;
    const x1=i%2?width:Math.floor(width/2), y1=i>=2?height:divider;
    frames.push(await clean(source.clone().extract({left:x0,top:y0,width:x1-x0,height:y1-y0}),job.id+'.'+i));
  }
  const scale=normalHeights[index]*.94/frames[0].bounds.height;
  const poses = await Promise.all(frames.map(frame=>resize(frame,scale)));
  const gun = index < gunShapes.length ? await isolateGun(job.id,gunShapes[index],normalHeights[index]) : null;
  const layers=[], definitions=[];
  let x=2,y=2,tallest=0;
  for(const tile of gun ? [...poses,gun] : poses){
    if(x+tile.info.width+2>1024){ x=2; y+=tallest+4; tallest=0; }
    layers.push({input:tile.data,left:x,top:y});
    definitions.push({x,y,width:tile.info.width,height:tile.info.height,outline:await outline(tile)});
    x+=tile.info.width+4;
    tallest=Math.max(tallest,tile.info.height);
  }
  const stem=path.join(art,job.id+'_fall');
  await sharp({create:{width:1024,height:y+tallest+2,channels:4,background:transparent}})
    .composite(layers).png().toFile(stem+'.png');
  fs.writeFileSync(stem+'.json',JSON.stringify({poses:definitions.slice(0,4),gun:gun?definitions[4]:null})+'\n');
  console.log(job.id, JSON.stringify(definitions));
}

(async()=>{for(const [i,job] of jobs.entries())await build(job,i);})()
  .catch(error=>{console.error(error);process.exitCode=1;});

