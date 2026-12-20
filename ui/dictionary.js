'use strict';
const dictNames=['custom_emoji.dict.yaml','custom_phrase.txt'];
function parseRows(source,strict=false) {
  const rows=[],issues=[];
  let body=String(source||'').replace(/^\ufeff/,'').split(/\r?\n/);
  const start=body.findIndex(l=>l.trim()==='...');
  body.slice(start+1).forEach((line,i)=>{
    if(!line.trim()||line.startsWith('#'))return;
    const [text,code,weight='10000',...rest]=line.split('\t');
    if(!code||rest.length||!text.trim()||!/^\d{1,10}$/.test(weight.trim())){issues.push(i+2+start);return}
    rows.push({text:text.trim(),code:code.trim(),weight:+weight});
  });
  if(strict&&issues.length)throw Error('第 '+issues.slice(0,5).join('、')+' 行格式不正确，请使用制表符分隔词条、编码和整数权重。');
  return rows;
}
function rowError(row,kind){
 if(!row.text||row.text.length>128||/[\x00-\x1f]/.test(row.text)||row.text.startsWith('#')||row.text==='...')return '请填写 1 至 128 个字符，不能包含换行、制表符或以 # 开头。';
 if(row.code.length>100||!(kind?/^[a-z]+$/:/^[a-z]+( [a-z]+)*$/).test(row.code))return kind?'短语编码请使用连续的小写英文字母。':'请用小写字母填写拼音，音节间留一个空格。';
 if(row.code==='ii')return '编码 ii 已用于输入统计，请换一个编码。';
 if(!Number.isInteger(row.weight)||row.weight<1||row.weight>2147483647)return '请输入 1 至 2147483647 之间的整数权重。';
}
function dictionary(){
 let kind=0,filter='',cursor=0,sort='source',size=30;
 let sets;
 try{sets=dictNames.map(name=>parseRows(state.files[name],true))}catch(error){
  page.innerHTML=head('我的词库','需要检查文件格式。')+info(esc(error.message))+btn('recover','从备份恢复','backup','tonal');
  $('#recover').onclick=()=>go('backup');return;
 }
 const undo=[];const original=sets.map((_,n)=>serialize(n));
 function markup(){
  page.innerHTML=head('我的词库','添加常用表达、专有名词和符号，调整它们在候选中的优先级。',
    btn('undo','撤销','backup')+btn('apply','保存并部署','check','primary'))+
   `<div class="tools"><div class="tabs"><button id="learn" class="${kind?'':'active'}">可学习词条　${sets[0].length}</button><button id="fixed" class="${kind?'active':''}">固定短语　${sets[1].length}</button></div>
   <div class="spacer"></div>${btn('import','导入','import')}${btn('export','导出','export')}${btn('add','添加词条','add','tonal')}</div>
   <section class="box tablebox"><div class="row">
    <label class="search">${icon('search')}<input aria-label="搜索词条或编码" type="search" placeholder="搜索词条或编码" value="${esc(filter)}"></label>
    <select id="sort" aria-label="排序"><option value="source">词库顺序</option><option value="alpha">编码顺序</option><option value="weight">权重从高到低</option></select></div>
    <table><thead><tr><th>词条</th><th>${kind?'快捷编码':'拼音编码'}</th><th>权重</th><th>操作</th></tr></thead><tbody></tbody></table><div id="empty"></div><div class="pager"></div></section>
    ${info(kind?'固定短语适合邮箱、落款或常用句。输入完整的快捷编码后，短语会出现在候选中。':'可学习词条随主词库一起编译。多音节用空格分隔，例如“shu ru fa”。权重越大，初始排序通常越靠前。')}`;
  $('#sort').value=sort;
  $('#sort').onchange=e=>{sort=e.target.value;cursor=0;draw()};
  $('.search input').oninput=e=>{filter=e.target.value;cursor=0;draw()};
  $('#undo').disabled=!undo.length;
  $('#apply').disabled=!dirty;
  $('#undo').onclick=()=>{const prev=undo.pop();kind=prev.kind;sets[kind]=prev.items;setDirty(original.some((v,n)=>v!==serialize(n)));markup()};
  $('#learn').onclick=()=>tab(0);$('#fixed').onclick=()=>tab(1);
  $('#add').onclick=()=>edit(-1);
  $('#apply').onclick=save;
  $('#import').onclick=importRows;
  $('#export').onclick=()=>rpc('export',{name:kind?'phrases.tsv':'learned.tsv',source:serialize(kind)});
  draw();
 }
 function tab(i){kind=i;cursor=0;filter='';markup()}
 function draw(){
  const needle=filter.trim().toLowerCase();
  const rows=sets[kind].map((r,i)=>({...r,i})).filter(r=>r.text.toLowerCase().includes(needle)||r.code.includes(needle)||r.code.replaceAll(' ','').includes(needle));
  if(sort==='weight')rows.sort((a,b)=>b.weight-a.weight);
  if(sort==='alpha')rows.sort((a,b)=>a.code.localeCompare(b.code));
  const pages=Math.max(1,Math.ceil(rows.length/size));cursor=Math.min(pages-1,cursor);
  $('tbody').innerHTML=rows.slice(cursor*size,cursor*size+size).map(({text,code,weight,i})=>
   `<tr><td>${esc(text)}</td><td>${esc(code)}</td><td>${fmt(weight)}</td><td>${btn('edit'+i,'编辑','edit','icon')}${btn('remove'+i,'删除','del','icon')}</td></tr>`).join('');
  $('#empty').innerHTML=rows.length?'':`<div class="empty">${filter?'未找到匹配的词条，试试拼音编码。':'这里还没有词条。点击“添加词条”开始。'}</div>`;
  $('.pager').innerHTML=`<span>共 ${rows.length} 条　 · 　第 ${cursor+1} / ${pages} 页</span>${btn('prev','上一页','left','icon')}${btn('next','下一页','right','icon')}`;
  $('#prev').disabled=cursor===0;$('#next').disabled=cursor+1>=pages;
  $('#prev').onclick=()=>{cursor--;draw();$('main').scrollTop=0};$('#next').onclick=()=>{cursor++;draw();$('main').scrollTop=0};
  for(const b of $$('tbody button'))b.onclick=()=>{let i=+b.id.match(/\d+/)[0];if(b.id.startsWith('edit'))edit(i);else remove(i)};
 }
 function push(){
   undo.push({kind,items:sets[kind].slice()});if(undo.length>30)undo.shift();setDirty(true);
 }
 function edit(i){
   const item=sets[kind][i]||{text:'',code:'',weight:kind?10000:20000};
   modal.innerHTML=`<h2>${i<0?'添加':'编辑'}${kind?'固定短语':'可学习词条'}</h2><p>${kind?'适合经常输入的固定文字。':'词条参与主词典学习，使用后排序会动态调整。'}</p>
   <form id="editor"><label class="field">词条<input id="text" required maxlength="128" placeholder="${kind?'如　祝工作顺利':'如　输入法'}" value="${esc(item.text)}" autofocus></label>
   <label class="field">${kind?'快捷编码':'拼音编码'}<input id="code" required maxlength="100" placeholder="${kind?'如　gzsl':'如　shu ru fa'}" value="${esc(item.code)}" spellcheck="false"></label>
   <label class="field">权重<input id="weight" type="number" required min="1" max="2147483647" value="${item.weight}"></label>
   <p class="error" role="alert"></p><div class="actions">${btn('cancel','取消')}<button class="primary" type="submit">${i<0?'添加':'完成'}</button></div></form>`;
   $('#cancel').onclick=()=>modal.close();
   $('#editor').onsubmit=e=>{
     e.preventDefault();
     const row={text:$('#text').value.trim(),code:$('#code').value.trim().toLowerCase().replace(/\s+/g,' '),weight:+$('#weight').value};
     let issue=rowError(row,kind);
     if(sets[kind].some((r,n)=>n!==i&&r.text===row.text&&r.code===row.code))issue='词条与编码已存在，请修改原词条。';
     if(issue){$('.error',modal).textContent=issue;return}
     push();if(i<0){sets[kind].unshift(row);cursor=0;filter='';sort='source'}else sets[kind][i]=row;
     modal.close();markup();
   };
   modal.showModal();
 }
 async function remove(i){
   if(await confirmBox('删除该词条？',`将从当前词库中移除“${esc(sets[kind][i].text)}”。保存前可撤销。`,'删除')){
    push();sets[kind].splice(i,1);markup()
   }
 }
 async function importRows(){
   const file=await rpc('import');if(!file)return;
   const incoming=parseRows(file.source,true);
   if(!incoming.length)throw Error('没有可导入的词条。');
   const merged=new Map(sets[kind].map(r=>[r.text+'\t'+r.code,r]));
   for(const row of incoming){
     const err=rowError(row,kind);if(err)throw Error('导入失败。'+err);
     merged.set(row.text+'\t'+row.code,row);
   }
   const added=merged.size-sets[kind].length;
   if(await confirmBox('合并词条？',`将从“${esc(file.name)}”新增 ${added} 条，并更新 ${incoming.length-added} 条重复记录的权重。保存前可撤销。`,'合并')){
     push();sets[kind]=[...merged.values()];cursor=0;filter='';markup()
   }
 }
 function serialize(n){return sets[n].map(r=>[r.text,r.code,r.weight].join('\t')).join('\n')+'\n'}
 async function save(){
   const version=Date.now();
   const header=`# Rime dictionary\n# encoding: utf-8\n---\nname: custom_emoji\nversion: "${version}"\nsort: by_weight\n...\n`;
   const files={};
   if(original[0]!==serialize(0)){
    files[dictNames[0]]=header+serialize(0);
    files['luna_pinyin.extended.dict.yaml']=state.files['luna_pinyin.extended.dict.yaml'].replace(/^version:.*$/m,'version: "'+version+'"');
   }
   if(original[1]!==serialize(1))files[dictNames[1]]='# EIME · UTF-8\n'+serialize(1);
   await apply(files);undo.length=0;original[0]=serialize(0);original[1]=serialize(1);markup()
 }
 markup();
}
