'use strict';
const $=(selector,base=document)=>base.querySelector(selector);
const $$=(selector,base=document)=>[...base.querySelectorAll(selector)];
const page=$('#page'),modal=$('#modal');
const esc=value=>String(value??'').replace(/[<>&"']/g,c=>({'<':'&lt;','>':'&gt;','&':'&amp;','"':'&quot;',"'":'&#39;'}[c]));
const paths={
 home:'M3 10l9-7 9 7v10a1 1 0 01-1 1h-5v-7H9v7H4a1 1 0 01-1-1z',
 dict:'M5 4a2 2 0 012-2h13v19H7a2 2 0 010-4h13M5 4v15M9 7h7m-7 4h4',
 stats:'M3 3v18h18M8 16v-5m5 5V5m5 11V8',
 options:'M3 6h5m4 0h9M3 12h10m4 0h4M3 18h2m4 0h12M8 4v4m9 2v4M5 16v4',
 expert:'M8 5l-6 7 6 7m8-14 6 7-6 7M14 3l-4 18',
 storage:'M4 4h16l2 10v5a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1v-5zM2 14h20M6 17h.1m3 0h.1',
 copy:'M9 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2zM3 16V4a2 2 0 0 1 2-2h10',
 backup:'M4 5v5h5m-5 0a8 8 0 118 10 8 8 0 01-6-3m6-10v5l3 2',
 help:'M21 12a9 9 0 11-18 0 9 9 0 1118 0M9 9a3 3 0 116 0c0 2-3 2-3 5m0 3h.01',
 folder:'M2 6a2 2 0 012-2h6l2 3h8a2 2 0 012 2v9a2 2 0 01-2 2H4a2 2 0 01-2-2z',
 arrow:'M5 12h14m-6-6 6 6-6 6',right:'M9 6l6 6-6 6',left:'M15 6l-6 6 6 6',
 add:'M12 4v16M4 12h16',search:'M16 16l5 5M18 10.5a7.5 7.5 0 11-15 0 7.5 7.5 0 1115 0',
 edit:'M4 16l13-13 4 4-13 13-5 1zM14 6l4 4',del:'M3 6h18m-15 0 1 15h10l1-15M9 6V3h6v3m-5 4v7m4-7v7',
 import:'M12 15V3M7 8l5-5 5 5M3 15v5h18v-5',export:'M12 3v12m-5-5 5 5 5-5M3 15v5h18v-5',
 info:'M21 12a9 9 0 11-18 0 9 9 0 1118 0M12 11v5m0-9v.5',
 check:'M4 12l5 5 11-11', keyboard:'M2 5h20v14H2zM6 9h.1m3 0h.1m3 0h.1m3 0h.1m3 0h.1M6 12h.1m3 0h.1m3 0h.1m3 0h.1m3 0h.1M9 15h6',
 refresh:'M4 4v6h6m-6 0a8 8 0 111 7',
};
const icon=(name)=>`<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${paths[name]}"/></svg>`;
const btn=(id,label,ic,kind='')=>`<button type="button" class="${kind}" id="${id}" title="${esc(label)}" aria-label="${esc(label)}">${ic?icon(ic):''}${kind==='icon'?'':label}</button>`;
const head=(title,caption,buttons='')=>`<header class="head"><div><h1>${title}</h1><p>${caption}</p></div><div class="actions">${buttons}</div></header>`;
const info=(s)=>`<div class="info">${icon('info')}<span>${s}</span></div>`;
const fmt=n=>(n||0).toLocaleString('zh-CN');
let state,current,dirty=false,timer,serial=0;
function setDirty(value){
 if(value===dirty)return;
 dirty=value;rpc('dirty',{value});
}
let pending=new Map();
function rpc(op,data={}){
 return new Promise((resolve,reject)=>{
   let id=++serial; pending.set(id,{resolve,reject});
   chrome.webview.postMessage({id,op,data});
 });
}
chrome.webview.addEventListener('message',({data:m})=>{
 const p=pending.get(m.id);if(!p)return;
 pending.delete(m.id); if(m.error)p.reject(Error(m.error)); else p.resolve(m.result);
});
function toast(message) {
 const s=$('#snack');s.innerText=message;s.classList.add('show');clearTimeout(timer);
 timer=setTimeout(()=>s.classList.remove('show'),3600);
}
window.addEventListener('unhandledrejection',e=>{toast(e.reason.message);e.preventDefault()});
async function work(label,task) {
 const el=$('#busy');el.hidden=false;$('p',el).textContent=label;
 try{return await task()} finally{el.hidden=true}
}
async function apply(files) {
 state=await work('正在保存设置…',()=>rpc('apply',{files,revision:state.revision}));
 setDirty(false);toast('修改已保存');
}
async function toggleReview(){
 const was=state.review;
 state=await work('正在更新选词明细设置…',()=>rpc('review',{enabled:!was}));
 if(state.review!==was)toast(state.review?'已开启中文选词明细':'已停止新增选词明细');
 return state.review;
}
function reviewEnabled(){return state.review}
function countEnabled(){return state.files['counting.txt'].trim()!=='off'}
function confirmBox(title,body,action='确定') {
 return new Promise(resolve=>{
   modal.innerHTML=`<h2>${title}</h2><p>${body}</p><div class="actions">${btn('no','取消')}${btn('yes',action,null,'primary')}</div>`;
   $('#yes').onclick=()=>modal.close('yes');$('#no').onclick=()=>modal.close('no');
   modal.onclose=()=>{modal.onclose=null;resolve(modal.returnValue==='yes')};
   modal.returnValue='';modal.showModal();
 });
}
const labels={home:'概览',dict:'我的词库',stats:'输入统计',options:'输入偏好',expert:'硬核模式',backup:'数据与备份',storage:'存储空间'};
async function go(key) {
 if(dirty&&!await confirmBox('放弃未保存的修改？','离开后，当前页面的修改会丢失。','放弃修改'))return;
 setDirty(false);current=key;
 $$('nav button').forEach(b=>b.classList.toggle('active',b.dataset.key===key));
 $('main').scrollTop=0;page.className=key;
 if(key==='stats'){page.innerHTML='<iframe title="输入统计" src="stats.html"></iframe>';return}
 if(key==='dict')return dictionary();
 if(key==='options'||key==='expert')return options(key==='expert');
 if(key==='backup')return backups();
 if(key==='storage')return storageView();
 await overview();
}
const art=`<svg viewBox="0 0 254 160" fill="none" aria-hidden="true">
<circle cx="143" cy="80" r="76" fill="#a8e4ca"/><path d="M16 105Q86 -10 224 89M45 129Q160 187 243 36" stroke="#77bca0" stroke-width="2" stroke-dasharray="4 6"/>
<g transform="translate(34 48) rotate(-7 80 45)">
<rect y="8" width="167" height="89" rx="19" fill="#174b40"/><rect width="167" height="90" rx="19" fill="#006b59"/>
${[0,1,2].map(r=>Array.from({length:r===2?2:6},(_,i)=>`<rect x="${14+24*i}" y="${13+r*23}" width="19" height="17" rx="5" fill="${r===0&&i===2?'#b8f276':'#eefff7'}"/>`).join('')).join('')}
<rect x="62" y="59" width="66" height="17" rx="5" fill="#eefff7"/><rect x="134" y="59" width="19" height="17" rx="5" fill="#b8f276"/></g>
<g transform="rotate(10 191 37)"><path d="M162 11h58q13 0 13 13v29q0 13-13 13h-25l-20 13V66h-13q-13 0-13-13V24q0-13 13-13" fill="#fff"/>
<path d="M173 30h36v17h-36zM191 20v37" stroke="#006b59" stroke-width="4" stroke-linejoin="round"/></g>
<path d="M38 15l3 10 10 3-10 3-3 10-3-10-10-3 10-3zM221 112l3 8 8 3-8 3-3 8-3-8-8-3 8-3z" fill="#006b59"/></svg>`;
async function overview(){
 const s=await rpc('today');if(current!=='home')return;
 const d=[s.today,s.words,s.keys];
 const count=parseRows(state.files['custom_emoji.dict.yaml']).length+parseRows(state.files['custom_phrase.txt']).length;
 const config=preferences();
 const status=state.running?'服务运行中':'服务未启动';
 const tile=(name,hint)=>`<button class="tile card" data-jump="${name}"><div class="glyph">${icon(name)}</div><span><h3>${labels[name]}</h3><small>${hint}</small></span>${icon('right')}</button>`;
 page.innerHTML=head('概览','管理输入方案、词库与本机统计。',`<span class="tag ${state.running?'':'off'}"><i class="dot"></i>${status}</span>${btn('refresh','刷新','refresh','icon')}`)+
 `<section class="hero"><div><h2>朙月拼音 · ${config.simple?'简化字':'繁体字'}</h2><p>按 <kbd>Win</kbd> + <kbd>空格</kbd> 选择 EIME，按 <kbd>${esc(config.hotkey)}</kbd> 切换方案。</p>
 ${state.running?btn('settings','调整输入偏好','options','primary'):btn('start','启动输入服务','keyboard','primary')}</div>${art}</section>
 <div class="metrics">${[['今日上屏',fmt(d[1]),'字','edit'],['今日按键',fmt(d[2]),'次','keyboard'],['我的词库',fmt(count),'条','dict']].map(([a,b,c,i])=>`<div class="card"><div class="row"><p>${a}</p>${icon(i)}</div><div class="big">${b} <small>${c}</small></div></div>`).join('')}</div>
 <h2>常用功能</h2><div class="tiles">${tile('dict','编辑固定短语和可学习词条')}${tile('stats','查看趋势、分布和每日明细')}${tile('options','调整候选窗、配色和快捷键')}${tile('backup','导入旧统计或恢复配置')}</div>
 <details class="box practice"><summary>试打区</summary><p>切换到 EIME 后试打。离开页面时清空内容，正常的学习和计数仍生效。</p>
 <textarea id="practice" rows="3" autocomplete="off" spellcheck="false" placeholder="试试 nihao、eime 或刚添加的词条"></textarea>
 <div class="row"><small id="length">已输入 0 字</small>${btn('clearPractice','清空')}</div></details>
 ${info('在中文模式输入 <kbd>ii</kbd>，即可在候选框查看今天和累计的字数、按键数。按 <kbd>Esc</kbd> 关闭。')}`;
 $('#practice').oninput=e=>$('#length').textContent='已输入 '+[...e.target.value].length+' 字';
 $('#clearPractice').onclick=()=>{$('#practice').value='';$('#length').textContent='已输入 0 字';$('#practice').focus()};
 for(const b of $$('[data-jump]'))b.onclick=()=>go(b.dataset.jump);
 if($('#settings'))$('#settings').onclick=()=>go('options');
 if($('#start'))$('#start').onclick=async()=>{await rpc('server');setTimeout(()=>$('#refresh')?.click(),1000)};
 $('#refresh').onclick=async()=>{
   const text=$('#practice').value,opened=$('.practice').open;
   state=await rpc('load');await overview();
   if(current==='home'){$('.practice').open=opened;$('#practice').value=text;$('#practice').dispatchEvent(new Event('input'))}
 };
}
async function backups(){
 const list=await rpc('history');if(current!=='backup')return;
 const line=(t,d,b)=>`<div class="line"><div>${t}<small>${d}</small></div>${b}</div>`;
 page.innerHTML=head('数据与备份','EIME 的配置、学习记录和统计保存在这台电脑上。',btn('folder','用户文件夹','folder','tonal'))+
 `<section class="box"><h2>迁移与维护</h2>
 ${line('中文选词明细',state.review?'已开启。保存中文候选的拼音与选词键，可在统计页查看。':'默认关闭。可选用当前 Windows 账户保护拼音和选词键信息。',btn('review',state.review?'关闭明细':'开启明细','keyboard'))}
 ${!state.review?line('清除选词明细','只清除 EIME 的中文选词记录，保留数字、时间和旧数据。',btn('purge','清除','del','danger')):''}
 ${line('导入 Rime-input-count',state.linked?'已关联旧目录。再次导入将替换旧统计快照。':'读取日汇总、分钟流水和月归档，旧文件保持原样。',btn('legacy','选择目录','import'))}
 ${state.linked?line('旧明细关联','解除后保留已导入的统计数字，停止读取旧目录的明细。',btn('unlink','解除关联')):''}
 ${line('同步用户词典','使用 Rime 的本地同步目录备份、合并学习记录。',btn('sync','立即同步','refresh'))}
 ${line('重新部署','手动调整方案与 Lua 后，重新编译并载入。',btn('rebuild','重新部署','refresh'))}
 ${line('输入偏好','导入或导出偏好，不包含词库、统计或学习数据。',`<div class="actions">${btn('readPref','导入','import')}${btn('savePref','导出','export')}</div>`)}
 </section><section class="box"><div class="row"><h2>配置备份</h2><small>共 ${list.length} 份</small></div><p>每次保存前自动备份词库和偏好。恢复时保留当前统计与学习数据。</p>
 ${list.length?list.map(id=>line(id.replace(/^(\d{4})(\d\d)(\d\d)-(\d\d)(\d\d)(\d\d)-(\d+)$/,'$1 年 $2 月 $3 日　$4∶$5∶$6 · $7'),'自动备份',btn('restore'+id,'恢复','backup'))).join(''):'<div class="empty">首次保存设置后，会在这里显示可恢复的版本。</div>'}</section>`;
 $('#review').onclick=async()=>{await toggleReview();backups()};
 if($('#purge'))$('#purge').onclick=async()=>{if(await rpc('clearReview'))toast('已清除 EIME 中文选词明细')};
 $('#folder').onclick=()=>rpc('folder');
 if($('#unlink'))$('#unlink').onclick=async()=>{
   if(await confirmBox('解除旧明细关联？','保留导入的数字与原始目录，以后可重新导入关联。','解除关联')){
     state=await rpc('unlink');backups();toast('已解除关联')
   }
 };
 for(let op of ['sync','rebuild','legacy'])$('#'+op).onclick=async()=>{
  let next=await work('正在处理本地数据…',()=>rpc(op));if(next){state=next;toast('操作已完成');backups()}
 };
 for(const id of list)$('#restore'+id).onclick=async()=>{
   if(await confirmBox('恢复这份配置？','当前词库和偏好会先备份，随后加载所选版本。','恢复')) {
     state=await work('正在恢复…',()=>rpc('restore',{name:id}));toast('已恢复配置');backups()
   }
 };
 $('#savePref').onclick=()=>rpc('export',{name:'eime-profile.json',source:JSON.stringify(preferences(),null,2)});
 $('#readPref').onclick=async()=>{
   const f=await rpc('import');if(!f)return;
   let v;try{v=JSON.parse(f.source)}catch{throw Error('无法读取偏好文件，请选择导出的 JSON 文件。')}
   if(!v||typeof v!=='object'||!('pageSize' in v))throw Error('这不是 EIME 偏好文件。');
   const p=validate({...defaults,...v});
   if(await confirmBox('应用导入的偏好？','请只导入可信配置。现有偏好将自动备份。','应用')){await apply(configFiles(p));backups()}
 };
}
document.addEventListener('DOMContentLoaded',async()=>{
 $('nav').innerHTML=Object.entries(labels).map(([k,v])=>`<button data-key="${k}">${icon(k)}${v}</button>`).join('');
 for(let b of $$('nav button'))b.onclick=()=>go(b.dataset.key);
 $('#open').insertAdjacentHTML('afterbegin',icon('folder'));$('#open').onclick=()=>rpc('folder');
 $('#guide').insertAdjacentHTML('afterbegin',icon('help'));$('#guide').onclick=()=>rpc('help');
 state=await rpc('load');
 $('#version').textContent='EIME  '+state.version+'  ·  x64';
 await go(state.view);
});
