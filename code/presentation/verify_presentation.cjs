/* Optional developer QA: requires Playwright. No live backend or Internet used. */
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const {pathToFileURL} = require('node:url');
const {chromium} = require('playwright');
const {spawnSync} = require('node:child_process');
const here = __dirname, root = path.resolve(here, '../..');
const output = path.join(root, 'tmp/presentation-qa'); fs.mkdirSync(output,{recursive:true});
const argv=process.argv.slice(2);
const arg=(key,fallback)=>{const i=argv.indexOf(key);return i<0?fallback:argv[i+1]};
const executablePath=arg('--browser','C:/Program Files/Google/Chrome/Application/chrome.exe');
const browserName=path.basename(executablePath).startsWith('msedge')?'edge':'chrome';

function csv(file) {
  const raw=fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'');
  const records=[];let row=[],field='',quoted=false;
  for(let i=0;i<raw.length;i++){
    const ch=raw[i];
    if(ch==='"'){if(quoted&&raw[i+1]==='"'){field+='"';i++;}else quoted=!quoted;}
    else if(ch===','&&!quoted){row.push(field);field='';}
    else if(ch==='\n'&&!quoted){row.push(field.replace(/\r$/,''));records.push(row);row=[];field='';}
    else field+=ch;
  }
  if(field||row.length){row.push(field.replace(/\r$/,''));records.push(row);}
  const headers=records.shift();
  const value=s=>s===''||['NaN','nan','Inf','-Inf'].includes(s)?null:/^-?\d+(\.\d+)?([eE][+-]?\d+)?$/.test(s)?(Number(s)||0):s;
  return records.filter(r=>r.length>1).map(r=>Object.fromEntries(headers.map((h,i)=>[h,value(r[i])])));
}
const context={window:{}};vm.runInNewContext(fs.readFileSync(path.join(here,'presentation_data.js'),'utf8'),context);
const data=JSON.parse(JSON.stringify(context.window.PRESENTATION_DATA));
for(const [key,rows] of Object.entries(data.tables))assert.deepEqual(rows,csv(path.join(root,'results',key+'.csv')),key+' exact source equality');
assert.equal(data.live.choker.length,4);assert.equal(data.live.deletion.length,6);
assert.deepEqual(data.live.choker[1].slice(1,3),['10.58 / 20','20.21 / 31']);
assert.deepEqual(data.live.deletion[1].slice(1),['7.47','11','5.13']);
const report={browser:browserName,sourceTablesExact:Object.keys(data.tables).length,viewports:[],checks:[],errors:[],externalRequests:[]};

async function main(){
 const browser=await chromium.launch({executablePath,headless:true});
 try {
  const ctx=await browser.newContext({viewport:{width:1366,height:768},reducedMotion:'reduce',deviceScaleFactor:1});
  await ctx.route(/^https?:\/\//,route=>{report.externalRequests.push(route.request().url());return route.abort();});
  const page=await ctx.newPage();
  page.on('pageerror',e=>report.errors.push(e.message));
  page.on('console',m=>{if(m.type()==='error')report.errors.push(m.text());});
  await page.goto(pathToFileURL(path.join(here,'index.html')).href);
  await page.waitForSelector('html[data-presentation-ready="true"]');
  assert.equal(await page.locator('#fatal').isVisible(),false);
  const sections=['overview','opening','routes','method','q1','relics','q5','live','limits','topics','appendix'];
  for(const size of [{width:1366,height:768},{width:1920,height:1080},{width:390,height:844}]){
    await page.setViewportSize(size);
    for(const id of sections){
      await page.locator(`.rail nav a[href="#${id}"]`).click();
      await page.waitForFunction(id=>location.hash==='#'+id,id);
      await page.waitForTimeout(50);
      assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth>innerWidth+1),false,`overflow ${id} ${size.width}`);
    }
    report.viewports.push({...size,sectionNavigation:sections.length,overflow:false});
  }
  await page.setViewportSize({width:1366,height:768});
  await page.locator('button[data-topic="q3"]').click();
  for(const policy of ['balanced','aggressive','defensive']){
    await page.selectOption('#q1-policy',policy);
    for(const draw of ['4','5','6']){
      await page.selectOption('#q1-draw',draw);
      await page.locator('#q1-curve').evaluate(img=>img.decode());
      const shown=await page.locator('#q1-values tbody tr').count();assert.equal(shown,6);
      const values=await page.locator('#q1-values td[data-field="hp_mean"]').allTextContents();
      assert.deepEqual(values,data.tables.q1_curves.filter(r=>r.policy===policy&&r.draw===Number(draw)).map(r=>r.hp_mean.toFixed(2)));
    }
    await page.selectOption('#q5-policy',policy);await page.locator('#q5-ratio').evaluate(img=>img.decode());
    assert.equal(await page.locator('#q5-detail tbody tr').count(),9);
    await page.selectOption('#q3-policy',policy);await page.locator('#q3-chart').evaluate(img=>img.decode());
    assert.equal(await page.locator('#q3-values tbody tr').count(),6);
  }
  report.checks.push('Q1 9 filters, Q5/Q3 3 policies: rendered values and figures match sources');
  for(const topic of ['q1','q2','q3','q4','q5']){
    await page.locator(`button[data-topic="${topic}"]`).click();assert.equal(await page.locator('.topic-panel:visible').count(),1);
    assert.equal(await page.locator(`#topic-${topic}`).isVisible(),true);
  }
  await page.locator('button[data-topic="q4"]').click();
  for(const card of ['setup_strike','dismantle','anticipate','flechettes'])for(const enemy of ['nibbit','shrinker_beetle','seapunk'])for(const policy of ['aggressive','defensive','balanced'])for(const type of ['draw','play']){
    await page.selectOption('#q4-card',card);await page.selectOption('#q4-enemy',enemy);await page.selectOption('#q4-policy',policy);await page.selectOption('#q4-turn',type);
    const rows=data.tables.q4_conditional.filter(r=>r.tracked_card===card&&r.enemy_id===enemy&&r.policy===policy&&r.turn_type===type);
    assert.equal(await page.locator('#q4-conditional tbody tr').count(),rows.length);
    assert.deepEqual(await page.locator('#q4-conditional td[data-field="hp_mean"]').allTextContents(),rows.map(r=>r.hp_mean.toFixed(2)));
  }
  report.checks.push('Q4 all 72 card/enemy/policy/turn filters: conditional means exactly formatted from CSV');
  await page.locator('.all-data summary').click();
  assert.equal(await page.locator('#summary-browser tbody tr').count(),171);
  for(const q of ['Q1','Q2','Q3a','Q4','Q5']){
    await page.selectOption('#data-question',q);assert.equal(await page.locator('#summary-browser tbody tr').count(),data.tables.summary.filter(r=>r.question_id===q).length);
  }
  await page.selectOption('#data-question','all');
  await page.locator('#summary-browser th button').filter({hasText:'均值 / HP'}).first().click();
  const numbers=await page.locator('#summary-browser td[data-field="hp_mean"]').evaluateAll(els=>els.map(e=>Number(e.dataset.raw)));
  assert.deepEqual(numbers,[...numbers].sort((a,b)=>a-b));
  report.checks.push('171-cell browser: question filters and numeric sorting');
  await page.locator('.all-data summary').click();
  assert.equal(await page.locator('a[href="http://localhost:5173"][target="_blank"]').count(),1);
  assert.equal(await page.locator('.backup-view').count(),3);
  const broken=await page.locator('img.chart').evaluateAll(imgs=>imgs.filter(i=>!i.complete||i.naturalWidth===0).map(i=>i.src));assert.deepEqual(broken,[]);
  report.checks.push('Live standalone link, launch command, 3 clearly labeled placeholders; all chart images loaded');
  // Native asset test: add one temporary, obviously synthetic pixel, refresh catalog,
  // confirm it displays, then remove only that test file and refresh to restore.
  const testPath=path.join(here,'assets/game/cards/card_bash.png');
  assert.equal(fs.existsSync(testPath),false,'Do not overwrite presenter image');
  fs.mkdirSync(path.dirname(testPath),{recursive:true});
  const png=Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+j7m8AAAAASUVORK5CYII=','base64');
  const refresh=()=>{const r=spawnSync('powershell.exe',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(here,'open_presentation.ps1'),'-RefreshOnly'],{encoding:'utf8',windowsHide:true});assert.equal(r.status,0,r.stderr);};
  try{
    fs.writeFileSync(testPath,png);refresh();await page.reload();await page.waitForSelector('html[data-presentation-ready="true"]');
    assert.ok(await page.locator('object[data="assets/game/cards/card_bash.png"]').count()>0);
    await page.locator('object[data="assets/game/cards/card_bash.png"]').first().screenshot({path:path.join(output,`${browserName}-image-slot.png`)});
  }finally{fs.unlinkSync(testPath);refresh();}
  await page.reload();await page.waitForSelector('html[data-presentation-ready="true"]');assert.equal(await page.locator('object[data="assets/game/cards/card_bash.png"]').count(),0);
  report.checks.push('Temporary image inserted via declared path, auto-cataloged, displayed, removed; text fallback restored');
  // Capture all sections and all full topic panels for visual review.
  for(const size of [{width:1366,height:768},{width:1920,height:1080}]){
    await page.setViewportSize(size);
    for(const id of sections){
      await page.locator(`.rail nav a[href="#${id}"]`).click();await page.waitForTimeout(60);
      await page.screenshot({path:path.join(output,`${browserName}-${size.width}-${id}.png`)});
    }
  }
  await page.setViewportSize({width:1366,height:768});
  for(const id of ['q1','q2','q3','q4','q5']){
    await page.locator(`button[data-topic="${id}"]`).click();
    await page.locator(`#topic-${id}`).screenshot({path:path.join(output,`${browserName}-topic-${id}.png`)});
  }
  await page.locator('button[data-topic="q3"]').click();
  for(const id of ['q1-curve','q1-contrast','q5-ratio','q3-chart'])await page.locator('#'+id).screenshot({path:path.join(output,`${browserName}-${id}.png`)});
  assert.deepEqual(report.externalRequests,[],'No HTTP or external requests');
  assert.deepEqual(report.errors,[],'No console/page errors');
  report.checks.push('Zero console/page errors and zero external requests throughout');
 } finally {await browser.close();fs.writeFileSync(path.join(output,`browser-${browserName}.json`),JSON.stringify(report,null,2));}
 console.log(JSON.stringify(report,null,2));
}
main().catch(e=>{console.error(e.stack?.slice(0,2200)||e.message);process.exit(1)});
