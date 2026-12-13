// Bounds are percentages of the same master painting for input, portrait crops and beams.
const art = '../../../../../Assets/_Game/Content/Resources/UI/Generated/Bosses/';
const bosses = [
  { id:'hunter', name:'Мисливець', bounds:[1.1,41,16.8,34], portrait:'hunter_tracker.png', arena:'hunter/varied_starts/start_1.png',
    tip:'Лазерна клітка замикається на початку ходу. Стріляй з місця або вибий кутовий генератор.' },
  { id:'salvager', name:'Утилізатор', bounds:[35.4,5.3,15.4,31.6], portrait:'salvage_portrait.png', arena:'salvage/ship-graveyard-battle.png',
    tip:'Цей жук латає панцир личинками. Підбери личинку першим, і вона полагодить твого дроїда.' },
  { id:'miner', name:'Кар’єрний мінер', bounds:[52,5.1,14.5,31.9],
    tip:'Бачиш міну в проході? Підірви її здалеку або зіштовхни на неї самого Мінера.' },
  { id:'echo', name:'Ехо-маяк', bounds:[67.7,4.7,14.8,32.1],
    tip:'Серед копій справжній маяк видає спалах антени. Дочекайся сигналу й бий у цей корпус.' },
  { id:'relay', name:'Релейний вартовий', bounds:[83.5,4.7,15.3,32.2],
    tip:'Реле на терасі щоходу підживлює щит. Розбий реле, а тоді пробий залишок щита.' },
  { id:'tugs', name:'Буксири', bounds:[82.4,41.5,16.5,33.2],
    tip:'Гарпуни тягнуть тебе з двох боків. Сховайся за скелею від одного Буксира й бий другого.' },
  { id:'twins', name:'Синхрони', bounds:[66.3,41.6,15.1,33.1],
    tip:'Кожен із близнюків може оживити іншого. Послаб обох і добий їх за один хід.' },
  { id:'guard', name:'Командир варти', bounds:[50.2,41.7,15.4,33],
    tip:'Вартові заряджають зброю командира для стрільби чергами. Вибий обох, щоб зупинити підзарядку.' },
  { id:'barrage', name:'Диспетчер обстрілу', bounds:[33.9,41.8,15.5,33],
    tip:'Мітка на землі показує, куди вдарить мортира. До кінця ходу виїдь із кола або під дах.' },
  { id:'core', name:'Дев’яте ядро', bounds:[18.5,41.6,15,33.1],
    tip:'Один згаслий вогник — одне втрачене життя. Бережи важкі заряди, коли вистачить бластера.' }
];
const table=document.querySelector('#table'), brief=document.querySelector('#brief');
const arena=document.querySelector('.arena'), launch=document.querySelector('#launch');
const portrait=document.querySelector('#portrait'), miniature=document.querySelector('#miniature');
const projection=document.querySelector('#projection');
let selected=bosses[0];

function paintPortrait(){
  portrait.hidden=!selected.portrait;
  miniature.hidden=Boolean(selected.portrait);
  if(selected.portrait){portrait.src=art+selected.portrait;return;}
  if(!table.naturalWidth)return;
  const [x,y,w,h]=selected.bounds;
  const sx=table.naturalWidth/100, sy=table.naturalHeight/100;
  // Zoom in on the unit and keep both partners in frame for paired encounters.
  const crop=[(x+.04*w)*sx,(y+.14*h)*sy,.92*w*sx,.8*h*sy];
  miniature.width=Math.round(crop[2]);miniature.height=Math.round(crop[3]);
  miniature.getContext('2d').drawImage(table,...crop,0,0,miniature.width,miniature.height);
}

function drawProjection(){
  const dpr=devicePixelRatio||1;
  const width=projection.clientWidth, height=projection.clientHeight;
  projection.width=Math.round(width*dpr);projection.height=Math.round(height*dpr);
  if(!width||!height||brief.hidden)return;
  const ctx=projection.getContext('2d');
  ctx.scale(width*dpr/100,height*dpr/100);
  const [x,y,w,h]=selected.bounds;
  // Fan terminates on the outside of the glass. Other worlds route through the clear lane between rows.
  let source, mouth;
  if(selected.id==='hunter'){
    source=[x+w*.5,y-.25];mouth=[[5.1,35.6],[16.6,35.6]];
  }else if(selected.id==='salvager'){
    source=[x-.2,y+h*.63];mouth=[[30.9,9.2],[30.9,28.8]];
  }else{
    source=[x+w*.5,y<40?y+h+.2:y-.2];
    const lane=39.1;
    ctx.beginPath();ctx.moveTo(...source);ctx.lineTo(source[0],lane);ctx.lineTo(24,lane);
    ctx.strokeStyle='#5bf5ffd9';ctx.lineWidth=.23;ctx.shadowColor='#30e8ff';ctx.shadowBlur=5;ctx.stroke();
    source=[24,lane];mouth=[[18.5,35.6],[28,35.6]];
  }
  const mid=[(mouth[0][0]+mouth[1][0])/2,(mouth[0][1]+mouth[1][1])/2];
  const glow=ctx.createLinearGradient(...source,...mid);
  glow.addColorStop(0,'#caffffda');glow.addColorStop(.4,'#20e0ffa0');glow.addColorStop(1,'#19bfff3d');
  ctx.beginPath();ctx.moveTo(...source);ctx.lineTo(...mouth[0]);ctx.lineTo(...mouth[1]);ctx.closePath();
  ctx.fillStyle=glow;ctx.fill();
  ctx.shadowColor='#23dbff';ctx.shadowBlur=5;
  for(const t of [0,.22,.5,.78,1]){
    ctx.beginPath();ctx.moveTo(...source);ctx.lineTo(mouth[0][0]*(1-t)+mouth[1][0]*t,mouth[0][1]*(1-t)+mouth[1][1]*t);
    ctx.strokeStyle=(t===0||t===1)?'#a0ffff':'#a0ffff78';ctx.lineWidth=.15;ctx.stroke();
  }
}

function selectBoss(boss){
  selected=boss;brief.hidden=false;
  document.querySelector('#boss-name').textContent=boss.name;
  document.querySelector('#tactics').textContent=boss.tip;
  document.querySelectorAll('.world').forEach(button=>button.setAttribute('aria-pressed',String(button.id===boss.id)));
  launch.disabled=!boss.arena;
  launch.textContent=boss.arena?'':'Бій у розробці';
  launch.setAttribute('aria-label',boss.arena?'Почати бій — переглянути кадр арени':'Бій у розробці');
  paintPortrait();drawProjection();
}
function dismiss(){
  if(!arena.hidden){arena.hidden=true;launch.focus();return;}
  brief.hidden=true;drawProjection();document.getElementById(selected.id).focus();
}
for(const boss of bosses){
  const button=document.createElement('button');
  const [left,top,width,height]=boss.bounds;
  button.id=boss.id;button.className='world';
  Object.assign(button.style,{left:left+'%',top:top+'%',width:width+'%',height:height+'%'});
  button.setAttribute('aria-label',boss.name);button.setAttribute('aria-controls','brief');
  button.onclick=()=>selectBoss(boss);document.querySelector('#targets').append(button);
}
brief.querySelector('button').onclick=dismiss;arena.querySelector('button').onclick=dismiss;
launch.onclick=()=>{
  if(!selected.arena)return;
  arena.querySelector('img').src='../../../../../Captures/'+selected.arena;
  arena.hidden=false;arena.querySelector('button').focus();
};
document.addEventListener('keydown',event=>{if(event.key==='Escape'&&(!brief.hidden||!arena.hidden))dismiss();});
new ResizeObserver(drawProjection).observe(table);
table.addEventListener('load',()=>{paintPortrait();drawProjection();});
selectBoss(selected);
