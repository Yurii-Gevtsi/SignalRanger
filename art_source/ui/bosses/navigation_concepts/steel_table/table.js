const slots = [[13.6,30.7], [25.9,63.0], [37.9,31.7], [50.7,63.0], [61.3,31.4]];
const worlds = document.querySelector('#worlds');
const brief = document.querySelector('#brief');
const portrait = brief.querySelector('img');
const route = document.querySelector('#route g');
const pageCount = Math.ceil(bosses.length / slots.length);
let page = 0;

function sphere(boss) {
  return boss.sphere || 'spheres/' + boss.id + '.png';
}

function select(boss) {
  brief.querySelector('h1').textContent = boss.name;
  portrait.src = boss.preview || sphere(boss);
  portrait.className = boss.preview ? (boss.previewStyle || '') : 'detail';
  brief.querySelector('p').textContent = boss.description || '';
  for (const button of worlds.children) {
    button.setAttribute('aria-pressed', String(button.dataset.id === boss.id));
  }
}

function drawLink(a, b) {
  // Ends sit outside the footprints, and one arrow follows the progression order.
  const x = a[0] * 10, y = a[1] * 5;
  const dx = b[0] * 10 - x, dy = b[1] * 5 - y;
  const edge = 1 / Math.hypot(dx / 84, dy / 76);
  const line = document.createElementNS('http://www.w3.org/2000/svg','line');
  for (const [key,value] of Object.entries({x1:x+dx*edge,y1:y+dy*edge,x2:x+dx*(1-edge),y2:y+dy*(1-edge)})) {
    line.setAttribute(key,value);
  }
  line.setAttribute('marker-end','url(#arrow)');
  route.append(line);
}

function showPage(index) {
  page = (index + pageCount) % pageCount;
  const visible = bosses.slice(page * slots.length, (page + 1) * slots.length);
  worlds.replaceChildren();
  route.replaceChildren();
  visible.forEach((boss, i) => {
    const [x,y] = slots[i];
    const button = document.createElement('button');
    button.className = 'world';
    button.dataset.id = boss.id;
    button.setAttribute('aria-label',boss.name);
    button.style.left = x + '%';
    button.style.top = y + '%';
    const img = new Image();
    img.src = sphere(boss);
    img.alt = '';
    button.append(img);
    button.onclick = () => select(boss);
    worlds.append(button);
    if (i) drawLink(slots[i-1],slots[i]);
  });
  document.querySelector('nav output').textContent = (page + 1) + '/' + pageCount;
  select(visible[0]);
}

document.querySelector('#prev').onclick = () => showPage(page - 1);
document.querySelector('#next').onclick = () => showPage(page + 1);
showPage(0);
